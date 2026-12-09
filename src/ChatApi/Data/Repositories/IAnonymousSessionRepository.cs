using ChatApi.Data.Entities;

namespace ChatApi.Data.Repositories;

public interface IAnonymousSessionRepository
{
    Task<User> CreateWithSessionAsync(
        string nickname,
        string tokenHash,
        DateTime expiresAt);

    Task<AnonymousSession?> GetByTokenHashAsync(
        string tokenHash);

    Task RenewAsync(
        AnonymousSession session,
        DateTime expiresAt);
}