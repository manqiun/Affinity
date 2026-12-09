using ChatApi.Application.Models;

namespace ChatApi.Application;

public sealed class MatchQueue
{
    internal SemaphoreSlim Gate { get; } = new(1, 1);

    internal Dictionary<Guid, MatchSearchEntry> Entries
    { get; } = new();
}