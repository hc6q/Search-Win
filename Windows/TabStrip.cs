namespace Search;

// One HWND for the whole strip. Session restore never creates a control per tab.
sealed class TabStrip : Panel
{
    List<Page> pages = [];
    Page? selected, hover, pressed;
    Point origin;
    bool vertical;
    int extent;
    readonly ToolTip tooltip = new();
    public event Action<Page, MouseButtons>? Choose;
    public event Action<Page, Page>? Reorder;
    public event Action<Page>? Divide;
    public TabStrip()
    {
        AutoScroll = true; DoubleBuffered = true; ResizeRedraw = true;
        MouseLeave += (_, _) => { hover = null; Invalidate(); };
        Scroll += (_, _) => Invalidate();
    }
    int Offset => vertical ? -AutoScrollPosition.Y : -AutoScrollPosition.X;
    int Length => vertical ? ClientSize.Height : ClientSize.Width;
    Page? At(Point pt)
    {
        if (extent <= 0 || !ClientRectangle.Contains(pt)) return null;
        return pages.ElementAtOrDefault(((vertical ? pt.Y : pt.X) + Offset) / extent);
    }
    public void Display(List<Page> items, Page current, bool side)
    {
        bool reveal = selected != current || vertical != side;
        pages = items; selected = current; vertical = side;
        extent = (side ? 34 : 178) * DeviceDpi / 96;
        AutoScrollMinSize = side ? new(0, extent * pages.Count) : new(extent * pages.Count, 0);
        if (reveal && Length > 0)
        {
            int pos = extent * items.IndexOf(current);
            int offset = pos < Offset ? pos : Math.Max(Offset, pos + extent - Length);
            AutoScrollPosition = side ? new(0, offset) : new(offset, 0);
        }
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (extent <= 0) return;
        using var fill = new SolidBrush(ForeColor.GetBrightness() > .5 ? Color.FromArgb(60, 60, 63) : Color.FromArgb(236, 236, 238));
        int pad = 6 * DeviceDpi / 96;
        for (int i = Offset / extent; i < pages.Count && i * extent < Offset + Length; i++)
        {
            int start = i * extent - Offset;
            var bounds = vertical ? new Rectangle(pad, start + 1, ClientSize.Width - 2 * pad, extent - 2)
                : new Rectangle(start + 1, 1, extent - 2, 34 * DeviceDpi / 96 - 2);
            Page p = pages[i];
            if (p == selected || p == hover) e.Graphics.FillRectangle(fill, bounds);
            bounds.Inflate(-pad, 0);
            var text = (p.Private ? "◈ " : "") + (p.Pinned ? "◆ " : "") + (p.Muted ? "♪× " : "") + (p.Group == "" ? "" : p.Group + "  /  ") + p.Label;
            if (p == hover)
            {
                var close = bounds; close.X = bounds.Right - pad * 3; close.Width = pad * 3;
                TextRenderer.DrawText(e.Graphics, "×", Font, close, ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                bounds.Width -= pad * 4;
            }
            TextRenderer.DrawText(e.Graphics, text, Font, bounds, ForeColor, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
        }
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        origin = e.Location; pressed = At(origin);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var p = At(e.Location);
        if (p == hover) return;
        hover = p;
        tooltip.SetToolTip(this, p == null ? "" : p.Label + "\n" + p.Url);
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (pressed is not Page source) return;
        pressed = null;
        var p = At(e.Location);
        if (p == null)
        {
            if (e.Button == MouseButtons.Left && (vertical ? e.X > Width : e.Y > Height)) Divide?.Invoke(source);
            return;
        }
        if (p != source)
        {
            if (e.Button == MouseButtons.Left) Reorder?.Invoke(source, p);
            return;
        }
        int right = vertical ? ClientSize.Width : (pages.IndexOf(p) + 1) * extent - Offset;
        Choose?.Invoke(p, e.Button == MouseButtons.Left && e.X > right - 32 * DeviceDpi / 96 ? MouseButtons.Middle : e.Button);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) tooltip.Dispose();
        base.Dispose(disposing);
    }
}
