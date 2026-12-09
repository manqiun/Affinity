using ChatApi.Data.Entities;

using Microsoft.EntityFrameworkCore;

namespace ChatApi.Data.Repositories;

public sealed class MessageRepository : IMessageRepository
{
    private readonly AffinityDbContext _db;

    public MessageRepository(AffinityDbContext db)
    {
        _db = db;
    }

    public async Task<List<Message>> GetByChatIdAsync(
        Guid chatId)
    {
        return await _db.Messages
            .AsNoTracking()
            .Where(m => m.ChatId == chatId)
            .OrderBy(m => m.SentAt)
            .ThenBy(m => m.Id)
            .ToListAsync();
    }

    public async Task<Message> CreateAsync(Message message)
    {
        _db.Messages.Add(message);

        await _db.SaveChangesAsync();

        return message;
    }
}