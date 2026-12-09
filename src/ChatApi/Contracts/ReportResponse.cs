namespace ChatApi.Contracts;

public sealed record ReportResponse(
    Guid Id,
    Guid ChatId,
    Guid? MessageId,
    string Reason,
    string Status,
    DateTime CreatedAt,
    DateTime? ReviewedAt);