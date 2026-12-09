using ChatApi.Data.Entities;
using ChatApi.Data.Repositories;

namespace ChatApi.Application;

public class UserService
{
    private readonly IUserRepository _repository;

    public UserService(IUserRepository repository)
    {
        _repository = repository;
    }

    public Task<User> CreateAsync(string nickname)
    {
        return _repository.CreateAsync(nickname);
    }

    public Task<User?> GetByIdAsync(Guid id)
    {
        return _repository.GetByIdAsync(id);
    }
}