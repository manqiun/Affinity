using ChatApi.Data.Models;
using ChatApi.Data.Repositories;

namespace ChatApi.Application;

public sealed class ActiveChatService
{
    private readonly IChatRepository _chats;

    public ActiveChatService(IChatRepository chats)
    {
        _chats = chats;
    }

    public Task<ActiveChatInfo?> GetActiveForUserAsync(Guid userId)
        => _chats.GetActiveForUserAsync(userId);
}