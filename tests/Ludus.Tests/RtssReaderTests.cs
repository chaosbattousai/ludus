using System.Buffers.Binary;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using Ludus.Data.Sensors;
using Ludus.Domain;

namespace Ludus.Tests;

public class RtssReaderTests
{
    private const uint Signature = 0x52545353, Version = 0x00020015;
    // RivaTuner's entries are far larger than the fields read, and its overlay buffers sit before them.
    private const int EntrySize = 1024, EntriesAt = 4096;

    private static readonly RtssEntry Game = new(1234, @"J:\Games\Señor™\game.exe", 1000, 2000, 144);
    private static readonly RtssEntry Other = new(99, @"C:\Windows\explorer.exe", 5, 4000000000, 60);

    [Fact]
    public void ReadsTheEntriesAndSkipsTheFreeSlots()
    {
        var memory = Build(Game, null, Other);

        Assert.Equal([Game, Other], RtssReader.Parse(memory));
    }

    [Fact]
    public void ReadsAPathThatFillsItsWholeField()
    {
        var entry = Game with { Path = new string('a', 260) };

        Assert.Equal([entry], RtssReader.Parse(Build(entry)));
    }

    [Theory]
    [InlineData(0, 0xDEADu)]            // RivaTuner closed and marked its memory dead
    [InlineData(4, 0x00010000u)]        // older layout
    [InlineData(8, 0u)]                 // entries with no size
    [InlineData(8, 279u)]               // entries too short for the fields
    [InlineData(8, uint.MaxValue)]      // size past the end
    [InlineData(12, 4u)]                // entries on top of the header
    [InlineData(12, uint.MaxValue)]     // array past the end
    [InlineData(16, 0u)]                // no entries
    [InlineData(16, uint.MaxValue)]     // count past the end
    public void AnOddHeaderGivesNothing(int offset, uint value)
    {
        var memory = Build(Game, Other);
        BinaryPrimitives.WriteUInt32LittleEndian(memory.AsSpan(offset), value);

        Assert.Empty(RtssReader.Parse(memory));
    }

    [Fact]
    public void ACutShortMemoryGivesNothing()
    {
        Assert.Empty(RtssReader.Parse([]));
        Assert.Empty(RtssReader.Parse(Build(Game)[..19]));
        Assert.Empty(RtssReader.Parse(Build(Game)[..^1]));
    }

    [Fact]
    public void ReadsTheSharedMemory()
    {
        var name = "Ludus.Tests." + Guid.NewGuid().ToString("N");
        var memory = Build(Game, null, Other);
        using var map = MemoryMappedFile.CreateNew(name, memory.Length);
        using (var view = map.CreateViewAccessor()) view.WriteArray(0, memory, 0, memory.Length);
        var reader = new RtssReader(name);

        Assert.Equal([Game, Other], reader.Read());
        Assert.Equal([Game, Other], reader.Read());
    }

    [Fact]
    public void AnOddSharedMemoryGivesNothing()
    {
        var name = "Ludus.Tests." + Guid.NewGuid().ToString("N");
        var memory = Build(Game);
        BinaryPrimitives.WriteUInt32LittleEndian(memory.AsSpan(16), uint.MaxValue);
        using var map = MemoryMappedFile.CreateNew(name, memory.Length);
        using (var view = map.CreateViewAccessor()) view.WriteArray(0, memory, 0, memory.Length);

        Assert.Empty(new RtssReader(name).Read());
    }

    [Fact]
    public void MissingSharedMemoryGivesNothing() =>
        Assert.Empty(new RtssReader("Ludus.Tests." + Guid.NewGuid().ToString("N")).Read());

    private static byte[] Build(params RtssEntry?[] entries)
    {
        var memory = new byte[EntriesAt + entries.Length * EntrySize];
        Write(0, Signature);
        Write(4, Version);
        Write(8, EntrySize);
        Write(12, EntriesAt);
        Write(16, (uint)entries.Length);
        for (var i = 0; i < entries.Length; i++)
        {
            if (entries[i] is not { } entry) continue;
            var at = EntriesAt + i * EntrySize;
            Write(at, entry.ProcessId);
            var path = Ansi(entry.Path);
            path.CopyTo(memory, at + 4);
            Write(at + 268, entry.From);
            Write(at + 272, entry.To);
            Write(at + 276, entry.Frames);
        }

        return memory;

        void Write(int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(memory.AsSpan(offset), value);
    }

    private static byte[] Ansi(string text)
    {
        var pointer = Marshal.StringToHGlobalAnsi(text);
        try
        {
            var length = 0;
            while (Marshal.ReadByte(pointer, length) != 0) length++;
            var bytes = new byte[length];
            Marshal.Copy(pointer, bytes, 0, length);
            return bytes;
        }
        finally
        {
            Marshal.FreeHGlobal(pointer);
        }
    }
}
