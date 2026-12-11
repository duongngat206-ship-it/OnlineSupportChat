
using Microsoft.AspNetCore.SignalR.Client;

Console.OutputEncoding = System.Text.Encoding.UTF8;

Console.WriteLine("===== CUSTOMER CLIENT =====");

Console.Write("Nhap ID phien chat: ");
string conversationInput = Console.ReadLine() ?? "";

if (!Guid.TryParse(conversationInput, out Guid conversationId))
{
    Console.WriteLine("ID phien chat khong hop le.");
    return;
}

Console.Write("Nhap ten khach hang: ");
string customerName = Console.ReadLine() ?? "";

if (string.IsNullOrWhiteSpace(customerName))
{
    Console.WriteLine("Ten khach hang khong duoc de trong.");
    return;
}

var connection = new HubConnectionBuilder()
    .WithUrl("http://localhost:5200/hubs/chat")
    .WithAutomaticReconnect()
    .Build();

// Lang nghe tin nhan
connection.On<string, string, DateTime>(
    "ReceiveMessage",
    (sender, content, sentAt) =>
    {
        Console.WriteLine();
        Console.WriteLine(
            $"[{sentAt:HH:mm:ss}] {sender}: {content}"
        );
        Console.Write("Ban: ");
    }
);

// Lang nghe thanh vien tham gia
connection.On<string, string>(
    "UserJoined",
    (name, role) =>
    {
        Console.WriteLine();
        Console.WriteLine($"{name} da tham gia ({role})");
        Console.Write("Ban: ");
    }
);

try
{
    await connection.StartAsync();

    Console.WriteLine("Da ket noi SignalR.");

    await connection.InvokeAsync(
        "JoinConversation",
        conversationId,
        customerName,
        "Customer"
    );

    Console.WriteLine("Da tham gia phien chat.");
    Console.WriteLine("Nhap /exit de thoat.");

    while (true)
    {
        Console.Write("Ban: ");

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
            customerName,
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
