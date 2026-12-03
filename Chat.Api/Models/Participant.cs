
namespace Chat.Api.Models;

public class Participant
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ConversationId { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string Role { get; set; } = "Customer";

    public Conversation? Conversation { get; set; }
}
