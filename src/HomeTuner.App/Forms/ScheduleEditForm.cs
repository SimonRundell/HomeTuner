using HomeTuner.Core.Models;
using HomeTuner.Core.Scheduling;

namespace HomeTuner.App.Forms;

/// <summary>Creates or edits a timed recording.</summary>
internal sealed class ScheduleEditForm : Form
{
    private readonly ComboBox _channel = new() { Width = 320, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _title = new() { Width = 320, PlaceholderText = "Optional" };
    private readonly DateTimePicker _date = new() { Width = 260, Format = DateTimePickerFormat.Long };
    private readonly DateTimePicker _from = TimeBox();
    private readonly DateTimePicker _to = TimeBox();
    private readonly ComboBox _repeat = new() { Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ScheduledRecording _item;
    private readonly Func<ScheduledRecording, bool> _accept;

    private sealed record Choice(Channel Channel)
    {
        public override string ToString() => Channel.Name;
    }

    /// <param name="item">Values to start from.</param>
    /// <param name="channels">Channels offered. The first is selected.</param>
    /// <param name="accept">Checks and saves the result; false keeps the window open.</param>
    public ScheduleEditForm(ScheduledRecording item, IReadOnlyList<Channel> channels, Func<ScheduledRecording, bool> accept)
    {
        _item = item;
        _accept = accept;
        Text = "Timed recording";
        Icon = AppIcon.Window;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;

        _channel.Items.AddRange([.. channels.Select(c => new Choice(c))]);
        _channel.SelectedIndex = 0;
        _title.Text = item.Title;
        var start = item.StartUtc.ToLocalTime();
        _date.Value = start.Date;
        _from.Value = start;
        _to.Value = start + item.Duration;
        _repeat.Items.AddRange([.. Enum.GetNames<Repeat>()]);
        _repeat.SelectedIndex = (int)item.Repeat;

        var ok = new Button { Text = "Save", AutoSize = true };
        ok.Click += (_, _) => Accept();
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        AcceptButton = ok;
        CancelButton = cancel;
        var buttons = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right };
        buttons.Controls.AddRange([ok, cancel]);

        var fields = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(10) };
        (string, Control)[] rows =
            [("Channel", _channel), ("Title", _title), ("Date", _date), ("From", _from), ("To", _to), ("Repeat", _repeat)];
        foreach (var (label, control) in rows)
        {
            fields.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left });
            fields.Controls.Add(control);
        }
        fields.Controls.Add(buttons, 1, rows.Length);
        Controls.Add(fields);
    }

    private static DateTimePicker TimeBox() =>
        new() { Width = 80, Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true };

    private void Accept()
    {
        var from = new TimeSpan(_from.Value.Hour, _from.Value.Minute, 0);
        var duration = new TimeSpan(_to.Value.Hour, _to.Value.Minute, 0) - from;
        if (duration <= TimeSpan.Zero) duration += TimeSpan.FromDays(1); // runs past midnight
        var local = _date.Value.Date + from;
        var result = new ScheduledRecording
        {
            Id = _item.Id,
            Channel = ((Choice)_channel.SelectedItem!).Channel,
            Title = _title.Text.Trim(),
            StartUtc = ScheduleRules.ToUtc(local, TimeZoneInfo.Local),
            ClockTime = from,
            Duration = duration,
            Repeat = (Repeat)_repeat.SelectedIndex,
        };
        if (_accept(result)) DialogResult = DialogResult.OK;
    }
}
