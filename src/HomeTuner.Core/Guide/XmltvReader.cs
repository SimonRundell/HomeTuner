using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace HomeTuner.Core.Guide;

/// <summary>Reads XMLTV guide files, plain or gzipped.</summary>
/// <remarks>Guide files come from strangers: DTDs are ignored and the unpacked size is limited.</remarks>
public static class XmltvReader
{
    private const long MaxUnpacked = 400L * 1024 * 1024;

    /// <summary>Reads the channel list, stopping at the first programme.</summary>
    public static List<GuideChannel> ReadChannels(string path, string source, string country)
    {
        var result = new List<GuideChannel>();
        using var reader = Open(path);
        reader.MoveToContent();
        reader.Read();
        while (!reader.EOF)
        {
            if (reader.NodeType != XmlNodeType.Element) reader.Read();
            else if (reader.Name == "programme") break;
            else if (reader.Name != "channel") reader.Skip();
            else
            {
                var element = (XElement)XNode.ReadFrom(reader);
                var id = (string?)element.Attribute("id") ?? "";
                if (id.Length == 0) continue;
                var names = element.Elements("display-name").Select(e => e.Value.Trim()).Where(n => n.Length > 0).ToList();
                result.Add(new GuideChannel(source, id, names.FirstOrDefault() ?? id, names, country));
            }
        }
        return result;
    }

    /// <summary>Reads the programmes of the wanted channels that overlap a period.</summary>
    /// <returns>Programmes in start order, by XMLTV channel id.</returns>
    public static Dictionary<string, List<Programme>> ReadProgrammes(
        string path, IReadOnlySet<string> ids, DateTime fromUtc, DateTime toUtc)
    {
        var result = new Dictionary<string, List<Programme>>();
        using var reader = Open(path);
        reader.MoveToContent();
        reader.Read();
        while (!reader.EOF)
        {
            if (reader.NodeType != XmlNodeType.Element) { reader.Read(); continue; }
            var id = reader.Name == "programme" ? reader.GetAttribute("channel") : null;
            if (id is null || !ids.Contains(id)
                || ParseTime(reader.GetAttribute("start")) is not { } start
                || ParseTime(reader.GetAttribute("stop")) is not { } stop
                || stop <= fromUtc || start >= toUtc || stop <= start)
            {
                reader.Skip();
                continue;
            }
            var element = (XElement)XNode.ReadFrom(reader);
            if (!result.TryGetValue(id, out var list)) result[id] = list = [];
            list.Add(new Programme(start, stop,
                element.Element("title")?.Value.Trim() ?? "(no title)",
                element.Element("desc")?.Value.Trim() ?? ""));
        }
        foreach (var list in result.Values) list.Sort((a, b) => a.StartUtc.CompareTo(b.StartUtc));
        return result;
    }

    /// <summary>Parses "20261228103000 +0000". A missing offset means UTC.</summary>
    public static DateTime? ParseTime(string? value)
    {
        if (value is null || value.Length < 14
            || !DateTime.TryParseExact(value[..14], "yyyyMMddHHmmss", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var time))
            return null;
        var zone = value[14..].Trim();
        if (zone.Length == 5 && zone[0] is '+' or '-'
            && int.TryParse(zone.AsSpan(1, 2), out var hours) && int.TryParse(zone.AsSpan(3, 2), out var minutes))
        {
            var offset = new TimeSpan(hours, minutes, 0);
            time = zone[0] == '+' ? time - offset : time + offset;
        }
        return DateTime.SpecifyKind(time, DateTimeKind.Utc);
    }

    private static XmlReader Open(string path)
    {
        Stream stream = File.OpenRead(path);
        var gzip = stream.ReadByte() == 0x1F && stream.ReadByte() == 0x8B;
        stream.Position = 0;
        if (gzip) stream = new GZipStream(stream, CompressionMode.Decompress);
        return XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            MaxCharactersInDocument = MaxUnpacked,
            IgnoreComments = true,
            CloseInput = true,
        });
    }
}
