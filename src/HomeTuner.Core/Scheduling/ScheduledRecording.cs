using HomeTuner.Core.Models;

namespace HomeTuner.Core.Scheduling;

/// <summary>How often a timed recording repeats.</summary>
public enum Repeat
{
    /// <summary>Once only.</summary>
    Once,
    /// <summary>Every day.</summary>
    Daily,
    /// <summary>Every week.</summary>
    Weekly,
}

/// <summary>Where a timed recording has got to.</summary>
public enum ScheduleState
{
    /// <summary>Waiting for its time.</summary>
    Pending,
    /// <summary>Recording now.</summary>
    Recording,
    /// <summary>Finished.</summary>
    Done,
    /// <summary>Its time passed while the app could not record it.</summary>
    Missed,
    /// <summary>Recording did not work.</summary>
    Failed,
}

/// <summary>One timed recording. For a repeat, the times are those of the next occurrence.</summary>
public sealed class ScheduledRecording
{
    /// <summary>Identifier.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>Channel or station.</summary>
    public required Channel Channel { get; set; }
    /// <summary>Programme title or the user's label.</summary>
    public string Title { get; set; } = "";
    /// <summary>Start of the next occurrence.</summary>
    public DateTime StartUtc { get; set; }
    /// <summary>Local clock time the user chose, so repeats survive the clocks changing.</summary>
    public TimeSpan ClockTime { get; set; }
    /// <summary>Length.</summary>
    public TimeSpan Duration { get; set; }
    /// <summary>Repeat pattern.</summary>
    public Repeat Repeat { get; set; }
    /// <summary>Current state.</summary>
    public ScheduleState State { get; set; }
    /// <summary>What happened last time.</summary>
    public string Message { get; set; } = "";

    /// <summary>End of the next occurrence.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public DateTime EndUtc => StartUtc + Duration;
}
