using System.Text;
using System.Text.Json;
using Chat.Api.Events;
using RabbitMQ.Client;

namespace Chat.Api.Services;

public class RabbitMqPublisher
{
    private readonly IConnection _connection;
    private readonly string _queueName;

    public RabbitMqPublisher(
        IConnection connection,
        IConfiguration configuration)
    {
        _connection = connection;
        _queueName = configuration["RabbitMQ:QueueName"]
            ?? "chat.message.events";
    }

    public async Task PublishMessageAsync(
        ChatMessageEvent message)
    {
        await using var channel = await _connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: _queueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        var json = JsonSerializer.Serialize(message);
        var body = Encoding.UTF8.GetBytes(json);

        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: _queueName,
            body: body);
    }
}
