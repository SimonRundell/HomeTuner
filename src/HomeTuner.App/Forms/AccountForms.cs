using HomeTuner.Core.Xtream;

namespace HomeTuner.App.Forms;

/// <summary>Lists, adds and removes Xtream accounts.</summary>
internal sealed class AccountsForm : Form
{
    private readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly List<XtreamAccount> _accounts;

    private sealed record Item(XtreamAccount Account)
    {
        public override string ToString() => $"{Account.Name}  ({Account.Server})";
    }

    /// <summary>True if an account was added or removed.</summary>
    public bool Changed { get; private set; }

    /// <param name="accounts">Accounts to edit in place.</param>
    /// <param name="client">Used to check a new login.</param>
    /// <param name="save">Stores the accounts.</param>
    public AccountsForm(List<XtreamAccount> accounts, XtreamClient client, Action save)
    {
        _accounts = accounts;
        Text = "Accounts";
        Icon = AppIcon.Window;
        Size = new Size(520, 320);
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;

        var add = new Button { Text = "Add account...", AutoSize = true };
        add.Click += (_, _) =>
        {
            using var form = new AddAccountForm(client);
            if (form.ShowDialog(this) != DialogResult.OK) return;
            _accounts.Add(form.Result);
            Changed = true;
            save();
            Fill();
        };
        var remove = new Button { Text = "Remove", AutoSize = true };
        remove.Click += (_, _) =>
        {
            if (_list.SelectedItem is not Item item) return;
            if (MessageBox.Show(this, $"Remove the account '{item.Account.Name}'?", "Accounts",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _accounts.Remove(item.Account);
            Changed = true;
            save();
            Fill();
        };
        var close = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.Cancel };
        CancelButton = close;
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
        buttons.Controls.AddRange([add, remove, close]);
        Controls.Add(_list);
        Controls.Add(buttons);
        Fill();
    }

    private void Fill()
    {
        _list.Items.Clear();
        _list.Items.AddRange([.. _accounts.Select(a => new Item(a))]);
    }
}

/// <summary>Asks for a login and checks it with the server.</summary>
internal sealed class AddAccountForm : Form
{
    private readonly TextBox _name = new() { Width = 300, PlaceholderText = "Anything you like" };
    private readonly TextBox _server = new() { Width = 300, PlaceholderText = "http://server:port" };
    private readonly TextBox _user = new() { Width = 300 };
    private readonly TextBox _password = new() { Width = 300, UseSystemPasswordChar = true };
    private readonly Button _ok = new() { Text = "Check and save", AutoSize = true };
    private readonly XtreamClient _client;

    /// <summary>The checked account. Valid once the dialog has returned OK.</summary>
    public XtreamAccount Result { get; } = new();

    public AddAccountForm(XtreamClient client)
    {
        _client = client;
        Text = "Add account";
        Icon = AppIcon.Window;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;

        _ok.Click += async (_, _) => await CheckAsync();
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        AcceptButton = _ok;
        CancelButton = cancel;
        var buttons = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right };
        buttons.Controls.AddRange([_ok, cancel]);

        var fields = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(10) };
        (string, Control)[] rows = [("Name", _name), ("Server address", _server), ("User name", _user), ("Password", _password)];
        foreach (var (label, box) in rows)
        {
            fields.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left });
            fields.Controls.Add(box);
        }
        fields.Controls.Add(new Label
        {
            Text = "Only use a provider that is licensed to carry its channels.", AutoSize = true,
        }, 1, rows.Length);
        fields.Controls.Add(buttons, 1, rows.Length + 1);
        Controls.Add(fields);
    }

    private async Task CheckAsync()
    {
        var server = XtreamAddress.NormaliseServer(_server.Text);
        if (server is null || _user.Text.Trim().Length == 0 || _password.Text.Length == 0)
        {
            Say("Enter the server address, user name and password.");
            return;
        }
        if (server.StartsWith("http:") && MessageBox.Show(this,
                "This server uses plain http, so your user name and password cross the network unencrypted.\n\nCarry on?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

        Result.Server = server;
        Result.UserName = _user.Text.Trim();
        Result.Password = _password.Text;
        Result.Name = _name.Text.Trim().Length > 0 ? _name.Text.Trim() : new Uri(server).Host;
        _ok.Enabled = false;
        try
        {
            var login = await _client.LoginAsync(Result);
            if (IsDisposed || !Visible) return;
            Result.MaxConnections = login.MaxConnections;
            var expiry = login.ExpiresUtc is { } date ? $"\nExpires {date.ToLocalTime():d MMMM yyyy}." : "";
            var limit = login.MaxConnections > 0 ? $"\nConnections allowed at once: {login.MaxConnections}." : "";
            Say($"Logged in.{expiry}{limit}");
            DialogResult = DialogResult.OK;
        }
        catch (XtreamException ex)
        {
            if (!IsDisposed && Visible) Say(ex.Message);
        }
        finally
        {
            _ok.Enabled = true;
        }
    }

    private void Say(string text) => MessageBox.Show(this, text, "Add account", MessageBoxButtons.OK, MessageBoxIcon.Information);
}
