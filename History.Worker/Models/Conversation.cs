namespace History.Worker.Models;

public class Conversation
{
    public Guid Id { get; set; }

    public string Status { get; set; } = "Waiting";

    public DateTime CreatedAt { get; set; }

    public DateTime? ClosedAt { get; set; }

    public ICollection<ChatMessage> Messages { get; set; }
        = new List<ChatMessage>();
}
