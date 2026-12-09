using ChatApi.Hubs;

using Microsoft.AspNetCore.SignalR;

namespace ChatApi.Application;

public sealed class ChatNotifier
{
    private readonly IHubContext<ChatHub> _hub;
    private readonly ILogger<ChatNotifier> _logger;

    public ChatNotifier(
        IHubContext<ChatHub> hub,
        ILogger<ChatNotifier> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    public Task MatchFoundAsync(
        Guid userOneId,
        Guid userTwoId,
        Guid chatId)
    {
        return NotifyParticipantsAsync(
            userOneId,
            userTwoId,
            "MatchFound",
            new
            {
                chatId,
            });
    }

    public Task MessageCreatedAsync(
        Guid userOneId,
        Guid userTwoId,
        Guid chatId,
        Guid messageId)
    {
        return NotifyParticipantsAsync(
            userOneId,
            userTwoId,
            "MessageCreated",
            new
            {
                chatId,
                messageId,
            });
    }

    public Task SaveRequestCreatedAsync(
        Guid userOneId,
        Guid userTwoId,
        Guid chatId,
        Guid requestId)
    {
        return NotifyParticipantsAsync(
            userOneId,
            userTwoId,
            "SaveRequestCreated",
            new
            {
                chatId,
                requestId,
            });
    }

    public Task SaveRequestUpdatedAsync(
        Guid userOneId,
        Guid userTwoId,
        Guid chatId,
        Guid requestId,
        string status)
    {
        return NotifyParticipantsAsync(
            userOneId,
            userTwoId,
            "SaveRequestUpdated",
            new
            {
                chatId,
                requestId,
                status,
            });
    }

    public Task ChatSavedAsync(
        Guid userOneId,
        Guid userTwoId,
        Guid chatId)
    {
        return NotifyParticipantsAsync(
            userOneId,
            userTwoId,
            "ChatSaved",
            new
            {
                chatId,
            });
    }

    public Task ChatEndedAsync(
        Guid userOneId,
        Guid userTwoId,
        Guid chatId)
    {
        return NotifyParticipantsAsync(
            userOneId,
            userTwoId,
            "ChatEnded",
            new
            {
                chatId,
            });
    }

    private async Task NotifyParticipantsAsync(
        Guid userOneId,
        Guid userTwoId,
        string eventName,
        object payload)
    {
        string[] groups =
        {
            ChatHub.UserGroup(userOneId),
            ChatHub.UserGroup(userTwoId),
        };

        try
        {
            await _hub.Clients
                .Groups(groups)
                .SendAsync(eventName, payload);
        }
        catch (Exception e)
        {
            _logger.LogWarning(
                e,
                "Не удалось доставить событие {EventName}",
                eventName);
        }
    }
}