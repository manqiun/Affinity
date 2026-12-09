using ChatApi.Data.Entities;

namespace ChatApi.Data.Repositories;

public interface IInterestRepository
{
    Task<List<Interest>> GetAllAsync();

    Task<List<int>> GetUserInterestIdsAsync(Guid userId);

    Task<bool> AllExistAsync(IReadOnlyCollection<int> interestIds);

    Task ReplaceUserInterestsAsync(
        Guid userId,
        IReadOnlyCollection<int> interestIds);
}