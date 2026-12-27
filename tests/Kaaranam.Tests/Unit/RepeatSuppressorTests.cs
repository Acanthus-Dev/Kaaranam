using Kaaranam.Output;

namespace Kaaranam.Tests.Unit;

public class RepeatSuppressorTests
{
    private sealed class ManualTime : TimeProvider
    {
        public TimeSpan Now { get; set; } = TimeSpan.FromHours(1);

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Now.Ticks;
    }

    private readonly ManualTime _time = new();

    [Fact]
    public void Repeats_are_counted_and_reported_after_the_window()
    {
        var suppressor = new RepeatSuppressor(TimeSpan.FromSeconds(60), _time);

        Assert.True(suppressor.ShouldWrite("K404.1", "", out int skipped));
        Assert.Equal(0, skipped);
        for (int i = 0; i < 999; i++)
        {
            Assert.False(suppressor.ShouldWrite("K404.1", "", out _));
        }

        Assert.True(suppressor.ShouldWrite("K404.1", "/other", out _));
        Assert.True(suppressor.ShouldWrite("K404.3", "", out _));

        _time.Now += TimeSpan.FromSeconds(60);
        Assert.True(suppressor.ShouldWrite("K404.1", "", out skipped));
        Assert.Equal(999, skipped);
    }

    [Fact]
    public void Zero_turns_it_off()
    {
        var suppressor = new RepeatSuppressor(TimeSpan.Zero, _time);

        Assert.True(suppressor.ShouldWrite("K404.1", "", out _));
        Assert.True(suppressor.ShouldWrite("K404.1", "", out _));
    }

    [Fact]
    public void Memory_is_bounded()
    {
        var suppressor = new RepeatSuppressor(TimeSpan.FromSeconds(60), _time);

        for (int i = 0; i < RepeatSuppressor.MaxEntries * 3; i++)
        {
            suppressor.ShouldWrite("K404.1", "/" + i, out _);
        }

        Assert.Equal(RepeatSuppressor.MaxEntries, suppressor.Count);
    }
}
