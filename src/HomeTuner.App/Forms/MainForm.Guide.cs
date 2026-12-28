using HomeTuner.Core.Guide;
using HomeTuner.Core.Models;
using HomeTuner.Core.Storage;

namespace HomeTuner.App.Forms;

/// <summary>The TV guide: loading, now and next, and the day schedule.</summary>
internal sealed partial class MainForm
{
    private static readonly TimeSpan GuideRefresh = TimeSpan.FromHours(12);

    private readonly TableLayoutPanel _guidePanel = new()
    {
        Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 2, Padding = new Padding(6, 4, 6, 0),
    };
    private readonly Label _nowLabel = new() { AutoSize = false, Height = 20, Dock = DockStyle.Fill, AutoEllipsis = true };
    private readonly Label _nextLabel = new() { AutoSize = false, Height = 20, Dock = DockStyle.Fill, AutoEllipsis = true };
    private readonly ProgressBar _progress = new() { Dock = DockStyle.Fill, Height = 6, Maximum = 1000 };
    private readonly Button _schedule = Button("Schedule");

    private GuideService? _guideService;
    private GuideData _guide = GuideData.Empty;
    private bool _guideLoaded;
    private int _guideGeneration;
    private DateTime _guideLoadedAt, _guideShownAt;

    private void BuildGuidePanel()
    {
        _guideService = new GuideService(_http, Path.Combine(_dataFolder, "guide"));
        _guidePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _guidePanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _guidePanel.Controls.Add(_nowLabel, 0, 0);
        _guidePanel.Controls.Add(_progress, 0, 1);
        _guidePanel.Controls.Add(_nextLabel, 0, 2);
        _guidePanel.Controls.Add(_schedule, 1, 0);
        _guidePanel.SetRowSpan(_schedule, 3);
        _schedule.Anchor = AnchorStyles.None;
        _schedule.Click += (_, _) => ShowDaySchedule();
        _list.SelectedIndexChanged += (_, _) => UpdateGuidePanel();
    }

    private IReadOnlyList<GuideSource> GuideSources() => [.. _config.Guides, .. AccountGuides()];

    private List<Channel> GuideCandidates() =>
        [.. _tv, .. MyChannels, .. _data.Favourites, .. _data.Recent, .. _schedules.Select(s => s.Channel)];

    private async Task LoadGuideAsync(TimeSpan maxAge)
    {
        var generation = ++_guideGeneration;
        _guideLoadedAt = DateTime.UtcNow;
        var data = await _guideService!.LoadAsync(GuideSources(), GuideCandidates(), _data.GuideOverrides, maxAge, DateTime.UtcNow);
        if (generation != _guideGeneration || _closing) return;
        _guide = data;
        _guideLoaded = true;
        if (data.Warnings.Count > 0) _status.Text = string.Join("; ", data.Warnings);
        _list.Invalidate();
        UpdateGuidePanel();
    }

    private void GuideTick()
    {
        var now = DateTime.UtcNow;
        if (_guideLoaded && now - _guideLoadedAt > GuideRefresh) _ = LoadGuideAsync(GuideRefresh);
        if (now - _guideShownAt < TimeSpan.FromSeconds(30)) return;
        _guideShownAt = now;
        if (Visible) _list.Invalidate();
        UpdateGuidePanel();
    }

    private string NowText(Channel channel)
    {
        if (channel.IsRadio || !_guideLoaded) return "";
        return _guide.NowNext(channel, DateTime.UtcNow).Now?.Title ?? "No EPG Available";
    }

    private Channel? GuideChannelShown => SelectedChannel ?? _playing;

    private void UpdateGuidePanel()
    {
        _guidePanel.Visible = !_fullScreen && _mode is Mode.Tv or Mode.MyList;
        var channel = GuideChannelShown;
        var utc = DateTime.UtcNow;
        var (now, next) = channel is null ? (null, null) : _guide.NowNext(channel, utc);
        _nowLabel.Text = channel is null ? "" : now is null
            ? (_guideLoaded ? "No EPG Available" : "Loading guide...")
            : $"Now {now.StartUtc.ToLocalTime():HH:mm}  {now.Title}";
        _nextLabel.Text = next is null ? "" : $"Next {next.StartUtc.ToLocalTime():HH:mm}  {next.Title}";
        _progress.Value = now is null ? 0
            : (int)Math.Clamp((utc - now.StartUtc) / (now.StopUtc - now.StartUtc) * 1000, 0, 1000);
        _schedule.Enabled = channel is not null && _guide.For(channel).Count > 0;
    }

    private void ShowDaySchedule()
    {
        if (GuideChannelShown is not { } channel) return;
        var programmes = _guide.For(channel);
        if (programmes.Count == 0) return;
        using var form = new DayScheduleForm(channel, programmes, p => ScheduleProgramme(channel, p));
        form.ShowDialog(this);
    }

    private void ChooseGuideChannel()
    {
        if (SelectedChannel is not { IsRadio: false } channel) return;
        using var form = new GuidePickForm(channel, _guide.Channels);
        if (form.ShowDialog(this) != DialogResult.OK) return;
        var key = GuideMatcher.ChannelKey(channel);
        if (form.Key is null) _data.GuideOverrides.Remove(key);
        else _data.GuideOverrides[key] = form.Key;
        SaveData();
        _status.Text = "Updating the guide...";
        _ = LoadGuideAsync(GuideRefresh);
    }
}
