using SubtitleUtf8Fixer.Core;

namespace SubtitleUtf8Fixer.Tray;

/// <summary>Watched folders: add, remove, tick on/off, then save through the service.</summary>
internal sealed class FoldersView : UserControl
{
    private readonly ListView _list = new()
    {
        View = View.Details,
        CheckBoxes = true,
        FullRowSelect = true,
        HeaderStyle = ColumnHeaderStyle.Nonclickable,
    };
    private readonly ColumnHeader _pathColumn = new() { Text = "Folder", Width = 400 };
    private const string HintText =
        "Subfolders are included. Untick a folder to stop watching it without removing it.\n" +
        "New subtitle files get a UTF-8 copy with a language code next to them; originals are never changed.";
    private readonly Label _hint = Ui.Text(HintText);
    private readonly Button _add, _remove, _save, _undo;
    private readonly Func<Task> _onSaved;

    private ServiceSettings? _settings;
    private ServiceStatus? _status;
    private bool _loading;

    public FoldersView(Func<Task> onSaved)
    {
        _onSaved = onSaved;
        _list.Columns.Add(_pathColumn);
        _list.Columns.Add("State", 130);
        Ui.FillColumn(_list, _pathColumn);

        _add = Ui.Button("Add folder…", (_, _) => AddFolder());
        _remove = Ui.Button("Remove", (_, _) => RemoveSelected());
        _save = Ui.Button("Save changes", async (_, _) => await SaveAsync());
        _undo = Ui.Button("Undo changes", async (_, _) => await LoadAsync());
        _add.Margin = new Padding(0, 4, 0, 4);

        Controls.Add(Ui.Stack(1, _hint, _list, Ui.Bar([_add, _remove], [_undo, _save])));

        _list.SelectedIndexChanged += (_, _) => UpdateButtons();
        // ItemChecked also fires while Windows is (re)inserting rows, e.g. when the tab is first shown,
        // and the item collection is incomplete at that moment. Look at it only once the event is done.
        _list.ItemChecked += (_, _) => { if (!_loading) QueueUpdateButtons(); };
        _list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSelected(); };
        UpdateButtons();
    }

    private bool _updateQueued;

    private void QueueUpdateButtons()
    {
        if (_updateQueued || !IsHandleCreated) return;
        _updateQueued = true;
        BeginInvoke(() => { _updateQueued = false; UpdateButtons(); });
    }

    /// <summary>Compared with the saved settings, not tracked through events: the list re-raises
    /// ItemChecked when its tab is first shown, which must not count as an edit.</summary>
    public bool HasUnsavedChanges
    {
        get
        {
            if (_settings is null) return false;
            var saved = _settings.Folders;
            if (_list.Items.Count != saved.Count) return true;
            for (int i = 0; i < saved.Count; i++)
            {
                var item = _list.Items[i];
                if (item is null) return false; // list is being rebuilt; nothing the user did
                if (!string.Equals(item.Text, saved[i].Path, StringComparison.OrdinalIgnoreCase) || item.Checked != saved[i].Enabled)
                    return true;
            }
            return false;
        }
    }

    public async Task LoadAsync()
    {
        try
        {
            var response = await PipeClient.SendAsync(new PipeRequest { Command = PipeCommand.GetSettings });
            Display(response.Settings ?? throw new InvalidOperationException(response.Error ?? "No settings returned."), _status);
        }
        catch (Exception ex)
        {
            _settings = null;
            _list.Items.Clear();
            _hint.Text = "Can't load the folder list: the service isn't reachable (" + ex.Message + ").";
            UpdateButtons();
        }
    }

    /// <summary>Fills the list directly (used by LoadAsync and by the screenshot demo).</summary>
    public void Display(ServiceSettings settings, ServiceStatus? status)
    {
        _settings = settings;
        _status = status;
        _hint.Text = HintText;
        _loading = true;
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var f in settings.Folders)
            _list.Items.Add(new ListViewItem([f.Path, StateText(f.Path, f.Enabled)]) { Checked = f.Enabled });
        _list.EndUpdate();
        _loading = false;
        UpdateButtons();
    }

    public void ApplyStatus(ServiceStatus? status)
    {
        _status = status;
        foreach (ListViewItem item in _list.Items)
            item.SubItems[1].Text = StateText(item.Text, item.Checked);
    }

    private string StateText(string path, bool enabled)
    {
        var s = _status?.Folders.FirstOrDefault(f => string.Equals(f.Path, path, StringComparison.OrdinalIgnoreCase));
        if (s is null)
            return _settings?.Folders.Any(f => string.Equals(f.Path, path, StringComparison.OrdinalIgnoreCase)) == true ? "" : "not saved yet";
        if (!s.Exists) return "missing";
        if (!enabled) return "off";
        return s.Watching ? "watching" : "starting…";
    }

    private void UpdateButtons()
    {
        bool up = _settings is not null;
        _add.Enabled = up;
        _remove.Enabled = up && _list.SelectedItems.Count > 0;
        bool dirty = HasUnsavedChanges;
        _save.Enabled = up && dirty;
        _undo.Enabled = up && dirty;
    }

    private void AddFolder()
    {
        using var dialog = new FolderBrowserDialog { Description = "Choose a folder to watch for subtitle files", UseDescriptionForTitle = true };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
        var path = Path.TrimEndingDirectorySeparator(dialog.SelectedPath);
        if (_list.Items.Cast<ListViewItem>().Any(i => string.Equals(i.Text, path, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(FindForm(), "That folder is already in the list.", "Subtitle UTF-8 Fixer", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        _loading = true;
        _list.Items.Add(new ListViewItem([path, "not saved yet"]) { Checked = true });
        _loading = false;
        UpdateButtons();
    }

    private void RemoveSelected()
    {
        if (_list.SelectedItems.Count == 0) return;
        foreach (ListViewItem item in _list.SelectedItems) _list.Items.Remove(item);
        UpdateButtons();
    }

    private async Task SaveAsync()
    {
        if (_settings is null) return;
        _settings.Folders = _list.Items.Cast<ListViewItem>()
            .Select(i => new WatchedFolder { Path = i.Text, Enabled = i.Checked })
            .ToList();
        _save.Enabled = false;
        try
        {
            var response = await PipeClient.SendAsync(new PipeRequest { Command = PipeCommand.SaveSettings, Settings = _settings });
            if (!response.Ok)
            {
                MessageBox.Show(FindForm(), response.Error, "Subtitle UTF-8 Fixer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                UpdateButtons();
                return;
            }
            Display(response.Settings ?? _settings, response.Status);
            await _onSaved();
        }
        catch (Exception ex)
        {
            MessageBox.Show(FindForm(), "Could not save: " + ex.Message, "Subtitle UTF-8 Fixer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            UpdateButtons();
        }
    }
}
