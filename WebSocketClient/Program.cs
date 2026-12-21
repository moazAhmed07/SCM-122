using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

if (args.Length == 0)
{
    Console.WriteLine("Usage: WebSocketClient <jwt-token> [resourceId]");
    return;
}

var jwtToken = args[0];
var resourceId = args.Length > 1 ? args[1] : "4122-R1";
var serverAddress = new Uri("wss://localhost:7179/ws");

using var socket = new ClientWebSocket();

socket.Options.SetRequestHeader(
    "Authorization",
    $"Bearer {jwtToken}");

Console.WriteLine($"Connecting to {serverAddress}...");
await socket.ConnectAsync(serverAddress, CancellationToken.None);

var subscribeMessage = JsonSerializer.SerializeToUtf8Bytes(new
{
    type = "subscribe",
    resourceId
});

await socket.SendAsync(
    new ArraySegment<byte>(subscribeMessage),
    WebSocketMessageType.Text,
    endOfMessage: true,
    CancellationToken.None);

Console.WriteLine($"Sent subscription for {resourceId}.");

while (socket.State == WebSocketState.Open)
{
    var message = await ReceiveMessageAsync(socket);

    if (message is null)
    {
        break;
    }

    Console.WriteLine($"Received: {message}");
}

static async Task<string?> ReceiveMessageAsync(ClientWebSocket socket)
{
    var buffer = new byte[4096];

    using var messageStream = new MemoryStream();
    WebSocketReceiveResult result;

    do
    {
        result = await socket.ReceiveAsync(
            new ArraySegment<byte>(buffer),
            CancellationToken.None);

        if (result.MessageType == WebSocketMessageType.Close)
        {
            if (socket.State == WebSocketState.CloseReceived)
            {
                await socket.CloseOutputAsync(
                    result.CloseStatus ?? WebSocketCloseStatus.NormalClosure,
                    result.CloseStatusDescription,
                    CancellationToken.None);
            }

            return null;
        }

        messageStream.Write(buffer, 0, result.Count);
    }
    while (!result.EndOfMessage);

    return Encoding.UTF8.GetString(messageStream.ToArray());
}