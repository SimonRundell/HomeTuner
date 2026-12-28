using System.Security.Cryptography;
using HomeTuner.Core.Models;
using HomeTuner.Core.Scheduling;
using HomeTuner.Core.Storage;
using HomeTuner.Core.Xtream;

namespace HomeTuner.App.Forms;

/// <summary>Xtream accounts: their channels, guides and real addresses.</summary>
internal sealed partial class MainForm
{
    private List<XtreamAccount> _accounts = [];
    private List<Channel> _listChannels = [], _accountChannels = [];
    private XtreamClient? _xtream;
    private int _accountGeneration;

    private string AccountsPath => Path.Combine(_dataFolder, "accounts.dat");

    private void SetUpAccounts()
    {
        _xtream = new XtreamClient(_http);
        _accounts = AccountStore.Load(AccountsPath, out var problem);
        if (problem is not null) _status.Text = problem;
    }

    private void ComposeTv() => _tv = ApplyTrust(_accountChannels.Concat(_listChannels));

    private async Task LoadAccountsAsync()
    {
        var generation = ++_accountGeneration;
        var channels = new List<Channel>();
        var warnings = new List<string>();
        foreach (var account in _accounts.ToList())
        {
            try
            {
                channels.AddRange(await _xtream!.LiveChannelsAsync(account));
            }
            catch (XtreamException ex)
            {
                warnings.Add($"{account.Name}: {ex.Message}");
            }
        }
        if (generation != _accountGeneration || _closing) return;
        _accountChannels = channels;
        ComposeTv();
        ShowList();
        if (warnings.Count > 0) _status.Text = string.Join("; ", warnings);
        else if (_accounts.Count > 0) _status.Text = $"{_tv.Count} channels loaded.";
    }

    private async Task ShowAccountsAsync()
    {
        using var form = new AccountsForm(_accounts, _xtream!, SaveAccounts);
        form.ShowDialog(this);
        if (!form.Changed) return;
        await LoadAccountsAsync();
        await LoadGuideAsync(GuideRefresh);
    }

    private void SaveAccounts()
    {
        try
        {
            AccountStore.Save(AccountsPath, _accounts);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            MessageBox.Show(this, "The account could not be saved: " + ex.Message, "HomeTuner");
        }
    }

    private XtreamAccount? AccountOf(Channel channel, out string streamId) =>
        XtreamAddress.TryParse(channel.Url, out var accountId, out streamId)
            ? _accounts.FirstOrDefault(a => a.Id == accountId)
            : null;

    /// <summary>Gives a channel its real address, or null if its account has gone.</summary>
    private Channel? Resolve(Channel channel)
    {
        if (!XtreamAddress.IsReference(channel.Url)) return channel;
        if (AccountOf(channel, out var streamId) is { } account)
            return channel with { Url = XtreamAddress.StreamUrl(account, streamId) };
        _status.Text = $"The account for {channel.Name} has been removed.";
        return null;
    }

    private IEnumerable<GuideSource> AccountGuides() => _accounts.Select(a => new GuideSource
    {
        Name = "xtream:" + a.Id, Label = a.Name, Url = XtreamAddress.ApiUrl(a, "xmltv.php"), Private = true,
    });

    private string? ConnectionWarning(ScheduledRecording item) =>
        AccountOf(item.Channel, out _) is { MaxConnections: 1 } account
            ? $"{account.Name} allows one connection at a time. Watching or recording anything else on it "
              + "during this recording may cut one of them off."
            : null;
}
