using ChatApi.Application;

using Microsoft.AspNetCore.SignalR;

namespace ChatApi.Hubs;

public sealed class ChatHub : Hub
{
    private readonly SessionService _sessions;
    private readonly PresenceService _presence;
    private readonly MatchQueue _queue;

    public ChatHub(
        SessionService sessions,
        PresenceService presence,
        MatchQueue queue)
    {
        _sessions = sessions;
        _presence = presence;
        _queue = queue;
    }

    public override async Task OnConnectedAsync()
    {
        HttpContext? httpContext = Context.GetHttpContext();

        string? token =
            httpContext?.Request.Cookies["affinity_session"];

        Guid? userId =
            await _sessions.GetCurrentUserIdAsync(token);

        if (userId is null)
        {
            Context.Abort();
            return;
        }

        await _queue.Gate.WaitAsync();

        try
        {
            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                UserGroup(userId.Value));

            Context.Items["UserId"] = userId.Value;

            _presence.Connect(
                userId.Value,
                Context.ConnectionId);

            Console.WriteLine(
                $"[CONNECT] User: {userId.Value}");
        }
        finally
        {
            _queue.Gate.Release();
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(
        Exception? exception)
    {
        if (Context.Items.TryGetValue(
            "UserId", out object? value) &&
            value is Guid userId)
        {
            await _queue.Gate.WaitAsync();

            try
            {
                bool lastConnection =
                    _presence.Disconnect(
                        userId,
                        Context.ConnectionId);

                Console.WriteLine(
                    $"[DISCONNECT] User: {userId}, " +
                    $"Last connection: {lastConnection}");

                if (lastConnection)
                {
                    _queue.Entries.Remove(userId);
                }
            }
            finally
            {
                _queue.Gate.Release();
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    public static string UserGroup(Guid userId)
    {
        return $"user:{userId:D}";
    }
}