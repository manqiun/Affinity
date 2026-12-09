namespace ChatApi.Application.Models;

internal sealed record MatchSearchEntry(
    Guid UserId,
    Guid Id,
    IReadOnlyList<int> InterestIds,
    DateTime StartedAt,
    bool Expanded)
{
    public DateTime CanExpandAt =>
        StartedAt.AddSeconds(30);
}