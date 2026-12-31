using System.Drawing.Text;
namespace Search;

// Fractional glyph advances and grayscale coverage for our own surfaces.
// Leave edit controls, font linking, bidirectional runs and high contrast to GDI.
static class InterfaceText
{
    // Use the same face, advances and layout mode for sizing and drawing.
    public static int Width(Graphics g, string text, Font font)
    {
        if (NeedsFallback(text) || SystemInformation.HighContrast)
            return TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
        var old = g.TextRenderingHint;
        using var format = StringFormat.GenericTypographic;
        try
        {
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            return (int)Math.Ceiling(g.MeasureString(text, font, PointF.Empty, format).Width);
        }
        finally { g.TextRenderingHint = old; }
    }
    public static void Draw(Graphics g, string? value, Font font, Rectangle box, Color ink, TextFormatFlags flags, int fade = 0)
    {
        if (string.IsNullOrEmpty(value) || box.Width <= 0 || box.Height <= 0) return;
        if (SystemInformation.HighContrast || (flags & TextFormatFlags.RightToLeft) != 0 || NeedsFallback(value))
        {
            if (fade > 0) box.Width = Math.Max(0,box.Width-fade);
            TextRenderer.DrawText(g, value, font, box, ink, flags);
            return;
        }
        using var format = StringFormat.GenericTypographic;
        format.FormatFlags = (format.FormatFlags | StringFormatFlags.NoWrap) & ~(StringFormatFlags.NoClip | StringFormatFlags.NoFontFallback);
        format.Trimming = StringTrimming.EllipsisCharacter;
        format.Alignment = (flags & TextFormatFlags.HorizontalCenter) != 0 ? StringAlignment.Center : (flags & TextFormatFlags.Right) != 0 ? StringAlignment.Far : StringAlignment.Near;
        format.LineAlignment = StringAlignment.Center;
        // Hold the title layout still as the close button appears (SideRow.withCross).
        using Brush brush = fade > 0 && box.Width > 2 * fade
            ? new System.Drawing.Drawing2D.LinearGradientBrush(box, ink, Color.Transparent, 0f)
              {
                  InterpolationColors = new System.Drawing.Drawing2D.ColorBlend
                  {
                      Colors = [ink, ink, Color.FromArgb(0,ink), Color.FromArgb(0,ink)],
                      Positions = [0, 1f-2f*fade/box.Width, 1f-(float)fade/box.Width, 1]
                  }
              }
            : new SolidBrush(ink);
        if (fade > 0 && box.Width <= 2*fade) box.Width = Math.Max(0, box.Width-fade);
        var old = g.TextRenderingHint;
        try
        {
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.DrawString(value, font, brush, box, format);
        }
        finally { g.TextRenderingHint = old; }
    }
    static bool NeedsFallback(string value)
    {
        foreach (char c in value)
            if (c > '\u024f' && c is not (>= '\u2000' and <= '\u206f')) return true;
        return false;
    }
}

sealed class InterfaceLabel : Label
{
    public InterfaceLabel() { DoubleBuffered = true; UseMnemonic = false; }
    public override Size GetPreferredSize(Size proposedSize)
    {
        var size = base.GetPreferredSize(proposedSize);
        if (!AutoSize || string.IsNullOrEmpty(Text)) return size;
        // Layout can run before a control has a window handle.
        using var probe = new Bitmap(1, 1);
        probe.SetResolution(DeviceDpi, DeviceDpi);
        using var graphics = Graphics.FromImage(probe);
        int padding = (int)Math.Ceiling(9 * DeviceDpi / 96d);
        return new Size(Math.Max(size.Width, InterfaceText.Width(graphics, Text, Font) + padding), size.Height);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var r = ClientRectangle;
        if (AutoSize) r.Inflate(-(int)Math.Round(3 * DeviceDpi / 96d), 0);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        if (TextAlign == ContentAlignment.MiddleRight) flags |= TextFormatFlags.Right;
        InterfaceText.Draw(e.Graphics, Text, Font, r, ForeColor, flags);
    }
}
