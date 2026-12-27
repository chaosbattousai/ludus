using System.IO;
using Ludus.Data.Sensors;

namespace Ludus.Tests;

/// <summary>Runs against the real driver; without an AMD card only the null results are exercised.</summary>
public class AmdGpuSensorTests
{
    private static bool HasDriver => File.Exists(Path.Combine(Environment.SystemDirectory, "atiadlxx.dll"));

    [Fact]
    public void ReadsTheCardWhenThereIsADriver()
    {
        using var sensor = new AmdGpuSensor();

        var (usage, temperature) = sensor.Read();

        if (!HasDriver)
        {
            Assert.Null(usage);
            Assert.Null(temperature);
            return;
        }

        Assert.InRange(Assert.NotNull(usage), 0, 100);
        Assert.InRange(Assert.NotNull(temperature), 1, 130);
    }

    [Fact]
    public void GivesNothingOnceDisposed()
    {
        var sensor = new AmdGpuSensor();
        sensor.Dispose();
        sensor.Dispose();

        Assert.Equal((null, null), sensor.Read());
    }
}
