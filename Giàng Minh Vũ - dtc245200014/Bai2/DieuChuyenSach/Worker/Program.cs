using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "library.transfers";
var factory = new ConnectionFactory
{
    HostName = "localhost",
    Port = 5672,
    UserName = "guest",
    Password = "guest"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync(queue: queueName, durable: true, exclusive: false, autoDelete: false, arguments: null);
await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    try
    {
        var message = JsonSerializer.Deserialize<TransferMessage>(eventArgs.Body.Span);
        if (message is null || string.IsNullOrWhiteSpace(message.TicketId) ||
            string.IsNullOrWhiteSpace(message.BookId) || message.Quantity < 1)
        {
            await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
            Console.Error.WriteLine("Rejected malformed transfer message (not requeued).");
            return;
        }

        Console.WriteLine($"Ticket {message.TicketId}: book {message.BookId}, quantity {message.Quantity}");
        await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.Error.WriteLine($"Rejected invalid JSON (not requeued): {ex.Message}");
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(queue: queueName, autoAck: false, consumer: consumer);
Console.WriteLine($"Worker is consuming {queueName}. Press Ctrl+C to stop.");
await Task.Delay(Timeout.Infinite);

internal sealed class TransferMessage
{
    public string TicketId { get; init; } = "";
    public string BookId { get; init; } = "";
    public int Quantity { get; init; }
}
