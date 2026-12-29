using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
namespace Search;

// Background coordinates are shared by the window, internal pages, and their
// child controls. Win32 buttons otherwise paint an opaque hover rectangle.
sealed class MaterialPanel : Panel
{
    public bool Rail;
    public MaterialPanel() { DoubleBuffered = true; ResizeRedraw = true; }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (FindForm() is Browser b && b.PaintMaterial(this, e.Graphics, Rail)) return;
        base.OnPaintBackground(e);
    }
}

sealed class SettingButton : Button
{
    public bool Hot;
    public event PaintEventHandler? Render;
    public SettingButton(Action click)
    {
        DoubleBuffered = true; FlatStyle = FlatStyle.Flat; TabStop = true; UseMnemonic = false;
        Click += (_, _) => click();
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hot = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hot = false; Invalidate(); }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (FindForm() is not Browser b || !b.PaintMaterial(this, e.Graphics, Parent is MaterialPanel { Rail: true })) e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Render?.Invoke(this, e);
        if (Focused && ShowFocusCues)
        {
            using var path = Surface.Round(Rectangle.Inflate(ClientRectangle, -2, -2), 8 * DeviceDpi / 96f);
            using var pen = new Pen(SystemColors.Highlight, 1.4f); e.Graphics.DrawPath(pen, path);
        }
    }
}

partial class Browser
{
    [StructLayout(LayoutKind.Sequential)] struct Margins { public int Left, Right, Top, Bottom; }
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int option, ref int value, int size);
    bool acrylic;
    bool? previousGlass;
    Bitmap? texture;
    readonly System.Windows.Forms.Timer reflectionClock = new() { Interval = 32 };
    PointF reflection;
    bool internalScene => current != null && !full && Frost && (own != null || current.Url == "");
    void InstallMaterial()
    {
        reflectionClock.Tick += (_, _) =>
        {
            if (!internalScene || WindowState == FormWindowState.Minimized || ActiveForm != this || !SystemInformation.IsMenuAnimationEnabled) return;
            MoveReflection(PointToClient(Cursor.Position));
        };
        Shown += (_, _) => { ApplyBackdrop(); reflectionClock.Start(); };
        FormClosed += (_, _) => { reflectionClock.Dispose(); texture?.Dispose(); };
        HandleCreated += (_, _) => previousGlass = null;
    }
    void MoveReflection(Point pt)
    {
        if (!ClientRectangle.Contains(pt)) return;
        var before = reflection;
        if (Math.Abs(pt.X - before.X) + Math.Abs(pt.Y - before.Y) < 1) return;
        reflection = new(before.X + (pt.X - before.X) * .32f, before.Y + (pt.Y - before.Y) * .32f);
        var host = own ?? stage;
        int radius = Px(170);
        var rect = Rectangle.Union(new Rectangle(Point.Round(before), Size.Empty), new Rectangle(Point.Round(reflection), Size.Empty));
        rect.Offset(-stage.Left, -stage.Top); rect.Inflate(radius + 2, radius + 2);
        host.Invalidate(rect, true);
    }
    void ApplyBackdrop()
    {
        if (!IsHandleCreated) return;
        bool enable = Frost && !full;
        if (previousGlass == enable) return;
        previousGlass = enable; acrylic = false;
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621)) return;
        int kind = enable ? 3 : 1;
        var margins = new Margins { Left = enable ? -1 : 0 };
        if (DwmSetWindowAttribute(Handle, 38, ref kind, 4) == 0)
            acrylic = DwmExtendFrameIntoClientArea(Handle, ref margins) == 0 && enable;
    }
    void PrepareMaterial()
    {
        texture?.Dispose(); texture = null;
        ApplyBackdrop();
        if (!Frost) return;
        texture = new Bitmap(96, 64, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(texture);
        g.Clear(paper);
        if (stage.BackgroundImage is { } wallpaper)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.DrawImage(wallpaper, 0, 0, 96, 64);
            using var wash = new SolidBrush(Color.FromArgb(174, paper)); g.FillRectangle(wash, 0, 0, 96, 64);
        }
        else
        {
            bool dark = paper.GetBrightness() < .5;
            if (data.Wallpaper.StartsWith('#')) g.Clear(Glass.Mix(paper, stage.BackColor, .25));
            void Pool(float x, float y, float radius, Color color, int alpha)
            {
                using var shape = new GraphicsPath(); shape.AddEllipse(x - radius, y - radius, radius * 2, radius * 2);
                using var brush = new PathGradientBrush(shape) { CenterColor = Color.FromArgb(alpha, color), SurroundColors = [Color.FromArgb(0, color)] };
                g.FillPath(brush, shape);
            }
            Pool(2, 7, 74, Color.FromArgb(85, 153, 244), dark ? 57 : 63);
            Pool(90, 5, 67, Color.FromArgb(191, 130, 224), dark ? 46 : 55);
            Pool(55, 71, 66, Color.FromArgb(61, 183, 186), dark ? 39 : 46);
        }
        reflection = new(ClientSize.Width * .3f, ClientSize.Height * .3f);
    }
    public bool PaintMaterial(Control surface, Graphics g, bool rail = false)
    {
        if (texture == null || !Frost || full || Width < 1 || Height < 1) return false;
        var origin = PointToClient(surface.PointToScreen(Point.Empty));
        var state = g.Save();
        g.TranslateTransform(-origin.X, -origin.Y);
        using var attr = new ImageAttributes(); attr.SetWrapMode(WrapMode.TileFlipXY);
        if (acrylic)
        {
            g.CompositingMode = CompositingMode.SourceCopy;
            attr.SetColorMatrix(new ColorMatrix { Matrix33 = rail ? .62f : .79f });
        }
        g.InterpolationMode = InterpolationMode.Bilinear;
        g.DrawImage(texture, ClientRectangle, 0, 0, texture.Width, texture.Height, GraphicsUnit.Pixel, attr);
        g.CompositingMode = CompositingMode.SourceOver;
        if (rail)
        {
            using var shade = new SolidBrush(Color.FromArgb(27, ink));
            g.FillRectangle(shade, ClientRectangle);
        }
        if (internalScene)
        {
            int r = Px(168);
            using var path = new GraphicsPath(); path.AddEllipse(reflection.X - r, reflection.Y - r, 2 * r, 2 * r);
            var glow = paper.GetBrightness() < .5 ? Color.FromArgb(121, 188, 255) : Color.White;
            using var brush = new PathGradientBrush(path) { CenterColor = Color.FromArgb(paper.GetBrightness() < .5 ? 51 : 177, glow), SurroundColors = [Color.FromArgb(0, glow)] };
            g.FillPath(brush, path);
        }
        g.Restore(state); return true;
    }
}
