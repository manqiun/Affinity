namespace ChatApi.Application;

public sealed class PresenceService
{
    internal Dictionary<Guid, HashSet<string>> Connections
    { get; } = new();

    internal Dictionary<Guid, DateTime> DisconnectedAt
    { get; } = new();

    internal void Connect(
        Guid userId,
        string connectionId)
    {
        if (!Connections.TryGetValue(
                userId, out HashSet<string>? connections))
        {
            connections = new HashSet<string>();

            Connections[userId] = connections;
        }

        connections.Add(connectionId);

        DisconnectedAt.Remove(userId);
    }

    internal bool Disconnect(
        Guid userId,
        string connectionId)
    {
        if (!Connections.TryGetValue(
                userId, out HashSet<string>? connections))
        {
            return false;
        }

        if (!connections.Remove(connectionId))
        {
            return false;
        }

        if (connections.Count > 0)
        {
            return false;
        }

        Connections.Remove(userId);

        DisconnectedAt[userId] = DateTime.UtcNow;

        return true;
    }

    internal bool IsOnline(Guid userId)
    {
        return Connections.ContainsKey(userId);
    }
}