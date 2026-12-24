using System.Text;
using System.Text.Json;
using History.Worker.Data;
using History.Worker.Events;
using History.Worker.Models;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace History.Worker;

public class Worker : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ILogger<Worker> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;

    public Worker(
        ILogger<Worker> logger,
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _configuration = configuration;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var rabbitConfig = _configuration.GetSection("RabbitMQ");
        var hostName = rabbitConfig["HostName"] ?? "localhost";
        var port = int.Parse(rabbitConfig["Port"] ?? "5672");
        var userName = rabbitConfig["UserName"] ?? "admin";
        var password = rabbitConfig["Password"] ?? "SupportChat123";
        var queueName = rabbitConfig["QueueName"] ?? "chat.message.events";

        var factory = new ConnectionFactory
        {
            HostName = hostName,
            Port = port,
            UserName = userName,
            Password = password
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            IConnection? connection = null;
            IChannel? channel = null;

            try
            {
                connection = await factory.CreateConnectionAsync(stoppingToken);
                channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

                await channel.QueueDeclareAsync(
                    queue: queueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null,
                    cancellationToken: stoppingToken);

                await channel.BasicQosAsync(
                    prefetchSize: 0,
                    prefetchCount: 1,
                    global: false,
                    cancellationToken: stoppingToken);

                using var disconnectCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);

                connection.ConnectionShutdownAsync += (_, args) =>
                {
                    if (!stoppingToken.IsCancellationRequested)
                    {
                        _logger.LogWarning(
                            "Mat ket noi RabbitMQ ({Reason}). Dang thu ket noi lai...",
                            args.ReplyText);
                        disconnectCts.Cancel();
                    }
                    return Task.CompletedTask;
                };

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    await HandleMessageAsync(channel, ea, stoppingToken);
                };

                await channel.BasicConsumeAsync(
                    queue: queueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                _logger.LogInformation(
                    "History.Worker da ket noi RabbitMQ ({HostName}:{Port}) va dang cho su kien tu queue {QueueName}",
                    hostName,
                    port,
                    queueName);

                await Task.Delay(Timeout.Infinite, disconnectCts.Token);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (OperationCanceledException)
            {
                // Ket noi RabbitMQ bi ngat; vong lap se thu ket noi lai.
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Khong the ket noi RabbitMQ tai {HostName}:{Port}. Thu lai sau 5 giay...",
                    hostName,
                    port);
            }
            finally
            {
                if (channel is not null)
                {
                    await channel.DisposeAsync();
                }

                if (connection is not null)
                {
                    await connection.DisposeAsync();
                }
            }

            if (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task HandleMessageAsync(
        IChannel channel,
        BasicDeliverEventArgs ea,
        CancellationToken stoppingToken)
    {
        ChatMessageEvent? messageEvent;
        var rawJson = Encoding.UTF8.GetString(ea.Body.Span);

        try
        {
            messageEvent = JsonSerializer.Deserialize<ChatMessageEvent>(rawJson, JsonOptions);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Su kien JSON khong hop le, bo qua message (DeliveryTag={DeliveryTag})",
                ea.DeliveryTag);
            await SafeAckAsync(channel, ea.DeliveryTag, stoppingToken);
            return;
        }

        if (messageEvent is null
            || messageEvent.ConversationId == Guid.Empty
            || string.IsNullOrWhiteSpace(messageEvent.SenderName)
            || string.IsNullOrWhiteSpace(messageEvent.Content)
            || messageEvent.Content.Length > 4000)
        {
            _logger.LogWarning(
                "Su kien tin nhan khong hop le (noi dung rong hoac thieu thong tin), bo qua message (DeliveryTag={DeliveryTag})",
                ea.DeliveryTag);
            await SafeAckAsync(channel, ea.DeliveryTag, stoppingToken);
            return;
        }

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HistoryDbContext>();

            var conversationExists = await db.Conversations
                .AnyAsync(c => c.Id == messageEvent.ConversationId, stoppingToken);

            if (!conversationExists)
            {
                _logger.LogWarning(
                    "Khong tim thay phien chat {ConversationId} trong PostgreSQL, bo qua su kien",
                    messageEvent.ConversationId);
                await SafeAckAsync(channel, ea.DeliveryTag, stoppingToken);
                return;
            }

            var sentAt = messageEvent.SentAt == default
                ? DateTime.UtcNow
                : messageEvent.SentAt.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(messageEvent.SentAt, DateTimeKind.Utc)
                    : messageEvent.SentAt.ToUniversalTime();

            var chatMessage = new ChatMessage
            {
                ConversationId = messageEvent.ConversationId,
                SenderName = messageEvent.SenderName.Trim(),
                Content = messageEvent.Content,
                SentAt = sentAt
            };

            db.Messages.Add(chatMessage);
            await db.SaveChangesAsync(stoppingToken);

            await SafeAckAsync(channel, ea.DeliveryTag, stoppingToken);

            _logger.LogInformation(
                "Da luu tin nhan {MessageId} cho phien chat {ConversationId} tu {SenderName}",
                chatMessage.Id,
                chatMessage.ConversationId,
                chatMessage.SenderName);
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            _logger.LogError(
                ex,
                "Loi khi luu tin nhan cho phien chat {ConversationId}; khong ack message de xu ly lai",
                messageEvent.ConversationId);

            try
            {
                await channel.BasicNackAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken: stoppingToken);
            }
            catch (Exception nackEx)
            {
                _logger.LogWarning(
                    nackEx,
                    "Khong the gui Nack cho message (DeliveryTag={DeliveryTag})",
                    ea.DeliveryTag);
            }
        }
    }

    private async Task SafeAckAsync(
        IChannel channel,
        ulong deliveryTag,
        CancellationToken stoppingToken)
    {
        try
        {
            await channel.BasicAckAsync(
                deliveryTag: deliveryTag,
                multiple: false,
                cancellationToken: stoppingToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Khong the gui Ack cho message (DeliveryTag={DeliveryTag})",
                deliveryTag);
        }
    }
}
