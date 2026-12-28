using System.Net;
using HomeTuner.Core.Playlists;
using HomeTuner.Core.Xtream;

namespace HomeTuner.Core.Tests;

/// <summary>Tests for Xtream accounts.</summary>
public class XtreamTests
{
    private static readonly XtreamAccount Account = new()
    {
        Id = "abc", Name = "Test", Server = "http://s.example:8080", UserName = "viewer", Password = "s3cret pass",
    };

    private sealed class Fake(Func<string, string> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(reply(request.RequestUri!.Query)),
            });
    }

    [Fact]
    public async Task ChannelsHoldNoPassword()
    {
        var client = new XtreamClient(new HttpClient(new Fake(query => query.Contains("categories")
            ? """[{"category_id":"1","category_name":"News"},{"category_id":"2","category_name":"Adult"}]"""
            : """[{"stream_id":7,"name":"One","category_id":"1","epg_channel_id":"One.uk","stream_icon":"http://s.example/viewer/s3cret%20pass/i.png"},{"stream_id":8,"name":"Two","category_id":"2"}]""")));
        var channel = Assert.Single(await client.LiveChannelsAsync(Account));
        Assert.Equal("xtream://abc/7", channel.Url);
        Assert.Equal("Test;News", channel.Group);
        Assert.Equal("GB", channel.Country);
        Assert.Equal("", channel.LogoUrl);
    }

    [Fact]
    public async Task RefusedLoginSaysSoWithoutTheLogin()
    {
        var client = new XtreamClient(new HttpClient(new Fake(_ => """{"user_info":{"auth":0}}""")));
        var error = await Assert.ThrowsAsync<XtreamException>(() => client.LoginAsync(Account));
        Assert.DoesNotContain("s3cret", error.Message);
    }

    [Fact]
    public void ReferencesAreOnlyReadFromOurOwnFiles()
    {
        const string list = "#EXTM3U\n#EXTINF:-1,A\nxtream://abc/7\n";
        Assert.Empty(M3uParser.Parse(new StringReader(list)));
        Assert.Single(M3uParser.Parse(new StringReader(list), allowAccounts: true));
        Assert.Equal("http://s.example:8080/live/viewer/s3cret%20pass/7.ts", XtreamAddress.StreamUrl(Account, "7"));
        Assert.Equal("http://s.example:8080", XtreamAddress.NormaliseServer("s.example:8080/player_api.php"));
        Assert.False(XtreamAddress.IsReference("xtream://abc/../7x"));
    }
}
