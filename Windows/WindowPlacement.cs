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
