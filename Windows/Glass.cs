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
        using var tiny = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(tiny))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.DrawImage(image, 0, 0, 32, 32);
        }
        return Enumerable.Range(0, 1024).Select(i => tiny.GetPixel(i % 32, i / 32)).ToArray();
    }
}

partial class Browser
{
    bool Frost => data.LiquidGlass && !SystemInformation.HighContrast;
    readonly HashSet<(Live, int)> pendingGlass = [];
    async void SampleGlass(Live l, bool refresh = false)
    {
        if (!Frost || current.Private || l.Loading || (!refresh && l.Palette != null) || l.Core is not { } c || !Address.Web(c.Source)) return;
        if (!pendingGlass.Add((l, l.Navigation))) return;
        var epoch = l.Navigation; var prior = l.LastSample;
        try
        {
            await Task.Delay(refresh ? (int)Math.Clamp(700 - (Environment.TickCount64 - l.LastSample), 130, 700) : 240);
            if (IsDisposed || l != active || epoch != l.Navigation || !Frost || !l.View.Visible) return;
            using var buffer = new MemoryStream();
            await c.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, buffer);
            var field = await Task.Run(() => Glass.Reduce(buffer.ToArray()));
            if (IsDisposed || l != active || epoch != l.Navigation || !Frost) return;
            if (l.LastSample == prior) ApplyPalette(l, field);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException or OutOfMemoryException or NotSupportedException) { }
        finally { pendingGlass.Remove((l, epoch)); }
    }
    void UpdateGlass()
    {
        var field = Frost && !current.Private ? active?.Palette : null;
        if (tabs.Field != field || tabs.GlassEnabled != Frost)
        {
            address.Light = Frost ? field?[16] ?? Color.FromArgb(128, 164, 222) : null; address.Invalidate();
            foreach (var key in keysBar)
            {
                key.Reflection = field?[Math.Clamp((key.Left + key.Width / 2) * 32 / Math.Max(1, toolbar.Width), 0, 31)]; key.Invalidate();
            }
            if (field == null) tabs.EndFade();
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
    Bitmap? cachedField, priorField;
    long fadeStart;
    (Size, Color[]?, bool, bool, Color, int) cacheKey;
    public void EndFade() { priorField?.Dispose(); priorField = null; }
    void Backdrop(Graphics g)
    {
        if (Width < 2 || Height < 2) return;
        var key = (ClientSize, Field, vertical, RightColumn, BackColor, DeviceDpi);
        if (cachedField == null || cacheKey != key)
        {
            priorField?.Dispose(); priorField = null;
            if (Field != null && cachedField != null && cachedField.Size == ClientSize && Motion && cacheKey.Item2 != Field)
            {
                priorField = cachedField; fadeStart = Environment.TickCount64; pulse.Start();
            }
            else cachedField?.Dispose();
            cachedField = new Bitmap(Width, Height);
            using var surface = Graphics.FromImage(cachedField);
            PaintField(surface);
            cacheKey = key;
        }
        if (FindForm() is Browser b && b.PaintMaterial(this, g))
        {
            using var wash = new System.Drawing.Imaging.ImageAttributes();
            wash.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = Field == null ? .24f : .66f });
            g.DrawImage(cachedField, ClientRectangle, 0, 0, Width, Height, GraphicsUnit.Pixel, wash);
        }
        else g.DrawImageUnscaled(cachedField, 0, 0);
        if (priorField != null)
        {
            var t = Math.Clamp((Environment.TickCount64 - fadeStart) / 85f, 0, 1);
            using var fade = new System.Drawing.Imaging.ImageAttributes();
            fade.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = 1 - t * t * (3 - 2 * t) });
            g.DrawImage(priorField, ClientRectangle, 0, 0, Width, Height, GraphicsUnit.Pixel, fade);
            if (t < 1) pulse.Start();
        }
    }
    // Reflect the actual adjacent strip of page in two dimensions. Keep the
    // colour map small enough to rebuild on resize without processing a full frame.
    void PaintField(Graphics g)
    {
        int nx = vertical ? 40 : 96, ny = vertical ? 96 : 40;
        using var map = new Bitmap(nx, ny);
        Color Tap(int x, int y) => Field![Math.Clamp(y, 0, 31) * 32 + Math.Clamp(x, 0, 31)];
        Color At(double u, double v)
        {
            double x = 31 * u, y = 31 * v; int a = (int)x, b = (int)y;
            return Glass.Mix(Glass.Mix(Tap(a, b), Tap(a + 1, b), x - a), Glass.Mix(Tap(a, b + 1), Tap(a + 1, b + 1), x - a), y - b);
        }
        for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
            {
                double x = i / (nx - 1d), y = j / (ny - 1d);
                double across = vertical ? (RightColumn ? x : 1 - x) : 1 - y, along = vertical ? y : x;
                double edge = Math.Min(1, Math.Min(along, 1 - along) * 20);
                var wash = Glass.Mix(Color.FromArgb(119, 173, 244), Color.FromArgb(195, 157, 220), .5 + .5 * Math.Sin(8 * along + 3 * across));
                double depth = .33 * across + .08 * Math.Exp(-across * 22);
                var hue = Field == null ? wash : vertical ? At(RightColumn ? 1 - depth : depth, y) : At(x, depth);
                double lum = .299 * hue.R + .587 * hue.G + .114 * hue.B;
                int Channel(int n) => (int)Math.Clamp(lum + (n - lum) * 1.55, 0, 255);
                var vivid = Color.FromArgb(Channel(hue.R), Channel(hue.G), Channel(hue.B));
                var baseTone = Glass.Mix(BackColor, wash, .12 * edge);
                double amount = (Field == null ? .08 : .27) * edge * (1 - .48 * across);
                map.SetPixel(i, j, Glass.Mix(baseTone, vivid, amount));
            }
        using var attr = new System.Drawing.Imaging.ImageAttributes();
        attr.SetWrapMode(WrapMode.TileFlipXY);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(map, ClientRectangle, 0, 0, nx, ny, GraphicsUnit.Pixel, attr);
    }

    // Sample a curved lens over the cached backdrop. More displacement near
    // the rim, with a narrow caustic that follows the pointer.
    void Refract(Graphics g, Rectangle r, Color tint, float heat)
    {
        if (cachedField == null || r.Width < 5 || r.Height < 5) return;
        float radius = Math.Min(U(14), r.Height / 2f);
        var rect = new RectangleF(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
        using var shape = Surface.Round(rect, radius);
        // Paint the bent texture into an unmasked surface. FillPath provides
        // subpixel coverage where a Win32 clip region would give a binary edge.
        var output = g;
        using var buffer = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var layer = Graphics.FromImage(buffer);
        g = layer;
        g.TranslateTransform(-r.X, -r.Y);
        int bend = Math.Min(U(6), r.Height / 4);
        g.InterpolationMode = InterpolationMode.Bilinear;
        var src = Rectangle.Inflate(r, U(9), U(7));
        using var attr = new System.Drawing.Imaging.ImageAttributes();
        attr.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(cachedField, r, src.X, src.Y, src.Width, src.Height, GraphicsUnit.Pixel, attr);
        for (int d = 0; d < bend; d++)
        {
            int k = (int)Math.Round(U(19) * Math.Pow(1 - d / (double)bend, 2));
            foreach (int sign in new[] { -1, 1 })
            {
                int y = sign < 0 ? r.Top + d : r.Bottom - d - 1;
                int x = sign < 0 ? r.Left + d : r.Right - d - 1;
                g.DrawImage(cachedField, new Rectangle(r.X, y, r.Width, 1), r.X - k, y - sign * k, r.Width + 2 * k, 1, GraphicsUnit.Pixel, attr);
                g.DrawImage(cachedField, new Rectangle(x, r.Y, 1, r.Height), x - sign * k, r.Y - k, 1, r.Height + 2 * k, GraphicsUnit.Pixel, attr);
            }
        }
        using var body = new LinearGradientBrush(rect, Color.FromArgb(Dark ? 68 : 130, Color.White), Color.FromArgb(Dark ? 85 : 55, tint), 90f);
        body.InterpolationColors = new ColorBlend
        {
            Positions = [0, .15f, .65f, .91f, 1],
            Colors = [Color.FromArgb(Dark ? 64 : 192, Color.White), Color.FromArgb(Dark ? 26 : 110, Color.White), Color.FromArgb(64, tint), Color.FromArgb(Dark ? 24 : 16, Color.Black), Color.FromArgb(80, Color.White)]
        };
        body.WrapMode = WrapMode.TileFlipXY;
        g.FillRectangle(body, r);
        if (Motion && (heat > 0 || r == highlight || selected != null && pages.IndexOf(selected) is int n && n >= 0 && r == Cell(n)))
        {
            float phase = Environment.TickCount64 % 5200 / 5200f * (2 * MathF.PI);
            float focus = r.Left + r.Width * (.5f + .44f * MathF.Sin(phase));
            using var flare = new GraphicsPath();
            flare.AddEllipse(focus - r.Height * 1.7f, r.Top - r.Height, r.Height * 3.4f, r.Height * 1.65f);
            using var specular = new PathGradientBrush(flare) { CenterColor = Color.FromArgb(Dark ? 72 : 176, Color.White), SurroundColors = [Color.Transparent] };
            g.FillPath(specular, flare);
        }
        if (heat > 0)
        {
            using var halo = new GraphicsPath();
            halo.AddEllipse(lightX - U(72), r.Top - U(31), U(144), U(62));
            using var glow = new PathGradientBrush(halo) { CenterColor = Color.FromArgb((int)(heat * (Dark ? 70 : 165)), Color.White), SurroundColors = [Color.Transparent] };
            g.FillPath(glow, halo);
        }
        g.Flush(); g = output;
        using var texture = new TextureBrush(buffer, WrapMode.TileFlipXY);
        texture.TranslateTransform(r.X, r.Y);
        g.FillPath(texture, shape);
        using var rim = new LinearGradientBrush(rect, Color.FromArgb(Dark ? 126 : 245, Color.White), Color.FromArgb(Dark ? 48 : 36, Dark ? Color.White : Color.Black), 65f);
        rim.WrapMode = WrapMode.TileFlipXY;
        using var edge = new Pen(rim, Math.Max(1, DeviceDpi / 96f));
        g.DrawPath(edge, shape);
        using var gleam = new Pen(Color.FromArgb(Dark ? 80 : 180, Color.White), 1);
        g.DrawArc(gleam, r.X + 2, r.Y + 2, 2 * radius - 2, 2 * radius - 2, 184, 80);
    }
}
