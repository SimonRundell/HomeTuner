using HomeTuner.Core.Models;
using HomeTuner.Core.Playlists;

namespace HomeTuner.App.Forms;

/// <summary>Adds or edits one entry of My List.</summary>
internal sealed class ChannelForm : Form
{
    private readonly TextBox _name = new() { Width = 420 };
    private readonly TextBox _url = new() { Width = 420, PlaceholderText = "https://..." };
    private readonly TextBox _group = new() { Width = 220 };
    private readonly TextBox _logo = new() { Width = 420, PlaceholderText = "Optional picture address" };
    private readonly CheckBox _radio = new() { Text = "Radio station (sound only)", AutoSize = true };
    private readonly Channel _original;

    /// <param name="channel">Entry to edit, or null to add one.</param>
    public ChannelForm(Channel? channel = null)
    {
        _original = channel ?? new Channel { Name = "", Url = "" };
        Text = channel is null ? "Add to My List" : "Edit entry";
        Icon = AppIcon.Window;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;

        _name.Text = _original.Name;
        _url.Text = _original.Url;
        _group.Text = _original.Group;
        _logo.Text = _original.LogoUrl;
        _radio.Checked = _original.IsRadio;

        var ok = new Button { Text = "Save", AutoSize = true };
        ok.Click += (_, _) => Accept();
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        AcceptButton = ok;
        CancelButton = cancel;
        var buttons = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right };
        buttons.Controls.AddRange([ok, cancel]);

        var fields = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(10) };
        (string, Control)[] rows = [("Name", _name), ("Stream address", _url), ("Group", _group), ("Logo address", _logo)];
        foreach (var (label, box) in rows)
        {
            fields.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left });
            fields.Controls.Add(box);
        }
        fields.Controls.Add(_radio, 1, 4);
        fields.Controls.Add(buttons, 1, 5);
        Controls.Add(fields);
    }

    /// <summary>The entry as entered. Valid once the dialog has returned OK.</summary>
    public Channel Result => _original with
    {
        Name = _name.Text.Trim().Length > 0 ? _name.Text.Trim() : new Uri(_url.Text.Trim()).Host,
        Url = _url.Text.Trim(),
        Group = _group.Text.Trim(),
        LogoUrl = _logo.Text.Trim(),
        IsRadio = _radio.Checked,
    };

    private void Accept()
    {
        if (!M3uParser.IsStreamAddress(_url.Text.Trim()))
        {
            MessageBox.Show(this, "Enter a full http, https, rtsp or rtmp address.", "HomeTuner",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            _url.Focus();
            return;
        }
        DialogResult = DialogResult.OK;
    }
}
