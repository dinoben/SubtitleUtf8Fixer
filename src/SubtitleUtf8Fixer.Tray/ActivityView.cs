using System.Diagnostics;
using SubtitleUtf8Fixer.Core;

namespace SubtitleUtf8Fixer.Tray;

/// <summary>Recent results from the service: files fixed and files that need attention.</summary>
internal sealed class ActivityView : UserControl
{
    private readonly ListView _list = new()
    {
        View = View.Details,
        FullRowSelect = true,
    };
    private readonly ColumnHeader _fileColumn = new() { Text = "File", Width = 400 };
    private readonly Label _empty = new()
    {
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter,
        Text = "Nothing yet. Subtitle files show up here as soon as they are fixed.",
        Visible = false,
    };
    private readonly Button _reveal;
    private long _lastId;
    private bool _busy;

    public ActivityView()
    {
        _list.Columns.Add("Time", 115);
        _list.Columns.Add("Result", 105);
        _list.Columns.Add("Lang", 50);
        _list.Columns.Add(_fileColumn);
        _list.Columns.Add("Details", 170);
        Ui.FillColumn(_list, _fileColumn);

        _reveal = Ui.Button("Show in Explorer", (_, _) => RevealSelected());
        _reveal.Enabled = false;
        _reveal.Margin = new Padding(0, 4, 0, 4);
        var hint = Ui.Text("Only files that were fixed or need attention are listed (last 500). Double-click a row to show the file.", wrap: false);
        hint.Anchor = AnchorStyles.Left;
        hint.Margin = new Padding(10, 0, 0, 0);

        var listHost = new Panel { Margin = new Padding(0) };
        listHost.Controls.Add(_list);
        listHost.Controls.Add(_empty);
        _list.Dock = DockStyle.Fill;
        Controls.Add(Ui.Stack(0, listHost, Ui.Bar([_reveal, hint], [])));

        _list.DoubleClick += (_, _) => RevealSelected();
        _list.SelectedIndexChanged += (_, _) => _reveal.Enabled = _list.SelectedItems.Count > 0;
    }

    /// <summary>Fetches entries the list doesn't have yet. A restarted service starts its ids over.</summary>
    public async Task RefreshAsync(ServiceStatus? status)
    {
        if (_busy || status is null) return;
        if (status.LastActivityId < _lastId) { _list.Items.Clear(); _lastId = 0; }
        if (status.LastActivityId == _lastId && _list.Items.Count > 0) { UpdateEmpty(); return; }
        _busy = true;
        try
        {
            var response = await PipeClient.SendAsync(new PipeRequest { Command = PipeCommand.GetActivity, SinceId = _lastId }, 1000);
            if (response.Activity is { } entries) Add(entries);
        }
        catch { /* service unreachable: keep what we have */ }
        finally { _busy = false; }
        UpdateEmpty();
    }

    public void Add(IEnumerable<ActivityEntry> entries)
    {
        _list.BeginUpdate();
        foreach (var e in entries)
        {
            _lastId = Math.Max(_lastId, e.Id);
            _list.Items.Insert(0, ToRow(e));
        }
        while (_list.Items.Count > 500) _list.Items.RemoveAt(_list.Items.Count - 1);
        _list.EndUpdate();
        UpdateEmpty();
    }

    private void UpdateEmpty()
    {
        _empty.Visible = _list.Items.Count == 0;
        if (_empty.Visible) _empty.BringToFront();
    }

    private static ListViewItem ToRow(ActivityEntry e)
    {
        var (result, color) = e.Action switch
        {
            ProcessAction.Created => ("Fixed", Color.DarkGreen),
            ProcessAction.Skipped => ("Needs attention", Color.DarkOrange),
            ProcessAction.Failed => ("Failed", Color.Firebrick),
            _ => (e.Action.ToString(), SystemColors.ControlText),
        };
        string file = e.Action == ProcessAction.Created && e.OutputPath is not null
            ? $"{Path.GetFileName(e.OutputPath)}   ({Path.GetDirectoryName(e.OutputPath)})"
            : e.SourcePath;
        string details = e.Action == ProcessAction.Created ? $"from {e.SourceEncoding}" : e.Reason ?? "";
        return new ListViewItem([e.TimeUtc.ToLocalTime().ToString("dd/MM HH:mm:ss"), result, e.Language ?? "", file, details])
        {
            ForeColor = color,
            Tag = e.OutputPath ?? e.SourcePath,
            ToolTipText = file,
        };
    }

    private void RevealSelected()
    {
        if (_list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not string path) return;
        if (File.Exists(path))
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
        else
            TrayContext.OpenFolder(Path.GetDirectoryName(path) ?? "");
    }
}
