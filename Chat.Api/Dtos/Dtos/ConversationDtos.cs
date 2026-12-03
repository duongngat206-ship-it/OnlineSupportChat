
namespace Chat.Api.Dtos;

public record CreateConversationRequest(string CustomerName);

public record ConversationResponse(
    Guid Id,
    string Status,
    DateTime CreatedAt
);

public record ParticipantResponse(
    Guid Id,
    string DisplayName,
    string Role
);

public record ConversationDetailResponse(
    Guid Id,
    string Status,
    DateTime CreatedAt,
    DateTime? ClosedAt,
    List<ParticipantResponse> Participants
);

public record MessageResponse(
    Guid Id,
    string SenderName,
    string Content,
    DateTime SentAt
);
