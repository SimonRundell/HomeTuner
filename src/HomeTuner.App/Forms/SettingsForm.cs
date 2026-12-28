using HomeTuner.Core.Storage;

namespace HomeTuner.App.Forms;

/// <summary>Edits .config.json.</summary>
internal sealed class SettingsForm : Form
{
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        RowHeadersWidth = 30,
    };
    private readonly TextBox _folder = new() { Width = 420, PlaceholderText = "Videos\\HomeTuner" };
    private readonly TextBox _country = new() { Width = 60, MaxLength = 2 };
    private readonly NumericUpDown _hours = new() { Width = 80, Minimum = 1, Maximum = 720 };

    /// <summary>Set when the user asked to forget trusted and blocked hosts.</summary>
    public bool ClearHostChoices { get; private set; }

    public SettingsForm(AppConfig config)
    {
        Text = "Settings";
        Icon = AppIcon.Window;
        Size = new Size(760, 460);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;

        _grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "On", FillWeight = 8 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Name", FillWeight = 20 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Address or file", FillWeight = 52 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Groups", ToolTipText = "Comma separated. Empty keeps all.", FillWeight = 20 });
        foreach (var p in config.Playlists)
            _grid.Rows[_grid.Rows.Add(p.Enabled, p.Name, p.Url, string.Join(", ", p.Groups))].Tag = p;
        _grid.DefaultValuesNeeded += (_, e) => e.Row.Cells[0].Value = true;

        _folder.Text = config.RecordingFolder;
        _country.Text = config.RadioCountryCode;
        _hours.Value = Math.Clamp(config.RefreshHours, 1, 720);

        var addFile = Button("Add playlist file...", (_, _) =>
        {
            using var dialog = new OpenFileDialog { Filter = "Playlists|*.m3u;*.m3u8|All files|*.*" };
            if (dialog.ShowDialog(this) == DialogResult.OK)
                _grid.Rows.Add(true, Path.GetFileNameWithoutExtension(dialog.FileName), dialog.FileName, "");
        });
        var browse = Button("Browse...", (_, _) =>
        {
            using var dialog = new FolderBrowserDialog();
            if (dialog.ShowDialog(this) == DialogResult.OK) _folder.Text = dialog.SelectedPath;
        });
        var clear = Button("Forget my trusted and blocked hosts", (s, _) =>
        {
            ClearHostChoices = true;
            ((Button)s!).Enabled = false;
        });
        var ok = new Button { Text = "Save", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        AcceptButton = ok;
        CancelButton = cancel;

        var fields = new TableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 2, Padding = new Padding(6) };
        fields.Controls.Add(Label("Recordings folder"), 0, 0);
        fields.Controls.Add(Row(_folder, browse), 1, 0);
        fields.Controls.Add(Label("Radio country code"), 0, 1);
        fields.Controls.Add(_country, 1, 1);
        fields.Controls.Add(Label("Refresh playlists (hours)"), 0, 2);
        fields.Controls.Add(_hours, 1, 2);
        fields.Controls.Add(Row(addFile, clear), 1, 3);

        var buttons = Row(cancel, ok);
        buttons.Dock = DockStyle.Bottom;
        buttons.FlowDirection = FlowDirection.RightToLeft;

        Controls.Add(_grid);
        Controls.Add(fields);
        Controls.Add(buttons);
    }

    /// <summary>Copies the form contents into <paramref name="config"/>.</summary>
    public void ApplyTo(AppConfig config)
    {
        _grid.EndEdit();
        config.Playlists = _grid.Rows.Cast<DataGridViewRow>()
            .Where(r => !r.IsNewRow && Cell(r, 2).Length > 0)
            .Select(r => new PlaylistSource
            {
                // Language settings have no column, so carry them over.
                English = (r.Tag as PlaylistSource)?.English ?? false,
                EnglishGroups = (r.Tag as PlaylistSource)?.EnglishGroups ?? [],
                Enabled = r.Cells[0].Value is true,
                Name = Cell(r, 1),
                Url = Cell(r, 2).Trim('"'),
                Groups = Cell(r, 3).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
            }).ToList();
        config.RecordingFolder = _folder.Text.Trim();
        config.RadioCountryCode = _country.Text.Trim().ToUpperInvariant();
        config.RefreshHours = (int)_hours.Value;
    }

    private static string Cell(DataGridViewRow row, int i) => row.Cells[i].Value?.ToString()?.Trim() ?? "";

    private static Label Label(string text) => new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };

    private static Button Button(string text, EventHandler click)
    {
        var button = new Button { Text = text, AutoSize = true };
        button.Click += click;
        return button;
    }

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var panel = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        panel.Controls.AddRange(controls);
        return panel;
    }
}
