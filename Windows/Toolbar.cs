using System.Drawing.Drawing2D;
namespace Search;

sealed class ToolKey : Button
{
    public bool Frost, LocationKey;
    bool hot, down;
    int pointer;
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Frost && LocationKey && Math.Abs(pointer - e.X) > 2) { pointer = e.X; Invalidate(); }
    }
    readonly System.Windows.Forms.Timer motion = new() { Interval = 12 };
    float amount, from, goal;
    long since;
    public Color? Reflection;
    void Ease()
    {
        from = amount; goal = down ? 1 : hot ? .6f : 0;
        since = Environment.TickCount64;
        if (!Frost || !SystemInformation.IsMenuAnimationEnabled || SystemInformation.HighContrast) { amount = goal; motion.Stop(); Invalidate(); return; }
        motion.Start();
    }
    void Tick(object? sender, EventArgs e)
    {
        double t = Math.Min(1, (Environment.TickCount64 - since) / (down ? 85d : 195d));
        amount = goal + (from - goal) * (float)Math.Pow(1 - t, 3);
        if (t >= 1) motion.Stop();
        Invalidate();
    }
    protected override void Dispose(bool disposing) { if (disposing) motion.Dispose(); base.Dispose(disposing); }

    public ToolKey() { FlatStyle = FlatStyle.Flat; DoubleBuffered = true; UseMnemonic = false; motion.Tick += Tick; }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Ease(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = down = false; Ease(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down = true; Ease(); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Ease(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        if (!Frost || FindForm() is not Browser b || !b.PaintMaterial(this, g)) g.Clear(BackColor);
        bool dark = BackColor.GetBrightness() < .5;
        var r = Rectangle.Inflate(ClientRectangle, -1, -1);
        var tone = Glass.Mix(BackColor, ForeColor, .055 + .105 * amount);
        if (Frost)
        {
            if (Reflection is Color c) tone = Glass.Mix(tone, c, LocationKey ? .19 : .12);
            r.Inflate(0, -(int)Math.Round(2 - amount * 2));
        }
        if (Frost) Glass.Lens(g, r, r.Height / 2, tone, dark);
        else if (hot || LocationKey) Surface.Fill(g, r, r.Height / 2, tone);
        if (Frost && amount > 0 && r.Width > 4)
        {
            using var glow = new LinearGradientBrush(r, Color.FromArgb((int)(amount * 165), Color.White), Color.Transparent, 76f);
            using var border = new Pen(glow, 1.4f);
            using var shape = Surface.Round(Rectangle.Inflate(r, -1, -1), r.Height / 2);
            g.DrawPath(border, shape);
            if (LocationKey)
            {
                var save = g.Save(); g.SetClip(shape, CombineMode.Intersect);
                using var orb = new GraphicsPath();
                orb.AddEllipse(pointer - r.Height * 2, -r.Height, r.Height * 4, r.Height * 2);
                using var highlight = new PathGradientBrush(orb) { CenterColor = Color.FromArgb((int)((dark ? 85 : 205) * amount), Color.White), SurroundColors = [Color.Transparent] };
                g.FillPath(highlight, orb);
                g.Restore(save);
            }
        }
        if (LocationKey) r.Inflate(-Height / 2, 0);
        if (!LocationKey)
        {
            string glyph = Text switch { "\uE76B" => "back", "\uE76C" => "next", "\uE72C" => "reload", "\uE711" => "stop", "\uE734" => "bookmark", "\uE896" => "download", "\uEA86" => "puzzlepiece.extension", _ => "more" };
            int size = Height / 2;
            Symbols.Draw(g, glyph, new((Width - size) / 2, (Height - size) / 2, size, size), Enabled ? ForeColor : SystemColors.GrayText); return;
        }
        TextRenderer.DrawText(g, Text, Font, r, Enabled ? ForeColor : SystemColors.GrayText, TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, r);
    }
}
partial class Browser
{
    readonly MaterialPanel toolbar = new() { Visible = false };
    readonly List<ToolKey> keysBar = [];
    void SetupToolbar()
    {
        Controls.Add(toolbar);
        void Add(string glyph, string name, Action run)
        {
            var key = new ToolKey { Text = glyph, AccessibleName = name, LocationKey = glyph == "" };

            key.Click += (_, _) => run(); tip.SetToolTip(key, name);
            keysBar.Add(key); toolbar.Controls.Add(key);
        }
        Add("\uE76B", "Back", () => WindowAction(3));
        Add("\uE76C", "Forward", () => WindowAction(4));
        Add("\uE72C", "Reload", () => WindowAction(5));
        Add("", "Open Address", FocusAddress);
        Add("\uE734", "Bookmark This Tab", Bookmark);
        Add("\uE896", "Downloads", Downloads);
        Add("\uEA86", "Extensions", Extensions);
        Add("\uE712", "Menu", () => AppMenu().Show(keysBar[7], new Point(keysBar[7].Width, keysBar[7].Height), ToolStripDropDownDirection.BelowLeft));
    }
    void ToolbarLayout(int left, int top, int width)
    {
        toolbar.Visible = data.Toolbar && !full;
        head.NavigationElsewhere = data.Toolbar && !Compact;
        head.Invalidate();
        if (!data.Toolbar || full) return;
        toolbar.SetBounds(left, top, width, Px(40));
        int step = Px(34), extra = Math.Clamp((width - Px(104)) / step - 4, 0, 3);
        int end = width - step * (extra + 1);
        for (int i = 0; i < 8; i++)
        {
            var key = keysBar[i]; key.Visible = i <= 3 || i == 7 || i < 4 + extra;
            key.BackColor = toolbar.BackColor = BackColor; key.ForeColor = ink; key.Frost = Frost;
            int x = i < 4 ? i * step : i == 7 ? width - step : end + (i - 4) * step;
            key.SetBounds(x, Px(4), i == 3 ? Math.Max(1, end - x) : step, Px(32)); key.Invalidate();
        }
    }
    void ToolbarState()
    {
        if (!data.Toolbar || current == null) return;
        keysBar[0].Enabled = active?.CanBack == true; keysBar[1].Enabled = active?.CanForward == true;
        bool busy = active?.Loading == true;
        keysBar[2].Text = busy ? "\uE711" : "\uE72C";
        keysBar[2].AccessibleName = busy ? "Stop" : "Reload";
        tip.SetToolTip(keysBar[2], keysBar[2].AccessibleName);
        keysBar[2].Enabled = web != null;
        keysBar[3].Text = current.Url == "" ? "Enter a web address" : current.Host != "" ? current.Host : current.Label;
        keysBar[4].Enabled = Address.Web(current.Url);
    }
}
