using ChatApi.Data.Entities;

namespace ChatApi.Data.Repositories;

public interface IUserRepository
{
    Task<User> CreateAsync(string nickname);

    Task<User?> GetByIdAsync(Guid id);
}