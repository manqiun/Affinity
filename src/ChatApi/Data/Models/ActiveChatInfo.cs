namespace ChatApi.Data.Models;

public sealed record ActiveChatInfo(
    Guid Id,
    string PeerNickname,
    string Status,
    DateTime StartedAt,
    DateTime? EndedAt);