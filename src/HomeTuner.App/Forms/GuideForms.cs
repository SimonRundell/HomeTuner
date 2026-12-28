using HomeTuner.Core.Guide;
using HomeTuner.Core.Models;

namespace HomeTuner.App.Forms;

/// <summary>A channel's programmes, a day at a time.</summary>
internal sealed class DayScheduleForm : Form
{
    private readonly ComboBox _day = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ListView _list = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
    };
    private readonly TextBox _description = new()
    {
        Dock = DockStyle.Bottom, Multiline = true, ReadOnly = true, Height = 90, ScrollBars = ScrollBars.Vertical,
    };
    private readonly IReadOnlyList<Programme> _programmes;

    /// <param name="channel">Channel shown in the title.</param>
    /// <param name="programmes">Its programmes, in time order.</param>
    /// <param name="record">Called to schedule a programme.</param>
    public DayScheduleForm(Channel channel, IReadOnlyList<Programme> programmes, Action<Programme> record)
    {
        _programmes = programmes;
        Text = $"{channel.Name}: schedule";
        Icon = AppIcon.Window;
        Size = new Size(620, 620);
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;

        _list.Columns.Add("Time", 110);
        _list.Columns.Add("Programme", 450);
        var button = new Button { Text = "Record this...", AutoSize = true, Dock = DockStyle.Bottom };
        void RecordSelected()
        {
            if (_list.SelectedItems.Count > 0) record((Programme)_list.SelectedItems[0].Tag!);
        }
        button.Click += (_, _) => RecordSelected();
        _list.DoubleClick += (_, _) => RecordSelected();
        _list.SelectedIndexChanged += (_, _) => _description.Text =
            _list.SelectedItems.Count > 0 ? ((Programme)_list.SelectedItems[0].Tag!).Description : "";
        _day.SelectedIndexChanged += (_, _) => ShowDay((DateTime)_day.SelectedItem!);
        _day.FormatString = "dddd d MMMM";
        _day.FormattingEnabled = true;

        Controls.Add(_list);
        Controls.Add(_day);
        Controls.Add(_description);
        Controls.Add(button);
        foreach (var day in programmes.Select(p => p.StartUtc.ToLocalTime().Date).Distinct()) _day.Items.Add(day);
        var today = _day.Items.IndexOf(DateTime.Today);
        if (_day.Items.Count > 0) _day.SelectedIndex = Math.Max(0, today);
    }

    /// <inheritdoc />
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
        Close();
        return true;
    }

    private void ShowDay(DateTime day)
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        var now = DateTime.UtcNow;
        foreach (var p in _programmes.Where(p => p.StartUtc.ToLocalTime().Date == day))
        {
            var item = new ListViewItem([$"{p.StartUtc.ToLocalTime():HH:mm} to {p.StopUtc.ToLocalTime():HH:mm}", p.Title]) { Tag = p };
            if (p.StopUtc <= now) item.ForeColor = SystemColors.GrayText;
            _list.Items.Add(item);
            if (p.StartUtc <= now && now < p.StopUtc) item.Selected = true;
        }
        _list.EndUpdate();
        if (_list.SelectedItems.Count > 0) _list.SelectedItems[0].EnsureVisible();
    }
}

/// <summary>Picks the guide channel for a playlist channel by hand.</summary>
internal sealed class GuidePickForm : Form
{
    private const int Limit = 300;
    private readonly TextBox _search = new() { Dock = DockStyle.Top, PlaceholderText = "Search guide channels" };
    private readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false };

    private sealed record Item(GuideChannel Channel)
    {
        public override string ToString() => $"{Channel.Name}  ({(Channel.Source.StartsWith("xtream:") ? "account" : Channel.Source)})";
    }

    /// <summary>The chosen guide key, or null for automatic matching.</summary>
    public string? Key { get; private set; }

    public GuidePickForm(Channel channel, IReadOnlyList<GuideChannel> channels)
    {
        Text = $"Guide channel for {channel.Name}";
        Icon = AppIcon.Window;
        Size = new Size(520, 560);
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;

        var ok = new Button { Text = "Use selected", AutoSize = true };
        ok.Click += (_, _) => Choose();
        var auto = new Button { Text = "Match automatically", AutoSize = true, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        _list.DoubleClick += (_, _) => Choose();
        AcceptButton = ok;
        CancelButton = cancel;
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.AddRange([cancel, ok, auto]);

        void Fill()
        {
            var text = _search.Text.Trim();
            _list.BeginUpdate();
            _list.Items.Clear();
            _list.Items.AddRange([.. channels
                .Where(c => c.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                    || c.Id.Contains(text, StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.Name).Take(Limit).Select(c => new Item(c))]);
            _list.EndUpdate();
        }
        _search.TextChanged += (_, _) => Fill();
        _search.Text = channel.Name.Split(' ')[0];
        Fill();

        Controls.Add(_list);
        Controls.Add(_search);
        Controls.Add(buttons);
    }

    private void Choose()
    {
        if (_list.SelectedItem is not Item item) return;
        Key = item.Channel.Key;
        DialogResult = DialogResult.OK;
    }
}
