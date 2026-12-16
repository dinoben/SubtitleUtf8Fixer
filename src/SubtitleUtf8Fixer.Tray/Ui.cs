namespace SubtitleUtf8Fixer.Tray;

/// <summary>Small layout helpers. Everything auto-sizes, so nothing gets clipped at any DPI or font size.</summary>
internal static class Ui
{
    public static Button Button(string text, EventHandler? click = null)
    {
        var b = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(100, 0),
            Padding = new Padding(8, 3, 8, 3),
            Margin = new Padding(4, 4, 0, 4),
            UseVisualStyleBackColor = true,
        };
        if (click is not null) b.Click += click;
        return b;
    }

    /// <summary>A one-line bar: <paramref name="left"/> controls, flexible space, then <paramref name="right"/> controls.</summary>
    public static TableLayoutPanel Bar(Control[] left, Control[] right)
    {
        var bar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            RowCount = 1,
            ColumnCount = left.Length + 1 + right.Length,
            Margin = new Padding(0),
            Padding = new Padding(0, 4, 0, 0),
        };
        bar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        int col = 0;
        foreach (var c in left) { bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); bar.Controls.Add(c, col++, 0); }
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        col++;
        foreach (var c in right) { bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); bar.Controls.Add(c, col++, 0); }
        return bar;
    }

    /// <summary>Vertical stack: rows sized to content, except <paramref name="fillRow"/> which takes the rest.</summary>
    public static TableLayoutPanel Stack(int fillRow, params Control[] rows)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = rows.Length, Margin = new Padding(0) };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < rows.Length; i++)
        {
            t.RowStyles.Add(i == fillRow ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            rows[i].Dock = DockStyle.Fill;
            t.Controls.Add(rows[i], 0, i);
        }
        return t;
    }

    public static Label Text(string text, bool wrap = true) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = wrap ? new Size(900, 0) : Size.Empty,
        Margin = new Padding(0, 4, 0, 4),
    };

    /// <summary>Makes <paramref name="fill"/> take whatever width the other columns leave.</summary>
    public static void FillColumn(ListView list, ColumnHeader fill)
    {
        bool queued = false;
        void Resize()
        {
            queued = false;
            int others = list.Columns.Cast<ColumnHeader>().Where(c => c != fill).Sum(c => c.Width);
            // Leave room for a vertical scrollbar that may appear later, so no horizontal one shows up.
            int width = list.ClientSize.Width - others - SystemInformation.VerticalScrollBarWidth - 4;
            if (width > 80 && fill.Width != width) fill.Width = width;
        }
        void Queue()
        {
            // Run after the layout pass has settled, otherwise the size used can be stale.
            if (queued || !list.IsHandleCreated) return;
            queued = true;
            list.BeginInvoke(Resize);
        }
        list.ClientSizeChanged += (_, _) => Queue();
        list.HandleCreated += (_, _) => Queue();
    }
}
