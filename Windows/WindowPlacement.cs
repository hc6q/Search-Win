using System.Drawing;
namespace Search;

// Keep the pre-fullscreen rectangle independent of WinForms' RestoreBounds:
// re-maximizing on a different display overwrites the native restore position.
internal readonly record struct WindowPlacement(Rectangle Normal, Rectangle Work, int Dpi)
{
    public Rectangle Restore(Rectangle target, int dpi, Size minimum)
    {
        // A user may intentionally span monitors. Leave that alone unless
        // the work area or the DPI actually changed.
        if (target == Work && dpi == Dpi) return Normal;
        double scale = (double)Math.Max(1,dpi)/Math.Max(1,Dpi);
        int Length(int old, int limit, int min) =>
            Math.Min(limit, Math.Max(min,(int)Math.Round(old*scale)));
        int width = Length(Normal.Width,target.Width,minimum.Width);
        int height = Length(Normal.Height,target.Height,minimum.Height);
        // Anchor each edge proportionally within the available travel range.
        static int Offset(int value, int range, int travel) =>
            (int)Math.Round(travel * (range<=0 ? .5 : Math.Clamp((double)value/range,0,1)));
        return new Rectangle(
            target.Left + Offset(Normal.Left-Work.Left,Work.Width-Normal.Width,target.Width-width),
            target.Top + Offset(Normal.Top-Work.Top,Work.Height-Normal.Height,target.Height-height),
            width,height);
    }
}

internal static class PopupGeometry
{
    // Client dimensions are stored in logical units. The outer frame and
    // taskbar are already in physical pixels on the destination monitor.
    public static Size Fit(int w, int h, Rectangle screen, int dpi)
    {
        int Scale(int n) => (int)Math.Round(n * dpi / 96d);
        return new Size(Math.Min(Math.Max(1, screen.Width - Scale(36)), Scale(Math.Clamp(w,260,800))),
            Math.Min(Math.Max(1, screen.Height - Scale(84)), Scale(Math.Clamp(h,150,600))));
    }

    public static Point Anchor(Rectangle work, Size outer, int right, int top) =>
        new(Math.Clamp(right - outer.Width, work.Left, Math.Max(work.Left, work.Right - outer.Width)),
            Math.Clamp(top, work.Top, Math.Max(work.Top, work.Bottom - outer.Height)));
}
