# HomeTuner (working title): IPTV player design

**Status:** Draft for your approval. No code has been written.
**Date:** 28 December 2026
**For:** personal, home use on Windows, mouse and keyboard

## 1. Recommendation

Build a .NET 10 (LTS) Windows Forms app that plays streams with **LibVLC** through `LibVLCSharp.WinForms`. It reads free public M3U playlists for TV, uses the Radio Browser directory for radio, and records with a second hidden LibVLC player. There are no subscriptions, accounts, servers or databases.

## 2. Read this before approving: what "free" really gets you

I downloaded the two best known public list projects today and checked their UK entries.

| List | UK entries | Served from a bare IP address |
|---|---|---|
| Free-TV/IPTV | 55 | 7 |
| iptv-org (UK) | 264 | 23 |

* **Public lists are not all legitimate.** Free-TV's ITV 1 to 4 and Channel 5 entries point at anonymous IP addresses. Those look like unauthorised restreams, even though the project aims to list only free official channels. iptv-org has similar entries for BBC and ITV.
* **ITV, Channel 4 and Channel 5** should be watched in their own apps or websites. The app will not try to get round their protection.
* **BBC streams** on the BBC's own delivery hosts appear in both lists. Many are marked geo-blocked, which means UK only. They are publicly reachable, but I have not confirmed that BBC terms allow third-party players. Treat that as your call.
* **TV Licence.** You need one to watch or record live TV on any channel or online service, on any device ([TV Licensing](https://tvlicensing.co.uk/info)).
* **Streams break.** Addresses change without notice. The app has to treat a dead channel as normal.

So the app has a **source trust filter**, switched on by default (section 5).

## 3. Options considered

| Choice | Option | Verdict |
|---|---|---|
| Playback | **LibVLC + LibVLCSharp** | **Chosen.** Plays HLS, DASH, MPEG-TS and radio formats. Has a WinForms video control and NuGet packages for the native files. |
| Playback | libmpv | Good picture quality, but .NET wrappers are thinner, the DLL is fetched by hand and default builds are GPL. |
| Playback | WebView2 + hls.js | Browser cross-origin rules and missing request headers would stop many streams. |
| Playback | Windows Media Foundation | Too limited for the range of stream types. |
| Recording | **Second LibVLC player writing to file** | **Chosen.** No extra download. You can record one channel while watching another. |
| Recording | Duplicate output on the viewing player | Playback restarts whenever recording starts or stops. |
| Recording | ffmpeg as a separate process | Fallback if the LibVLC method fails testing. |
| Storage | **JSON files** | **Chosen.** A few thousand channels for one user does not need a database. |

Why not just use VLC or Kodi? Either will open an M3U today at no cost. Writing your own gets you the trust filter, favourites, one-click recording and radio in one simple window.

### Packages

| Package | Version | Licence |
|---|---|---|
| LibVLCSharp.WinForms | 3.10.2 | LGPL 2.1 or later |
| VideoLAN.LibVLC.Windows | 3.0.24 | LGPL 2.1 or later (some plugins GPL) |

.NET 10 is supported until 14 November 2028. .NET 8 and 9 went out of support on 10 November 2026.

## 4. Scope

**Version 1**

* Load playlists from a URL or a local file, with a cached copy for offline start
* Channel list with logos, grouping and instant search
* Favourites and a "recently watched" list
* Play, stop, volume, mute, full screen, choice of audio and subtitle tracks
* Radio tab: search by name, country (UK by default) and tag
* Record now, with an optional "stop after N minutes"
* Source trust filter and clear messages for dead or blocked streams

**Not in version 1:** TV guide (EPG), timed future recordings, Xtream logins, aerial tuners, casting, remote control, DRM services.

## 5. Source trust filter

Every channel is given one of three levels from its stream host name.

| Level | Meaning | Shown by default |
|---|---|---|
| Trusted | Host matches a pattern in `trusted-hosts.json` (broadcaster or known free channel distributor) | Yes |
| Unverified | Named host that is not on the list | No, tick "Show unverified" |
| Blocked | Bare public IP address, or a host you have blocked | No |

* Patterns are matched against the whole host name. Shared delivery networks are never trusted outright: `vs-hls-push-uk-live.akamaized.net` can be listed, `*.akamaized.net` cannot.
* The starting list is short and editable. Right-click a channel to trust or block its host.
* The filter is a sensible guard, not a legal check. It cannot prove that a stream is licensed.
* Private network addresses count as Unverified, so a home tuner could be added later.
* Adult categories are always excluded.

## 6. Architecture

```
HomeTuner.sln
  src/HomeTuner.Core        (net10.0, no UI)
    Models/                 Channel, Playlist, Station, Recording, TrustLevel
    Playlists/              M3uParser, PlaylistService (download, cache)
    Radio/                  RadioBrowserClient
    Trust/                  TrustEvaluator
    Storage/                JsonStore, ConfigLoader
  src/HomeTuner.App         (net10.0-windows, WinForms)
    Forms/                  MainForm, FullScreenHost, SettingsForm
    Controls/               ChannelList, TransportBar
    Playback/               PlaybackService, RecordingService
    Program.cs
  tests/HomeTuner.Core.Tests
  .config.json
  trusted-hosts.json
```

Logic lives in `Core` so it can be tested without a window. `PlaybackService` and `RecordingService` are the only classes that touch LibVLC.

### Data flow

1. Start: load `.config.json`, show cached channels at once, refresh playlists in the background if older than 24 hours.
2. Parse: `M3uParser` reads `#EXTINF` attributes (`tvg-id`, `tvg-logo`, `group-title`) and `#EXTVLCOPT` request headers, which some streams need.
3. Filter: `TrustEvaluator` marks each channel.
4. Play: double-click passes the URL and headers to `PlaybackService`.

### Radio

`RadioBrowserClient` finds a server through the [Radio Browser API](https://api.radio-browser.info), sends the `HomeTuner/<version>` User-Agent the service asks for, and hides stations it reports as broken. The trust filter does not apply to radio, because stations use thousands of hosts; bare IP addresses are still hidden.

### Recording

* A separate `MediaPlayer` with output `#standard{access=file,mux=ts,dst=...}` and no video window.
* File name: `<channel> yyyy-MM-dd HHmm.ts` in `Videos\HomeTuner`.
* One recording at a time in version 1. It uses a second connection, so roughly double the bandwidth if you watch the same channel.
* Refuses to start with less than 2 GB free, and stops safely if space falls below 500 MB.
* Reconnects up to three times if the stream drops, writing a new numbered part.
* Closing the app during a recording asks first.

**Main technical risk:** some HLS streams keep audio separate from video, and LibVLC 3 may record them badly. I will prove recording against several real streams before building the rest. If it fails, I switch to ffmpeg and tell you.

## 7. User interface

```
+--------------------------------------------------------------------+
| [TV] [Radio] [Recordings]   Search: [__________]        [Settings] |
+----------------------+---------------------------------------------+
| Favourites           |                                             |
| Recent               |                                             |
| Group: [All      v]  |                 Video                       |
| ( ) Show unverified  |                                             |
|  * BBC One           |                                             |
|    BBC Two           |                                             |
|    S4C               +---------------------------------------------+
|    ...               | [Play] [Stop] [Rec] Vol ----o  Audio Subs [ ]|
+----------------------+---------------------------------------------+
| Status: Playing BBC Two HD                    REC 00:12:41         |
+--------------------------------------------------------------------+
```

The window follows the Windows light or dark setting. Font is Trebuchet MS. The channel list is virtualised so long lists stay quick.

| Key | Action |
|---|---|
| Enter | Play selected channel |
| Space | Play or stop |
| F or F11 | Full screen (Esc leaves) |
| Up / Down | Previous or next channel |
| Ctrl + Up / Down, mouse wheel on video | Volume |
| M | Mute |
| R | Start or stop recording |
| Ctrl + D | Add or remove favourite |
| Ctrl + F | Search |

## 8. Configuration and data

`.config.json`, beside the program:

```json
{
  "playlists": [
    { "name": "Free-TV", "url": "https://raw.githubusercontent.com/Free-TV/IPTV/master/playlist.m3u8", "enabled": true },
    { "name": "iptv-org UK", "url": "https://iptv-org.github.io/iptv/countries/uk.m3u", "enabled": true }
  ],
  "countryGroups": ["UK"],
  "radioCountryCode": "GB",
  "recordingFolder": "",
  "refreshHours": 24
}
```

`countryGroups` limits the multi-country Free-TV list; leave it empty to show everything. Favourites, history, your host choices and cached playlists go in `%LOCALAPPDATA%\HomeTuner`.

## 9. Build plan

| Phase | Content | You can check |
|---|---|---|
| 0 | Solution skeleton, local git, packages | It builds and opens |
| 1 | Playback and recording proof | A stream plays and records |
| 2 | Playlist parser, cache, trust filter, unit tests | Channel list fills |
| 3 | Main window, search, favourites, full screen | Day-to-day viewing |
| 4 | Radio tab | Stations play |
| 5 | Recording features and Recordings tab | Files play back |
| 6 | README, PROGRESS, final smoke test | Sign off |

* Code carries XML documentation comments (the C# form of JSDoc).
* Each phase is committed locally; you push.
* Testing is smoke testing plus unit tests for the parser and trust filter. You carry out the rest.
* You need the .NET 10 SDK on your PC. At present I can read and write files in `E:\IPTV` but have no command line on your PC, so I will compile here where possible and you run it there.

## 10. Licence

Your own code is released under **Creative Commons Attribution-NonCommercial-ShareAlike 4.0**: others may copy and adapt it if they credit you, do not use it commercially and share changes under the same licence. [Full terms](https://creativecommons.org/licenses/by-nc-sa/4.0/). LibVLC and LibVLCSharp keep their own LGPL and GPL terms. Creative Commons advises against its licences for software, so if you ever publish this, PolyForm Noncommercial is worth a look.

## 11. Decisions for you

Write your answer after each, or edit the design directly.

1. **Name:** keep HomeTuner? YES
2. **Trust filter:** on by default, as described? YES
3. **BBC streams:** include BBC delivery hosts in the trusted list? YES
4. **Timed recordings** (start later at a set time): leave for version 2? VERSION 2
5. **Licence:** stay with CC BY-NC-SA 4.0? YES
