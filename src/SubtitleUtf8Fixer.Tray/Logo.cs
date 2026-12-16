using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace SubtitleUtf8Fixer.Tray;

internal enum LogoState { Ok, Paused, Attention, Unreachable }

/// <summary>
/// The app logo: a navy "screen" with a white globe (languages) and two amber subtitle lines, and a round
/// status badge in the corner (green ✓ OK, grey ❚❚ paused, orange ! attention, red × service down).
/// Drawn in code on a 64-unit grid so every size (16 px tray to 256 px) stays sharp.
/// </summary>
internal static class Logo
{
    private static readonly int[] IcoSizes = [16, 20, 24, 32, 40, 48, 64, 256];

    private static readonly Color Screen = Color.FromArgb(30, 43, 74);
    private static readonly Color ScreenEdge = Color.FromArgb(58, 76, 120);
    private static readonly Color Caption = Color.FromArgb(255, 200, 61);

    public static Color BadgeColor(LogoState state) => state switch
    {
        LogoState.Ok => Color.FromArgb(46, 160, 67),
        LogoState.Paused => Color.FromArgb(128, 134, 145),
        LogoState.Attention => Color.FromArgb(245, 124, 0),
        _ => Color.FromArgb(211, 47, 47),
    };

    private static readonly Dictionary<LogoState, Icon> Cache = [];

    /// <summary>Multi-resolution icon; Windows picks the right size for the tray and DPI.</summary>
    public static Icon Icon(LogoState state)
    {
        lock (Cache)
        {
            if (!Cache.TryGetValue(state, out var icon))
            {
                using var ms = new MemoryStream(BuildIco(state));
                Cache[state] = icon = new Icon(ms);
            }
            return icon;
        }
    }

    public static Bitmap Render(int size, LogoState state)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        float u = size / 64f;              // one design unit in pixels
        bool small = size <= 20;

        // Screen
        using (var screen = RoundedRect(new RectangleF(2 * u, 5 * u, 60 * u, 52 * u), 11 * u))
        {
            using var fill = new SolidBrush(Screen);
            g.FillPath(fill, screen);
            // Lighter outline keeps the navy tile visible on a dark taskbar, even at 16 px.
            using var edge = new Pen(ScreenEdge, Math.Max(1f, 1.5f * u));
            g.DrawPath(edge, screen);
        }

        // Globe (the usual sign for "languages"), centred left of the badge
        {
            float cx = 32 * u, cy = 21.5f * u, gr = 13.5f * u;
            float stroke = MathF.Max(2.8f * u, small ? 1.3f : 1f);
            using var pen = new Pen(Color.White, stroke);
            g.DrawEllipse(pen, cx - gr, cy - gr, 2 * gr, 2 * gr);              // outline
            g.DrawEllipse(pen, cx - gr * 0.42f, cy - gr, gr * 0.84f, 2 * gr);  // meridian
            g.DrawLine(pen, cx - gr, cy, cx + gr, cy);                       // equator
            if (!small)
            {
                float half = gr * 0.82f;                                    // parallels
                g.DrawLine(pen, cx - half, cy - gr * 0.55f, cx + half, cy - gr * 0.55f);
                g.DrawLine(pen, cx - half, cy + gr * 0.55f, cx + half, cy + gr * 0.55f);
            }
        }

        // Two subtitle lines (thicker at tiny sizes so they don't vanish)
        // Snapped to whole pixels so they stay crisp instead of smearing over two pixel rows.
        float thick = MathF.Max(MathF.Round(5.5f * u), small ? 2f : 1f);
        float Snap(float y) => MathF.Round(y - thick / 2) + thick / 2;
        using (var bar = new Pen(Caption, thick) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            float y1 = Snap(41 * u), y2 = Snap(MathF.Max(50 * u, y1 + thick + (small ? 1 : 1.5f * u)));
            g.DrawLine(bar, 12 * u, y1, 42 * u, y1);
            g.DrawLine(bar, 17 * u, y2, 36 * u, y2);
        }

        // Status badge (kept inside the canvas so it is never clipped)
        var c = new PointF(49.5f * u, 49.5f * u);
        float ring = 13.5f * u, r = 11f * u;
        using (var ringBrush = new SolidBrush(Color.White))
            g.FillEllipse(ringBrush, c.X - ring, c.Y - ring, ring * 2, ring * 2);
        using (var badge = new SolidBrush(BadgeColor(state)))
            g.FillEllipse(badge, c.X - r, c.Y - r, r * 2, r * 2);
        if (size >= 24) DrawBadgeGlyph(g, state, c, u);

        return bmp;
    }

    private static void DrawBadgeGlyph(Graphics g, LogoState state, PointF c, float u)
    {
        using var pen = new Pen(Color.White, 3.2f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        switch (state)
        {
            case LogoState.Ok:
                g.DrawLines(pen, [new PointF(c.X - 5.5f * u, c.Y + 0.2f * u), new PointF(c.X - 1.5f * u, c.Y + 4.2f * u), new PointF(c.X + 5.5f * u, c.Y - 4f * u)]);
                break;
            case LogoState.Paused:
                g.DrawLine(pen, c.X - 3f * u, c.Y - 5f * u, c.X - 3f * u, c.Y + 5f * u);
                g.DrawLine(pen, c.X + 3f * u, c.Y - 5f * u, c.X + 3f * u, c.Y + 5f * u);
                break;
            case LogoState.Attention:
                g.DrawLine(pen, c.X, c.Y - 6f * u, c.X, c.Y + 1.2f * u);
                g.FillEllipse(Brushes.White, c.X - 1.9f * u, c.Y + 3.6f * u, 3.8f * u, 3.8f * u);
                break;
            default:
                g.DrawLine(pen, c.X - 4.5f * u, c.Y - 4.5f * u, c.X + 4.5f * u, c.Y + 4.5f * u);
                g.DrawLine(pen, c.X + 4.5f * u, c.Y - 4.5f * u, c.X - 4.5f * u, c.Y + 4.5f * u);
                break;
        }
    }

    private static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        float d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(rect.X, rect.Y, d, d, 180, 90);
        p.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        p.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        p.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>An .ico file with PNG frames for every standard size.</summary>
    public static byte[] BuildIco(LogoState state)
    {
        var frames = IcoSizes.Select(s =>
        {
            using var bmp = Render(s, state);
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            return (Size: s, Data: ms.ToArray());
        }).ToList();

        using var output = new MemoryStream();
        using var w = new BinaryWriter(output);
        w.Write((short)0); w.Write((short)1); w.Write((short)frames.Count);
        int offset = 6 + 16 * frames.Count;
        foreach (var (s, data) in frames)
        {
            w.Write((byte)(s >= 256 ? 0 : s)); w.Write((byte)(s >= 256 ? 0 : s));
            w.Write((byte)0); w.Write((byte)0);
            w.Write((short)1); w.Write((short)32);
            w.Write(data.Length); w.Write(offset);
            offset += data.Length;
        }
        foreach (var (_, data) in frames) w.Write(data);
        w.Flush();
        return output.ToArray();
    }

    /// <summary>Writes app.ico and a preview sheet (all states and sizes on light and dark backgrounds).</summary>
    public static void Export(string dir)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, "app.ico"), BuildIco(LogoState.Ok));
        using (var big = Render(256, LogoState.Ok)) big.Save(Path.Combine(dir, "logo.png"), ImageFormat.Png);

        int[] sizes = [16, 24, 32, 48, 96, 256];
        var states = Enum.GetValues<LogoState>();
        int cell = 272, labelW = 150, w = labelW + sizes.Length * cell, rowH = cell;
        using var sheet = new Bitmap(w, rowH * states.Length * 2 + 40);
        using var g = Graphics.FromImage(sheet);
        g.Clear(Color.White);
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        using var font = new Font("Segoe UI", 14);
        using var small = new Font("Segoe UI", 10);
        for (int i = 0; i < sizes.Length; i++)
            g.DrawString($"{sizes[i]} px", small, Brushes.Gray, labelW + i * cell + 8, 10);
        int y = 40;
        foreach (var dark in new[] { false, true })
            foreach (var state in states)
            {
                using (var bg = new SolidBrush(dark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(243, 243, 243)))
                    g.FillRectangle(bg, 0, y, w, rowH);
                g.DrawString($"{state}\n{(dark ? "dark" : "light")} taskbar", font, dark ? Brushes.White : Brushes.Black, 10, y + rowH / 2 - 24);
                for (int i = 0; i < sizes.Length; i++)
                {
                    using var bmp = Render(sizes[i], state);
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    int x = labelW + i * cell + (cell - sizes[i]) / 2;
                    g.DrawImage(bmp, x, y + (rowH - sizes[i]) / 2, sizes[i], sizes[i]);
                }
                y += rowH;
            }
        sheet.Save(Path.Combine(dir, "logo-preview.png"), ImageFormat.Png);

        // Tray-size close-up: 16/24/32 px scaled 8x so the pixels can be judged.
        using var zoom = new Bitmap(3 * 8 * 32 + 80, states.Length * (8 * 32 + 20) + 20);
        using var gz = Graphics.FromImage(zoom);
        gz.Clear(Color.FromArgb(32, 32, 32));
        gz.InterpolationMode = InterpolationMode.NearestNeighbor;
        gz.PixelOffsetMode = PixelOffsetMode.Half;
        int zy = 20;
        foreach (var state in states)
        {
            int zx = 20;
            foreach (var s in new[] { 16, 24, 32 })
            {
                using var bmp = Render(s, state);
                gz.DrawImage(bmp, zx, zy, s * 8, s * 8);
                zx += 8 * 32 + 20;
            }
            zy += 8 * 32 + 20;
        }
        zoom.Save(Path.Combine(dir, "logo-tray-zoom.png"), ImageFormat.Png);
    }
}
