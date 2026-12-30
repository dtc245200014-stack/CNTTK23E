using Microsoft.AspNetCore.Server.Kestrel.Core;
using Transfer;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5001, endpoint => endpoint.Protocols = HttpProtocols.Http2);
});
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<TransferBooksService>();
app.Run();
