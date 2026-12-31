using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;

Console.OutputEncoding = System.Text.Encoding.UTF8;

const string BaseApiUrl = "http://localhost:5200";

Console.WriteLine("===== CUSTOMER CLIENT =====");

Console.Write("Nhap ID phien chat (bo trong de tao phien moi): ");
string conversationInput = Console.ReadLine() ?? "";

Guid conversationId;
string customerName;

if (string.IsNullOrWhiteSpace(conversationInput))
{
    Console.Write("Nhap ten khach hang: ");
    customerName = (Console.ReadLine() ?? "").Trim();

    if (string.IsNullOrWhiteSpace(customerName))
    {
        Console.WriteLine("Ten khach hang khong duoc de trong.");
        return;
    }

    using var httpClient = new HttpClient { BaseAddress = new Uri(BaseApiUrl) };
    try
    {
        var createResponse = await httpClient.PostAsJsonAsync(
            "/conversations",
            new { customerName }
        );

        if (!createResponse.IsSuccessStatusCode)
        {
            var errorBody = await createResponse.Content.ReadAsStringAsync();
            Console.WriteLine($"Khong the tao phien chat ({(int)createResponse.StatusCode}): {errorBody}");
            return;
        }

        var payload = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        conversationId = payload.GetProperty("id").GetGuid();
        Console.WriteLine($"Da tao phien chat moi: {conversationId}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Loi khi tao phien chat: {ex.Message}");
        return;
    }
}
else
{
    if (!Guid.TryParse(conversationInput, out conversationId))
    {
        Console.WriteLine("ID phien chat khong hop le.");
        return;
    }

    Console.Write("Nhap ten khach hang: ");
    customerName = (Console.ReadLine() ?? "").Trim();

    if (string.IsNullOrWhiteSpace(customerName))
    {
        Console.WriteLine("Ten khach hang khong duoc de trong.");
        return;
    }
}

var connection = new HubConnectionBuilder()
    .WithUrl($"{BaseApiUrl}/hubs/chat")
    .WithAutomaticReconnect()
    .Build();

// Lang nghe tin nhan
connection.On<string, string, DateTime>(
    "ReceiveMessage",
    (sender, content, sentAt) =>
    {
        Console.WriteLine();
        Console.WriteLine(
            $"[{sentAt.ToLocalTime():HH:mm:ss}] {sender}: {content}"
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

// Lang nghe thong bao dong phien chat
connection.On<Guid, DateTime?>(
    "ConversationClosed",
    (closedId, closedAt) =>
    {
        Console.WriteLine();
        Console.WriteLine($"Phien chat {closedId} da duoc dong.");
        Console.Write("Ban: ");
    }
);

connection.Reconnected += async _ =>
{
    await connection.InvokeAsync(
        "JoinConversation",
        conversationId,
        customerName,
        "Customer"
    );
};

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
