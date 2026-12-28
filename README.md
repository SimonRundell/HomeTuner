# HomeTuner

A small IPTV and internet radio player for Windows, using free public sources or your own Xtream account. C#, .NET 10, Windows Forms, LibVLC.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). In this folder:

```
dotnet run --project src/HomeTuner.App
```

The first build downloads the packages, including LibVLC. To make a copy you can run from anywhere:

```
publish.cmd
```

That makes `publish\HomeTuner.exe`, a single file holding the program, .NET 10 and the VLC libraries. Nothing else needs installing. The first start of each new build is slower while it unpacks to a temporary folder.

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
* **Now**, the panel under the video and **Schedule** show the TV guide.
* **Recordings**, **Scheduled** holds your timed recordings.
* **Accounts** adds an Xtream login. Its channels join the TV tab; pick the account name in the group list to see only those.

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
| `.config.json` | Playlists, guide files, radio country, recording folder, refresh interval |
| `trusted-hosts.json` | Hosts shown by default |
| `%LOCALAPPDATA%\HomeTuner` | Favourites, history, My List (`mylist.m3u`), your host choices, cached playlists and guides, timed recordings (`schedules.json`), accounts (`accounts.dat`) |

The program reads `.config.json` and `trusted-hosts.json` from beside `HomeTuner.exe` if they are there, and otherwise uses the copies built into it. **Settings** saves a `.config.json` beside the program. With `dotnet run` the build copies both there, so a later change to the one in this folder replaces it.

## Please note

* In the UK you need a [TV Licence](https://tvlicensing.co.uk/info) to watch or record live TV.
* Playlists are maintained by other people. With **Trusted only** off, expect some unlicensed streams; watching those is unlawful in the UK.
* My List plays whatever you put on it. Check that you have the right to watch a stream; unknown servers can see your IP address.
* Streams change and fail. Many BBC channels only work from the UK.

## Versions

### 0.4.0: TV guide

* A **Now** column, now and next below the video, and a **Schedule** window for each day.
* Guides are XMLTV files listed under `guides` in `.config.json`, refreshed every 12 hours. They cover about four days.
* Channels are matched by code, then name. Right-click, **Choose guide channel**, to fix a wrong or missing match. Unmatched channels show "No EPG Available".

### 0.5.0: timed recordings

* Book from the **Schedule** window (2 minutes before, 5 after), or right-click a channel or station, **Schedule recording**. Once, daily or weekly.
* **Recordings**, **Scheduled** lists, edits and cancels them. Up to two recordings run at once; click the red **REC** text to stop one.
* HomeTuner must be running; it can sit in the system tray. It keeps Windows awake from ten minutes before, but **cannot wake a sleeping or switched-off PC**.

### 0.6.0: Xtream accounts

* **Accounts**, **Add account**: name, server address, user name and password. The login is checked before it is saved. Live channels only.
* Logins are encrypted with Windows data protection in `accounts.dat`, tied to your Windows user. Favourites, history, My List and schedules store only a channel reference.
* Most servers use plain `http`, so your password crosses the network unencrypted. The app warns you.
* Account channels always count as English and trusted. Only use a provider that is licensed to carry them.
* Tested against the stand-in server in `tests/mock`, not a real provider.

## Licence

[CC BY-NC-SA 4.0](LICENSE.md): you may copy, share and adapt this for non-commercial purposes if you credit the author, say what you changed and release your version under the same licence. Full terms: <https://creativecommons.org/licenses/by-nc-sa/4.0/>.
