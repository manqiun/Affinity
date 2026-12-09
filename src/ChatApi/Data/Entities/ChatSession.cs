namespace ChatApi.Data.Entities;

public sealed class ChatSession
{
    public Guid Id { get; set; }

    public Guid UserOneId { get; set; }

    public Guid UserTwoId { get; set; }

    public string Status { get; set; } = "active";

    public DateTime StartedAt { get; set; }

    public DateTime? EndedAt { get; set; }
}