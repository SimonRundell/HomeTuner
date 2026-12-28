using HomeTuner.Core.Models;
using HomeTuner.Core.Playlists;
using HomeTuner.Core.Radio;
using HomeTuner.Core.Recording;
using HomeTuner.Core.Storage;
using HomeTuner.Core.Trust;
using Xunit;

namespace HomeTuner.Core.Tests;

/// <summary>Tests for the parser, trust filter and related rules.</summary>
public class CoreTests
{
    [Fact]
    public void ParsesAttributesAndAllowedOptionsOnly()
    {
        var list = M3uParser.Parse(new StringReader("""
            #EXTM3U
            #EXTINF:-1 tvg-id="A.uk" tvg-logo="http://x/a.png" group-title="UK",One, the channel
            #EXTVLCOPT:http-referrer=https://ref.example/
            #EXTVLCOPT:sout=#standard{access=file,dst=c:\evil}
            https://a.example/live.m3u8
            """));
        var channel = Assert.Single(list);
        Assert.Equal("One, the channel", channel.Name);
        Assert.Equal("UK", channel.Group);
        Assert.Equal("A.uk", channel.TvgId);
        Assert.Equal("https://ref.example/", channel.Referrer);
    }

    [Theory]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("screen://")]
    [InlineData("vlc://quit")]
    [InlineData("smb://server/share")]
    public void DropsNonStreamAddresses(string url) =>
        Assert.Empty(M3uParser.Parse(new StringReader($"#EXTINF:-1,Bad\n{url}\n")));

    [Fact]
    public void DropsAdultEntries() =>
        Assert.Empty(M3uParser.Parse(new StringReader("#EXTINF:-1 group-title=\"XXX\",Name\nhttps://a.example/x\n")));

    [Theory]
    [InlineData("45.14.84.37", TrustLevel.Blocked)]
    [InlineData("192.168.1.20", TrustLevel.Unverified)]
    [InlineData("news.bbci.co.uk", TrustLevel.Trusted)]
    [InlineData("bbci.co.uk.evil.example", TrustLevel.Unverified)]
    [InlineData("vs-hls-push-uk-live.akamaized.net", TrustLevel.Trusted)]
    [InlineData("other.akamaized.net", TrustLevel.Unverified)]
    public void EvaluatesHosts(string host, TrustLevel expected)
    {
        var trust = new TrustEvaluator(
            ["*.bbci.co.uk", "vs-hls-push-uk-live.akamaized.net", "*.akamaized.net"],
            new HashSet<string>(), new HashSet<string>());
        Assert.Equal(expected, trust.Evaluate(host));
    }

    [Fact]
    public void UserChoicesWin()
    {
        var trust = new TrustEvaluator(["good.example"], new HashSet<string> { "8.8.8.8" },
            new HashSet<string> { "good.example" });
        Assert.Equal(TrustLevel.Trusted, trust.Evaluate("8.8.8.8"));
        Assert.Equal(TrustLevel.Blocked, trust.Evaluate("good.example"));
    }

    [Fact]
    public async Task FiltersGroupsPerPlaylistAndRemovesDuplicates()
    {
        var file = Path.GetTempFileName();
        await File.WriteAllTextAsync(file, """
            #EXTINF:-1 group-title="UK",A
            https://a.example/1
            #EXTINF:-1 group-title="Italy",B
            https://a.example/2
            """);
        var service = new PlaylistService(new HttpClient(), Path.GetTempPath());
        var result = await service.LoadAsync(
            [new PlaylistSource { Url = file, Groups = ["UK"] }, new PlaylistSource { Url = file }],
            TimeSpan.Zero);
        Assert.Equal(["A", "B"], result.Channels.Select(c => c.Name));
        File.Delete(file);
    }

    [Fact]
    public void RadioParserKeepsWebStationsOnly()
    {
        var stations = RadioBrowserClient.Parse("""
            [{"name":"Good","url_resolved":"https://radio.example/a","codec":"MP3"},
             {"name":"File","url_resolved":"file:///c:/a.mp3"}]
            """);
        Assert.Equal("Good", Assert.Single(stations).Name);
    }

    [Fact]
    public void RecordingNamesAreSafe()
    {
        Assert.Equal("Bob s TV HD 1", RecordingPlan.CleanName("Bob's TV: {HD}, 1"));
        Assert.Equal("Recording", RecordingPlan.CleanName("???"));
        var channel = new Channel { Name = "X", Url = "https://a.example/", IsRadio = true, Codec = "mp3" };
        Assert.Equal(".mp3", RecordingPlan.Format(channel).Extension);
    }

    [Fact]
    public void MyListRoundTripsUntrustedEntriesAndRejectsFiles()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".m3u");
        try
        {
            var list = new MyList(path);
            var station = new Models.Channel
            {
                Name = "Jazz \"Late\", xxx", Url = "http://203.0.113.9/a", Group = "Mine", Codec = "MP3",
                IsRadio = true, Referrer = "https://ref.example/",
            };
            Assert.True(list.Add(station));
            Assert.False(list.Add(station));
            Assert.False(list.Add(new Models.Channel { Name = "f", Url = "file:///c:/x.ts" }));
            list.Save();

            var saved = Assert.Single(new MyList(path).Items);
            Assert.Equal("Jazz 'Late', xxx", saved.Name);
            Assert.True(saved.IsRadio);
            Assert.Equal("MP3", saved.Codec);
            Assert.Equal("https://ref.example/", saved.Referrer);
            Assert.Equal(Models.TrustLevel.Trusted, saved.Trust);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void PublicPlaylistCannotMarkItselfAsRadio()
    {
        var channel = Assert.Single(M3uParser.Parse(new StringReader(
            "#EXTINF:-1 radio=\"true\",A\nhttp://a.example/x\n")));
        Assert.False(channel.IsRadio);
    }

    [Fact]
    public async Task MarksEnglishAndCountryAcrossLists()
    {
        var first = Path.GetTempFileName();
        var second = Path.GetTempFileName();
        try
        {
            File.WriteAllText(first, "#EXTM3U\n#EXTINF:-1 tvg-id=\"A.uk\",A\nhttp://a.example/1\n"
                + "#EXTINF:-1 tvg-country=\"AL\",B\nhttp://b.example/1\n");
            File.WriteAllText(second, "#EXTM3U\n#EXTINF:-1 tvg-id=\"A.uk@SD\",A\nhttp://a.example/2\n");
            var service = new PlaylistService(new HttpClient(), Path.GetTempPath());
            var result = await service.LoadAsync(
                [new PlaylistSource { Url = first }, new PlaylistSource { Url = second, English = true }],
                TimeSpan.Zero);

            Assert.True(result.Channels[0].IsEnglish);
            Assert.Equal("GB", result.Channels[0].Country);
            Assert.False(result.Channels[1].IsEnglish);
            Assert.Equal("AL", result.Channels[1].Country);
        }
        finally
        {
            File.Delete(first);
            File.Delete(second);
        }
    }
}
