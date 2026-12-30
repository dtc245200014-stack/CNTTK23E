using Grpc.Core;
using Grpc.Net.Client;
using Transfer;

if (args.Length != 2 || string.IsNullOrWhiteSpace(args[0]) ||
    !int.TryParse(args[1], out var quantity))
{
    Console.Error.WriteLine("Usage: Client <book-id> <quantity>");
    return 1;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5001");
var client = new LibraryTransfer.LibraryTransferClient(channel);

try
{
    var reply = await client.TransferBooksAsync(
        new TransferBooksRequest { BookId = args[0], Quantity = quantity },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Transfer ticket: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine("The transfer request timed out (3-second deadline exceeded).");
    return 1;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Invalid transfer data: {ex.Status.Detail}");
    return 1;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"gRPC error ({ex.StatusCode}): {ex.Status.Detail}");
    return 1;
}
