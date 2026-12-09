using ChatApi;
using ChatApi.Application;
using ChatApi.Application.Exceptions;
using ChatApi.Application.Models;
using ChatApi.Contracts;
using ChatApi.Data;
using ChatApi.Data.Entities;
using ChatApi.Data.Models;
using ChatApi.Data.Repositories;
using ChatApi.Hubs;
using Microsoft.EntityFrameworkCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddScoped<ChatService>();
builder.Services.AddScoped<
    IMessageRepository,
    MessageRepository>();

string connectionString =
    builder.Configuration.GetConnectionString("AffinityDb")
    ?? throw new InvalidOperationException(
        "Не настроена строка подключения AffinityDb."
    );

builder.Services.AddDbContext<AffinityDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddScoped<IInterestRepository, InterestRepository>();
builder.Services.AddScoped<InterestService>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<
    IAnonymousSessionRepository,
    AnonymousSessionRepository>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<IChatRepository, ChatRepository>();
builder.Services.AddScoped<ActiveChatService>();
builder.Services.AddSingleton<MatchQueue>();
builder.Services.AddScoped<MatchingService>();
builder.Services.AddSignalR();
builder.Services.AddSingleton<ChatNotifier>();
builder.Services.AddSingleton<PresenceService>();
builder.Services.AddHostedService<
    DisconnectCleanupService>();
builder.Services.AddScoped<
    ISaveRequestRepository,
    SaveRequestRepository>();
builder.Services.AddScoped<SaveRequestService>();
builder.Services.AddScoped<
    IReportRepository,
    ReportRepository>();

builder.Services.AddScoped<ReportService>();

builder.Services.AddSingleton<
    AdminAuthorizationService>();
builder.Services.AddScoped<StartupCleanupService>();

WebApplication app = builder.Build();

await using (AsyncServiceScope scope =
             app.Services.CreateAsyncScope())
{
    StartupCleanupService cleanup =
        scope.ServiceProvider
            .GetRequiredService<StartupCleanupService>();

    await cleanup.CleanupAsync();
}

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.StatusCode =
            StatusCodes.Status500InternalServerError;

        await context.Response.WriteAsJsonAsync(new
        {
            code = "INTERNAL_ERROR",
            message = "Внутренняя ошибка сервера",
        });
    });
});

app.MapGet("/api/interests", async (
    InterestService service) =>
{
    List<Interest> interests = await service.GetAllAsync();

    return Results.Ok(new
    {
        interests = interests.Select(i => new
        {
            id = i.Id,
            name = i.Name,
        }),
    });
});

app.MapGet("/api/users/me/interests", async (
    HttpContext context,
    SessionService sessionService,
    InterestService interestService) =>
{
    Guid? userId = await sessionService.GetCurrentUserIdAsync(
        context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return Results.Json(
            new
            {
                code = "UNAUTHORIZED",
                message = "Требуется авторизация",
            },
            statusCode: StatusCodes.Status401Unauthorized);
    }

    List<int> interestIds =
        await interestService.GetMyInterestsAsync(userId.Value);

    return Results.Ok(new
    {
        interestIds,
    });
});

app.MapPut("/api/users/me/interests", async (
    HttpContext context,
    InterestSelectionRequest request,
    SessionService sessionService,
    InterestService interestService) =>
{
    Guid? userId = await sessionService.GetCurrentUserIdAsync(
        context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return Results.Json(
            new
            {
                code = "UNAUTHORIZED",
                message = "Требуется авторизация",
            },
            statusCode: StatusCodes.Status401Unauthorized);
    }

    try
    {
        List<int> interestIds =
            await interestService.ReplaceMyInterestsAsync(
                userId.Value,
                request.InterestIds);

        return Results.Ok(new
        {
            interestIds,
        });
    }
    catch (ArgumentException e)
    {
        return Results.BadRequest(new
        {
            code = "VALIDATION_ERROR",
            message = e.Message,
            details = new Dictionary<string, string>
            {
                ["interestIds"] = e.Message,
            },
        });
    }
    catch (InvalidOperationException e)
    {
        return Results.Conflict(new
        {
            code = "INVALID_STATE",
            message = e.Message,
        });
    }
});

app.MapPost("/api/sessions", async (
    HttpContext context,
    SessionService sessionService) =>
{
    const string cookieName = "affinity_session";

    string? token = context.Request.Cookies[cookieName];

    if (!string.IsNullOrEmpty(token))
    {
        SessionResult? existing =
            await sessionService.RenewAsync(token);

        if (existing is not null)
        {
            SetSessionCookie(context, existing);

            return Results.Ok(new
            {
                userId = existing.UserId,
                nickname = existing.Nickname,
                expiresAt = existing.ExpiresAt,
            });
        }
    }

    // Новая сессия требует JSON с nickname.
    if (!context.Request.HasJsonContentType())
    {
        return Results.BadRequest(new
        {
            code = "VALIDATION_ERROR",
            message = "Для создания сессии требуется JSON с nickname.",
        });
    }

    CreateSessionRequest? request;

    try
    {
        request = await context.Request.ReadFromJsonAsync<
            CreateSessionRequest>();
    }
    catch (System.Text.Json.JsonException)
    {
        return Results.BadRequest(new
        {
            code = "VALIDATION_ERROR",
            message = "Некорректный JSON.",
        });
    }

    try
    {
        SessionResult created =
            await sessionService.CreateAsync(request?.Nickname);

        SetSessionCookie(context, created);

        return Results.Json(
            new
            {
                userId = created.UserId,
                nickname = created.Nickname,
                expiresAt = created.ExpiresAt,
            },
            statusCode: StatusCodes.Status201Created);
    }
    catch (NicknameTakenException e)
    {
        return Results.Conflict(new
        {
            code = "NICKNAME_TAKEN",
            message = e.Message,
        });
    }
    catch (ArgumentException e)
    {
        return Results.BadRequest(new
        {
            code = "VALIDATION_ERROR",
            message = e.Message,
            details = new Dictionary<string, string>
            {
                ["nickname"] = e.Message,
            },
        });
    }
});

// Восстановление активного временного чата после повторного подключения.
// Сначала проверяем cookie: userId никогда не принимаем от клиента.
app.MapGet("/api/chats/active", async (
    HttpContext context,
    SessionService sessionService,
    ActiveChatService activeChatService) =>
{
    Guid? userId = await sessionService.GetCurrentUserIdAsync(
        context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return Results.Json(
            new
            {
                code = "UNAUTHORIZED",
                message = "Требуется авторизация",
            },
            statusCode: StatusCodes.Status401Unauthorized
        );
    }

    ActiveChatInfo? chat = await activeChatService.GetActiveForUserAsync(userId.Value);
    if (chat is null)
    {
        return Results.NotFound(new { code = "NOT_FOUND", message = "Активный чат не найден." });
    }

    return Results.Ok(new
    {
        id = chat.Id,
        peerNickname = chat.PeerNickname,
        status = chat.Status,
        startedAt = chat.StartedAt,
        endedAt = chat.EndedAt,
    });
});

app.MapPost("/api/match-searches", async (
    HttpContext context,
    CreateMatchSearchRequest request,
    SessionService sessionService,
    MatchingService matchingService) =>
{
    Guid? userId =
        await sessionService.GetCurrentUserIdAsync(
            context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return MatchUnauthorized();
    }

    try
    {
        MatchSearchInfo search = await matchingService.StartAsync(
            userId.Value,
            request.NextChatId);

        return Results.Json(
            search,
            statusCode: StatusCodes.Status201Created);
    }
    catch (InvalidOperationException e)
    {
        return Results.Conflict(new
        {
            code = "INVALID_STATE",
            message = e.Message,
        });
    }
});

app.MapGet("/api/match-searches/current", async (
    HttpContext context,
    SessionService sessionService,
    MatchingService matchingService) =>
{
    Guid? userId =
        await sessionService.GetCurrentUserIdAsync(
            context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return MatchUnauthorized();
    }

    MatchSearchInfo? search = await matchingService.GetCurrentAsync(
        userId.Value);

    if (search is null)
    {
        return MatchNotFound();
    }

    return Results.Ok(search);
});

app.MapPatch("/api/match-searches/current", async (
    HttpContext context,
    ExpandMatchSearchRequest request,
    SessionService sessionService,
    MatchingService matchingService) =>
{
    Guid? userId =
        await sessionService.GetCurrentUserIdAsync(
            context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return MatchUnauthorized();
    }

    if (!request.Expanded)
    {
        return Results.BadRequest(new
        {
            code = "VALIDATION_ERROR",
            message = "Expanded должен иметь значение true.",
        });
    }

    try
    {
        MatchSearchInfo search = await matchingService.ExpandAsync(
            userId.Value);

        return Results.Ok(search);
    }
    catch (KeyNotFoundException)
    {
        return MatchNotFound();
    }
    catch (InvalidOperationException e)
    {
        return Results.Conflict(new
        {
            code = "INVALID_STATE",
            message = e.Message,
        });
    }
});

app.MapDelete("/api/match-searches/current", async (
    HttpContext context,
    SessionService sessionService,
    MatchingService matchingService) =>
{
    Guid? userId =
        await sessionService.GetCurrentUserIdAsync(
            context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return MatchUnauthorized();
    }

    bool cancelled =
        await matchingService.CancelAsync(userId.Value);

    if (!cancelled)
    {
        return MatchNotFound();
    }

    return Results.NoContent();
});

static IResult MatchUnauthorized()
{
    return Results.Json(
        new
        {
            code = "UNAUTHORIZED",
            message = "Требуется авторизация",
        },
        statusCode: StatusCodes.Status401Unauthorized);
}

static IResult MatchNotFound()
{
    return Results.NotFound(new
    {
        code = "NOT_FOUND",
        message = "Активный поиск не найден.",
    });
}

app.MapPost("/api/chats/{chatId:guid}/messages", async (
    Guid chatId,
    HttpContext context,
    CreateChatMessageRequest request,
    SessionService sessionService,
    ChatService chatService) =>
{
    Guid? userId =
        await sessionService.GetCurrentUserIdAsync(
            context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return Results.Json(
            new
            {
                code = "UNAUTHORIZED",
                message = "Требуется авторизация",
            },
            statusCode: StatusCodes.Status401Unauthorized);
    }

    try
    {
        MessageResponse message =
            await chatService.SendMessageAsync(
                userId.Value,
                chatId,
                request.Text);

        return Results.Json(
            message,
            statusCode: StatusCodes.Status201Created);
    }
    catch (ArgumentException e)
    {
        return Results.BadRequest(new
        {
            code = "VALIDATION_ERROR",
            message = e.Message,
            details = new Dictionary<string, string>
            {
                ["text"] = e.Message,
            },
        });
    }
    catch (KeyNotFoundException e)
    {
        return Results.NotFound(new
        {
            code = "NOT_FOUND",
            message = e.Message,
        });
    }
    catch (InvalidOperationException e)
    {
        return Results.Conflict(new
        {
            code = "INVALID_STATE",
            message = e.Message,
        });
    }
});

app.MapGet("/api/chats/{chatId:guid}/messages", async (
    Guid chatId,
    HttpContext context,
    SessionService sessionService,
    ChatService chatService) =>
{
    Guid? userId =
        await sessionService.GetCurrentUserIdAsync(
            context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return Results.Json(
            new
            {
                code = "UNAUTHORIZED",
                message = "Требуется авторизация",
            },
            statusCode: StatusCodes.Status401Unauthorized);
    }

    try
    {
        List<MessageResponse> messages =
            await chatService.GetMessagesAsync(
                userId.Value,
                chatId);

        return Results.Ok(new
        {
            messages,
        });
    }
    catch (KeyNotFoundException e)
    {
        return Results.NotFound(new
        {
            code = "NOT_FOUND",
            message = e.Message,
        });
    }
});

app.MapHub<ChatHub>("/hubs/chat");

app.MapDelete("/api/chats/{chatId:guid}", async (
    Guid chatId,
    HttpContext context,
    SessionService sessionService,
    ChatService chatService) =>
{
    Guid? userId =
        await sessionService.GetCurrentUserIdAsync(
            context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return Results.Json(
            new
            {
                code = "UNAUTHORIZED",
                message = "Требуется авторизация",
            },
            statusCode: StatusCodes.Status401Unauthorized);
    }

    try
    {
        await chatService.EndChatAsync(
            userId.Value,
            chatId);

        return Results.NoContent();
    }
    catch (KeyNotFoundException e)
    {
        return Results.NotFound(new
        {
            code = "NOT_FOUND",
            message = e.Message,
        });
    }
    catch (InvalidOperationException e)
    {
        return Results.Conflict(new
        {
            code = "INVALID_STATE",
            message = e.Message,
        });
    }
});

app.MapGet("/api/chats/{chatId:guid}/save-requests", async (
    Guid chatId,
    HttpContext context,
    SessionService sessions,
    SaveRequestService service) =>
{
    Guid? userId = await sessions.GetCurrentUserIdAsync(
        context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return MatchUnauthorized();
    }

    try
    {
        return Results.Ok(
            await service.GetCurrentAsync(
                userId.Value,
                chatId));
    }
    catch (KeyNotFoundException e)
    {
        return SaveNotFound(e.Message);
    }
});

app.MapPost("/api/chats/{chatId:guid}/save-requests", async (
    Guid chatId,
    HttpContext context,
    SessionService sessions,
    SaveRequestService service) =>
{
    Guid? userId = await sessions.GetCurrentUserIdAsync(
        context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return MatchUnauthorized();
    }

    try
    {
        SaveRequestResponse result =
            await service.CreateAsync(
                userId.Value,
                chatId);

        return Results.Json(
            result,
            statusCode: result.ChatSaved
                ? StatusCodes.Status200OK
                : StatusCodes.Status201Created);
    }
    catch (KeyNotFoundException e)
    {
        return SaveNotFound(e.Message);
    }
    catch (InvalidOperationException e)
    {
        return SaveConflict(e.Message);
    }
});

app.MapPatch(
    "/api/chats/{chatId:guid}/save-requests/{requestId:guid}",
    async (
        Guid chatId,
        Guid requestId,
        HttpContext context,
        SaveRequestDecision request,
        SessionService sessions,
        SaveRequestService service) =>
{
    Guid? userId = await sessions.GetCurrentUserIdAsync(
        context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return MatchUnauthorized();
    }

    try
    {
        return Results.Ok(
            await service.RespondAsync(
                userId.Value,
                chatId,
                requestId,
                request.Decision));
    }
    catch (ArgumentException e)
    {
        return Results.BadRequest(new
        {
            code = "VALIDATION_ERROR",
            message = e.Message,
            details = new Dictionary<string, string>
            {
                ["decision"] = e.Message,
            },
        });
    }
    catch (KeyNotFoundException e)
    {
        return SaveNotFound(e.Message);
    }
    catch (InvalidOperationException e)
    {
        return SaveConflict(e.Message);
    }
});

app.MapGet("/api/chats", async (
    HttpContext context,
    SessionService sessions,
    IChatRepository chats) =>
{
    Guid? userId = await sessions.GetCurrentUserIdAsync(
        context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return MatchUnauthorized();
    }

    return Results.Ok(new
    {
        chats = await chats.GetSavedForUserAsync(
            userId.Value),
    });
});

app.MapGet("/api/chats/{chatId:guid}", async (
    Guid chatId,
    HttpContext context,
    SessionService sessions,
    IChatRepository chats) =>
{
    Guid? userId = await sessions.GetCurrentUserIdAsync(
        context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return MatchUnauthorized();
    }

    ActiveChatInfo? chat =
        await chats.GetAvailableChatAsync(
            userId.Value,
            chatId);

    if (chat is null)
    {
        return SaveNotFound("Чат не найден или недоступен.");
    }

    return Results.Ok(chat);
});

static IResult SaveNotFound(string message)
{
    return Results.NotFound(new
    {
        code = "NOT_FOUND",
        message,
    });
}

static IResult SaveConflict(string message)
{
    return Results.Conflict(new
    {
        code = "INVALID_STATE",
        message,
    });
}

app.MapPost("/api/reports", async (
    HttpContext context,
    CreateReportRequest request,
    SessionService sessions,
    ReportService service) =>
{
    Guid? userId = await sessions.GetCurrentUserIdAsync(
        context.Request.Cookies["affinity_session"]);

    if (userId is null)
    {
        return MatchUnauthorized();
    }

    try
    {
        ReportResponse report =
            await service.CreateAsync(
                userId.Value,
                request);

        return Results.Json(
            report,
            statusCode: StatusCodes.Status201Created);
    }
    catch (ArgumentException e)
    {
        return Results.BadRequest(new
        {
            code = "VALIDATION_ERROR",
            message = e.Message,
        });
    }
    catch (KeyNotFoundException e)
    {
        return SaveNotFound(e.Message);
    }
    catch (InvalidOperationException e)
    {
        return SaveConflict(e.Message);
    }
});

app.MapGet("/api/admin/reports", async (
    HttpContext context,
    AdminAuthorizationService admin,
    ReportService service) =>
{
    if (!admin.IsAuthorized(context))
    {
        return MatchUnauthorized();
    }

    return Results.Ok(new
    {
        reports = await service.GetAllAsync(),
    });
});

app.MapGet("/api/admin/reports/{reportId:guid}", async (
    Guid reportId,
    HttpContext context,
    AdminAuthorizationService admin,
    ReportService service) =>
{
    if (!admin.IsAuthorized(context))
    {
        return MatchUnauthorized();
    }

    try
    {
        return Results.Ok(
            await service.GetDetailAsync(reportId));
    }
    catch (KeyNotFoundException e)
    {
        return SaveNotFound(e.Message);
    }
});

app.MapPatch("/api/admin/reports/{reportId:guid}", async (
    Guid reportId,
    HttpContext context,
    ReviewReportRequest request,
    AdminAuthorizationService admin,
    ReportService service) =>
{
    if (!admin.IsAuthorized(context))
    {
        return MatchUnauthorized();
    }

    try
    {
        return Results.Ok(
            await service.ReviewAsync(
                reportId,
                request.Status));
    }
    catch (ArgumentException e)
    {
        return Results.BadRequest(new
        {
            code = "VALIDATION_ERROR",
            message = e.Message,
        });
    }
    catch (KeyNotFoundException e)
    {
        return SaveNotFound(e.Message);
    }
    catch (InvalidOperationException e)
    {
        return SaveConflict(e.Message);
    }
});

app.Run();

static void SetSessionCookie(
    HttpContext context,
    SessionResult session)
{
    context.Response.Cookies.Append(
        "affinity_session",
        session.Token,
        new CookieOptions
        {
            HttpOnly = true,
            Secure = !context.RequestServices
                .GetRequiredService<IHostEnvironment>()
                .IsDevelopment(),
            SameSite = SameSiteMode.Lax,
            Path = "/",
            Expires = new DateTimeOffset(session.ExpiresAt),
            MaxAge = TimeSpan.FromDays(30),
        });
}