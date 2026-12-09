using ChatApi.Contracts;
using ChatApi.Data.Entities;
using ChatApi.Data.Repositories;

namespace ChatApi.Application;

public sealed class SaveRequestService
{
    private readonly ISaveRequestRepository _requests;
    private readonly IChatRepository _chats;
    private readonly MatchQueue _queue;
    private readonly ChatNotifier _notifier;

    public SaveRequestService(
        ISaveRequestRepository requests,
        IChatRepository chats,
        MatchQueue queue,
        ChatNotifier notifier)
    {
        _requests = requests;
        _chats = chats;
        _queue = queue;
        _notifier = notifier;
    }

    public async Task<SaveRequestResponse> GetCurrentAsync(
        Guid userId,
        Guid chatId)
    {
        await _queue.Gate.WaitAsync();

        try
        {
            ChatSession chat = await GetParticipantChatAsync(
                userId,
                chatId);

            SaveRequest? request =
                await _requests.GetByChatIdAsync(chatId);

            if (chat.Status != "active" ||
                request is null ||
                request.Status != "pending")
            {
                throw new KeyNotFoundException(
                    "Ожидающий запрос не найден.");
            }

            return ToResponse(request);
        }
        finally
        {
            _queue.Gate.Release();
        }
    }

    public async Task<SaveRequestResponse> CreateAsync(
        Guid userId,
        Guid chatId)
    {
        await _queue.Gate.WaitAsync();

        try
        {
            ChatSession chat = await GetParticipantChatAsync(
                userId,
                chatId);

            EnsureActive(chat);

            SaveRequest? existing =
                await _requests.GetByChatIdAsync(chatId);

            if (existing is not null)
            {
                if (existing.Status != "pending")
                {
                    throw new InvalidOperationException(
                        "Повторный запрос на сохранение запрещён.");
                }

                if (existing.InitiatedById == userId)
                {
                    throw new InvalidOperationException(
                        "Запрос уже ожидает ответа собеседника.");
                }

                // Второй участник тоже предложил сохранение.
                // Считаем это взаимным согласием.
                await ApplyDecisionAsync(
                    chat,
                    existing,
                    "accepted");

                return ToResponse(existing);
            }

            SaveRequest request = new SaveRequest
            {
                Id = Guid.NewGuid(),
                ChatId = chatId,
                InitiatedById = userId,
                Status = "pending",
                CreatedAt = DateTime.UtcNow,
            };

            await _requests.CreateAsync(request);

            await _notifier.SaveRequestCreatedAsync(
                chat.UserOneId,
                chat.UserTwoId,
                chat.Id,
                request.Id);

            return ToResponse(request);
        }
        finally
        {
            _queue.Gate.Release();
        }
    }

    public async Task<SaveRequestResponse> RespondAsync(
        Guid userId,
        Guid chatId,
        Guid requestId,
        string? decision)
    {
        if (decision != "accepted" &&
            decision != "declined")
        {
            throw new ArgumentException(
                "Decision должен быть accepted или declined.");
        }

        await _queue.Gate.WaitAsync();

        try
        {
            ChatSession chat = await GetParticipantChatAsync(
                userId,
                chatId);

            EnsureActive(chat);

            SaveRequest? request =
                await _requests.GetByChatIdAsync(chatId);

            if (request is null ||
                request.Id != requestId)
            {
                throw new KeyNotFoundException(
                    "Запрос не найден.");
            }

            if (request.Status != "pending")
            {
                throw new InvalidOperationException(
                    "Запрос больше не ожидает решения.");
            }

            if (request.InitiatedById == userId)
            {
                throw new InvalidOperationException(
                    "Нельзя отвечать на собственный запрос.");
            }

            await ApplyDecisionAsync(
                chat,
                request,
                decision);

            return ToResponse(request);
        }
        finally
        {
            _queue.Gate.Release();
        }
    }

    private async Task ApplyDecisionAsync(
        ChatSession chat,
        SaveRequest request,
        string decision)
    {
        await _requests.SetDecisionAsync(
            request,
            decision);

        await _notifier.SaveRequestUpdatedAsync(
            chat.UserOneId,
            chat.UserTwoId,
            chat.Id,
            request.Id,
            decision);

        if (decision == "accepted")
        {
            await _notifier.ChatSavedAsync(
                chat.UserOneId,
                chat.UserTwoId,
                chat.Id);
        }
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

    private static void EnsureActive(ChatSession chat)
    {
        if (chat.Status != "active")
        {
            throw new InvalidOperationException(
                "Чат не является активным временным чатом.");
        }
    }

    private static SaveRequestResponse ToResponse(
        SaveRequest request)
    {
        return new SaveRequestResponse(
            request.Id,
            request.ChatId,
            request.InitiatedById,
            request.Status,
            request.CreatedAt,
            request.Status == "accepted");
    }
}