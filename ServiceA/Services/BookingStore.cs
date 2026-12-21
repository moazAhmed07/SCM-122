using ServiceA.Models;

namespace ServiceA.Services;

public class BookingStore
{
    public Dictionary<Guid, Booking> Bookings { get; } = new();
}