using System.Drawing.Drawing2D;
namespace Search;

class BufferedPanel : Panel
{
    public BufferedPanel() { DoubleBuffered = true; ResizeRedraw = true; }
}

sealed class SettingButton : Button
{
    public bool Hot;
    public bool AnimateHover;
    System.Windows.Forms.Timer? transition;
    double from, amount;
    long start;
    public double HoverAmount => transition?.Enabled == true ? amount : Hot ? 1 : 0;
    void Hover(bool hot)
    {
        from = HoverAmount;
        Hot = hot;
        if (!AnimateHover || !SystemInformation.IsMenuAnimationEnabled || SystemInformation.HighContrast)
        {
            transition?.Stop();
            Invalidate();
            return;
        }
        if (transition == null)
        {
            transition = new() { Interval = 15 };
            transition.Tick += (_,_) =>
            {
                double t = Math.Min(1,(Environment.TickCount64-start)/(Hot ? 110d : 150d));
                int goal = Hot ? 1 : 0;
                amount = goal + (from-goal)*Math.Pow(1-t,3);
                if (t >= 1 || !Visible) transition.Stop();
                Invalidate();
            };
        }
        start = Environment.TickCount64;
        amount = from;
        transition.Start();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) transition?.Dispose();
        base.Dispose(disposing);
    }
    public event PaintEventHandler? Render;
    public SettingButton(Action? click = null)
    {
        DoubleBuffered = true; FlatStyle = FlatStyle.Flat; TabStop = true; UseMnemonic = false;
        if (click != null) Click += (_, _) => click();
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hover(true); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hover(false); }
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
