namespace HomeTuner.Core.Guide;

/// <summary>A channel as a guide file describes it.</summary>
/// <param name="Source">Name of the guide source it came from.</param>
/// <param name="Id">XMLTV channel id.</param>
/// <param name="Name">First display name.</param>
/// <param name="Names">All display names.</param>
/// <param name="Country">Country the guide file covers, or empty.</param>
public sealed record GuideChannel(string Source, string Id, string Name, IReadOnlyList<string> Names, string Country)
{
    /// <summary>Identifies the channel across all sources.</summary>
    public string Key => Source + "|" + Id;
}

/// <summary>One programme. Times are UTC.</summary>
public sealed record Programme(DateTime StartUtc, DateTime StopUtc, string Title, string Description);
