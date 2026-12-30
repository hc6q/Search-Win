using System.Drawing.Imaging;
using System.Runtime.InteropServices;
namespace Search;

// A WebView is a separate HWND. Four tiny, input-transparent layered children
// cover only its corners. No readback of the web content or full-window overlay.
sealed class PageCorner(int quadrant) : Control
{
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr screen, IntPtr position, ref Size size, IntPtr dc, ref Point source, uint key, ref uint blend, uint flags);
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x20 | 0x8000000; return p; }
    }
    (int, Color) painted;
    protected override void WndProc(ref Message msg)
    {
        if (msg.Msg == 0x84) { msg.Result = (IntPtr)(-1); return; } // HTTRANSPARENT
        base.WndProc(ref msg);
    }
    protected override void OnHandleDestroyed(EventArgs e) { painted = default; base.OnHandleDestroyed(e); }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) { }
    public static int Coverage(int radius, int x, int y)
    {
        int outside = 0;
        for (int j = 0; j < 8; j++) for (int i = 0; i < 8; i++)
            {
                double dx = radius - x - (i + .5) / 8, dy = radius - y - (j + .5) / 8;
                if (dx * dx + dy * dy > radius * radius) outside++;
            }
        return (255 * outside + 32) / 64;
    }
    public bool Place(Rectangle page, int radius, Color ground)
    {
        bool right = (quadrant & 1) != 0, bottom = (quadrant & 2) != 0;
        SetBounds(right ? page.Right - radius : page.Left, bottom ? page.Bottom - radius : page.Top, radius, radius);
        if (painted != (radius, ground))
        {
            using var mask = new Bitmap(radius, radius, PixelFormat.Format32bppPArgb);
            for (int y = 0; y < radius; y++) for (int x = 0; x < radius; x++)
                    mask.SetPixel(right ? radius - 1 - x : x, bottom ? radius - 1 - y : y, Color.FromArgb(Coverage(radius, x, y), ground));
            var dc = CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            IntPtr handle = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                handle = mask.GetHbitmap(Color.FromArgb(0)); old = SelectObject(dc, handle);
                var size = mask.Size; var source = Point.Empty; uint blend = 0x01ff0000;
                if (!UpdateLayeredWindow(Handle, IntPtr.Zero, IntPtr.Zero, ref size, dc, ref source, 0, ref blend, 2)) return false;
                painted = (radius, ground);
            }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(dc, old);
                if (handle != IntPtr.Zero) DeleteObject(handle);
                DeleteDC(dc);
            }
        }
        Show();
        return true;
    }
}

partial class Browser
{
    readonly PageCorner[] corners = Enumerable.Range(0, 4).Select(i => new PageCorner(i) { Visible = false, TabStop = false }).ToArray();
    void PageEdges()
    {
        if (!IsHandleCreated || IsDisposed || Disposing) return;
        int radius = Px(10);
        if (!full && data.Cards && stage.Width > 2 * radius && stage.Height > 2 * radius && !SystemInformation.HighContrast)
        {
            if (corners.Select((c,i)=>c.Place(stage.Bounds,radius,CornerTint(i))).All(ok=>ok)) return;
        }
        foreach (var c in corners) c.Hide();
    }
}
