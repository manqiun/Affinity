namespace ChatApi.Contracts;

public sealed class CreateReportRequest
{
    public Guid ChatId { get; set; }

    public Guid? MessageId { get; set; }

    public string? Reason { get; set; }
}