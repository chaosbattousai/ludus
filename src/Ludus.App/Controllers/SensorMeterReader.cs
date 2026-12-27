using Ludus.Data.Sensors;

namespace Ludus.App.Controllers;

/// <summary>Asks each sensor only when its meter is shown.</summary>
public class SensorMeterReader(SystemUsageSensor system, HwinfoCpuSensor cpu, AmdGpuSensor gpu, FpsMeter fps) : IMeterReader
{
    public MeterValues Read(IReadOnlySet<string> codes)
    {
        var hasCpu = codes.Contains("cpu");
        var graphics = codes.Contains("gpu") ? gpu.Read() : default;
        return new MeterValues(
            hasCpu ? cpu.Read() : null,
            hasCpu ? system.ReadCpu() : null,
            graphics.Temperature,
            graphics.Usage,
            codes.Contains("ram") ? system.ReadRam() : null,
            codes.Contains("fps") ? fps.Read() : null);
    }
}
