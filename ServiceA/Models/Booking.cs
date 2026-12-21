namespace ServiceA.Models;

/// <summary>Represents a booking for seats in an event resource.</summary>
/// <example>{"id":"00000000-0000-0000-0000-000000000001","resourceId":"4122-R1","seats":2,"status":"Active"}</example>

public class Booking
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string ResourceId { get; set; } = string.Empty;

    public int Seats { get; set; }

    public string Status { get; set; } = "Active";
}