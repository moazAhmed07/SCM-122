namespace ServiceB.Models;

public class ResourceCapacity
{
    public string ResourceId { get; set; } = string.Empty;

    public int InitialCapacity { get; set; }

    public int RemainingCapacity { get; set; }
}