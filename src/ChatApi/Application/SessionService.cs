using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

using ChatApi.Application.Models;
using ChatApi.Data.Entities;
using ChatApi.Data.Repositories;

namespace ChatApi.Application;

public class SessionService
{
    private readonly IAnonymousSessionRepository _sessions;
    private readonly IUserRepository _users;

    public SessionService(
        IAnonymousSessionRepository sessions,
        IUserRepository users)
    {
        _sessions = sessions;
        _users = users;
    }

    public async Task<SessionResult> CreateAsync(string? nickname)
    {
        if (nickname is null ||
            !Regex.IsMatch(
                nickname,
                @"\A[A-Za-zА-Яа-яЁё0-9_]{3,24}\z"))
        {
            throw new ArgumentException(
                "Nickname должен содержать от 3 до 24 символов: " +
                "буквы, цифры или подчёркивание.");
        }

        string token = GenerateToken();
        string tokenHash = HashToken(token);
        DateTime expiresAt = DateTime.UtcNow.AddDays(30);

        User user = await _sessions.CreateWithSessionAsync(
            nickname,
            tokenHash,
            expiresAt);

        return new SessionResult(
            user.Id,
            user.Nickname,
            expiresAt,
            token);
    }

    public async Task<SessionResult?> RenewAsync(string token)
    {
        string tokenHash = HashToken(token);

        AnonymousSession? session = await _sessions.GetByTokenHashAsync(tokenHash);

        if (session is null ||
            session.ExpiresAt <= DateTime.UtcNow)
        {
            return null;
        }

        User? user = await _users.GetByIdAsync(session.UserId);

        if (user is null)
        {
            return null;
        }

        DateTime expiresAt = DateTime.UtcNow.AddDays(30);

        await _sessions.RenewAsync(session, expiresAt);

        return new SessionResult(
            user.Id,
            user.Nickname,
            expiresAt,
            token);
    }

    // Проверяет сессию, не продлевая её и не изменяя cookie.
    public async Task<Guid?> GetCurrentUserIdAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        AnonymousSession? session = await _sessions.GetByTokenHashAsync(HashToken(token));
        if (session is null || session.ExpiresAt <= DateTime.UtcNow)
        {
            return null;
        }

        User? user = await _users.GetByIdAsync(session.UserId);
        return user?.Id;
    }

    private static string GenerateToken()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(32);

        return Convert.ToBase64String(bytes);
    }

    private static string HashToken(string token)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(token);
        byte[] hash = SHA256.HashData(bytes);

        return Convert.ToHexString(hash);
    }
}