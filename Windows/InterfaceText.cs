using System.Drawing.Text;
namespace Search;

// Fractional glyph advances and grayscale coverage for our own surfaces.
// Leave edit controls, font linking, bidirectional runs and high contrast to GDI.
static class InterfaceText
{
    public static void Draw(Graphics g, string? value, Font font, Rectangle box, Color ink, TextFormatFlags flags)
    {
        if (string.IsNullOrEmpty(value) || box.Width <= 0 || box.Height <= 0) return;
        if (SystemInformation.HighContrast || (flags & TextFormatFlags.RightToLeft) != 0 || NeedsFallback(value))
        {
            TextRenderer.DrawText(g, value, font, box, ink, flags);
            return;
        }
        using var format = StringFormat.GenericTypographic;
        format.FormatFlags = (format.FormatFlags | StringFormatFlags.NoWrap) & ~(StringFormatFlags.NoClip | StringFormatFlags.NoFontFallback);
        format.Trimming = StringTrimming.EllipsisCharacter;
        format.Alignment = (flags & TextFormatFlags.HorizontalCenter) != 0 ? StringAlignment.Center : (flags & TextFormatFlags.Right) != 0 ? StringAlignment.Far : StringAlignment.Near;
        format.LineAlignment = StringAlignment.Center;
        using var brush = new SolidBrush(ink);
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
    protected override void OnPaint(PaintEventArgs e)
    {
        var r = ClientRectangle;
        if (AutoSize) r.Inflate(-(int)Math.Round(3 * DeviceDpi / 96d), 0);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        if (TextAlign == ContentAlignment.MiddleRight) flags |= TextFormatFlags.Right;
        InterfaceText.Draw(e.Graphics, Text, Font, r, ForeColor, flags);
    }
}
