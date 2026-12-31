using System.Drawing.Drawing2D;
namespace Search;

// Match the symbol roles in Settings.swift and SettingsIndex.swift. Paths use
// a 24 point grid and are rasterized at the actual monitor scale.
static class Symbols
{
    public static readonly string[] Sections = ["sparkle", "gearshape", "paintbrush", "photo.artframe", "square.on.square", "globe", "square.stack", "key", "hand.raised", "puzzlepiece.extension", "keyboard", "info.circle"];
    public static string Row(string title, int section) => title switch
    {
        "Window buttons on the right" => "window",
        "Edit Space…" => "paintbrush",
        "Reduce animations" => "sparkle",
        "Show Toolbar" => "link",
        "Show pages as cards" => "inset",
        "Bookmarks bar" => "bookmark",
        "Icons only" => "grid",
        "Sidebar on the right" => "toolbar",
        "Manage extensions" => "puzzlepiece.extension",
        "Strict tracking prevention" => "shield.check",
        "Limit fingerprinting" => "fingerprint",
        "Limit font enumeration" => "text.size",
        "Fingerprinting exceptions" => "globe",
        "Save to" => "folder",
        "Email links open in" => "mail",
        "Set Search as default browser" => "link",
        "Import from another browser" => "import",
        "Appearance · Sistema" or "Appearance · Claro" or "Appearance · Escuro" => "half",
        _ => Sections[section]
    };
    // Draw once at 4x, then cache the coverage at the requested device size.
    // All browser windows paint on the same UI thread.
    static readonly Dictionary<(string, int, int), Bitmap> icons = new();
    public static void Draw(Graphics g, string icon, Rectangle box, Color ink)
    {
        int size = Math.Min(box.Width, box.Height);
        if (size < 1) return;
        if (size > 48 || box.Width != box.Height) { DrawVector(g, icon, box, ink); return; }
        var key = (icon, size, ink.ToArgb());
        if (!icons.TryGetValue(key, out var result))
        {
            if (icons.Count >= 192)
            {
                foreach (var bitmap in icons.Values) bitmap.Dispose();
                icons.Clear();
            }
            using var large = new Bitmap(size * 4, size * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var canvas = Graphics.FromImage(large))
            {
                canvas.PixelOffsetMode = PixelOffsetMode.Half;
                DrawVector(canvas, icon, new Rectangle(0, 0, large.Width, large.Height), ink);
            }
            result = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var canvas = Graphics.FromImage(result))
            {
                canvas.InterpolationMode = InterpolationMode.HighQualityBicubic;
                canvas.PixelOffsetMode = PixelOffsetMode.Half;
                canvas.DrawImage(large, new Rectangle(0, 0, size, size), 0, 0, large.Width, large.Height, GraphicsUnit.Pixel);
            }
            icons.Add(key, result);
        }
        // Both rectangles are pixels. DrawImageUnscaled would apply the bitmap
        // DPI a second time on a scaled monitor.
        g.DrawImage(result, box, 0, 0, size, size, GraphicsUnit.Pixel);
    }
    public static void DrawVector(Graphics g, string icon, Rectangle box, Color ink)
    {
        if (box.Width < 1 || box.Height < 1) return;
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float scale = Math.Min(box.Width, box.Height) / 24f;
        g.TranslateTransform(box.X + (box.Width - 24 * scale) / 2, box.Y + (box.Height - 24 * scale) / 2);
        g.ScaleTransform(scale, scale);
        using var pen = new Pen(ink, 1.65f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var fill = new SolidBrush(ink);
        void Line(params float[] points) { var p = new PointF[points.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new(points[i * 2], points[i * 2 + 1]); g.DrawLines(pen, p); }
        void Rect(float x, float y, float w, float h, float r = 2.5f) { using var path = Surface.Round(new(x, y, w, h), r); g.DrawPath(pen, path); }
        void Circle(float x, float y, float r) => g.DrawEllipse(pen, x - r, y - r, 2 * r, 2 * r);
        void Dot(float x, float y, float r = 1) => g.FillEllipse(fill, x - r, y - r, 2 * r, 2 * r);
        switch (icon)
        {
            case "text.size":
                Line(2,19,8,4,14,19); Line(4,14,12,14);
                Line(15,19,19,9,23,19); Line(17,16,21,16);
                break;
            case "shield.check":
                Line(4,10,4,5,12,2,20,5,20,10);
                g.DrawBezier(pen,20,10,20,16,17,19,12,22);
                g.DrawBezier(pen,12,22,7,19,4,16,4,10);
                Line(8,11,11,14,16,9);
                break;
            case "fingerprint":
                g.DrawArc(pen,3,2,18,18,184,169);
                g.DrawArc(pen,6,5,12,12,180,180);
                g.DrawArc(pen,9,8,6,6,180,180);
                g.DrawBezier(pen,6,11,6,14,5,16,4,17);
                g.DrawBezier(pen,9,11,9,15,8,17,6,20);
                g.DrawBezier(pen,12,11,12,16,11,19,9,22);
                g.DrawBezier(pen,15,11,15,15,14,19,13,21);
                g.DrawBezier(pen,18,11,18,14,18,16,17,19);
                Line(21,11,21,14);
                break;
            case "plus": Line(3, 12, 21, 12); Line(12, 3, 12, 21); break;
            case "lock": Rect(5, 10, 14, 11); g.DrawArc(pen, 8, 2, 8, 10, 180, 180); Line(8, 7, 8, 10); Line(16, 7, 16, 10); break;
            case "window": Rect(2, 4, 20, 16); Line(2, 9, 22, 9); Dot(5, 6.5f, .8f); Dot(8, 6.5f, .8f); break;
            case "reader": Line(3, 5, 21, 5); Line(3, 10, 21, 10); Line(3, 15, 21, 15); Line(3, 20, 14, 20); break;
            case "hide": g.DrawBezier(pen, 2, 12, 7, 4, 17, 4, 22, 12); g.DrawBezier(pen, 2, 12, 7, 20, 17, 20, 22, 12); Line(3, 3, 21, 21); break;
            case "mail": Rect(2, 5, 20, 14); Line(3, 6, 12, 13, 21, 6); Line(3, 18, 9, 11); Line(21, 18, 15, 11); break;
            case "folder": Line(2, 9, 22, 9); Line(2, 18, 2, 5, 9, 5, 11, 7, 21, 7, 22, 8, 22, 18, 21, 19, 3, 19, 2, 18); break;
            case "import": Line(12, 2, 12, 14); Line(8, 10, 12, 14, 16, 10); Line(6, 8, 4, 8, 2, 14, 2, 20, 22, 20, 22, 14, 20, 8, 18, 8); Line(2, 14, 7, 14, 9, 17, 15, 17, 17, 14, 22, 14); break;
            case "inset": Rect(2, 4, 20, 16); using (var card = Surface.Round(new(5, 7, 14, 10), 1.5f)) g.FillPath(fill, card); break;
            case "link": Line(8, 16, 16, 8); g.DrawBezier(pen, 10, 8, 18, -4, 28, 6, 16, 14); g.DrawBezier(pen, 8, 10, -4, 18, 6, 28, 14, 16); break;
            case "sparkle":
                using (var star = new GraphicsPath())
                {
                    star.AddBezier(12, 2, 14, 10, 14, 10, 22, 12);
                    star.AddBezier(22, 12, 14, 14, 14, 14, 12, 22);
                    star.AddBezier(12, 22, 10, 14, 10, 14, 2, 12);
                    star.AddBezier(2, 12, 10, 10, 10, 10, 12, 2);
                    g.FillPath(fill, star); g.DrawPath(pen, star);
                }
                break;
            case "gearshape":
                Circle(12, 12, 3.5f);
                var teeth = new PointF[32];
                for (int i = 0; i < 32; i++) { float a = MathF.PI * (i - .5f) / 16, r = i % 4 < 2 ? 10 : 7.7f; teeth[i] = new(12 + r * MathF.Cos(a), 12 + r * MathF.Sin(a)); }
                g.DrawPolygon(pen, teeth); break;
            case "paintbrush":
                Line(8, 13, 17, 3); g.DrawBezier(pen, 17, 3, 20, 0, 24, 4, 20, 7); Line(20, 7, 11, 16, 8, 13);
                g.DrawBezier(pen, 8, 13, 2, 13, 6, 19, 2, 21); g.DrawBezier(pen, 2, 21, 9, 22, 12, 20, 11, 16); break;
            case "photo.artframe": Rect(2, 4, 20, 16); Circle(8, 9, 1.7f); Line(3, 17, 8, 13, 11, 16, 16, 10, 22, 16); break;
            case "square.on.square":
                Rect(8, 3, 13, 13); Line(5, 8, 3, 8, 3, 21, 16, 21, 16, 19);
                break;
            case "globe": Circle(12, 12, 10); g.DrawEllipse(pen, 7, 2, 10, 20); Line(2, 12, 22, 12); break;
            case "square.stack": Rect(3, 9, 18, 12); Line(5, 6, 19, 6); Line(8, 3, 16, 3); break;
            case "key": Circle(16, 8, 5.8f); Dot(17.5f, 6.5f, 1.2f); Line(10.5f, 10, 2, 18, 2, 22, 6, 22, 6, 19, 9, 19, 9, 16, 13, 13); break;
            case "hand.raised":
                Line(7, 14, 7, 5); g.DrawArc(pen, 7, 3, 3, 4, 180, 180); Line(10, 5, 10, 11); g.DrawArc(pen, 10, 1, 3, 4, 180, 180); Line(13, 3, 13, 11); g.DrawArc(pen, 13, 3, 3, 4, 180, 180); Line(16, 5, 16, 12); g.DrawArc(pen, 16, 6, 3, 4, 180, 180); Line(19, 8, 19, 15);
                g.DrawBezier(pen, 19, 15, 19, 23, 10, 25, 6, 18); Line(6, 18, 2, 12); g.DrawBezier(pen, 2, 12, 2, 8, 5, 11, 7, 14); break;
            case "puzzlepiece.extension":
                Line(3, 6, 9, 6); g.DrawArc(pen, 9, 1, 6, 6, 140, 260); Line(15, 6, 19, 6, 19, 10); g.DrawArc(pen, 16, 10, 6, 6, 270, 180); Line(19, 16, 19, 21, 3, 21, 3, 16); g.DrawArc(pen, 0, 10, 6, 6, 90, -180); Line(3, 10, 3, 6); break;
            case "keyboard": Rect(1, 5, 22, 14); for (int x = 5; x < 21; x += 3) { Dot(x, 9, .85f); Dot(x, 12, .85f); } Line(7, 16, 17, 16); break;
            case "info.circle": Circle(12, 12, 10); Dot(12, 7, 1.25f); Line(10, 11, 12, 11, 12, 17, 14, 17); break;
            case "bookmark": Line(5, 21, 5, 3, 19, 3, 19, 21, 12, 16, 5, 21); break;
            case "toolbar": Rect(2, 4, 20, 16); Line(2, 9, 22, 9); Dot(5, 6.5f, .65f); Dot(8, 6.5f, .65f); break;
            case "grid": foreach (int x in new[] { 3, 14 }) foreach (int y in new[] { 3, 14 }) Rect(x, y, 7, 7, 1.5f); break;
            case "half": Circle(12, 12, 10); g.FillPie(fill, 2, 2, 20, 20, 90, 180); break;
            case "history": Circle(12, 12, 10); Line(12, 6, 12, 12, 16, 15); break;
            case "download": Line(12, 2, 12, 16); Line(6, 10, 12, 16, 18, 10); Line(3, 16, 3, 21, 21, 21, 21, 16); break;
            case "search": Circle(10, 10, 7); Line(15, 15, 21, 21); break;
            case "back": Line(15, 4, 7, 12, 15, 20); break;
            case "down": Line(4, 9, 12, 17, 20, 9); break;
            case "next": Line(9, 4, 17, 12, 9, 20); break;
            case "reload": g.DrawArc(pen, 3, 3, 18, 18, 12, 302); Line(18, 1, 18, 6, 13, 6); break;
            case "stop": Line(6, 6, 18, 18); Line(18, 6, 6, 18); break;
            case "more": Dot(4, 12, 1.7f); Dot(12, 12, 1.7f); Dot(20, 12, 1.7f); break;
        }
        g.Restore(state);
    }
}
