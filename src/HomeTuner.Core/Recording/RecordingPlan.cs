using System.Text;
using HomeTuner.Core.Models;

namespace HomeTuner.Core.Recording;

/// <summary>Rules for where and how a recording is written.</summary>
public static class RecordingPlan
{
    /// <summary>Free space needed before a recording starts.</summary>
    public const long MinimumToStart = 2L * 1024 * 1024 * 1024;
    /// <summary>A recording stops when free space falls below this.</summary>
    public const long MinimumToContinue = 500L * 1024 * 1024;

    /// <summary>Chooses the LibVLC container and file extension.</summary>
    public static (string Mux, string Extension) Format(Channel channel)
    {
        if (!channel.IsRadio) return ("ts", ".ts");
        return channel.Codec.ToUpperInvariant() switch
        {
            "MP3" => ("raw", ".mp3"),
            "AAC" or "AAC+" => ("raw", ".aac"),
            "OGG" => ("ogg", ".ogg"),
            _ => ("ts", ".ts"),
        };
    }

    /// <summary>Builds "&lt;channel&gt; yyyy-MM-dd HHmm[ part N].ext" without overwriting a file.</summary>
    public static string NextPath(string folder, Channel channel, DateTime start, int part)
    {
        var stem = $"{CleanName(channel.Name)} {start:yyyy-MM-dd HHmm}" + (part > 1 ? $" part {part}" : "");
        var extension = Format(channel).Extension;
        var path = Path.Combine(folder, stem + extension);
        for (var n = 2; File.Exists(path); n++)
            path = Path.Combine(folder, $"{stem} ({n}){extension}");
        return path;
    }

    /// <summary>Keeps only characters that are safe in a file name and in a LibVLC output chain.</summary>
    public static string CleanName(string name)
    {
        var clean = new StringBuilder();
        foreach (var c in name)
            clean.Append(char.IsLetterOrDigit(c) || c is '-' or '_' or '&' ? c : ' ');
        var text = string.Join(' ', clean.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > 60) text = text[..60].TrimEnd();
        return text.Length == 0 ? "Recording" : text;
    }

    /// <summary>True if two recorded parts are both present, not empty and exactly the same length.</summary>
    /// <remarks>Lengths only: the player may still hold the file open, and muxer counters differ between runs.</remarks>
    public static bool IsSameRecording(string first, string second)
    {
        var (a, b) = (new FileInfo(first), new FileInfo(second));
        return a.Exists && b.Exists && a.Length > 0 && a.Length == b.Length;
    }

    /// <summary>Builds the LibVLC media option that writes a stream to a file.</summary>
    public static string SoutOption(string path, Channel channel) =>
        $":sout=#standard{{access=file,mux={Format(channel).Mux},dst='{path.Replace("'", "\\'")}'}}";
}
