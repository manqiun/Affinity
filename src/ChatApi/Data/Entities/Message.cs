namespace ChatApi.Data.Entities;

public sealed class Message
{
    public Guid Id { get; set; }

    public Guid ChatId { get; set; }

    public Guid SenderId { get; set; }

    public string Body { get; set; } = string.Empty;

    public DateTime SentAt { get; set; }
}