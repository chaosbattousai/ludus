using System.Buffers.Binary;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using Ludus.Domain;

namespace Ludus.Data.Sensors;

/// <summary>
/// Reads what RivaTuner Statistics Server measures for each process that draws frames. Its memory belongs to
/// another program, so no size or offset in it is taken on trust.
/// </summary>
public class RtssReader
{
    private const uint Signature = 0x52545353, MajorVersion = 2;
    private const int HeaderSize = 20, PathAt = 4, PathLength = 260, FieldsSize = 280, MaxCopy = 16 * 1024 * 1024;

    private readonly string _mapName;

    public RtssReader() : this("RTSSSharedMemoryV2")
    {
    }

    internal RtssReader(string mapName) => _mapName = mapName;

    /// <summary>Opens the memory each time, so RivaTuner can be closed and reopened while the bar runs.</summary>
    public IReadOnlyList<RtssEntry> Read()
    {
        try
        {
            using var map = MemoryMappedFile.OpenExisting(_mapName, MemoryMappedFileRights.Read);
            using var view = map.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            return Parse(Copy(view));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // RivaTuner is not running.
            return [];
        }
    }

    internal static IReadOnlyList<RtssEntry> Parse(byte[] memory)
    {
        if (!TryReadLayout(memory, memory.Length, out var size, out var start, out var count)) return [];
        var entries = new List<RtssEntry>();
        var pin = GCHandle.Alloc(memory, GCHandleType.Pinned);
        try
        {
            for (var i = 0; i < count; i++)
            {
                var at = start + i * size;
                var process = UInt32(memory, at);
                if (process == 0) continue;
                var path = memory.AsSpan(at + PathAt, PathLength);
                var length = path.IndexOf((byte)0);
                entries.Add(new RtssEntry(
                    process,
                    Marshal.PtrToStringAnsi(pin.AddrOfPinnedObject() + at + PathAt, length < 0 ? PathLength : length),
                    UInt32(memory, at + 268),
                    UInt32(memory, at + 272),
                    UInt32(memory, at + 276)));
            }
        }
        finally
        {
            pin.Free();
        }

        return entries;
    }

    /// <summary>
    /// The map also holds large overlay buffers, so only the fields of the entries in use are copied, packed in
    /// the same layout for <see cref="Parse"/>.
    /// </summary>
    private static byte[] Copy(MemoryMappedViewAccessor view)
    {
        var header = new byte[HeaderSize];
        view.ReadArray(0, header, 0, HeaderSize);
        if (!TryReadLayout(header, view.Capacity, out var size, out var start, out var count)) return [];

        var used = 0;
        for (var i = 0; i < count; i++)
        {
            if (view.ReadUInt32(start + (long)i * size) != 0) used++;
        }

        var copy = new byte[HeaderSize + used * FieldsSize];
        header.CopyTo(copy, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(8), FieldsSize);
        BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(12), HeaderSize);
        BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(16), (uint)used);
        // RivaTuner keeps writing: a slot that appears after the count is left for the next read.
        for (int i = 0, at = HeaderSize; i < count && at < copy.Length; i++)
        {
            var entry = start + (long)i * size;
            if (view.ReadUInt32(entry) == 0) continue;
            view.ReadArray(entry, copy, at, FieldsSize);
            at += FieldsSize;
        }

        return copy;
    }

    /// <summary>True when the whole entry array lies inside <paramref name="length"/> and is small enough to copy.</summary>
    private static bool TryReadLayout(byte[] header, long length, out int size, out int start, out int count)
    {
        (size, start, count) = (0, 0, 0);
        if (header.Length < HeaderSize || UInt32(header, 0) != Signature || UInt32(header, 4) >> 16 != MajorVersion) return false;

        uint entrySize = UInt32(header, 8), offset = UInt32(header, 12), entries = UInt32(header, 16);
        // Unsigned 64 bits hold any product of two 32 bit values plus a third.
        var end = offset + (ulong)entrySize * entries;
        if (entrySize < FieldsSize || offset < HeaderSize || end > (ulong)length || end > int.MaxValue
            || (ulong)entries * FieldsSize > MaxCopy) return false;

        (size, start, count) = ((int)entrySize, (int)offset, (int)entries);
        return true;
    }

    private static uint UInt32(byte[] memory, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(memory.AsSpan(offset));
}
