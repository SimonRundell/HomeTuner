using System.Runtime.InteropServices;
using HomeTuner.App.Playback;
using HomeTuner.Core.Guide;
using HomeTuner.Core.Models;
using HomeTuner.Core.Scheduling;
using HomeTuner.Core.Storage;

namespace HomeTuner.App.Forms;

/// <summary>Recording, timed recordings and the system tray.</summary>
internal sealed partial class MainForm
{
    private static readonly TimeSpan Before = TimeSpan.FromMinutes(2), After = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan WakeLead = TimeSpan.FromMinutes(10);

    private readonly ComboBox _recordingView = new() { Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button _addSchedule = Button("Add...");
    private readonly Button _editSchedule = Button("Edit...");
    private readonly NotifyIcon _tray = new() { Text = "HomeTuner" };
    private List<ScheduledRecording> _schedules = [];
    private bool _keptAwake;

    private string SchedulePath => Path.Combine(_dataFolder, "schedules.json");

    private bool ShowingSchedules => _mode == Mode.Recordings && _recordingView.SelectedIndex == 1;

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    private void SetUpScheduling()
    {
        _schedules = JsonStore.Load(SchedulePath, () => new List<ScheduledRecording>());
        // Anything left as "recording" was cut off; the time check decides whether to resume it.
        foreach (var item in _schedules.Where(s => s.State == ScheduleState.Recording)) item.State = ScheduleState.Pending;
        _schedules.RemoveAll(s => s.Repeat == Repeat.Once && s.State != ScheduleState.Pending
            && s.EndUtc < DateTime.UtcNow.AddDays(-30));

        _recordingView.Items.AddRange(["Files", "Scheduled"]);
        _recordingView.SelectedIndex = 0;
        _recordingView.SelectedIndexChanged += (_, _) => SetMode(_mode);
        _addSchedule.Click += (_, _) => AddSchedule(null);
        _editSchedule.Click += (_, _) => EditSchedule();
        _recStatus.IsLink = true;
        _recStatus.LinkColor = Color.Red;
        _recStatus.ToolTipText = "Stop a recording";
        _recStatus.Click += (_, _) => ShowStopMenu();

        _tray.Icon = AppIcon.Window;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open HomeTuner", null, (_, _) => ShowFromTray());
        menu.Items.Add("Quit", null, (_, _) => { ShowFromTray(); _quitting = true; Close(); });
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => ShowFromTray();
    }

    /// <summary>Brings the window back from the tray.</summary>
    public void ShowFromTray()
    {
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        _tray.Visible = false;
    }

    private void HideToTray()
    {
        _ = _playback.StopAsync();
        _ = ShowArtworkAsync(null);
        _playing = null;
        _tray.Visible = true;
        Hide();
        _tray.ShowBalloonTip(4000, "HomeTuner", "Still running so that timed recordings happen.", ToolTipIcon.Info);
    }

    private void SaveSchedules()
    {
        try
        {
            JsonStore.Save(SchedulePath, _schedules);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _status.Text = "Could not save timed recordings: " + ex.Message;
        }
    }

    // ---------------------------------------------------------------- the Record button

    private Recording? RecordingOf(Channel? channel) =>
        channel is null ? null : _recording.Active.FirstOrDefault(r => r.Url == channel.Url);

    private Channel? RecordTarget => _playing ?? SelectedChannel;

    private async Task ToggleRecordingAsync()
    {
        if (RecordTarget is not { } channel)
        {
            _status.Text = "Play or select a channel first.";
            return;
        }
        if (RecordingOf(channel) is { } running)
        {
            await StopRecordingAsync(running);
            return;
        }
        if (Resolve(channel) is not { } playable) return;
        TimeSpan? limit = _minutes.Value > 0 ? TimeSpan.FromMinutes((double)_minutes.Value) : null;
        if (_recording.Start(channel, playable, RecordingFolder, limit) is { } problem)
        {
            MessageBox.Show(this, problem, "Recording", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _status.Text = $"Recording {channel.Name}";
        UpdateRecordingStatus();
    }

    private async Task StopRecordingAsync(Recording recording)
    {
        await _recording.StopAsync(recording);
        // Stopping a timed recording settles this occurrence, so that it does not start again.
        FinishSchedule(recording.ScheduleId, ScheduleState.Done, "Stopped by you.");
        RecordingChanged($"Recording of {recording.Name} saved.");
    }

    private void ShowStopMenu()
    {
        var menu = new ContextMenuStrip();
        foreach (var recording in _recording.Active)
            menu.Items.Add($"Stop {recording.Name}", null, async (_, _) => await StopRecordingAsync(recording));
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(Cursor.Position, ToolStripDropDownDirection.AboveLeft);
    }

    private void RecordingChanged(string message)
    {
        _status.Text = message;
        UpdateRecordingStatus();
        if (_mode == Mode.Recordings) ShowList();
    }

    private void UpdateRecordingStatus()
    {
        _record.Text = RecordingOf(RecordTarget) is null ? "Record" : "Stop rec";
        _recStatus.Text = string.Join("   ",
            _recording.Active.Select(r => $"REC {r.Name} {r.Service.Elapsed:hh\\:mm\\:ss}"));
    }

    // ---------------------------------------------------------------- the clock

    private void RecordingTick()
    {
        foreach (var (recording, message) in _recording.Tick())
        {
            var failed = message.StartsWith("Nothing", StringComparison.Ordinal) || message.Contains("stopped:");
            FinishSchedule(recording.ScheduleId, failed ? ScheduleState.Failed : ScheduleState.Done, message);
            RecordingChanged($"{recording.Name}: {message}");
        }
        StartDue();
        UpdateRecordingStatus();
        KeepAwake();
    }

    private void StartDue()
    {
        var now = DateTime.UtcNow;
        foreach (var item in _schedules.Where(s => s.State == ScheduleState.Pending && s.StartUtc <= now).ToList())
        {
            if (item.EndUtc <= now)
            {
                FinishSchedule(item.Id, ScheduleState.Missed,
                    item.Message.StartsWith("Waiting", StringComparison.Ordinal) ? "Missed: two others were recording." : "Missed.");
                continue;
            }
            if (_recording.Active.Count >= ScheduleRules.MaxAtOnce)
            {
                item.Message = "Waiting for a free recorder.";
                continue;
            }
            var channel = CurrentVersion(item.Channel);
            var name = item.Title.Length > 0 ? $"{channel.Name} - {item.Title}" : channel.Name;
            var problem = Resolve(channel) is { } playable
                ? _recording.Start(channel with { Name = name }, playable with { Name = name }, RecordingFolder, item.EndUtc - now, item.Id)
                : "The account for this channel has been removed.";
            if (problem is not null)
            {
                FinishSchedule(item.Id, ScheduleState.Failed, problem);
                RecordingChanged($"{name}: {problem}");
                continue;
            }
            item.State = ScheduleState.Recording;
            item.Message = "";
            SaveSchedules();
            RecordingChanged($"Recording {name}");
        }
    }

    // Free streams move, so prefer the address the lists give today.
    private Channel CurrentVersion(Channel stored)
    {
        var lists = MyChannels.Concat(_tv);
        return lists.FirstOrDefault(c => c.Url == stored.Url)
            ?? (stored.IsRadio ? null : lists.FirstOrDefault(c => c.Name == stored.Name && c.TvgId == stored.TvgId))
            ?? stored;
    }

    private void FinishSchedule(Guid? id, ScheduleState outcome, string message)
    {
        if (_schedules.FirstOrDefault(s => s.Id == id) is not { } item) return;
        ScheduleRules.Complete(item, outcome, message, DateTime.UtcNow, TimeZoneInfo.Local);
        SaveSchedules();
        if (ShowingSchedules) ShowList();
    }

    private void KeepAwake()
    {
        const uint continuous = 0x80000000, systemRequired = 0x00000001;
        var needed = _recording.Active.Count > 0 || _schedules.Any(s =>
            s.State == ScheduleState.Pending && s.StartUtc - DateTime.UtcNow < WakeLead && s.EndUtc > DateTime.UtcNow);
        if (needed == _keptAwake) return;
        _keptAwake = needed;
        _ = SetThreadExecutionState(needed ? continuous | systemRequired : continuous);
    }

    // ---------------------------------------------------------------- making and listing

    private void ScheduleProgramme(Channel channel, Programme programme)
    {
        var start = programme.StartUtc - Before;
        EditSchedule(new ScheduledRecording
        {
            Channel = channel, Title = programme.Title, StartUtc = start,
            Duration = programme.StopUtc + After - start,
        }, [channel]);
    }

    private void AddSchedule(Channel? channel)
    {
        List<Channel> channels = channel is not null ? [channel]
            : [.. new[] { _playing }.OfType<Channel>().Concat(_data.Favourites).Concat(_data.Recent).Concat(MyChannels)
                .DistinctBy(c => c.Url)];
        if (channels.Count == 0)
        {
            _status.Text = "Right-click a channel or station and choose Schedule recording.";
            return;
        }
        var next = DateTime.Now.AddHours(1);
        var start = next.Date.AddHours(next.Hour);
        EditSchedule(new ScheduledRecording
        {
            Channel = channels[0], StartUtc = start.ToUniversalTime(), Duration = TimeSpan.FromHours(1),
        }, channels);
    }

    private void EditSchedule()
    {
        if (!ShowingSchedules || SelectedSchedule is not { } item) return;
        if (item.State == ScheduleState.Recording)
        {
            _status.Text = "Stop the recording first.";
            return;
        }
        EditSchedule(item, [item.Channel]);
    }

    private void EditSchedule(ScheduledRecording item, IReadOnlyList<Channel> channels)
    {
        using var form = new ScheduleEditForm(item, channels, Accept);
        // Owned by the window in front, which may be the schedule window: closing must not unlock the main one.
        form.ShowDialog(ActiveForm ?? this);
    }

    private bool Accept(ScheduledRecording item)
    {
        var now = DateTime.UtcNow;
        if (item.EndUtc <= now)
        {
            if (item.Repeat == Repeat.Once) return Refuse("That time has already passed.");
            ScheduleRules.Complete(item, ScheduleState.Done, "", now, TimeZoneInfo.Local);
        }
        var clashes = ScheduleRules.Clashes(_schedules, item, TimeZoneInfo.Local);
        if (clashes.Count > 0)
            return Refuse("Two recordings are already booked then:\n\n" + string.Join("\n",
                clashes.Select(c => $"{c.Channel.Name} {c.Title}, {c.StartUtc.ToLocalTime():ddd d MMM HH:mm}")));
        if (ConnectionWarning(item) is { } warning
            && MessageBox.Show(ActiveForm ?? this, warning + "\n\nBook it anyway?", "Timed recording",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return false;

        _schedules.RemoveAll(s => s.Id == item.Id);
        _schedules.Add(item);
        SaveSchedules();
        _status.Text = $"Booked {item.Channel.Name}, {item.StartUtc.ToLocalTime():ddd d MMM HH:mm}. HomeTuner must be running.";
        if (ShowingSchedules) ShowList();
        return true;
    }

    private bool Refuse(string message)
    {
        MessageBox.Show(ActiveForm ?? this, message, "Timed recording", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return false;
    }

    private List<ScheduledRecording> _shownSchedules = [];

    private ScheduledRecording? SelectedSchedule =>
        SelectedIndex >= 0 && SelectedIndex < _shownSchedules.Count ? _shownSchedules[SelectedIndex] : null;

    private ListViewItem ScheduleItem(ScheduledRecording item) => new([
        item.Title.Length > 0 ? $"{item.Channel.Name}: {item.Title}" : item.Channel.Name,
        $"{item.StartUtc.ToLocalTime():ddd d MMM HH:mm} to {item.EndUtc.ToLocalTime():HH:mm}",
        item.Repeat.ToString(),
        item.Message.Length > 0 ? $"{item.State}: {item.Message}" : item.State.ToString(),
    ]);

    private async Task DeleteScheduleAsync()
    {
        if (SelectedSchedule is not { } item) return;
        if (MessageBox.Show(this, $"Cancel the recording of '{item.Channel.Name}'?", "Timed recording",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        if (_recording.Active.FirstOrDefault(r => r.ScheduleId == item.Id) is { } running)
            await _recording.StopAsync(running);
        _schedules.Remove(item);
        SaveSchedules();
        RecordingChanged("Timed recording cancelled.");
    }
}
