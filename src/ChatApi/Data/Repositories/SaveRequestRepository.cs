using ChatApi.Data.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ChatApi.Data.Repositories;

public sealed class SaveRequestRepository
    : ISaveRequestRepository
{
    private readonly AffinityDbContext _db;

    public SaveRequestRepository(AffinityDbContext db)
    {
        _db = db;
    }

    public async Task<SaveRequest?> GetByChatIdAsync(
        Guid chatId)
    {
        return await _db.SaveRequests
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.ChatId == chatId);
    }

    public async Task CreateAsync(SaveRequest request)
    {
        _db.SaveRequests.Add(request);

        await _db.SaveChangesAsync();
    }

    public async Task SetDecisionAsync(
        SaveRequest request,
        string decision)
    {
        await using IDbContextTransaction transaction =
            await _db.Database.BeginTransactionAsync();

        int updatedRequests = await _db.SaveRequests
            .Where(r =>
                r.Id == request.Id &&
                r.Status == "pending")
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(
                    r => r.Status,
                    decision));

        if (updatedRequests != 1)
        {
            throw new InvalidOperationException(
                "Запрос больше не ожидает решения.");
        }

        if (decision == "accepted")
        {
            int updatedChats = await _db.ChatSessions
                .Where(c =>
                    c.Id == request.ChatId &&
                    c.Status == "active")
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(
                        c => c.Status,
                        "saved"));

            if (updatedChats != 1)
            {
                throw new InvalidOperationException(
                    "Чат больше не является активным.");
            }
        }

        await transaction.CommitAsync();

        request.Status = decision;
    }
}