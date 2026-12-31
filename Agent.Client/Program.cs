using Microsoft.AspNetCore.SignalR.Client;

Console.OutputEncoding = System.Text.Encoding.UTF8;

Console.WriteLine("===== AGENT CLIENT =====");

Console.Write("Nhap ID phien chat: ");
string conversationInput = Console.ReadLine() ?? "";

if (!Guid.TryParse(conversationInput, out Guid conversationId))
{
    Console.WriteLine("ID phien chat khong hop le.");
    return;
}

Console.Write("Nhap ten nhan vien: ");
string agentName = (Console.ReadLine() ?? "").Trim();

if (string.IsNullOrWhiteSpace(agentName))
{
    Console.WriteLine("Ten nhan vien khong duoc de trong.");
    return;
}

var connection = new HubConnectionBuilder()
    .WithUrl("http://localhost:5200/hubs/chat")
    .WithAutomaticReconnect()
    .Build();

connection.On<string, string, DateTime>(
    "ReceiveMessage",
    (sender, content, sentAt) =>
    {
        Console.WriteLine();
        Console.WriteLine(
            $"[{sentAt.ToLocalTime():HH:mm:ss}] {sender}: {content}"
        );
        Console.Write("Nhan vien: ");
    }
);

connection.On<string, string>(
    "UserJoined",
    (name, role) =>
    {
        Console.WriteLine();
        Console.WriteLine($"{name} da tham gia ({role})");
        Console.Write("Nhan vien: ");
    }
);

connection.On<Guid, DateTime?>(
    "ConversationClosed",
    (closedId, closedAt) =>
    {
        Console.WriteLine();
        Console.WriteLine($"Phien chat {closedId} da duoc dong.");
        Console.Write("Nhan vien: ");
    }
);

connection.Reconnected += async _ =>
{
    await connection.InvokeAsync(
        "JoinConversation",
        conversationId,
        agentName,
        "Agent"
    );
};

try
{
    await connection.StartAsync();

    Console.WriteLine("Da ket noi SignalR.");

    await connection.InvokeAsync(
        "JoinConversation",
        conversationId,
        agentName,
        "Agent"
    );

    Console.WriteLine("Da tham gia phien chat.");
    Console.WriteLine("Nhap /exit de thoat.");

    while (true)
    {
        Console.Write("Nhan vien: ");

        string message = Console.ReadLine() ?? "";

        if (message.Equals(
            "/exit",
            StringComparison.OrdinalIgnoreCase))
        {
            break;
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            continue;
        }

        await connection.InvokeAsync(
            "SendMessage",
            conversationId,
            agentName,
            message
        );
    }
}
catch (Exception ex)
{
    Console.WriteLine($"Loi: {ex.Message}");
}
finally
{
    await connection.DisposeAsync();
}
