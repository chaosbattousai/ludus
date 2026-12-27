using System.Text;
using Ludus.Domain;

namespace Ludus.Tests;

public class NsfwLockTests
{
    private readonly FakePins _pins = new();
    private readonly FakeSettings _settings = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 26, 12, 0, 0));

    private NsfwLock NewLock() => new(_pins, _settings, _clock);

    private NsfwLock WithPin(string pin = "1234")
    {
        var nsfwLock = NewLock();
        Assert.Equal(PinResult.Ok, nsfwLock.Create(pin, pin));
        nsfwLock.Close();
        return nsfwLock;
    }

    private static void Fail(NsfwLock nsfwLock, int times)
    {
        for (var i = 0; i < times; i++) Assert.Equal(PinResult.Wrong, nsfwLock.Open("0000"));
    }

    [Theory]
    [InlineData("1234", "1234", PinResult.Ok)]
    [InlineData("12345678", "12345678", PinResult.Ok)]
    [InlineData("123", "123", PinResult.Invalid)]
    [InlineData("123456789", "123456789", PinResult.Invalid)]
    [InlineData("12a4", "12a4", PinResult.Invalid)]
    [InlineData("١٢٣٤", "١٢٣٤", PinResult.Invalid)]
    [InlineData("1234", "1235", PinResult.Mismatch)]
    public void Create_checks_the_pin_and_opens_the_lock(string pin, string repeated, PinResult expected)
    {
        var nsfwLock = NewLock();
        Assert.Equal(expected, nsfwLock.Create(pin, repeated));
        Assert.Equal(expected == PinResult.Ok, nsfwLock.HasPin);
        Assert.Equal(expected == PinResult.Ok, nsfwLock.IsOpen);
    }

    [Fact]
    public void A_second_pin_cannot_replace_the_first()
    {
        Assert.Equal(PinResult.Invalid, WithPin().Create("9999", "9999"));
        Assert.Equal(PinResult.Ok, NewLock().Open("1234"));
    }

    [Fact]
    public void The_pin_is_stored_as_a_salted_hash()
    {
        WithPin();
        var first = _pins.State!;
        _pins.Delete();
        WithPin();
        Assert.NotEqual(first.Hash, _pins.State!.Hash);
        Assert.DoesNotContain("1234", Encoding.Latin1.GetString([.. first.Hash, .. first.Salt]));
        Assert.Equal((32, 16, 600_000), (first.Hash.Length, first.Salt.Length, first.Iterations));
    }

    [Fact]
    public void Close_locks_it_again()
    {
        var nsfwLock = WithPin();
        Assert.Equal(PinResult.Ok, nsfwLock.Open("1234"));
        Assert.True(nsfwLock.IsOpen);
        nsfwLock.Close();
        Assert.False(nsfwLock.IsOpen);
    }

    [Fact]
    public void Without_a_pin_it_cannot_be_opened()
    {
        var nsfwLock = NewLock();
        Assert.Equal(PinResult.Invalid, nsfwLock.Open("1234"));
        Assert.False(nsfwLock.IsOpen);
    }

    [Fact]
    public void The_last_allowed_failure_blocks_even_the_right_pin_until_the_wait_ends()
    {
        var nsfwLock = WithPin();
        Fail(nsfwLock, 4);
        Assert.Equal(PinResult.Blocked, nsfwLock.Open("0000"));
        Assert.Equal(PinResult.Blocked, NewLock().Open("1234"));
        _clock.Advance(TimeSpan.FromSeconds(59));
        Assert.Equal(PinResult.Blocked, nsfwLock.Open("1234"));
        Assert.Equal(1, nsfwLock.SecondsBlocked);
        _clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0, nsfwLock.SecondsBlocked);
        Assert.Equal(PinResult.Ok, nsfwLock.Open("1234"));
    }

    [Fact]
    public void Success_and_an_expired_wait_reset_the_count()
    {
        var nsfwLock = WithPin();
        Fail(nsfwLock, 4);
        Assert.Equal(PinResult.Ok, nsfwLock.Open("1234"));
        Fail(nsfwLock, 4);
        Assert.Equal(PinResult.Blocked, nsfwLock.Open("0000"));
        _clock.Advance(TimeSpan.FromSeconds(60));
        Fail(nsfwLock, 4);
        Assert.Equal(PinResult.Blocked, nsfwLock.Open("0000"));
    }

    [Fact]
    public void A_failure_closes_a_lock_that_was_open()
    {
        var nsfwLock = WithPin();
        nsfwLock.Open("1234");
        nsfwLock.Open("0000");
        Assert.False(nsfwLock.IsOpen);
    }

    [Fact]
    public void Moving_the_clock_back_never_blocks_longer_than_the_wait()
    {
        var nsfwLock = WithPin();
        Fail(nsfwLock, 4);
        nsfwLock.Open("0000");
        _clock.Advance(TimeSpan.FromDays(-1));
        Assert.Equal(PinResult.Blocked, nsfwLock.Open("1234"));
        _clock.Advance(TimeSpan.FromSeconds(60));
        Assert.Equal(PinResult.Ok, nsfwLock.Open("1234"));
    }

    [Fact]
    public void Change_needs_the_current_pin()
    {
        var nsfwLock = WithPin();
        Assert.Equal(PinResult.Wrong, nsfwLock.Change("0000", "5678", "5678"));
        Assert.Equal(1, _pins.State!.FailedAttempts);
        Assert.Equal(PinResult.Mismatch, nsfwLock.Change("1234", "5678", "5679"));
        Assert.Equal(PinResult.Invalid, nsfwLock.Change("1234", "56", "56"));
        Assert.Equal(PinResult.Ok, NewLock().Open("1234"));
        Assert.Equal(PinResult.Ok, nsfwLock.Change("1234", "5678", "5678"));
        Assert.Equal(PinResult.Ok, NewLock().Open("5678"));
        Assert.Equal(PinResult.Wrong, NewLock().Open("1234"));
    }

    [Fact]
    public void Remove_needs_the_current_pin_and_closes_the_lock()
    {
        var nsfwLock = WithPin();
        Assert.Equal(PinResult.Wrong, nsfwLock.Remove("0000"));
        Assert.True(nsfwLock.HasPin);
        Assert.Equal(PinResult.Ok, nsfwLock.Remove("1234"));
        Assert.False(nsfwLock.HasPin);
        Assert.False(nsfwLock.IsOpen);
    }

    [Fact]
    public void Guessing_through_change_and_remove_is_blocked_too()
    {
        var nsfwLock = WithPin();
        Fail(nsfwLock, 3);
        Assert.Equal(PinResult.Wrong, nsfwLock.Change("0000", "5678", "5678"));
        Assert.Equal(PinResult.Blocked, nsfwLock.Remove("0000"));
        Assert.Equal(PinResult.Blocked, nsfwLock.Remove("1234"));
    }
}
