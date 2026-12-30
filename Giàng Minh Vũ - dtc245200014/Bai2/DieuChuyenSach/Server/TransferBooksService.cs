
using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using Transfer;

public sealed class TransferBooksService : LibraryTransfer.LibraryTransferBase
{
    private const string QueueName = "library.transfers";

    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "BookId must not be empty or whitespace."));
        if (request.Quantity < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Quantity must be at least 1."));

        var ticketId = Guid.NewGuid().ToString();
        var message = new TransferMessage
        {
            TicketId = ticketId,
            BookId = request.BookId,
            Quantity = request.Quantity
        };
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

        var factory = new ConnectionFactory
        {
            HostName = "localhost",
            Port = 5672,
            UserName = "guest",
            Password = "guest"
        };

        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        var properties = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent
        };
        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: QueueName,
            mandatory: true,
            basicProperties: properties,
            body: body,
            cancellationToken: context.CancellationToken);

        Console.WriteLine($"[Server] Published transfer ticket {ticketId}.");
        return new TransferBooksReply { TicketId = ticketId };
    }
}
