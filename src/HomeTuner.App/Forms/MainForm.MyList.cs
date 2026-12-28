using HomeTuner.Core.Models;
using HomeTuner.Core.Playlists;
using HomeTuner.Core.Xtream;

namespace HomeTuner.App.Forms;

/// <summary>The My List tab: the user's own channels and stations.</summary>
internal sealed partial class MainForm
{
    private readonly Button _addEntry = Button("Add...");
    private readonly Button _editEntry = Button("Edit...");
    private readonly Button _removeEntry = Button("Remove");
    private readonly Button _import = Button("Import file...");

    private MyList? _myList;

    private string MyListPath => Path.Combine(_dataFolder, "mylist.m3u");

    private IEnumerable<Channel> MyChannels => _myList?.Items ?? [];

    private void LoadMyList()
    {
        try
        {
            _myList = new MyList(MyListPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Left null so that an unreadable file is never overwritten with an empty list.
            _status.Text = "My List could not be read: " + ex.Message;
        }
    }

    private void WireMyList()
    {
        _addEntry.Click += (_, _) => AddEntry();
        _editEntry.Click += (_, _) => EditEntry();
        _removeEntry.Click += (_, _) => RemoveEntry();
        _import.Click += (_, _) => ImportFile();
    }

    private void AddEntry()
    {
        if (_myList is null) return;
        using var form = new ChannelForm();
        if (form.ShowDialog(this) != DialogResult.OK) return;
        AddToMyList(form.Result);
    }

    private void AddToMyList(Channel channel)
    {
        if (_myList is null) return;
        if (!_myList.Add(channel))
        {
            _status.Text = "That address is already on My List.";
            return;
        }
        MyListChanged($"Added {channel.Name} to My List.");
    }

    private void EditEntry()
    {
        if (_myList is null || _mode != Mode.MyList || SelectedChannel is not { } channel) return;
        if (XtreamAddress.IsReference(channel.Url))
        {
            _status.Text = "Account channels cannot be edited.";
            return;
        }
        using var form = new ChannelForm(channel);
        if (form.ShowDialog(this) != DialogResult.OK) return;
        if (_myList.Replace(channel.Url, form.Result)) MyListChanged($"Saved {form.Result.Name}.");
        else _status.Text = "Another entry already uses that address.";
    }

    private void RemoveEntry()
    {
        if (_myList is null || _mode != Mode.MyList || SelectedChannel is not { } channel) return;
        if (MessageBox.Show(this, $"Remove '{channel.Name}' from My List?", "My List",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        _myList.Remove(channel.Url);
        MyListChanged($"Removed {channel.Name}.");
    }

    private void ImportFile()
    {
        if (_myList is null) return;
        using var dialog = new OpenFileDialog { Filter = "Playlists|*.m3u;*.m3u8|All files|*.*" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var added = _myList.Import(dialog.FileName);
            MyListChanged($"Imported {added} new entries.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _status.Text = "Could not import: " + ex.Message;
        }
    }

    private void MyListChanged(string message)
    {
        try
        {
            _myList!.Save();
            _status.Text = message;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _status.Text = "Could not save My List: " + ex.Message;
        }
        // Being on the list changes how a channel is trusted elsewhere.
        _tv = ApplyTrust(_tv);
        _stations = ApplyTrust(_stations);
        ShowList();
    }
}
