
namespace Chat.Api.Models;

public class Conversation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Status { get; set; } = "Waiting";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ClosedAt { get; set; }

    public ICollection<Participant> Participants { get; set; }
        = new List<Participant>();

    public ICollection<ChatMessage> Messages { get; set; }
        = new List<ChatMessage>();
}
