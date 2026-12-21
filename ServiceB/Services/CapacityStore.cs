using ServiceB.Models;

namespace ServiceB.Services;

public class CapacityStore
{
    public Dictionary<string, ResourceCapacity> Resources { get; } = new();

    public Dictionary<string, (string ResourceId, int Seats)> Reservations { get; } = new();

    public CapacityStore()
    {
        Reset();
    }

    public void Reset()
    {
        Resources.Clear();
        Reservations.Clear();

        Resources["4122-R1"] = new ResourceCapacity
        {
            ResourceId = "4122-R1",
            InitialCapacity = 4142,
            RemainingCapacity = 4142
        };

        Resources["4122-R2"] = new ResourceCapacity
        {
            ResourceId = "4122-R2",
            InitialCapacity = 4147,
            RemainingCapacity = 4147
        };

        Resources["4122-R3"] = new ResourceCapacity
        {
            ResourceId = "4122-R3",
            InitialCapacity = 4152,
            RemainingCapacity = 4152
        };
    }
}