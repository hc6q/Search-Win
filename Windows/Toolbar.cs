using System.Drawing.Drawing2D;
namespace Search;

sealed class ToolKey : Button
{
    public bool LocationKey, TabPosition;
    bool hot, down;
    readonly System.Windows.Forms.Timer motion = new() { Interval = 12 };
    float amount, from, goal;
    long since;
    void Ease()
    {
        from = amount; goal = down ? 1 : hot ? .6f : 0;
        since = Environment.TickCount64;
        if (!Program.MotionEnabled) { amount = goal; motion.Stop(); Invalidate(); return; }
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
        g.Clear(BackColor);
        if(FindForm() is Browser owner)owner.PaintWash(this,g);
        var r = Rectangle.Inflate(ClientRectangle, -1, -1);
        if (LocationKey || amount > 0)
            Surface.Fill(g, r, LocationKey ? r.Height / 2 : 7 * DeviceDpi / 96f, Color.FromArgb((int)((LocationKey ? 14 : 0) + 32 * amount), ForeColor));
        if (Focused && ShowFocusCues)
        {
            using var focus = Surface.Round(Rectangle.Inflate(r, -1, -1), LocationKey ? r.Height / 2 : 7 * DeviceDpi / 96f);
            using var pen = new Pen(SystemColors.Highlight, 1.5f); g.DrawPath(pen, focus);
        }
        if (TabPosition)
        {
            float scale = DeviceDpi / 96f;
            g.TranslateTransform(Width/2f,Height/2f);
            g.ScaleTransform(scale,scale);
            using var shape = Surface.Round(new RectangleF(-8,-6.5f,16,13),2.7f);
            using var pen = new Pen(Color.FromArgb(hot ? 240 : 166, ForeColor),1.3f);
            g.DrawPath(pen,shape);
            if (Parent is FrameBar { RightLights:true }) g.DrawLine(pen,-8,-2,8,-2);
            else g.DrawLine(pen,-2.5f,-6,-2.5f,6);
            return;
        }
        if (LocationKey) r.Inflate(-Height / 2, 0);
        if (!LocationKey)
        {
            string glyph = Text switch { "\uE76B" => "back", "\uE76C" => "next", "\uE72C" => "reload", "\uE711" => "stop", "\uE734" => "bookmark", "\uE896" => "download", "\uEA86" => "puzzlepiece.extension", _ => "more" };
            int size = Height / 2;
            Symbols.Draw(g, glyph, new((Width - size) / 2, (Height - size) / 2, size, size), Enabled ? ForeColor : SystemColors.GrayText); return;
        }
        InterfaceText.Draw(g, Text, Font, r, Enabled ? ForeColor : SystemColors.GrayText, TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }
}
partial class Browser
{
    readonly ToolKey tabPosition = new() { TabPosition = true };
    readonly AddressSurface upperSurface = new() { Visible = false, Radius = 16, ShowFocusBorder = true };
    readonly BufferedPanel toolbar = new() { Visible = false };
    readonly List<ToolKey> keysBar = [];
    readonly List<SettingButton> pinKeys = [];
    readonly Dictionary<SettingButton,string> pinBadges = new();
    readonly Dictionary<SettingButton,Color> badgeColors = new();
    readonly Dictionary<SettingButton,Color> badgeTextColors = new();
    void SetPinBadge(SettingButton pin,string? value,System.Text.Json.JsonElement background,System.Text.Json.JsonElement foreground)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsControl)) pinBadges.Remove(pin);
        else pinBadges[pin] = value.Length <= 4 ? value : value[..3]+"…";
        void ColorFor(Dictionary<SettingButton,Color> colors,System.Text.Json.JsonElement rgba)
        {
            colors.Remove(pin);
            if (rgba.ValueKind == System.Text.Json.JsonValueKind.Array && rgba.GetArrayLength()==4 &&
                rgba.EnumerateArray().All(v=>v.ValueKind==System.Text.Json.JsonValueKind.Number && v.TryGetByte(out _)) &&
                rgba[3].GetByte()>0)
                colors[pin]=Color.FromArgb(rgba[3].GetByte(),rgba[0].GetByte(),rgba[1].GetByte(),rgba[2].GetByte());
        }
        ColorFor(badgeColors,background);
        ColorFor(badgeTextColors,foreground);
        pin.Invalidate();
    }
    string? displayedPins;
    string PinSignature() => current == null || current.Private ? "" : session.Profile + ":" + string.Join(",", library.ExtensionPins.Keys);
    void PositionPins(int step, int end)
    {
        displayedPins = PinSignature();
        var pins = current == null || current.Private ? [] : library.ExtensionPins.Take(Math.Max(0, (end - 3 * step - Px(150)) / step)).ToArray();
        while (pinKeys.Count > pins.Length)
        {
            var last = pinKeys[^1]; pinKeys.RemoveAt(pinKeys.Count - 1);
            tip.SetToolTip(last, null); last.Dispose();
        }
        for (int i = 0; i < pins.Length; i++)
        {
            if (i == pinKeys.Count)
            {
                var b = new SettingButton { Cursor = Cursors.Hand, AnimateHover = true };
                b.Click += (_, _) => ExtensionTask(() => OpenExtensions(b, (string)b.Tag!));
                b.MouseUp += (_, e) => { if (e.Button == MouseButtons.Right) ExtensionTask(() => OpenExtensions(b, (string)b.Tag!, true)); };
                b.Render += (_, e) =>
                {
                    if (b.HoverAmount > 0) Surface.Fill(e.Graphics, Rectangle.Inflate(b.ClientRectangle, -1, -1), Px(7), Color.FromArgb((int)(255*b.HoverAmount),selected));
                    if (b.Image != null)
                    {
                        int size = Px(18);
                        e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        e.Graphics.DrawImage(b.Image, new Rectangle((b.Width - size) / 2, (b.Height - size) / 2, size, size));
                    }
                    else InterfaceText.Draw(e.Graphics, b.Text, Font, b.ClientRectangle, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    if (inactiveActions.Contains(b))
                    {
                        using var veil = new SolidBrush(Color.FromArgb(150,b.BackColor));
                        e.Graphics.FillRectangle(veil,b.ClientRectangle);
                    }
                    if (pinBadges.TryGetValue(b,out var badge))
                    {
                        using var font = Typography.UI(9f * DeviceDpi / 96,true,GraphicsUnit.Pixel);
                        int w = Math.Clamp(InterfaceText.Width(e.Graphics,badge,font)+Px(6),Px(13),b.Width);
                        var rect = new Rectangle(b.Width-w,b.Height-Px(13),w,Px(13));
                        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        var fill = badgeColors.GetValueOrDefault(b,Color.FromArgb(192,48,48));
                        Surface.Fill(e.Graphics,rect,Px(5),fill);
                        var textColor = badgeTextColors.GetValueOrDefault(b, (299*fill.R + 587*fill.G + 114*fill.B) > 145000 ? Color.Black : Color.White);
                        InterfaceText.Draw(e.Graphics,badge,font,rect,textColor,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
                    }
                };
                b.Disposed += (_, _) => { inactiveActions.Remove(b); pinBadges.Remove(b); badgeColors.Remove(b); badgeTextColors.Remove(b); b.Image?.Dispose(); };
                pinKeys.Add(b); toolbar.Controls.Add(b);
            }
            var button = pinKeys[i];
            var (id, title) = pins[i];
            if (!Equals(button.Tag, id) || button.AccessibleDescription != session.Profile)
            {
                button.AccessibleDescription = session.Profile; inactiveActions.Remove(button); pinBadges.Remove(button); badgeColors.Remove(button); badgeTextColors.Remove(button);
                button.Image?.Dispose(); button.Image = ReadExtensionIcon(id);
                button.Tag = id; button.AccessibleName = title;
                button.Text = title.Length > 0 ? System.Globalization.StringInfo.GetNextTextElement(title) : "•";
                tip.SetToolTip(button, title);
            }
            button.BackColor = BackColor;
            button.SetBounds(end + (i - pins.Length) * step, Px(4), step, Px(32));
        }
        keysBar[3].Width = Math.Max(1, end - pins.Length * step - keysBar[3].Left);
        upperSurface.Bounds = keysBar[3].Bounds;
        upper.SetBounds(Px(15),(upperSurface.Height-upper.PreferredHeight)/2,Math.Max(1,upperSurface.Width-Px(30)),upper.PreferredHeight);
        if (editingTop) PositionSuggestions();
    }
    void SetupToolbar()
    {
        Controls.Add(toolbar);
        tabPosition.Click += (_,_) => ToggleTabPosition();
        upper.BorderStyle = BorderStyle.None;
        upper.Font = Font;
        upper.Prompt = "Search or enter a web address";
        upper.AccessibleName = "Address bar";
        upperSurface.Controls.Add(upper);
        upperSurface.MouseDown += (_,_) => upper.Focus();
        toolbar.Controls.Add(upperSurface);
        void Add(string glyph, string name, Action run)
        {
            var key = new ToolKey { Text = glyph, AccessibleName = name, LocationKey = glyph == "" };

            key.Click += (_, _) => run(); tip.SetToolTip(key, name);
            keysBar.Add(key); toolbar.Controls.Add(key);
        }
        Add("\uE76B", "Back", () => WindowAction(3));
        Add("\uE76C", "Forward", () => WindowAction(4));
        Add("\uE72C", "Reload", () => WindowAction(5));
        Add("", "Open Address", FocusToolbar);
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
            var key = keysBar[i]; key.Visible = i == 3 ? !editingTop : i < 3 || i == 7 || i < 4 + extra;
            key.BackColor = toolbar.BackColor = BackColor; key.ForeColor = ink;
            int x = i < 4 ? i * step : i == 7 ? width - step : end + (i - 4) * step;
            key.SetBounds(x, Px(4), i == 3 ? Math.Max(1, end - x) : step, Px(32)); key.Invalidate();
        }
        PositionPins(step, end);
    }
    void ToolbarState()
    {
        if (!data.Toolbar || current == null) return;
        if (displayedPins != PinSignature()) ToolbarLayout(toolbar.Left, toolbar.Top, toolbar.Width);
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
