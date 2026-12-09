using ChatApi.Data.Entities;
using ChatApi.Data.Models;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ChatApi.Data.Repositories;

public sealed class ChatRepository : IChatRepository
{
    private readonly AffinityDbContext _db;

    public ChatRepository(AffinityDbContext db)
    {
        _db = db;
    }

    public async Task<ActiveChatInfo?> GetActiveForUserAsync(Guid userId)
    {
        return await _db.ChatSessions
            .AsNoTracking()
            .Where(c =>
                c.Status == "active" &&
                (c.UserOneId == userId || c.UserTwoId == userId))
            .OrderByDescending(c => c.StartedAt)
            .Join(
                _db.Users.AsNoTracking(),
                c => c.UserOneId == userId
                    ? c.UserTwoId
                    : c.UserOneId,
                u => u.Id,
                (c, u) => new ActiveChatInfo(
                    c.Id,
                    u.Nickname,
                    c.Status,
                    c.StartedAt,
                    c.EndedAt))
            .FirstOrDefaultAsync();
    }

    public async Task<Guid> CreateAsync(
        Guid userOneId,
        Guid userTwoId)
    {
        ChatSession chat = new ChatSession
        {
            Id = Guid.NewGuid(),
            UserOneId = userOneId,
            UserTwoId = userTwoId,
            Status = "active",
            StartedAt = DateTime.UtcNow,
        };

        _db.ChatSessions.Add(chat);

        await _db.SaveChangesAsync();

        return chat.Id;
    }

    public async Task<ChatSession?> GetByIdAsync(
        Guid chatId)
    {
        return await _db.ChatSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == chatId);
    }

    public async Task EndAsync(Guid chatId)
    {
        await using IDbContextTransaction transaction =
            await _db.Database.BeginTransactionAsync();

        ChatSession? chat = await _db.ChatSessions
            .FirstOrDefaultAsync(c => c.Id == chatId);

        if (chat is null)
        {
            throw new KeyNotFoundException(
                "Чат не найден.");
        }

        if (chat.Status != "active" &&
            chat.Status != "saved")
        {
            throw new InvalidOperationException(
                "Чат уже завершён.");
        }

        chat.Status = "ended";
        chat.EndedAt = DateTime.UtcNow;

        await _db.SaveRequests
            .Where(r =>
                r.ChatId == chatId &&
                r.Status == "pending")
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(
                    r => r.Status,
                    "cancelled"));

        bool hasOpenReports = await _db.Reports
            .AnyAsync(r =>
                r.ChatId == chatId &&
                r.Status == "pending");

        if (!hasOpenReports)
        {
            await _db.Messages
                .Where(m => m.ChatId == chatId)
                .ExecuteDeleteAsync();
        }

        await _db.SaveChangesAsync();

        await transaction.CommitAsync();
    }

    public async Task<List<ActiveChatInfo>> GetSavedForUserAsync(
        Guid userId)
    {
        return await _db.ChatSessions
            .AsNoTracking()
            .Where(c =>
                c.Status == "saved" &&
                (c.UserOneId == userId ||
                 c.UserTwoId == userId))
            .OrderByDescending(c => c.StartedAt)
            .Join(
                _db.Users.AsNoTracking(),
                c => c.UserOneId == userId
                    ? c.UserTwoId
                    : c.UserOneId,
                u => u.Id,
                (c, u) => new ActiveChatInfo(
                    c.Id,
                    u.Nickname,
                    c.Status,
                    c.StartedAt,
                    c.EndedAt))
            .ToListAsync();
    }

    public async Task<ActiveChatInfo?> GetAvailableChatAsync(
        Guid userId,
        Guid chatId)
    {
        return await _db.ChatSessions
            .AsNoTracking()
            .Where(c =>
                c.Id == chatId &&
                (c.Status == "active" ||
                 c.Status == "saved") &&
                (c.UserOneId == userId ||
                 c.UserTwoId == userId))
            .Join(
                _db.Users.AsNoTracking(),
                c => c.UserOneId == userId
                    ? c.UserTwoId
                    : c.UserOneId,
                u => u.Id,
                (c, u) => new ActiveChatInfo(
                    c.Id,
                    u.Nickname,
                    c.Status,
                    c.StartedAt,
                    c.EndedAt))
            .FirstOrDefaultAsync();
    }

    public async Task<List<ChatSession>> GetAllActiveAsync()
    {
        return await _db.ChatSessions
            .AsNoTracking()
            .Where(c => c.Status == "active")
            .ToListAsync();
    }
}