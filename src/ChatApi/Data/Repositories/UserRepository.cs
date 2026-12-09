using ChatApi.Data.Entities;

using Microsoft.EntityFrameworkCore;

namespace ChatApi.Data.Repositories;

public class UserRepository : IUserRepository
{
    private readonly AffinityDbContext _db;

    public UserRepository(AffinityDbContext db)
    {
        _db = db;
    }

    public async Task<User> CreateAsync(string nickname)
    {
        User user = new User
        {
            Nickname = nickname,
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return user;
    }

    public async Task<User?> GetByIdAsync(Guid id)
    {
        return await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == id);
    }
}