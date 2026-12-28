using System.Diagnostics;
using System.Net.Http.Headers;
using HomeTuner.App.Controls;
using HomeTuner.App.Playback;
using HomeTuner.Core.Models;
using HomeTuner.Core.Playlists;
using HomeTuner.Core.Radio;
using HomeTuner.Core.Scheduling;
using HomeTuner.Core.Storage;
using HomeTuner.Core.Trust;
using HomeTuner.Core.Xtream;
using LibVLCSharp.Shared;
using LibVLCSharp.WinForms;
using Microsoft.VisualBasic.FileIO;

namespace HomeTuner.App.Forms;

/// <summary>The application window.</summary>
internal sealed partial class MainForm : Form, IMessageFilter
{
    private enum Mode { Tv, Radio, MyList, Recordings }

    private const int WmLeftDoubleClick = 0x0203, WmMouseWheel = 0x020A;
    private static readonly string[] RecordingExtensions = [".ts", ".mp3", ".aac", ".ogg"];

    private readonly string _configPath = BesideProgram(".config.json");
    private readonly string _dataFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HomeTuner");
    private readonly AppConfig _config;
    private readonly UserData _data;
    private readonly List<string> _trustPatterns;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly PlaylistService _playlists;
    private readonly RadioBrowserClient _radio;
    private readonly LibVLC _vlc;
    private readonly PlaybackService _playback;
    private readonly RecordingManager _recording;
    private readonly LogoCache _logos;

    private List<Channel> _tv = [], _stations = [], _shown = [];
    private List<FileInfo> _files = [];
    private Mode _mode = Mode.Tv;
    private Channel? _playing;
    private int _loadGeneration, _searchGeneration, _artGeneration;
    private bool _fullScreen, _closing, _readyToClose, _fillingGroups, _quitting;

    private readonly SplitContainer _split = new() { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
    private readonly FlowLayoutPanel _topBar = Bar(DockStyle.Top);
    private readonly FlowLayoutPanel _transport = Bar(DockStyle.Bottom);
    private readonly StatusStrip _statusStrip = new();
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel _recStatus = new() { ForeColor = Color.Red };
    private readonly VideoView _video = new() { Dock = DockStyle.Fill, BackColor = Color.Black };
    private readonly ArtworkView _artwork = new() { Dock = DockStyle.Fill, Visible = false };
    private readonly Panel _screen = new() { Dock = DockStyle.Fill, BackColor = Color.Black };
    private readonly ListView _list = new()
    {
        Dock = DockStyle.Fill, View = View.Details, VirtualMode = true, FullRowSelect = true,
        MultiSelect = false, HideSelection = false, HeaderStyle = ColumnHeaderStyle.Nonclickable,
    };
    private readonly ImageList _images = new() { ImageSize = new Size(32, 18), ColorDepth = ColorDepth.Depth32Bit };
    private readonly TextBox _search = new() { Width = 260, PlaceholderText = "Search (Ctrl+F)" };
    private readonly ComboBox _view = new() { Width = 130, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _group = new() { Width = 170, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly CheckBox _english = new() { Text = "English", AutoSize = true };
    private readonly CheckBox _trustedOnly = new() { Text = "Trusted only", AutoSize = true };
    private readonly ComboBox _country = new() { Width = 170, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _radioCountry = new() { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _tag = new() { Width = 110, PlaceholderText = "Tag, e.g. jazz" };
    private readonly Button _radioSearch = Button("Find stations");
    private readonly Button _openFolder = Button("Open folder");
    private readonly Button _delete = Button("Delete");
    private readonly Button _record = Button("Record");
    private readonly NumericUpDown _minutes = new() { Width = 70, Maximum = 720 };
    private readonly TrackBar _volume = new() { Width = 130, Maximum = 100, TickStyle = TickStyle.None, AutoSize = false, Height = 28 };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private readonly System.Windows.Forms.Timer _typing = new() { Interval = 250 };

    public MainForm()
    {
        Text = "HomeTuner";
        Icon = AppIcon.Window;
        ClientSize = new Size(1280, 720);
        MinimumSize = new Size(900, 560);
        StartPosition = FormStartPosition.CenterScreen;

        _config = JsonStore.Load(Existing(".config.json"), () => new AppConfig());
        _data = JsonStore.Load(DataPath, () => new UserData());
        _trustPatterns = JsonStore.Load(Existing("trusted-hosts.json"), () => new List<string>());

        var version = typeof(MainForm).Assembly.GetName().Version?.ToString(3) ?? "0";
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("HomeTuner", version));
        _playlists = new PlaylistService(_http, Path.Combine(_dataFolder, "cache"));
        _radio = new RadioBrowserClient(_http);

        LibVLCSharp.Shared.Core.Initialize();
        _vlc = new LibVLC();
        _playback = new PlaybackService(_vlc);
        _recording = new RecordingManager(_vlc);
        _logos = new LogoCache(_http, _images);
        _logos.Loaded += () => { if (!_closing) _list.Invalidate(); };
        _video.MediaPlayer = _playback.Player;

        BuildGuidePanel();
        SetUpScheduling();
        BuildLayout();
        WireEvents();
        WireMyList();
        LoadMyList();
        SetUpAccounts();
    }

    // In the single-file build the bundled files are unpacked elsewhere, so look beside the .exe too.
    private static string BesideProgram(string name) =>
        Path.Combine(Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory, name);

    /// <summary>The user's copy beside the program if there is one, otherwise the bundled default.</summary>
    private static string Existing(string name) =>
        File.Exists(BesideProgram(name)) ? BesideProgram(name) : Path.Combine(AppContext.BaseDirectory, name);

    private string DataPath => Path.Combine(_dataFolder, "userdata.json");

    private string RecordingFolder => _config.RecordingFolder.Length > 0
        ? _config.RecordingFolder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "HomeTuner");

    // ---------------------------------------------------------------- layout

    private void BuildLayout()
    {
        foreach (var mode in Enum.GetValues<Mode>())
        {
            var tab = new RadioButton
            {
                Text = mode switch { Mode.Tv => "TV", Mode.MyList => "My List", _ => mode.ToString() }, Appearance = Appearance.Button,
                AutoSize = true, Checked = mode == Mode.Tv, TextAlign = ContentAlignment.MiddleCenter,
            };
            tab.CheckedChanged += (_, _) => { if (tab.Checked) SetMode(mode); };
            _topBar.Controls.Add(tab);
        }
        var refresh = Button("Refresh");
        refresh.Click += async (_, _) =>
        {
            await LoadPlaylistsAsync(TimeSpan.Zero);
            await LoadAccountsAsync();
            await LoadGuideAsync(TimeSpan.Zero);
        };
        var settings = Button("Settings");
        settings.Click += async (_, _) => await ShowSettingsAsync();
        var accounts = Button("Accounts");
        accounts.Click += async (_, _) => await ShowAccountsAsync();
        _topBar.Controls.AddRange([_search, refresh, accounts, settings]);

        _view.Items.AddRange(["All", "Favourites", "Recent"]);
        _view.SelectedIndex = 0;
        _english.Checked = _data.EnglishOnly;
        _trustedOnly.Checked = _data.TrustedOnly;
        FillRadioCountries();
        var filters = Bar(DockStyle.Top);
        filters.Controls.AddRange([_view, _country, _group, _english, _trustedOnly, _radioCountry, _tag, _radioSearch,
            _addEntry, _editEntry, _removeEntry, _import,
            _recordingView, _addSchedule, _editSchedule, _openFolder, _delete]);
        filters.WrapContents = true;

        _list.SmallImageList = _images;
        _list.Columns.Add("Name", 190);
        _list.Columns.Add("Now", 190);
        _list.Columns.Add("Country", 100);
        _list.Columns.Add("Group", 90);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Play", null, (_, _) => PlaySelected());
        menu.Items.Add("Add or remove favourite", null, (_, _) => ToggleFavourite());
        var addToList = menu.Items.Add("Add to My List", null, (_, _) => { if (SelectedChannel is { } c) AddToMyList(c); });
        var trust = menu.Items.Add("Trust this host", null, (_, _) => SetHostChoice(trust: true));
        var block = menu.Items.Add("Block this host", null, (_, _) => SetHostChoice(trust: false));
        var book = menu.Items.Add("Schedule recording...", null, (_, _) => { if (SelectedChannel is { } c) AddSchedule(c); });
        var guide = menu.Items.Add("Choose guide channel...", null, (_, _) => ChooseGuideChannel());
        var edit = menu.Items.Add("Edit...", null, (_, _) => EditEntry());
        var remove = menu.Items.Add("Remove from My List", null, (_, _) => RemoveEntry());
        menu.Opening += (_, e) =>
        {
            var own = _mode == Mode.MyList;
            var account = SelectedChannel is { } selected && XtreamAddress.IsReference(selected.Url);
            addToList.Visible = !own;
            trust.Visible = block.Visible = !own && !account;
            edit.Visible = remove.Visible = own;
            guide.Visible = SelectedChannel is { IsRadio: false };
            e.Cancel = _mode == Mode.Recordings || SelectedChannel is null;
        };
        _list.ContextMenuStrip = menu;

        var play = Button("Play");
        play.Click += (_, _) => { PlaySelected(); _list.Focus(); };
        var stop = Button("Stop");
        stop.Click += (_, _) => { Stop(); _list.Focus(); };
        _record.Click += async (_, _) => { await ToggleRecordingAsync(); _list.Focus(); };
        var mute = Button("Mute");
        mute.Click += (_, _) => ToggleMute();
        var audio = Button("Audio");
        audio.Click += (_, _) => ShowTrackMenu(audio, _playback.Player.AudioTrackDescription,
            _playback.Player.AudioTrack, id => _playback.Player.SetAudioTrack(id));
        var subtitles = Button("Subtitles");
        subtitles.Click += (_, _) => ShowTrackMenu(subtitles, _playback.Player.SpuDescription,
            _playback.Player.Spu, id => _playback.Player.SetSpu(id));
        var full = Button("Full screen");
        full.Click += (_, _) => SetFullScreen(true);
        _volume.Value = Math.Clamp(_data.Volume, 0, 100);
        var after = new Label { Text = "Stop after (min)", AutoSize = true, Anchor = AnchorStyles.Left };
        _transport.Controls.AddRange([play, stop, _record, after, _minutes, mute, _volume, audio, subtitles, full]);
        _transport.WrapContents = true;

        _split.Panel1.Controls.Add(_list);
        _split.Panel1.Controls.Add(filters);
        _screen.Controls.Add(_video);
        _screen.Controls.Add(_artwork);
        _split.Panel2.Controls.Add(_screen);
        _split.Panel2.Controls.Add(_guidePanel);
        _split.Panel2.Controls.Add(_transport);
        _statusStrip.Items.AddRange([_status, _recStatus]);

        // Dock order: the control added first fills what the others leave.
        Controls.Add(_split);
        Controls.Add(_topBar);
        Controls.Add(_statusStrip);
    }

    private void WireEvents()
    {
        _list.RetrieveVirtualItem += (_, e) => e.Item = MakeItem(e.ItemIndex);
        _list.DoubleClick += (_, _) => { if (ShowingSchedules) EditSchedule(); else PlaySelected(); };
        _list.SelectedIndexChanged += (_, _) => UpdateRecordingStatus();
        _search.TextChanged += (_, _) => { _typing.Stop(); _typing.Start(); };
        _typing.Tick += (_, _) => { _typing.Stop(); if (!RadioSearchMode) ShowList(); };
        _search.KeyDown += async (_, e) => await OnSearchKeyAsync(e);
        _tag.KeyDown += async (_, e) => await OnSearchKeyAsync(e);
        _view.SelectedIndexChanged += async (_, _) =>
        {
            ShowList();
            if (RadioSearchMode && _stations.Count == 0) await SearchRadioAsync();
        };
        _group.SelectedIndexChanged += (_, _) => { if (!_fillingGroups) ShowList(); };
        _country.SelectedIndexChanged += (_, _) => { if (!_fillingGroups) ShowList(); };
        _trustedOnly.CheckedChanged += (_, _) => { _data.TrustedOnly = _trustedOnly.Checked; ShowList(); };
        _english.CheckedChanged += async (_, _) =>
        {
            _data.EnglishOnly = _english.Checked;
            _stations = []; // the radio search depends on it too
            ShowList();
            if (RadioSearchMode) await SearchRadioAsync();
        };
        _radioCountry.SelectionChangeCommitted += async (_, _) =>
        {
            _data.RadioCountry = ((CountryItem)_radioCountry.SelectedItem!).Code;
            _view.SelectedIndex = 0;
            await SearchRadioAsync();
        };
        _radioSearch.Click += async (_, _) => { _view.SelectedIndex = 0; await SearchRadioAsync(); };
        _openFolder.Click += (_, _) => OpenRecordingFolder();
        _delete.Click += async (_, _) => { if (ShowingSchedules) await DeleteScheduleAsync(); else await DeleteRecordingAsync(); };
        _volume.ValueChanged += (_, _) => { _data.Volume = _volume.Value; _playback.Player.Volume = _volume.Value; };
        _playback.StateChanged += state => Post(() => OnPlayerState(state));
        _timer.Tick += (_, _) => OnTick();
        Load += async (_, _) => await StartAsync();
        FormClosing += OnClosingAsync;
    }

    private void Post(Action action)
    {
        if (!_closing && IsHandleCreated) BeginInvoke(action);
    }

    private async Task StartAsync()
    {
        _split.SplitterDistance = 560;
        Application.AddMessageFilter(this);
        _timer.Start();
        SetMode(Mode.Tv);
        await LoadPlaylistsAsync(TimeSpan.MaxValue); // saved copies first, so the list appears at once
        await LoadPlaylistsAsync(TimeSpan.FromHours(Math.Max(1, _config.RefreshHours)));
        await LoadAccountsAsync();
        await LoadGuideAsync(GuideRefresh);
    }

    // ---------------------------------------------------------------- lists

    private bool RadioSearchMode => _mode == Mode.Radio && _view.SelectedIndex == 0;

    private async Task LoadPlaylistsAsync(TimeSpan maxAge)
    {
        var generation = ++_loadGeneration;
        var cacheOnly = maxAge == TimeSpan.MaxValue;
        if (!cacheOnly) _status.Text = "Loading playlists...";
        var result = await _playlists.LoadAsync(_config.Playlists, maxAge);
        if (generation != _loadGeneration || _closing) return;
        _listChannels = result.Channels;
        ComposeTv();
        ShowList();
        if (!cacheOnly)
            _status.Text = result.Warnings.Count > 0
                ? string.Join("; ", result.Warnings)
                : $"{_tv.Count} channels loaded.";
    }

    private List<Channel> ApplyTrust(IEnumerable<Channel> channels)
    {
        var trust = new TrustEvaluator(_trustPatterns, _data.TrustedHosts, _data.BlockedHosts);
        // Radio stations come from thousands of hosts, so only the user's blocks apply to them.
        var own = MyChannels.Select(c => c.Url).ToHashSet();
        return channels.Select(c => c with
        {
            Trust = own.Contains(c.Url) || XtreamAddress.IsReference(c.Url) ? TrustLevel.Trusted : c.IsRadio
                ? _data.BlockedHosts.Contains(c.Host) ? TrustLevel.Blocked : TrustLevel.Trusted
                : trust.Evaluate(c.Host),
        }).ToList();
    }

    private void SetMode(Mode mode)
    {
        // Empty the virtual list first: a repaint must not ask the new mode for the old mode's rows.
        _list.SelectedIndices.Clear();
        _list.VirtualListSize = 0;
        _mode = mode;
        var tv = mode == Mode.Tv;
        var recordings = mode == Mode.Recordings;
        var myList = mode == Mode.MyList;
        _view.Visible = tv || mode == Mode.Radio;
        _addEntry.Enabled = _import.Enabled = _myList is not null;
        _country.Visible = _group.Visible = tv || myList;
        _trustedOnly.Visible = tv;
        _english.Visible = tv || mode == Mode.Radio;
        _radioCountry.Visible = mode == Mode.Radio;
        _addEntry.Visible = _editEntry.Visible = _removeEntry.Visible = _import.Visible = myList;
        _tag.Visible = _radioSearch.Visible = mode == Mode.Radio;
        _recordingView.Visible = _delete.Visible = recordings;
        _openFolder.Visible = recordings && !ShowingSchedules;
        _addSchedule.Visible = _editSchedule.Visible = ShowingSchedules;
        SetColumns(mode);
        ShowList();
        UpdateGuidePanel();
        if (RadioSearchMode && _stations.Count == 0) _ = SearchRadioAsync();
    }

    private void SetColumns(Mode mode)
    {
        (string Text, int Width)[] columns = mode switch
        {
            Mode.Recordings when ShowingSchedules => [("Name", 220), ("When", 190), ("Repeat", 60), ("State", 200)],
            Mode.Recordings => [("Name", 340), ("Size", 100), ("", 0), ("", 0)],
            Mode.Radio => [("Name", 260), ("", 0), ("Country", 120), ("Tags", 150)],
            _ => [("Name", 185), ("Now", 180), ("Country", 90), ("Group", 80)],
        };
        for (var i = 0; i < columns.Length; i++)
        {
            _list.Columns[i].Text = columns[i].Text;
            _list.Columns[i].Width = LogicalToDeviceUnits(columns[i].Width);
        }
    }

    private void ShowList()
    {
        var text = _search.Text.Trim();
        bool Matches(string name) => name.Contains(text, StringComparison.CurrentCultureIgnoreCase);
        _list.SelectedIndices.Clear();
        _list.VirtualListSize = 0;

        if (ShowingSchedules)
        {
            _shownSchedules = _schedules.Where(s => Matches(s.Channel.Name) || Matches(s.Title))
                .OrderBy(s => s.State is ScheduleState.Pending or ScheduleState.Recording ? 0 : 1)
                .ThenBy(s => s.StartUtc).ToList();
            _files = [];
            _list.VirtualListSize = _shownSchedules.Count;
            return;
        }

        if (_mode == Mode.Recordings)
        {
            var folder = new DirectoryInfo(RecordingFolder);
            _files = folder.Exists
                ? folder.GetFiles().Where(f => RecordingExtensions.Contains(f.Extension.ToLowerInvariant()) && Matches(f.Name))
                    .OrderByDescending(f => f.LastWriteTime).ToList()
                : [];
            _list.VirtualListSize = _files.Count;
            return;
        }

        var radio = _mode == Mode.Radio;
        var own = _mode == Mode.MyList;
        IEnumerable<Channel> items = own ? MyChannels : _view.SelectedIndex switch
        {
            1 => ApplyTrust(_data.Favourites.Where(c => c.IsRadio == radio)),
            2 => ApplyTrust(_data.Recent.Where(c => c.IsRadio == radio)),
            _ => radio ? _stations : _tv,
        };
        // The user's own list is shown whole, whatever the trust filter says.
        if (!own) items = items.Where(c => !_data.BlockedHosts.Contains(c.Host));
        var allTv = _mode == Mode.Tv && _view.SelectedIndex == 0;
        if (allTv && _data.TrustedOnly) items = items.Where(c => c.Trust == TrustLevel.Trusted);
        if (allTv && _data.EnglishOnly) items = items.Where(c => c.IsEnglish);
        if (allTv || own)
        {
            items = items.ToList();
            FillCountries(items);
            if (_country.SelectedIndex > 0)
            {
                var code = ((CountryItem)_country.SelectedItem!).Code;
                items = items.Where(c => c.Country == code).ToList();
            }
            FillGroups(items);
            if (_group.SelectedIndex > 0)
            {
                var group = (string)_group.SelectedItem!;
                items = items.Where(c => c.Group.Split(';').Contains(group));
            }
        }
        if (!RadioSearchMode) items = items.Where(c => Matches(c.Name));
        _shown = items.ToList();
        _list.VirtualListSize = _shown.Count;
        _list.Invalidate();
    }

    private sealed record CountryItem(string Code, string Name)
    {
        public override string ToString() => Name;
    }

    private void FillCountries(IEnumerable<Channel> channels)
    {
        var selected = _country.SelectedItem as CountryItem;
        var items = channels.Select(c => c.Country).Where(c => c.Length > 0).Distinct()
            .Select(c => new CountryItem(c, Countries.Name(c))).OrderBy(i => i.Name).ToList();
        items.Insert(0, new CountryItem("", "All countries"));
        _fillingGroups = true;
        _country.BeginUpdate();
        _country.Items.Clear();
        _country.Items.AddRange([.. items]);
        _country.SelectedIndex = Math.Max(0, items.FindIndex(i => i.Code == selected?.Code));
        _country.EndUpdate();
        _fillingGroups = false;
    }

    private string RadioCountry => _data.RadioCountry ?? _config.RadioCountryCode;

    private void FillRadioCountries()
    {
        string[] codes = ["GB", "US", "CA", "AU", "NZ", "IE", "ZA", "IN", "FR", "DE", "ES", "IT", "NL"];
        var current = RadioCountry.ToUpperInvariant();
        var items = codes.Append(current).Where(c => c.Length > 0).Distinct()
            .Select(c => new CountryItem(c, Countries.Name(c))).ToList();
        items.Insert(0, new CountryItem("", "Worldwide"));
        _radioCountry.Items.Clear();
        _radioCountry.Items.AddRange([.. items]);
        _radioCountry.SelectedIndex = Math.Max(0, items.FindIndex(i => i.Code == current));
    }

    private void FillGroups(IEnumerable<Channel> channels)
    {
        var groups = channels.SelectMany(c => c.Group.Split(';', StringSplitOptions.RemoveEmptyEntries))
            .Distinct().Order().ToList();
        var selected = _group.SelectedItem as string;
        _fillingGroups = true;
        _group.BeginUpdate();
        _group.Items.Clear();
        _group.Items.Add("All groups");
        _group.Items.AddRange([.. groups]);
        _group.SelectedIndex = Math.Max(0, selected is null ? 0 : _group.Items.IndexOf(selected));
        _group.EndUpdate();
        _fillingGroups = false;
    }

    private ListViewItem MakeItem(int index)
    {
        // Windows can ask for a row that has just gone; it must still get an item back.
        if (ShowingSchedules)
            return index < _shownSchedules.Count ? ScheduleItem(_shownSchedules[index]) : new ListViewItem(["", "", "", ""]);
        if (index >= (_mode == Mode.Recordings ? _files.Count : _shown.Count)) return new ListViewItem(["", "", "", ""]);
        if (_mode == Mode.Recordings)
        {
            var file = _files[index];
            return new ListViewItem([Path.GetFileNameWithoutExtension(file.Name), $"{(file.Exists ? file.Length / 1048576.0 : 0):N0} MB", "", ""]);
        }
        var channel = _shown[index];
        var star = _data.Favourites.Any(f => f.Url == channel.Url) ? "* " : "";
        return new ListViewItem([star + channel.Name, NowText(channel), Countries.Name(channel.Country), channel.Group]) { ImageIndex = _logos.IndexOf(channel.LogoUrl) };
    }

    private async Task OnSearchKeyAsync(KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.SuppressKeyPress = true;
        if (RadioSearchMode) await SearchRadioAsync();
        else { ShowList(); _list.Focus(); }
    }

    private async Task SearchRadioAsync()
    {
        var generation = ++_searchGeneration;
        _status.Text = "Searching for stations...";
        try
        {
            var found = await _radio.SearchAsync(
                RadioCountry, _search.Text, _tag.Text, _data.EnglishOnly ? "english" : "");
            if (generation != _searchGeneration || _closing) return;
            _stations = ApplyTrust(found);
            _status.Text = $"{_stations.Count} stations found.";
            if (_mode == Mode.Radio) ShowList();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            if (generation == _searchGeneration && !_closing)
                _status.Text = "The radio directory could not be reached. Try again. " + ex.Message;
        }
    }

    private int SelectedIndex => _list.SelectedIndices.Count > 0 ? _list.SelectedIndices[0] : -1;

    private Channel? SelectedChannel =>
        _mode != Mode.Recordings && SelectedIndex >= 0 && SelectedIndex < _shown.Count ? _shown[SelectedIndex] : null;

    private void Select(int index)
    {
        if (_list.VirtualListSize == 0) return;
        index = Math.Clamp(index, 0, _list.VirtualListSize - 1);
        _list.SelectedIndices.Clear();
        _list.SelectedIndices.Add(index);
        _list.FocusedItem = _list.Items[index];
        _list.EnsureVisible(index);
    }

    private void ToggleFavourite()
    {
        if ((SelectedChannel ?? _playing) is not { } channel) return;
        _data.ToggleFavourite(channel);
        SaveData();
        if (_view.SelectedIndex == 1) ShowList();
        else _list.Invalidate();
    }

    private void SetHostChoice(bool trust)
    {
        if (SelectedChannel is not { } channel || channel.Host.Length == 0) return;
        var (add, remove) = trust ? (_data.TrustedHosts, _data.BlockedHosts) : (_data.BlockedHosts, _data.TrustedHosts);
        add.Add(channel.Host);
        remove.Remove(channel.Host);
        SaveData();
        _tv = ApplyTrust(_tv);
        _stations = ApplyTrust(_stations);
        ShowList();
        _status.Text = $"{(trust ? "Trusted" : "Blocked")} {channel.Host}";
    }

    // ---------------------------------------------------------------- playback

    private void PlaySelected()
    {
        if (_mode == Mode.Recordings)
        {
            if (SelectedIndex < 0 || SelectedIndex >= _files.Count) return;
            _playing = null;
            Text = $"{_files[SelectedIndex].Name} - HomeTuner";
            _playback.PlayFile(_files[SelectedIndex].FullName);
            var audioOnly = _files[SelectedIndex].Extension.ToLowerInvariant() is not ".ts";
            _ = ShowArtworkAsync(audioOnly ? "" : null);
            return;
        }
        if (SelectedChannel is not { } channel || Resolve(channel) is not { } playable) return;
        _playing = channel;
        Text = $"{channel.Name} - HomeTuner";
        _status.Text = $"Opening {channel.Name}...";
        _playback.Play(playable);
        _ = ShowArtworkAsync(channel.IsRadio ? channel.LogoUrl : null);
        _data.AddRecent(channel);
        SaveData();
        UpdateGuidePanel();
    }

    private void Stop()
    {
        _playing = null;
        Text = "HomeTuner";
        _status.Text = "Stopped.";
        _ = _playback.StopAsync();
        _ = ShowArtworkAsync(null);
    }

    /// <summary>Swaps the video for a picture while a sound-only stream plays.</summary>
    /// <param name="logoUrl">Station icon address, empty for the program icon, or null to show video.</param>
    private async Task ShowArtworkAsync(string? logoUrl)
    {
        var generation = ++_artGeneration;
        if (logoUrl is null)
        {
            _video.Visible = true;
            _artwork.Visible = false;
            return;
        }
        _artwork.SetImage(AppIcon.LargeImage()); // shown at once, and kept if the station has no usable icon
        _artwork.Visible = true;
        _video.Visible = false;
        var picture = await _logos.TryFetchAsync(logoUrl);
        if (picture is null) return;
        if (generation == _artGeneration && !_closing) _artwork.SetImage(picture);
        else picture.Dispose();
    }

    private void OnPlayerState(VLCState state)
    {
        var name = _playing?.Name ?? "recording";
        switch (state)
        {
            case VLCState.Playing:
                _playback.Player.Volume = _volume.Value;
                _status.Text = $"Playing {name}";
                break;
            case VLCState.Ended when !_playback.PlaySubItem():
                _status.Text = _playing is null ? "Finished." : $"{name} stopped sending. It may be off air or blocked.";
                break;
            case VLCState.Error:
                _status.Text = $"Could not play {name}. The address may be dead, or limited to another country.";
                break;
        }
    }

    private void ToggleMute() => _playback.Player.Mute = !_playback.Player.Mute;

    private void ChangeVolume(int step) => _volume.Value = Math.Clamp(_volume.Value + step, 0, 100);

    private void ShowTrackMenu(
        Control anchor, LibVLCSharp.Shared.Structures.TrackDescription[] tracks, int current, Action<int> choose)
    {
        var menu = new ContextMenuStrip();
        foreach (var track in tracks)
        {
            var id = track.Id;
            menu.Items.Add(new ToolStripMenuItem(track.Name, null, (_, _) => choose(id)) { Checked = id == current });
        }
        if (tracks.Length == 0) menu.Items.Add("No tracks in this stream").Enabled = false;
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(anchor, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
    }

    private void SetFullScreen(bool on)
    {
        if (on == _fullScreen) return;
        _fullScreen = on;
        SuspendLayout();
        _topBar.Visible = _transport.Visible = _statusStrip.Visible = !on;
        _guidePanel.Visible = !on && _mode is Mode.Tv or Mode.MyList;
        _split.Panel1Collapsed = on;
        WindowState = FormWindowState.Normal;
        FormBorderStyle = on ? FormBorderStyle.None : FormBorderStyle.Sizable;
        WindowState = on ? FormWindowState.Maximized : FormWindowState.Normal;
        ResumeLayout();
        if (!on) _list.Focus();
    }

    // ---------------------------------------------------------------- recordings tab

    private void OnTick()
    {
        GuideTick();
        RecordingTick();
    }

    private void OpenRecordingFolder()
    {
        try
        {
            Directory.CreateDirectory(RecordingFolder);
            Process.Start(new ProcessStartInfo(Path.GetFullPath(RecordingFolder)) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            _status.Text = ex.Message;
        }
    }

    private async Task DeleteRecordingAsync()
    {
        if (SelectedIndex < 0 || SelectedIndex >= _files.Count) return;
        var file = _files[SelectedIndex];
        if (MessageBox.Show(this, $"Move '{file.Name}' to the Recycle Bin?", "Delete recording",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        await _playback.StopAsync(); // the file may be open
        try
        {
            FileSystem.DeleteFile(file.FullName, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            _status.Text = "Could not delete: " + ex.Message;
        }
        ShowList();
    }

    // ---------------------------------------------------------------- settings, keys, closing

    private async Task ShowSettingsAsync()
    {
        using var form = new SettingsForm(_config);
        if (form.ShowDialog(this) != DialogResult.OK) return;
        form.ApplyTo(_config);
        if (form.ClearHostChoices)
        {
            _data.TrustedHosts.Clear();
            _data.BlockedHosts.Clear();
            SaveData();
        }
        try
        {
            JsonStore.Save(_configPath, _config);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Settings could not be saved: " + ex.Message, "HomeTuner");
        }
        _data.RadioCountry = null; // the saved setting wins again
        FillRadioCountries();
        _stations = [];
        SetMode(_mode);
        await LoadPlaylistsAsync(TimeSpan.FromHours(_config.RefreshHours));
        await LoadGuideAsync(GuideRefresh);
    }

    private void SaveData()
    {
        try
        {
            JsonStore.Save(DataPath, _data);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _status.Text = "Could not save favourites: " + ex.Message;
        }
    }

    private static Control? FocusedLeaf(Control? control) =>
        control is ContainerControl { ActiveControl: { } inner } ? FocusedLeaf(inner) : control;

    /// <inheritdoc />
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var focused = FocusedLeaf(ActiveControl);
        var typing = focused is TextBoxBase or UpDownBase or ComboBox;
        switch (keyData)
        {
            case Keys.F11: SetFullScreen(!_fullScreen); return true;
            case Keys.Escape when _fullScreen: SetFullScreen(false); return true;
            case Keys.Control | Keys.F: SetFullScreen(false); _search.Focus(); _search.SelectAll(); return true;
        }
        if (typing) return base.ProcessCmdKey(ref msg, keyData);

        var inList = _list.Focused && !_fullScreen;
        switch (keyData)
        {
            case Keys.Enter when inList: PlaySelected(); return true;
            case Keys.Delete when inList && _mode == Mode.MyList: RemoveEntry(); return true;
            case Keys.Space when _fullScreen || focused is not ButtonBase:
                if (_playback.IsActive) Stop(); else PlaySelected();
                return true;
            case Keys.F: SetFullScreen(!_fullScreen); return true;
            case Keys.M: ToggleMute(); return true;
            case Keys.R: _ = ToggleRecordingAsync(); return true;
            case Keys.Control | Keys.D: ToggleFavourite(); return true;
            case Keys.Control | Keys.Up: ChangeVolume(5); return true;
            case Keys.Control | Keys.Down: ChangeVolume(-5); return true;
            case Keys.Up when !inList: Select(SelectedIndex - 1); PlaySelected(); return true;
            case Keys.Down when !inList: Select(SelectedIndex + 1); PlaySelected(); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>Catches the mouse wheel and double-click over the video.</summary>
    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg is not (WmMouseWheel or WmLeftDoubleClick) || ActiveForm != this
            || !_screen.RectangleToScreen(_screen.ClientRectangle).Contains(Cursor.Position))
            return false;
        if (m.Msg == WmLeftDoubleClick) SetFullScreen(!_fullScreen);
        else ChangeVolume((short)(m.WParam.ToInt64() >> 16) > 0 ? 5 : -5);
        return true;
    }

    private async void OnClosingAsync(object? sender, FormClosingEventArgs e)
    {
        if (_readyToClose) return;
        e.Cancel = true;
        if (_closing) return;
        if (e.CloseReason == CloseReason.UserClosing)
        {
            var booked = _schedules.Any(x => x.State is ScheduleState.Pending or ScheduleState.Recording);
            if (booked && !_quitting)
            {
                var answer = MessageBox.Show(this,
                    "Timed recordings are booked and only happen while HomeTuner runs.\n\n"
                    + "Yes: keep running in the system tray.\nNo: quit.", "HomeTuner",
                    MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (answer == DialogResult.Yes) HideToTray();
                if (answer != DialogResult.No) return;
            }
            else if (_recording.Active.Count > 0
                && MessageBox.Show(this, "A recording is running. Stop it and close?", "HomeTuner",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                _quitting = false;
                return;
            }
        }
        _closing = true;
        _timer.Stop();
        Application.RemoveMessageFilter(this);
        _tray.Dispose();
        SaveData();
        SaveSchedules();
        // Stop off the UI thread, then close again: LibVLC can deadlock if the window waits on it.
        await Task.WhenAny(Task.WhenAll(_recording.StopAllAsync(), _playback.StopAsync()), Task.Delay(5000));
        _readyToClose = true;
        BeginInvoke(Close);
    }

    private static FlowLayoutPanel Bar(DockStyle dock) =>
        new() { Dock = dock, AutoSize = true, WrapContents = false, Padding = new Padding(4) };

    private static Button Button(string text) => new() { Text = text, AutoSize = true };
}
