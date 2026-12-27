using Ludus.Data.Sensors;
using Microsoft.Win32;

namespace Ludus.Tests;

public sealed class HwinfoCpuSensorTests : IDisposable
{
    private readonly string _path = @"Software\Ludus.Tests\" + Guid.NewGuid().ToString("N");
    private readonly FakeClock _clock = new(DateTime.UtcNow);

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_path, false);

    [Theory]
    [InlineData("50.8")]
    [InlineData("50,8")]
    public void FindsTheCpuAmongOtherReadings(string raw)
    {
        Write(("Label0", "CPU Package"), ("ValueRaw0", "99"),
            ("Label1", "GPU Temperature"), ("ValueRaw1", "70"),
            ("Label3", "cpu (tctl/tdie)"), ("Value3", "ignored"), ("ValueRaw3", raw));

        Assert.Equal(51, Sensor().Read());
    }

    [Fact]
    public void MissingKeyGivesNothing() => Assert.Null(Sensor().Read());

    [Fact]
    public void MissingLabelGivesNothing()
    {
        Write(("Label0", "CPU (Tctl/Tdie) Average"), ("ValueRaw0", "50"));

        Assert.Null(Sensor().Read());
    }

    [Theory]
    [InlineData("N/A")]
    [InlineData("NaN")]
    public void TextValueGivesNothing(string raw)
    {
        Write(("Label0", "CPU (Tctl/Tdie)"), ("ValueRaw0", raw));

        Assert.Null(Sensor().Read());
    }

    [Fact]
    public void ValueDisappearsWhenHwinfoStopsWriting()
    {
        Write(("Label0", "CPU (Tctl/Tdie)"), ("ValueRaw0", "50"));
        var sensor = Sensor();

        _clock.Advance(TimeSpan.FromSeconds(8));
        Assert.Equal(50, sensor.Read());
        _clock.Advance(TimeSpan.FromSeconds(3));
        Assert.Null(sensor.Read());
    }

    private HwinfoCpuSensor Sensor() => new(_path, _clock);

    private void Write(params (string Name, string Value)[] values)
    {
        using var key = Registry.CurrentUser.CreateSubKey(_path);
        foreach (var (name, value) in values) key.SetValue(name, value);
    }
}
