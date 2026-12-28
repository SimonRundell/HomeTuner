using HomeTuner.Core.Models;
using HomeTuner.Core.Scheduling;

namespace HomeTuner.Core.Tests;

/// <summary>Tests for timed recording rules.</summary>
public class ScheduleTests
{
    private static readonly TimeZoneInfo London = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");

    private static ScheduledRecording At(DateTime local, int minutes, Repeat repeat = Repeat.Once) => new()
    {
        Channel = new Channel { Name = "A", Url = "http://a.example/" },
        StartUtc = ScheduleRules.ToUtc(local, London), ClockTime = local.TimeOfDay,
        Duration = TimeSpan.FromMinutes(minutes), Repeat = repeat,
    };

    [Fact]
    public void RepeatKeepsClockTimeWhenClocksChange()
    {
        var item = At(new DateTime(2027, 3, 27, 20, 0, 0), 60, Repeat.Daily);
        ScheduleRules.Complete(item, ScheduleState.Done, "ok", item.EndUtc, London);
        Assert.Equal(new DateTime(2027, 3, 28, 19, 0, 0), item.StartUtc);
        Assert.Equal(ScheduleState.Pending, item.State);
    }

    [Fact]
    public void ThirdOverlapClashesButTwoDoNot()
    {
        var day = new DateTime(2027, 1, 4, 20, 0, 0);
        var first = At(day, 60);
        var weekly = At(day.AddDays(-7).AddMinutes(30), 60, Repeat.Weekly);
        Assert.Empty(ScheduleRules.Clashes([first], weekly, London));
        Assert.Equal(2, ScheduleRules.Clashes([first, weekly], At(day.AddMinutes(45), 10), London).Count);
        Assert.Empty(ScheduleRules.Clashes([first, weekly], At(day.AddMinutes(90), 10), London));
    }
}
