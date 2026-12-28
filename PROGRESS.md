# Progress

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

### Version 2 ideas

* Timed recordings.
