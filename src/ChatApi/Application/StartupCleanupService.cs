using ChatApi.Data.Entities;
using ChatApi.Data.Repositories;

namespace ChatApi.Application;

public sealed class StartupCleanupService
{
    private readonly IChatRepository _chats;
    private readonly ChatService _chatService;
    private readonly ILogger<StartupCleanupService> _logger;

    public StartupCleanupService(
        IChatRepository chats,
        ChatService chatService,
        ILogger<StartupCleanupService> logger)
    {
        _chats = chats;
        _chatService = chatService;
        _logger = logger;
    }

    public async Task CleanupAsync()
    {
        List<ChatSession> activeChats =
            await _chats.GetAllActiveAsync();

        foreach (ChatSession chat in activeChats)
        {
            await _chatService.EndChatAsync(
                chat.UserOneId,
                chat.Id);
        }

        _logger.LogInformation(
            "При запуске завершено временных чатов: {Count}",
            activeChats.Count);
    }
}