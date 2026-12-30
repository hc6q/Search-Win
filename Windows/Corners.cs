using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
namespace Search;

static class Corners
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int bytes);
    // Win11's compositor owns the outer alpha channel. Leave square corners
    // on older desktops instead of rounding with a jagged 1-bit window region.
    public static void Window(Control window, bool round = true)
    {
        if (!window.IsHandleCreated || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;
        int preference = round ? 2 : 1;
        DwmSetWindowAttribute(window.Handle, 33, ref preference, sizeof(int));
    }
    // A drawn outline alone leaves a rectangular HWND on older Windows
    // versions and on popup classes that DWM does not round.
    public static void Popup(Control control, int radius)
    {
        void Clip(object? sender, EventArgs e)
        {
            if (!control.IsHandleCreated || control.IsDisposed || control.Width < 2 || control.Height < 2) return;
            using var contour = Surface.Round(control.ClientRectangle, radius * control.DeviceDpi / 96f);
            control.Region = new Region(contour);
        }
        // ToolStrip may reset the window region as the submenu is laid out.
        if (control is ToolStripDropDown popup) popup.Opened += Clip;
        control.HandleCreated += Clip;
        control.ClientSizeChanged += Clip;
        control.DpiChangedAfterParent += Clip;
        if (control is Form form) form.DpiChanged += (_, e) => Clip(form, e);
        Clip(control, EventArgs.Empty);
    }
    public static void Finish(Control control, int radius)
    {
        control.Paint += (_, e) =>
        {
            if (control.Width < 3 || control.Height < 3 || control.Parent == null) return;
            var g = e.Graphics;
            var saved = g.Save(); g.ResetTransform();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var outside = Surface.Round(new(.5f, .5f, control.Width - 1, control.Height - 1), radius * control.DeviceDpi / 96f);
            outside.FillMode = FillMode.Alternate;
            outside.AddRectangle(Rectangle.Inflate(control.ClientRectangle, 2, 2));
            using var brush = new SolidBrush(control.Parent.BackColor);
            g.FillPath(brush, outside);
            g.Restore(saved);
        };
    }
}
