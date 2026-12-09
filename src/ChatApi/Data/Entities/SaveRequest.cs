namespace ChatApi.Data.Entities;

public sealed class SaveRequest
{
    public Guid Id { get; set; }

    public Guid ChatId { get; set; }

    public Guid InitiatedById { get; set; }

    public string Status { get; set; } = "pending";

    public DateTime CreatedAt { get; set; }
}