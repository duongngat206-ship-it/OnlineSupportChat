namespace History.Worker.Events;

public class ChatMessageEvent
{
    public Guid ConversationId { get; set; }

    public string SenderName { get; set; } = string.Empty;

    public string SenderRole { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public DateTime SentAt { get; set; }
}
