using ChatApi.Data.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ChatApi.Data.Repositories;

public class InterestRepository : IInterestRepository
{
    private readonly AffinityDbContext _db;

    public InterestRepository(AffinityDbContext db)
    {
        _db = db;
    }

    public async Task<List<Interest>> GetAllAsync()
    {
        return await _db.Interests
            .AsNoTracking()
            .OrderBy(i => i.Id)
            .ToListAsync();
    }

    public async Task<List<int>> GetUserInterestIdsAsync(
        Guid userId)
    {
        return await _db.UserInterests
            .AsNoTracking()
            .Where(ui => ui.UserId == userId)
            .Select(ui => ui.InterestId)
            .OrderBy(id => id)
            .ToListAsync();
    }

    public async Task<bool> AllExistAsync(
        IReadOnlyCollection<int> interestIds)
    {
        int count = await _db.Interests
            .CountAsync(i => interestIds.Contains(i.Id));

        return count == interestIds.Count;
    }

    public async Task ReplaceUserInterestsAsync(
        Guid userId,
        IReadOnlyCollection<int> interestIds)
    {
        await using IDbContextTransaction transaction =
            await _db.Database.BeginTransactionAsync();

        await _db.UserInterests
            .Where(ui => ui.UserId == userId)
            .ExecuteDeleteAsync();

        IEnumerable<UserInterest> newInterests = interestIds.Select(id =>
            new UserInterest
            {
                UserId = userId,
                InterestId = id,
            });

        _db.UserInterests.AddRange(newInterests);

        await _db.SaveChangesAsync();

        await transaction.CommitAsync();
    }
}