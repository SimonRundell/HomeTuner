# Progress

## 0.6.1 (28 December 2026)

* Single-file publish (`publish.cmd`). Settings and trusted hosts are read from beside the .exe, with built-in defaults.
* Checked: the single .exe starts under Wine with no other files beside it. Not checked on real Windows.

## 0.4.0 to 0.6.0 (28 December 2026)

All of DESIGN-v2.md, built in one go and committed as separate versions. See "Versions" in README.md.

### Checked

* 27 unit tests pass, including guide matching, clash and clock-change rules, and Xtream parsing.
* Smoke test under Wine against the live guide files and the stand-in server: guide column and schedule window, adding an account, playing and recording one of its channels, booking a programme, that booking resuming after a restart, the close-to-tray question, and no password in `userdata.json` or `schedules.json`.

### Not yet checked

* Real Windows PC: tray icon and balloon, keeping the PC awake, encryption of `accounts.dat`, dark mode.
* A real Xtream provider.
* Daily and weekly repeats over real days, two recordings at once, editing and cancelling bookings, choosing a guide channel by hand.

### Differences from DESIGN-v2.md

* Account channels count as English, so the English filter does not hide them.
* The account name is offered in the group list, not as a separate filter.
* Only one copy of HomeTuner can run; starting it again shows the first.
* Many channels, especially Australian regional ones, have no automatic guide match.

## 0.3.0 (28 December 2026)

* Worldwide channel lists: Free-TV (all countries), iptv-org English and iptv-org UK.
* Country column and filter; English tickbox (default on); radio country picker.
* Trust filter is now the optional **Trusted only** tickbox, off by default. This changes decision 2 in DESIGN.md.
* "English" means listed as English by iptv-org, or in an English-speaking country group on Free-TV. It is not guaranteed.

## 0.2.0 (28 December 2026)

* HomeTuner.ico is the program and window icon.
* Radio playback shows the station icon, or the HomeTuner icon if there is none. Sound-only recordings show the HomeTuner icon.
* My List tab: add, edit, remove, import M3U, and add from TV or radio. Not subject to the trust filter.

Checked: 18 unit tests. Not checked on a real Windows PC.

## 0.1.0 (28 December 2026)

All version 1 features in DESIGN.md are written. Design decisions: name HomeTuner, trust filter on, BBC hosts trusted, timed recordings left for version 2, CC BY-NC-SA 4.0.

### Checked

* 16 unit tests pass (parser, trust filter, playlist groups, radio results, file names).
* Smoke test of the Windows build under Wine on Linux: list loading, playback (local test streams, including separate audio), full screen, recording a live and a finite stream, playing a recording, radio search against the live directory, settings window opening.

### Not yet checked (needs a real Windows PC and UK connection)

* Real TV channels from the public playlists, and recording them.
* Sound, dark mode, high DPI, mouse wheel and double-click over the video.
* Reconnecting after a real stream drop, the low disk space stop, and the time limit.
* Audio and subtitle menus, saving settings, favourites across restarts, deleting a recording.

### Differences from the design

* `countryGroups` became a `groups` list on each playlist. iptv-org groups by category, so one global country list would have hidden all of it.
* No separate `FullScreenHost` form: full screen hides the panels of the main window, which keeps the video running.
* A stream that replays identically on reconnect is treated as finished, and the duplicate is deleted.

### Version 2 ideas (from 0.1.0; the first three are now done)

* Timed recordings.
