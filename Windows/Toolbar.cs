using System.Drawing.Drawing2D;
namespace Search;

sealed class ToolKey : Button
{
    public bool Frost, LocationKey;
    bool hot, down;
    public ToolKey() { FlatStyle = FlatStyle.Flat; DoubleBuffered = true; UseMnemonic = false; }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = down = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down = true; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);
        bool dark = BackColor.GetBrightness() < .5;
        var r = Rectangle.Inflate(ClientRectangle, -1, -1);
        var tone = Glass.Mix(BackColor, ForeColor, down ? .19 : hot ? .12 : .055);
        if (Frost) Glass.Lens(g, r, r.Height / 2, tone, dark);
        else if (hot || LocationKey) Surface.Fill(g, r, r.Height / 2, tone);
        if (LocationKey) r.Inflate(-Height / 2, 0);
        TextRenderer.DrawText(g, Text, Font, r, Enabled ? ForeColor : SystemColors.GrayText, TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, r);
    }
}
partial class Browser
{
    readonly Panel toolbar = new() { Visible = false };
    readonly List<ToolKey> keysBar = [];
    void SetupToolbar()
    {
        Controls.Add(toolbar);
        void Add(string glyph, string name, Action run)
        {
            var key = new ToolKey { Text = glyph, AccessibleName = name, LocationKey = glyph == "" };
            if (!key.LocationKey) key.Font = new Font("Segoe MDL2 Assets", 11);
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
