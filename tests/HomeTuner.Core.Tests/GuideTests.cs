using HomeTuner.Core.Guide;
using HomeTuner.Core.Models;
using HomeTuner.Core.Storage;

namespace HomeTuner.Core.Tests;

/// <summary>Tests for the TV guide.</summary>
public class GuideTests
{
    private const string Xml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE tv SYSTEM "xmltv.dtd">
        <tv>
          <channel id="BBC.One.HD.uk"><display-name>BBC One HD</display-name></channel>
          <channel id="Other.uk"><display-name>Other</display-name></channel>
          <programme start="20261228100000 +0000" stop="20261228110000 +0000" channel="BBC.One.HD.uk"><title>News</title><desc>Now.</desc></programme>
          <programme start="20261228120000 +0100" stop="20261228130000 +0100" channel="BBC.One.HD.uk"><title>Later</title></programme>
        </tv>
        """;

    private static Channel Make(string name, string country = "GB", string id = "") =>
        new() { Name = name, Url = "http://a.example/" + name, Country = country, TvgId = id };

    [Fact]
    public void TimesHonourTheOffset() =>
        Assert.Equal(new DateTime(2026, 12, 28, 11, 0, 0), XmltvReader.ParseTime("20261228120000 +0100"));

    [Fact]
    public void MatchesByNameAndCountryButNotPlusOne()
    {
        var guide = new GuideMatcher([new GuideChannel("UK", "BBC.One.HD.uk", "BBC One HD", ["BBC One HD"], "GB")]);
        var none = new Dictionary<string, string>();
        Assert.NotNull(guide.Match(Make("BBC One (720p) [Geo-blocked]"), none));
        Assert.Null(guide.Match(Make("BBC One +1"), none));
        Assert.Null(guide.Match(Make("BBC One", "US"), none));
        Assert.NotNull(guide.Match(Make("Anything", "US"), new Dictionary<string, string> { ["Anything|US"] = "UK|BBC.One.HD.uk" }));
    }

    [Fact]
    public async Task LoadsNowAndNext()
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, Xml);
            var service = new GuideService(new HttpClient(), Path.GetTempPath());
            var channel = Make("BBC One");
            var time = new DateTime(2026, 12, 28, 10, 30, 0, DateTimeKind.Utc);
            var guide = await service.LoadAsync([new GuideSource { Name = "UK", Url = file, Country = "GB" }],
                [channel], new Dictionary<string, string>(), TimeSpan.Zero, time);
            var (now, next) = guide.NowNext(channel, time);
            Assert.Equal("News", now!.Title);
            Assert.Equal("Later", next!.Title);
            Assert.Empty(guide.Warnings);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
