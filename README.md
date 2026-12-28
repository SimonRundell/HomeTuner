# HomeTuner

A small IPTV and internet radio player for Windows, using free public sources. C#, .NET 10, Windows Forms, LibVLC.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). In this folder:

```
dotnet run --project src/HomeTuner.App
```

The first build downloads the packages, including LibVLC. To make a copy you can run from anywhere:

```
dotnet publish src/HomeTuner.App -c Release -r win-x64 --self-contained -o publish
```

Tests: `dotnet test`

## Using it

* **TV** lists channels from the playlists. Double-click or press Enter to play.
* Channels come from around the world. **English** (on by default) keeps those listed as English; untick it to see the rest. Pick a **country** or group to narrow the list.
* **Trusted only** (off by default) hides hosts that are not on the trusted list. Right-click a channel to trust or block its host.
* **Radio** searches the Radio Browser directory, worldwide or in one country. Type a name or tag, then **Find stations**.
* **My List** is your own list of channels and stations. Use **Add**, **Import file** (any M3U), or right-click a TV channel or radio station and choose **Add to My List**. The trust filter does not apply to anything on it. Right-click an entry to edit or remove it.
* While a radio station plays, its icon fills the screen. Stations without one show the HomeTuner icon.
* **Record** records what is playing (or selected). Set **Stop after (min)** for a time limit.
* **Recordings** plays or deletes what you have recorded. Files are in `Videos\HomeTuner`.

| Key | Action |
|---|---|
| Enter | Play selected |
| Space | Play or stop |
| F, F11 | Full screen (Esc leaves) |
| Up, Down | Previous or next channel when the list is not focused |
| Ctrl+Up, Ctrl+Down, wheel over video | Volume |
| M | Mute |
| R | Start or stop recording |
| Ctrl+D | Favourite |
| Delete | Remove the selected My List entry |
| Ctrl+F | Search |

## Files

| File | Purpose |
|---|---|
| `.config.json` | Playlists, radio country, recording folder, refresh interval |
| `trusted-hosts.json` | Hosts shown by default |
| `%LOCALAPPDATA%\HomeTuner` | Favourites, history, My List (`mylist.m3u`), your host choices, cached playlists |

The program reads `.config.json` and `trusted-hosts.json` from beside `HomeTuner.exe`. The build copies them there, and **Settings** saves to that copy, so a later change to the one in this folder replaces it.

## Please note

* In the UK you need a [TV Licence](https://tvlicensing.co.uk/info) to watch or record live TV.
* Playlists are maintained by other people. With **Trusted only** off, expect some unlicensed streams; watching those is unlawful in the UK.
* My List plays whatever you put on it. Check that you have the right to watch a stream; unknown servers can see your IP address.
* Streams change and fail. Many BBC channels only work from the UK.

## Licence

[CC BY-NC-SA 4.0](LICENSE.md): credit the author, non-commercial use only, share changes under the same terms.
