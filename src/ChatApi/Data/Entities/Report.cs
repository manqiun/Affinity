namespace ChatApi.Data.Entities;

public sealed class Report
{
    public Guid Id { get; set; }

    public Guid ChatId { get; set; }

    public Guid ReporterId { get; set; }

    public Guid? MessageId { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string Status { get; set; } = "pending";

    public DateTime CreatedAt { get; set; }

    public DateTime? ReviewedAt { get; set; }
}