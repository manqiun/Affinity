using ChatApi.Data.Entities;
using ChatApi.Data.Repositories;

namespace ChatApi.Application;

public class InterestService
{
    private readonly IInterestRepository _repository;
    private readonly IChatRepository _chatRepository;
    private readonly MatchQueue _queue;

    public InterestService(
        IInterestRepository repository,
        IChatRepository chatRepository,
        MatchQueue queue)
    {
        _repository = repository;
        _chatRepository = chatRepository;
        _queue = queue;
    }

    public async Task<List<Interest>> GetAllAsync()
    {
        return await _repository.GetAllAsync();
    }

    public async Task<List<int>> GetMyInterestsAsync(
        Guid userId)
    {
        return await _repository
            .GetUserInterestIdsAsync(userId);
    }

    public async Task<List<int>> ReplaceMyInterestsAsync(
        Guid userId,
        IReadOnlyCollection<int>? interestIds)
    {
        if (interestIds is null ||
            interestIds.Count < 1 ||
            interestIds.Count > 5)
        {
            throw new ArgumentException(
                "Необходимо выбрать от 1 до 5 интересов.");
        }

        if (interestIds.Distinct().Count() != interestIds.Count)
        {
            throw new ArgumentException(
                "Интересы не должны повторяться.");
        }

        await _queue.Gate.WaitAsync();

        try
        {
            if (_queue.Entries.ContainsKey(userId))
            {
                throw new InvalidOperationException(
                    "Нельзя менять интересы во время поиска.");
            }

            if (await _chatRepository
                .GetActiveForUserAsync(userId) is not null)
            {
                throw new InvalidOperationException(
                    "Нельзя менять интересы во время активного чата.");
            }

            if (!await _repository.AllExistAsync(interestIds))
            {
                throw new ArgumentException(
                    "Один или несколько интересов не существуют.");
            }

            await _repository.ReplaceUserInterestsAsync(
                userId,
                interestIds);

            return await _repository
                .GetUserInterestIdsAsync(userId);
        }
        finally
        {
            _queue.Gate.Release();
        }
    }
}