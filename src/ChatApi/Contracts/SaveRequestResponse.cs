namespace ChatApi.Contracts;

public sealed record SaveRequestResponse(
    Guid Id,
    Guid ChatId,
    Guid InitiatedById,
    string Status,
    DateTime CreatedAt,
    bool ChatSaved);