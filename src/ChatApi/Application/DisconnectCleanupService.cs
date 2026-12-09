using ChatApi.Data.Models;
using ChatApi.Data.Repositories;

namespace ChatApi.Application;

public sealed class DisconnectCleanupService
    : BackgroundService
{
    private readonly PresenceService _presence;
    private readonly MatchQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DisconnectCleanupService> _logger;

    public DisconnectCleanupService(
        PresenceService presence,
        MatchQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<DisconnectCleanupService> logger)
    {
        _presence = presence;
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new PeriodicTimer(
            TimeSpan.FromSeconds(1));

        while (await timer.WaitForNextTickAsync(
            stoppingToken))
        {
            try
            {
                await CleanupAsync(stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                _logger.LogError(
                    e,
                    "Ошибка обработки отключённых пользователей.");
            }
        }
    }

    private async Task CleanupAsync(
        CancellationToken cancellationToken)
    {
        await _queue.Gate.WaitAsync(cancellationToken);

        try
        {
            List<Guid> expiredUsers = _presence.DisconnectedAt
                .Where(entry =>
                    DateTime.UtcNow - entry.Value
                    >= TimeSpan.FromSeconds(15))
                .Select(entry => entry.Key)
                .ToList();

            if (expiredUsers.Count == 0)
            {
                return;
            }

            foreach (Guid userId in expiredUsers)
            {
                if (_presence.IsOnline(userId))
                {
                    _presence.DisconnectedAt.Remove(userId);
                    continue;
                }

                await using AsyncServiceScope scope =
                    _scopeFactory.CreateAsyncScope();

                IChatRepository chats = scope.ServiceProvider
                    .GetRequiredService<IChatRepository>();

                ChatService chatService = scope.ServiceProvider
                     .GetRequiredService<ChatService>();

                ActiveChatInfo? activeChat =
                    await chats.GetActiveForUserAsync(userId);

                if (activeChat is not null)
                {
                    await chatService.EndChatCoreAsync(
                        userId,
                        activeChat.Id);

                    _logger.LogInformation(
                        "Чат {ChatId} завершён из-за отключения пользователя",
                        activeChat.Id);
                }

                _presence.DisconnectedAt.Remove(userId);
            }
        }
        finally
        {
            _queue.Gate.Release();
        }
    }
}