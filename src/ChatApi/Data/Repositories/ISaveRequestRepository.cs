using ChatApi.Data.Entities;

namespace ChatApi.Data.Repositories;

public interface ISaveRequestRepository
{
    Task<SaveRequest?> GetByChatIdAsync(Guid chatId);

    Task CreateAsync(SaveRequest request);

    Task SetDecisionAsync(
        SaveRequest request,
        string decision);
}