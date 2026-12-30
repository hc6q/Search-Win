using System.Drawing.Drawing2D;
namespace Search;

class BufferedPanel : Panel
{
    public BufferedPanel() { DoubleBuffered = true; ResizeRedraw = true; }
}

sealed class SettingButton : Button
{
    public bool Hot;
    public event PaintEventHandler? Render;
    public SettingButton(Action? click = null)
    {
        DoubleBuffered = true; FlatStyle = FlatStyle.Flat; TabStop = true; UseMnemonic = false;
        if (click != null) Click += (_, _) => click();
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hot = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hot = false; Invalidate(); }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        if(Parent?.Parent is Browser owner)owner.PaintWash(this,e.Graphics);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Render?.Invoke(this, e);
        if (Focused && ShowFocusCues)
        {
            using var path = Surface.Round(Rectangle.Inflate(ClientRectangle, -2, -2), 8 * DeviceDpi / 96f);
            using var pen = new Pen(SystemColors.Highlight, 1.4f); e.Graphics.DrawPath(pen, path);
        }
    }
}
