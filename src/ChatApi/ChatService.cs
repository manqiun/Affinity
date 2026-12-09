using ChatApi.Application;
using ChatApi.Contracts;
using ChatApi.Data.Entities;
using ChatApi.Data.Repositories;

namespace ChatApi;

public sealed class ChatService
{
    private readonly IChatRepository _chats;
    private readonly IMessageRepository _messages;
    private readonly MatchQueue _queue;
    private readonly ChatNotifier _notifier;
    private readonly ISaveRequestRepository _saveRequests;

    public ChatService(
        IChatRepository chats,
        IMessageRepository messages,
        MatchQueue queue,
        ChatNotifier notifier,
        ISaveRequestRepository saveRequests)
    {
        _chats = chats;
        _messages = messages;
        _queue = queue;
        _notifier = notifier;
        _saveRequests = saveRequests;
    }

    public async Task<MessageResponse> SendMessageAsync(
        Guid userId,
        Guid chatId,
        string? text)
    {
        string body = ValidateText(text);

        await _queue.Gate.WaitAsync();

        try
        {
            ChatSession chat = await GetParticipantChatAsync(
                userId,
                chatId);

            if (chat.Status != "active" &&
                chat.Status != "saved")
            {
                throw new InvalidOperationException(
                    "Отправка сообщений в этот чат невозможна.");
            }

            Message message = new Message
            {
                Id = Guid.NewGuid(),
                ChatId = chatId,
                SenderId = userId,
                Body = body,
                SentAt = DateTime.UtcNow,
            };

            Message saved =
                await _messages.CreateAsync(message);

            await _notifier.MessageCreatedAsync(
                chat.UserOneId,
                chat.UserTwoId,
                chat.Id,
                saved.Id);

            return ToResponse(saved);
        }
        finally
        {
            _queue.Gate.Release();
        }
    }

    public async Task<List<MessageResponse>> GetMessagesAsync(
        Guid userId,
        Guid chatId)
    {
        await _queue.Gate.WaitAsync();

        try
        {
            ChatSession chat = await GetParticipantChatAsync(
                userId,
                chatId);

            if (chat.Status != "active" &&
                chat.Status != "saved")
            {
                throw new KeyNotFoundException(
                    "Чат не найден или недоступен.");
            }

            List<Message> messages =
                await _messages.GetByChatIdAsync(chatId);

            return messages
                .Select(ToResponse)
                .ToList();
        }
        finally
        {
            _queue.Gate.Release();
        }
    }

    public async Task EndChatAsync(
        Guid userId,
        Guid chatId)
    {
        await _queue.Gate.WaitAsync();

        try
        {
            await EndChatCoreAsync(userId, chatId);
        }
        finally
        {
            _queue.Gate.Release();
        }
    }

    internal async Task EndChatCoreAsync(
        Guid userId,
        Guid chatId)
    {
        ChatSession chat = await GetParticipantChatAsync(
            userId,
            chatId);

        if (chat.Status != "active" &&
            chat.Status != "saved")
        {
            throw new InvalidOperationException(
                "Чат уже завершён.");
        }

        SaveRequest? request =
            await _saveRequests.GetByChatIdAsync(chatId);

        await _chats.EndAsync(chatId);

        if (request is not null &&
            request.Status == "pending")
        {
            await _notifier.SaveRequestUpdatedAsync(
                chat.UserOneId,
                chat.UserTwoId,
                chat.Id,
                request.Id,
                "cancelled");
        }

        await _notifier.ChatEndedAsync(
            chat.UserOneId,
            chat.UserTwoId,
            chat.Id);
    }

    private async Task<ChatSession> GetParticipantChatAsync(
        Guid userId,
        Guid chatId)
    {
        ChatSession? chat =
            await _chats.GetByIdAsync(chatId);

        if (chat is null ||
            (chat.UserOneId != userId &&
             chat.UserTwoId != userId))
        {
            throw new KeyNotFoundException(
                "Чат не найден или недоступен.");
        }

        return chat;
    }

    private static string ValidateText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException(
                "Сообщение не может быть пустым.");
        }

        if (text.EnumerateRunes().Count() > 2000)
        {
            throw new ArgumentException(
                "Сообщение не может быть длиннее 2000 символов.");
        }

        return text.Trim();
    }

    private static MessageResponse ToResponse(
        Message message)
    {
        return new MessageResponse(
            message.Id,
            message.ChatId,
            message.SenderId,
            message.Body,
            message.SentAt);
    }
}