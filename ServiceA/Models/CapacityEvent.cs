using System.Text.Json.Serialization;

namespace ServiceA.Models;

/// <summary>Describes a booking transaction that changed resource capacity.</summary>
public class CapacityEvent
{
    /// <summary>Gets or sets the booking transaction ID.</summary>
    [JsonPropertyName("transactionId")]
    public string TransactionId { get; set; } = string.Empty;

    /// <summary>Gets or sets the affected resource ID.</summary>
    [JsonPropertyName("resourceId")]
    public string ResourceId { get; set; } = string.Empty;

    /// <summary>Gets or sets the transaction event type.</summary>
    [JsonPropertyName("eventType")]
    public string EventType { get; set; } = string.Empty;

    /// <summary>Gets or sets the resource's remaining capacity after the transaction.</summary>
    [JsonPropertyName("remainingCapacity")]
    public int RemainingCapacity { get; set; }
}