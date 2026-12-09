namespace ChatApi.Data.Entities;

public sealed class ReportEvidence
{
    public Guid Id { get; set; }

    public Guid ReportId { get; set; }

    public Guid OriginalMessageId { get; set; }

    public Guid SenderId { get; set; }

    public string Body { get; set; } = string.Empty;

    public DateTime SentAt { get; set; }
}