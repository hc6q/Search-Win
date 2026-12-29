using System.Drawing.Drawing2D;
using Microsoft.Web.WebView2.Core;

namespace Search;

// Independent GDI+ material inspired by Lumen's page mirror. Retain only a
// coarse colour field. Never capture the desktop, private tabs or other panes.
static class Glass
{
    public static Color Mix(Color a, Color b, double t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    public static void Lens(Graphics g, Rectangle box, float radius, Color tint, bool dark)
    {
        if (box.Width < 4 || box.Height < 4) return;
        var r = new RectangleF(box.X + .5f, box.Y + .5f, box.Width - 1, box.Height - 1);
        using var path = Surface.Round(r, radius);
        using var fill = new LinearGradientBrush(r, Color.White, tint, 90f);
        fill.InterpolationColors = new ColorBlend
        {
            Positions = [0, .09f, .54f, .88f, 1],
            Colors = [Mix(tint, Color.White, dark ? .13 : .55), Mix(tint, Color.White, dark ? .045 : .27), tint, Mix(tint, Color.Black, .045), Mix(tint, Color.White, .18)]
        };
        fill.WrapMode = WrapMode.TileFlipXY;
        g.FillPath(fill, path);
        using var rim = new LinearGradientBrush(r, Color.FromArgb(dark ? 80 : 160, Color.White), Color.FromArgb(26, Color.Black), 90f);
        rim.WrapMode = WrapMode.TileFlipXY;
        using var edge = new Pen(rim, 1);
        g.DrawPath(edge, path);
    }

    public static Color[] Reduce(byte[] jpeg)
    {
        using var stream = new MemoryStream(jpeg);
        using var image = Image.FromStream(stream);
        using var tiny = new Bitmap(12, 12);
        using (var g = Graphics.FromImage(tiny))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.DrawImage(image, 0, 0, 12, 12);
        }
        return Enumerable.Range(0, 144).Select(i => tiny.GetPixel(i % 12, i / 12)).ToArray();
    }
}

partial class Browser
{
    bool Frost => data.LiquidGlass && !SystemInformation.HighContrast;
    readonly HashSet<(Live, int)> pendingGlass = [];
    async void SampleGlass(Live l)
    {
        if (!Frost || current.Private || l.Loading || l.Palette != null || l.Core is not { } c || !Address.Web(c.Source)) return;
        if (!pendingGlass.Add((l, l.Navigation))) return;
        var epoch = l.Navigation;
        try
        {
            await Task.Delay(320);
            if (IsDisposed || l != active || epoch != l.Navigation || !Frost || !l.View.Visible) return;
            using var buffer = new MemoryStream();
            await c.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, buffer);
            var field = await Task.Run(() => Glass.Reduce(buffer.ToArray()));
            if (IsDisposed || l != active || epoch != l.Navigation || !Frost) return;
            l.Palette = field;
            UpdateGlass();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException or OutOfMemoryException or NotSupportedException) { }
        finally { pendingGlass.Remove((l, epoch)); }
    }
    void UpdateGlass()
    {
        var field = Frost && !current.Private ? active?.Palette : null;
        if (tabs.Field != field || tabs.GlassEnabled != Frost)
        {
            tabs.Field = field; tabs.GlassEnabled = Frost; tabs.Invalidate();
        }
        if (Frost && field == null && active is { } l) SampleGlass(l);
    }
    void ChangeLook(Action change)
    {
        change(); Program.Dirty = true;
        foreach (var window in Program.Open.ToArray()) { window.Theme(); window.LayoutFrame(); }
    }
}

partial class TabStrip
{
    public bool GlassEnabled;
    public Color[]? Field;
    Bitmap? cachedField;
    (Size, Color[]?, bool, bool, Color, int) cacheKey;
    void Backdrop(Graphics g)
    {
        if (Width < 2 || Height < 2) return;
        var key = (ClientSize, Field, vertical, RightColumn, BackColor, DeviceDpi);
        if (cachedField == null || cacheKey != key)
        {
            cachedField?.Dispose();
            cachedField = new Bitmap(Width, Height);
            using var surface = Graphics.FromImage(cachedField);
            PaintField(surface);
            cacheKey = key;
        }
        g.DrawImageUnscaled(cachedField, 0, 0);
    }
    void PaintField(Graphics g)
    {
        if (Width < 2 || Height < 2) return;
        var ice = Dark ? Color.FromArgb(55, 68, 91) : Color.FromArgb(183, 207, 241);
        Color Sample(int i)
        {
            if (i == 0 || i == 11) return BackColor;
            var baseTone = Glass.Mix(BackColor, ice, .21);
            if (Field == null) return Glass.Mix(baseTone, BackColor, i / 14d);
            int index = vertical ? 12 * i + (RightColumn ? 11 : 0) : i;
            var edge = Field[index]; var inside = Field[index + (vertical ? (RightColumn ? -2 : 2) : 24)];
            return Glass.Mix(baseTone, Glass.Mix(edge, inside, .36), .16);
        }
        using var blur = new LinearGradientBrush(ClientRectangle, BackColor, ice, vertical ? 90f : 0f);
        blur.InterpolationColors = new ColorBlend { Colors = Enumerable.Range(0, 12).Select(Sample).ToArray(), Positions = Enumerable.Range(0, 12).Select(i => i / 11f).ToArray() };
        g.FillRectangle(blur, ClientRectangle);
        // Mirror narrow bands of the softened page edge with a curved falloff.
        if (Field == null || !vertical) return;
        for (int x = 0; x < U(12); x++)
        {
            float t = 1 - x / (float)U(12);
            int col = (int)(4 * t * t);
            int y = (int)(U(9) * t * t);
            for (int j = 0; j < 11; j++)
            {
                int start = j * Height / 11 - y, end = (j + 1) * Height / 11 - y;
                using var b = new LinearGradientBrush(new Rectangle(0, start, 1, Math.Max(1, end - start)), Color.FromArgb((int)(34 * t), Field[j * 12 + (RightColumn ? 11 - col : col)]), Color.FromArgb((int)(34 * t), Field[(j + 1) * 12 + (RightColumn ? 11 - col : col)]), 90f);
                g.FillRectangle(b, RightColumn ? x : Width - 1 - x, start, 1, end - start);
            }
        }
    }
}
