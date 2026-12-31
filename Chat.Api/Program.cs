
using Chat.Api.Data;
using Chat.Api.Dtos;
using Chat.Api.Events;
using Chat.Api.Hubs;
using Chat.Api.Models;
using Chat.Api.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);

var rabbitConfig = builder.Configuration.GetSection("RabbitMQ");

var factory = new ConnectionFactory
{
    HostName = rabbitConfig["HostName"] ?? "localhost",
    Port = int.Parse(rabbitConfig["Port"] ?? "5672"),
    UserName = rabbitConfig["UserName"] ?? "admin",
    Password = rabbitConfig["Password"] ?? "SupportChat123"
};

var rabbitConnection = await factory.CreateConnectionAsync();

builder.Services.AddSingleton<IConnection>(rabbitConnection);
builder.Services.AddSingleton<RabbitMqPublisher>();

// 1. Ket noi PostgreSQL
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection");

builder.Services.AddDbContext<ChatDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddSignalR();

var app = builder.Build();

app.MapPost("/test/rabbitmq", async (
    RabbitMqPublisher publisher) =>
{
    var message = new ChatMessageEvent
    {
        ConversationId = Guid.NewGuid(),
        SenderName = "Nhan vien 01",
        SenderRole = "Agent",
        Content = "Test RabbitMQ",
        SentAt = DateTime.UtcNow
    };

    await publisher.PublishMessageAsync(message);

    return Results.Ok(new
    {
        message = "Da gui su kien vao RabbitMQ"
    });
});

// 2. Kiem tra API
app.MapGet("/", () => "Online Support Chat API is running");

// 3. Tao phien chat
app.MapPost("/conversations", async (
    CreateConversationRequest request,
    ChatDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(request.CustomerName))
    {
        return Results.BadRequest(new
        {
            message = "Ten khach hang khong duoc de trong"
        });
    }

    var conversation = new Conversation
    {
        Status = "Waiting",
        CreatedAt = DateTime.UtcNow
    };

    conversation.Participants.Add(new Participant
    {
        DisplayName = request.CustomerName.Trim(),
        Role = "Customer"
    });

    db.Conversations.Add(conversation);

    await db.SaveChangesAsync();

    var response = new ConversationResponse(
        conversation.Id,
        conversation.Status,
        conversation.CreatedAt
    );

    return Results.Created(
        $"/conversations/{conversation.Id}",
        response
    );
});

// 4. Lay danh sach phien chat
app.MapGet("/conversations", async (ChatDbContext db) =>
{
    var conversations = await db.Conversations
        .OrderByDescending(c => c.CreatedAt)
        .Select(c => new ConversationResponse(
            c.Id,
            c.Status,
            c.CreatedAt
        ))
        .ToListAsync();

    return Results.Ok(conversations);
});

// 5. Xem chi tiet phien chat
app.MapGet("/conversations/{id:guid}", async (
    Guid id,
    ChatDbContext db) =>
{
    var conversation = await db.Conversations
        .Include(c => c.Participants)
        .FirstOrDefaultAsync(c => c.Id == id);

    if (conversation == null)
    {
        return Results.NotFound(new
        {
            message = "Khong tim thay phien chat"
        });
    }

    var response = new ConversationDetailResponse(
        conversation.Id,
        conversation.Status,
        conversation.CreatedAt,
        conversation.ClosedAt,
        conversation.Participants.Select(p =>
            new ParticipantResponse(
                p.Id,
                p.DisplayName,
                p.Role
            )).ToList()
    );

    return Results.Ok(response);
});

// 6. Lay lich su tin nhan
app.MapGet("/conversations/{id:guid}/messages", async (
    Guid id,
    ChatDbContext db) =>
{
    var exists = await db.Conversations
        .AnyAsync(c => c.Id == id);

    if (!exists)
    {
        return Results.NotFound(new
        {
            message = "Khong tim thay phien chat"
        });
    }

    var messages = await db.Messages
        .Where(m => m.ConversationId == id)
        .OrderBy(m => m.SentAt)
        .Select(m => new MessageResponse(
            m.Id,
            m.SenderName,
            m.Content,
            m.SentAt
        ))
        .ToListAsync();

    return Results.Ok(messages);
});

// 7. Dong phien chat
app.MapPost("/conversations/{id:guid}/close", async (
    Guid id,
    ChatDbContext db,
    IHubContext<ChatHub> hubContext) =>
{
    var conversation = await db.Conversations
        .FirstOrDefaultAsync(c => c.Id == id);

    if (conversation == null)
    {
        return Results.NotFound(new
        {
            message = "Khong tim thay phien chat"
        });
    }

    if (conversation.Status == "Closed")
    {
        return Results.BadRequest(new
        {
            message = "Phien chat da duoc dong"
        });
    }

    conversation.Status = "Closed";
    conversation.ClosedAt = DateTime.UtcNow;

    await db.SaveChangesAsync();

    await hubContext.Clients.Group($"conversation_{id}").SendAsync(
        "ConversationClosed",
        conversation.Id,
        conversation.ClosedAt
    );

    return Results.Ok(new
    {
        message = "Dong phien chat thanh cong",
        conversation.Id,
        conversation.Status,
        conversation.ClosedAt
    });
});

app.MapHub<ChatHub>("/hubs/chat");

app.Run();
