using ChatApi.Data.Entities;
using ChatApi.Data.Models;

namespace ChatApi.Data.Repositories;

public interface IChatRepository
{
    Task<ActiveChatInfo?> GetActiveForUserAsync(Guid userId);

    Task<Guid> CreateAsync(
        Guid userOneId,
        Guid userTwoId);

    Task<ChatSession?> GetByIdAsync(Guid chatId);

    Task EndAsync(Guid chatId);

    Task<List<ActiveChatInfo>> GetSavedForUserAsync(
        Guid userId);

    Task<ActiveChatInfo?> GetAvailableChatAsync(
        Guid userId,
        Guid chatId);

    Task<List<ChatSession>> GetAllActiveAsync();
}