using Microsoft.Extensions.Hosting;
using SuperSocket.Server.Abstractions;
using SuperSocket.Server.Host;
using SuperSocket.WebSocket.Server;

var host = WebSocketHostBuilder.Create()
    .UseWebSocketMessageHandler(async (session, message) =>
    {
        await session.SendAsync(message.Message);
    })
    .ConfigureSuperSocket(options =>
    {
        options.Name = "Hydra Launcher Plugins";
        options.Listeners = [
            new ListenOptions
            {
                Ip = "127.0.0.1",
                Port = 4040
            }
        ];
    })
    .Build();

await host.RunAsync();