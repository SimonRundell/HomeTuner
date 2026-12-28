# HomeTuner version 2: design for approval

28 December 2026. Builds on 0.3.0. Edit anything you like, answer the questions in section 7, and I will build from your copy.

## 1. What is in it

| Feature | Your decision |
|---|---|
| TV guide | Now and Next in the list, full schedule for the selected channel |
| Timed recordings | Run only while HomeTuner is running |
| Overlaps | Two recordings may run at once |
| Xtream logins | Built and tested against a mock server |

Not included: a full grid guide, waking the PC, Xtream films and series, catch-up.

## 2. TV guide

### Sources

Guides are XMLTV files listed under `guides` in `.config.json`. The defaults are the epgshare01 files for the UK, Ireland, the US, Canada, Australia and New Zealand, from about 0.4 MB to 7 MB each, compressed. They are a community service with no guarantee, and they cover about four days ahead. An Xtream account's own guide is added when you add the account.

The app downloads them in the background, keeps a copy, and refreshes every 12 hours. Only programmes for channels you have, between three hours ago and four days ahead, are kept in memory. The XML reader ignores DTDs and limits the unpacked size, since these files come from strangers.

### Matching channels to the guide

This is the weak point. Of the 55 UK channels on Free-TV, only 6 matched the UK guide by channel code. Adding a match on the channel name raised that to 36. So the app tries, in this order:

1. A guide channel you picked yourself.
2. The same channel code.
3. The same name in the same country, ignoring case, spaces, "HD" and quality notes.

Channels with no match show "No EPG Available". Right-click, **Choose guide channel**, gives a searchable list and remembers the choice. Name matching can occasionally pick a regional variant, which the same menu corrects.

### Screen

* A **Now** column in the TV list.
* Below the video: now and next for the selected channel, with a progress bar.
* **Schedule** button: a day list with times, titles and descriptions. Double-click a programme to record it.

## 3. Timed recordings

### Making one

* From the schedule: pick a programme. Times come from the guide, plus 2 minutes before and 5 after (both adjustable).
* By hand: channel or station, date, start, end, and repeat (once, daily or weekly).

A **Scheduled** view on the Recordings tab lists what is coming, running, done, missed or failed, and lets you edit or cancel.

### Behaviour

* HomeTuner must be running. Closing the window while something is scheduled asks whether to minimise to the system tray or quit.
* Windows is kept awake during a recording and for the ten minutes before one. It **cannot** wake a PC that is already asleep or switched off.
* If the app starts while a programme is still on, recording starts late. If it has finished, the entry is marked missed.
* Repeats keep the same clock time across the change to and from summer time.
* The channel's address is looked up again at start time, because free streams move.
* A repeat records at the set time. It does not follow a programme that the broadcaster moves.

### Two at once

The recorder changes from one session to a manager holding up to two, including any you start with the Record button. A third is refused when you schedule it, with the clash named. Watching while recording twice means three streams, so bandwidth matters. Many Xtream accounts allow only one or two connections; the app reads that limit and warns you.

Schedules are stored in `%LOCALAPPDATA%\HomeTuner\schedules.json`.

## 4. Xtream logins

**Add account** takes a name, server address, username and password. The app checks the login, shows the expiry date and connection limit, and loads live categories and channels. They appear in the TV tab, with the account name usable as a filter. Favourites, guide and recording work as for other channels. Trusted only treats your accounts as trusted.

Only use a provider that is licensed to carry the channels. Many cheap resellers are not.

### Keeping the password safe

Xtream puts the username and password inside every stream address, so ordinary handling would leave them in several files. Instead:

* Credentials are encrypted with Windows data protection (tied to your Windows user) in `accounts.dat`. They never go in `.config.json` or the project folder.
* Favourites, history, My List and schedules store a reference (account and stream number). The real address is built only when playing or recording.
* Error messages, titles and cached files are stripped of credentials.

Most Xtream servers use plain `http`, so the password still crosses the network unencrypted. The app says so when you add such a server. Use a password you use nowhere else.

### Testing

I will write a small mock server that answers like an Xtream panel. Real providers differ in small ways, so expect a fix or two when one is first tried.

## 5. Code layout

| Part | New or changed |
|---|---|
| `Core/Guide` | XMLTV reader, matcher, cache |
| `Core/Scheduling` | Schedule rules, repeats, clashes |
| `Core/Xtream` | API client, reference addresses |
| `App/Playback` | Recording manager (two sessions) |
| `App/Forms` | Guide panel, schedule editor, account dialog, tray icon |

One new package: `System.Security.Cryptography.ProtectedData`. Parsing, matching, time and clash rules get unit tests. The windows get a smoke test under Wine, and you do the rest on your PC.

## 6. Order of work

| Release | Contents |
|---|---|
| 0.4.0 | TV guide |
| 0.5.0 | Timed recordings, two at once |
| 0.6.0 | Xtream logins |

Each one is delivered for you to try before the next begins.

## 7. Questions for you

1. Are the guide countries right (UK, Ireland, US, Canada, Australia, New Zealand)? YES
2. Is padding of 2 minutes before and 5 after right? YES
3. Are once, daily and weekly enough for repeats? YES
4. Xtream live channels only for now? YES
5. Three releases as above, or all in one go? ALL IN ONE, but log in README as separate versions.
