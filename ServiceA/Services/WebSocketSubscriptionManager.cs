using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;

namespace ServiceA.Services;

/// <summary>Tracks WebSocket clients subscribed to each resource.</summary>
public class WebSocketSubscriptionManager
{
    private readonly ConcurrentDictionary<
        string,
        ConcurrentDictionary<Guid, WebSocket>> _subscriptions = new();

    /// <summary>Adds a WebSocket client to a resource's subscribers.</summary>
    /// <param name="resourceId">The ID of the resource to subscribe to.</param>
    /// <param name="socket">The client's open WebSocket.</param>
    /// <returns>The ID used to remove this subscription later.</returns>
    public Guid Subscribe(string resourceId, WebSocket socket)
    {
        var subscriberId = Guid.NewGuid();

        var resourceSubscribers = _subscriptions.GetOrAdd(
            resourceId,
            _ => new ConcurrentDictionary<Guid, WebSocket>());

        resourceSubscribers[subscriberId] = socket;

        return subscriberId;
    }

    /// <summary>Removes a client from a resource's subscribers.</summary>
    /// <param name="resourceId">The ID of the resource.</param>
    /// <param name="subscriberId">The ID returned by <see cref="Subscribe"/>.</param>
    public void Unsubscribe(string resourceId, Guid subscriberId)
    {
        if (_subscriptions.TryGetValue(resourceId, out var resourceSubscribers))
        {
            resourceSubscribers.TryRemove(subscriberId, out _);
        }
    }

    /// <summary>Sends a JSON message to open subscribers of a resource.</summary>
    /// <param name="resourceId">The resource whose subscribers receive the message.</param>
    /// <param name="json">The JSON message to send.</param>
    /// <param name="cancellationToken">Token that can cancel the send operation.</param>
    public async Task BroadcastAsync(
        string resourceId,
        string json,
        CancellationToken cancellationToken = default)
    {
        if (!_subscriptions.TryGetValue(resourceId, out var resourceSubscribers))
        {
            return;
        }

        var message = new ArraySegment<byte>(
            Encoding.UTF8.GetBytes(json));

        foreach (var socket in resourceSubscribers.Values)
        {
            if (socket.State == WebSocketState.Open)
            {
                await socket.SendAsync(
                    message,
                    WebSocketMessageType.Text,
                    endOfMessage: true,
                    cancellationToken);
            }
        }
    }
}