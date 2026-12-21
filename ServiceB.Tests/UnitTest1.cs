using ServiceB.Services;

namespace ServiceB.Tests;

public class CapacityStoreTests
{
    [Fact]
    public void Constructor_CreatesThreeAssignedResources()
    {
        var store = new CapacityStore();

        Assert.Equal(3, store.Resources.Count);
        Assert.Equal(4142, store.Resources["4122-R1"].InitialCapacity);
        Assert.Equal(4147, store.Resources["4122-R2"].InitialCapacity);
        Assert.Equal(4152, store.Resources["4122-R3"].InitialCapacity);
    }

    [Fact]
    public void Reset_RestoresRemainingCapacity()
    {
        var store = new CapacityStore();
        store.Resources["4122-R1"].RemainingCapacity = 100;

        store.Reset();

        Assert.Equal(4142, store.Resources["4122-R1"].RemainingCapacity);
    }
}