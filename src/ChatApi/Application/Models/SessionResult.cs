namespace ChatApi.Application.Models;

public record SessionResult(
    Guid UserId,
    string Nickname,
    DateTime ExpiresAt,
    string Token);