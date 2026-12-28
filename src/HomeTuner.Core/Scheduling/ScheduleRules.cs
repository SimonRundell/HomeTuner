namespace HomeTuner.Core.Scheduling;

/// <summary>Times, repeats and clashes.</summary>
public static class ScheduleRules
{
    /// <summary>Recordings that may run at the same time.</summary>
    public const int MaxAtOnce = 2;

    private static readonly TimeSpan Horizon = TimeSpan.FromDays(15);

    /// <summary>Converts a local clock time to UTC.</summary>
    /// <remarks>A time skipped in spring moves on an hour; a time repeated in autumn takes the first.</remarks>
    public static DateTime ToUtc(DateTime local, TimeZoneInfo zone)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local)) local = local.AddHours(1);
        if (zone.IsAmbiguousTime(local))
            return DateTime.SpecifyKind(local - zone.GetAmbiguousTimeOffsets(local).Max(), DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    /// <summary>The start of the occurrence after one.</summary>
    public static DateTime NextStart(ScheduledRecording item, DateTime startUtc, TimeZoneInfo zone)
    {
        var date = TimeZoneInfo.ConvertTimeFromUtc(startUtc, zone).Date;
        return ToUtc(date.AddDays(item.Repeat == Repeat.Weekly ? 7 : 1) + item.ClockTime, zone);
    }

    /// <summary>Moves a finished or missed occurrence on: a repeat waits for its next one.</summary>
    /// <param name="item">Recording to update.</param>
    /// <param name="outcome">Done, Missed or Failed.</param>
    /// <param name="message">What happened.</param>
    /// <param name="utcNow">Current time.</param>
    /// <param name="zone">Local time zone.</param>
    public static void Complete(ScheduledRecording item, ScheduleState outcome, string message,
        DateTime utcNow, TimeZoneInfo zone)
    {
        item.Message = message;
        if (item.Repeat == Repeat.Once)
        {
            item.State = outcome;
            return;
        }
        var from = item.StartUtc;
        do item.StartUtc = NextStart(item, item.StartUtc, zone);
        while (item.EndUtc <= utcNow || item.StartUtc <= from);
        item.State = ScheduleState.Pending;
    }

    /// <summary>Returns the recordings that would make a new one the third at some moment. Empty if it fits.</summary>
    public static List<ScheduledRecording> Clashes(IEnumerable<ScheduledRecording> existing,
        ScheduledRecording candidate, TimeZoneInfo zone)
    {
        var others = existing
            .Where(e => e.Id != candidate.Id && e.State is ScheduleState.Pending or ScheduleState.Recording)
            .SelectMany(e => Occurrences(e, candidate.StartUtc + Horizon, zone)).ToList();
        foreach (var (_, start, end) in Occurrences(candidate, candidate.StartUtc + Horizon, zone))
        {
            // The number running can only rise at a start, so those are the moments to count.
            var moments = others.Select(o => o.Start).Where(s => s > start && s < end).Prepend(start);
            foreach (var moment in moments)
            {
                var running = others.Where(o => o.Start <= moment && moment < o.End).ToList();
                if (running.Count >= MaxAtOnce) return running.Select(r => r.Item).Distinct().ToList();
            }
        }
        return [];
    }

    private static IEnumerable<(ScheduledRecording Item, DateTime Start, DateTime End)> Occurrences(
        ScheduledRecording item, DateTime until, TimeZoneInfo zone)
    {
        var start = item.StartUtc;
        do
        {
            yield return (item, start, start + item.Duration);
            if (item.Repeat == Repeat.Once) yield break;
            start = NextStart(item, start, zone);
        }
        while (start < until);
    }
}
