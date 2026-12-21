namespace ServiceA.Models;

/// <summary>Represents a client's request to subscribe to a resource.</summary>
public class WebSocketSubscribeRequest
{
    /// <summary>Gets or sets the request type, such as "subscribe".</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Gets or sets the ID of the resource to subscribe to.</summary>
    public string ResourceId { get; set; } = string.Empty;
}