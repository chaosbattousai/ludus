using Ludus.Data.Sensors;

namespace Ludus.Tests;

public class SystemUsageSensorTests
{
    [Fact]
    public void CpuNeedsTwoReadings()
    {
        var sensor = new SystemUsageSensor();

        Assert.Null(sensor.ReadCpu());
        // The system counters only move every few milliseconds.
        Thread.Sleep(200);
        Assert.InRange(Assert.NotNull(sensor.ReadCpu()), 0, 100);
    }

    [Fact]
    public void RamIsAPercentage() => Assert.InRange(Assert.NotNull(new SystemUsageSensor().ReadRam()), 1, 100);
}
