namespace ChatApi.Contracts;

public sealed record MessageResponse(
    Guid Id,
    Guid ChatId,
    Guid SenderId,
    string Text,
    DateTime SentAt);