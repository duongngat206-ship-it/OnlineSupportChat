
using Chat.Api.Data;
using Chat.Api.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Chat.Api.Hubs;

public class ChatHub : Hub
{
    private readonly ChatDbContext _db;

    public ChatHub(ChatDbContext db)
    {
        _db = db;
    }

    // Khach hang hoac nhan vien tham gia mot phien chat
    public async Task JoinConversation(
        Guid conversationId,
        string displayName,
        string role)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            throw new HubException("Ten hien thi khong duoc de trong.");
        }

        displayName = displayName.Trim();

        if (role != "Customer" && role != "Agent")
        {
            throw new HubException("Vai tro khong hop le.");
        }

        var conversation = await _db.Conversations
            .Include(c => c.Participants)
            .FirstOrDefaultAsync(c => c.Id == conversationId);

        if (conversation == null)
        {
            throw new HubException("Khong tim thay phien chat.");
        }

        if (conversation.Status == "Closed")
        {
            throw new HubException("Phien chat da dong.");
        }

        // Khong cho phep mot nguoi dung tham gia lap lai
        var participantExists = conversation.Participants.Any(p =>
            p.DisplayName == displayName && p.Role == role);

        if (!participantExists)
        {
            _db.Participants.Add(new Participant
            {
                ConversationId = conversationId,
                DisplayName = displayName,
                Role = role
            });
        }

        // Khi nhan vien tham gia, chuyen trang thai sang Active
        if (role == "Agent")
        {
            conversation.Status = "Active";
        }
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new HubException($"Xung dot du lieu khi luu phien chat: {ex.Message}");
        }
        
        // Tao nhom rieng cho tung phien chat
        string groupName = $"conversation_{conversationId}";

        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            groupName
        );

        // Luu thong tin phien chat tren ket noi
        var joined = Context.Items["JoinedConversations"]
            as HashSet<Guid>;

        if (joined == null)
        {
            joined = new HashSet<Guid>();
            Context.Items["JoinedConversations"] = joined;
        }

        joined.Add(conversationId);

        await Clients.Group(groupName).SendAsync(
            "UserJoined",
            displayName,
            role
        );
    }

    // Gui tin nhan den cac thanh vien trong cung phien chat
    public async Task SendMessage(
        Guid conversationId,
        string senderName,
        string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new HubException("Noi dung tin nhan khong duoc de trong.");
        }

        if (content.Length > 4000)
        {
            throw new HubException("Tin nhan khong duoc vuot qua 4000 ky tu.");
        }

        var joined = Context.Items["JoinedConversations"]
            as HashSet<Guid>;

        if (joined == null || !joined.Contains(conversationId))
        {
            throw new HubException("Ban chua tham gia phien chat nay.");
        }

        var conversation = await _db.Conversations
            .FirstOrDefaultAsync(c => c.Id == conversationId);

        if (conversation == null || conversation.Status == "Closed")
        {
            throw new HubException("Phien chat khong con hoat dong.");
        }

        var groupName = $"conversation_{conversationId}";

        await Clients.Group(groupName).SendAsync(
            "ReceiveMessage",
            senderName,
            content,
            DateTime.UtcNow
        );
    }

    // Roi khoi phien chat
    public async Task LeaveConversation(Guid conversationId)
    {
        var joined = Context.Items["JoinedConversations"]
            as HashSet<Guid>;

        if (joined == null || !joined.Remove(conversationId))
        {
            return;
        }

        var groupName = $"conversation_{conversationId}";

        await Groups.RemoveFromGroupAsync(
            Context.ConnectionId,
            groupName
        );
    }
}
