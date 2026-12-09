namespace ChatApi.Application.Models;

public sealed record MatchSearchInfo(
    Guid Id,
    string Status,
    bool Expanded,
    DateTime StartedAt,
    DateTime CanExpandAt);