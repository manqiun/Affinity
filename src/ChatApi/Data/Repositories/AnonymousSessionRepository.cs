using ChatApi.Application.Exceptions;
using ChatApi.Data.Entities;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace ChatApi.Data.Repositories;

public class AnonymousSessionRepository
    : IAnonymousSessionRepository
{
    private readonly AffinityDbContext _db;

    public AnonymousSessionRepository(AffinityDbContext db)
    {
        _db = db;
    }

    public async Task<User> CreateWithSessionAsync(
        string nickname,
        string tokenHash,
        DateTime expiresAt)
    {
        User user = new User
        {
            Id = Guid.NewGuid(),
            Nickname = nickname,
        };

        AnonymousSession session = new AnonymousSession
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresAt = expiresAt,
        };

        _db.Users.Add(user);
        _db.AnonymousSessions.Add(session);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "idx_users_nickname_lower"
        })
        {
            // Не оставляем в DbContext сущности, не сохранённые после конфликта.
            _db.Entry(session).State = EntityState.Detached;
            _db.Entry(user).State = EntityState.Detached;
            throw new NicknameTakenException();
        }

        return user;
    }

    public async Task<AnonymousSession?> GetByTokenHashAsync(
        string tokenHash)
    {
        return await _db.AnonymousSessions
            .FirstOrDefaultAsync(s => s.TokenHash == tokenHash);
    }

    public async Task RenewAsync(
        AnonymousSession session,
        DateTime expiresAt)
    {
        session.ExpiresAt = expiresAt;

        await _db.SaveChangesAsync();
    }
}