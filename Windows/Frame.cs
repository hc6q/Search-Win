using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
namespace Search;

sealed class AddressSurface : Panel
{
    public int Radius = 14;
    public bool ShowFocusBorder;
    protected override void OnEnter(EventArgs e) { base.OnEnter(e); if (ShowFocusBorder) Invalidate(); }
    protected override void OnLeave(EventArgs e) { base.OnLeave(e); if (ShowFocusBorder) Invalidate(); }
    public AddressSurface() { DoubleBuffered = true; ResizeRedraw = true; }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (Width < 2 || Height < 2) return;
        var g = e.Graphics;
        if (Parent is Browser owner && owner.AddressGround.IsHandleCreated)
        {
            // Repaint the exact same wallpaper and soft shadow in the four
            // corners of the child window using the stage's coordinates.
            var stage = owner.AddressGround; var save = g.Save();
            int x = Left - stage.Left, y = Top - stage.Top;
            g.TranslateTransform(-x, -y);
            using var args = new PaintEventArgs(g, new Rectangle(x, y, Width, Height));
            InvokePaintBackground(stage, args);
            InvokePaint(stage, args);
            g.Restore(save);
        }
        else g.Clear(Parent?.BackColor ?? BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Surface.Fill(g, ClientRectangle, Radius * DeviceDpi / 96f, BackColor);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Surface.Round(new(.5f, .5f, Width - 1, Height - 1), Radius * DeviceDpi / 96f);
        bool focused = ShowFocusBorder && ContainsFocus;
        bool dark = BackColor.GetBrightness() < .5;
        var color = SystemInformation.HighContrast
            ? (focused ? SystemColors.Highlight : SystemColors.WindowText)
            : Surface.Gray(focused ? (dark ? 127 : 158) : (dark ? 65 : 230));
        using var pen = new Pen(color, (focused ? 1.35f : 1f) * DeviceDpi / 96f);
        e.Graphics.DrawPath(pen, path);
    }
}

sealed class FrameBar : BufferedPanel
{
    public bool HideLights, RightLights;
    public bool Compact;
    public bool Inset;
    public bool Footer, ShowSpaces;
    public SpaceLook? Look;
    public bool NavigationElsewhere;
    public bool CanBack, CanForward, Loading;
    public event Action<int>? Press;
    int hover = -1;
    public FrameBar() { DoubleBuffered = true; ResizeRedraw = true; }
    int U(int n) => (int)Math.Round(n * DeviceDpi / 96d);
    internal int At(int x, int y)
    {
        if (RightLights)
        {
            int slot = x - Width + U(78);
            return slot < 0 || slot >= U(69) ? -1 : slot < U(23) ? 1 : slot < U(46) ? 2 : 0;
        }
        if (HideLights && Compact) y += U(74);
        if (Compact)
        {
            if (x < U(10) || x >= Width - U(10)) return -1;
            if (Footer) return y < U(33) ? 7 : 6;
            if (!HideLights && y >= U(6) && y < U(75)) return (y - U(6)) / U(23);
            if (y >= U(110) && y < U(197)) return 3 + (y - U(110)) / U(29);
            return -1;
        }
        if (Footer)
        {
            if (Width >= U(180) && x < U(40)) return 9;
            return x < U(Width >= U(180) ? 72 : 34) ? 6 : x >= Width - U(34) ? 7 : -1;
        }
        if (Inset && Height > U(32)) x -= U(10);
        if (!HideLights && x >= U(5) && x < U(74)) return (x - U(5)) / U(23);
        if (NavigationElsewhere) return -1;
        if (Inset && Height > U(32)) return Width >= U(180) && x >= U(78) && x < U(168) ? 3 + (x - U(78)) / U(30) : -1;
        if (Width >= U(HideLights ? 90 : 158) && x >= Width - U(86)) return Math.Min(2, (x - Width + U(86)) / U(29)) + 3;
        return -1;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e); int hot = At(e.X, e.Y);
        if (hot != hover) { hover = hot; Invalidate(); }
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int i = At(e.X, e.Y);
        if (e.Button == MouseButtons.Right) Press?.Invoke(8);
        else if (e.Button == MouseButtons.Left && i >= 0) Press?.Invoke(i);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(DeviceDpi / 96f, DeviceDpi / 96f);
        float w = Width * 96f / DeviceDpi;
        var gray = Surface.Gray(BackColor.GetBrightness() < .5 ? 148 : 140);
        if (Look?.Gradient is { Valid:true } && !SystemInformation.HighContrast) gray = Surface.Gray(BackColor.GetBrightness() < .5 ? 214 : 62);
        using var ink = new Pen(gray, 1.15f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        if (HideLights && Compact) g.TranslateTransform(0,-74);
        if (Compact && hover >= 3)
        {
            int y = Footer ? (hover == 7 ? 16 : 49) : 124 + (hover - 3) * 29;
            Surface.Fill(g, new Rectangle(12, y - 13, 28, 26), 7, Surface.Gray(BackColor.GetBrightness() < .5 ? 45 : 229));
        }
        else if ((Footer && hover is 6 or 7 or 9) || (!Footer && hover is >= 3 and <= 5))
        {
            bool insetHover = Inset && Height > U(32) && !Footer;
            int center = Footer ? (hover == 9 ? 23 : hover == 6 ? w >= 180 ? 55 : 17 : (int)w - 17) : insetHover ? 103 + (hover - 3) * 30 : (int)w - 72 + (hover - 3) * 29;
            Surface.Fill(g, new Rectangle(center - 12, insetHover ? 14 : 4, 24, 24), 7, Surface.Gray(BackColor.GetBrightness() < .5 ? 45 : 239));
        }
        if (Footer)
        {
            if (Look is {} style)
            {
                var color = style.Rgb == 0 || SystemInformation.HighContrast ? gray : Color.FromArgb(255,Color.FromArgb(style.Rgb));
                Symbols.DrawVector(g, style.Symbol, new Rectangle(Compact ? 18 : (int)w-25,8,16,16),color);
            }
            if (Compact)
            {
                if (Look == null) for (int dot = -1; dot <= 1; dot++) g.FillEllipse(ink.Brush, 24.5f + dot * 5, 14.5f, 3, 3);
                g.TranslateTransform(9, 33);
            }
            var saved = g.Save();
            if (!Compact && w >= 180)
            {
                Symbols.DrawVector(g, "bookmark", new Rectangle(15, 8, 16, 16), gray);
                g.TranslateTransform(38, 0);
            }
            for (int i = 0; i < 3; i++)
            {
                int y = 12 + i * 4, x = i == 1 ? 14 : 20;
                g.DrawLine(ink, 11, y, 23, y);
                using var brush = new SolidBrush(BackColor);
                g.FillEllipse(brush, x - 1.5f, y - 1.5f, 3, 3);
                g.DrawEllipse(ink, x - 1.5f, y - 1.5f, 3, 3);
            }
            g.Restore(saved);
            if (ShowSpaces && Look == null) Symbols.DrawVector(g, "square.stack", new Rectangle((int)w-25,8,16,16),gray);
            else if (!Compact && Look == null && hover == 7) for (int i = 0; i < 3; i++) g.FillEllipse(ink.Brush, w - 23 + 5 * i, 15, 2.5f, 2.5f);
            return;
        }
        bool inset = !Compact && Inset && Height > U(32);
        if (inset) g.TranslateTransform(10, 10);
        Color[] lights = [Color.FromArgb(255, 95, 87), Color.FromArgb(255, 189, 46), Color.FromArgb(40, 200, 64)];
        for (int i = 0; i < 3; i++)
        {
            if (Compact) g.TranslateTransform(0, i == 0 ? 1 : 23);
            if (HideLights) continue;
            float x = RightLights ? w - 21 - (i == 0 ? 0 : i == 1 ? 46 : 23) : Compact ? 26 : 16 + 23 * i;
            using var fill = new SolidBrush(lights[i]);
            using var edge = new Pen(Color.FromArgb(34, 0, 0, 0), .7f);
            g.FillEllipse(fill, x - 7, 9, 14, 14); g.DrawEllipse(edge, x - 6.7f, 9.3f, 13.4f, 13.4f);
            if (hover is >= 0 and < 3)
            {
                using var glyph = new Pen(Color.FromArgb(155, 30, 30, 30), 1.3f);
                if (i == 0) { g.DrawLine(glyph, x - 3, 13, x + 3, 19); g.DrawLine(glyph, x + 3, 13, x - 3, 19); }
                if (i == 1) g.DrawLine(glyph, x - 4, 16, x + 4, 16);
                if (i == 2) { using var arrows = new SolidBrush(glyph.Color); g.FillPolygon(arrows, new PointF[] { new(x - 3, 13), new(x + 2, 13), new(x - 3, 18) }); g.FillPolygon(arrows, new PointF[] { new(x + 3, 19), new(x - 2, 19), new(x + 3, 14) }); }
            }
        }
        if (inset) g.TranslateTransform(-10, 0);
        if (NavigationElsewhere) return;
        if (Compact) g.TranslateTransform(0, 61);
        else if ((!Inset && !HideLights && hover < 3) || w < (inset ? 180 : HideLights ? 90 : 158)) return;
        for (int i = 0; i < 3; i++)
        {
            if (Compact && i > 0) g.TranslateTransform(0, 29);
            float x = Compact ? 26 : inset ? 103 + i * 30 : w - 72 + i * 29;
            ink.Color = Color.FromArgb(i == 0 && !CanBack || i == 1 && !CanForward ? 85 : 255, gray);
            if (i < 2)
            {
                int d = i == 0 ? -1 : 1;
                g.DrawLines(ink, new PointF[] { new(x - 2 * d, 11), new(x + 3 * d, 16), new(x - 2 * d, 21) });
            }
            else if (Loading)
            {
                g.DrawLine(ink, x - 4, 12, x + 4, 20); g.DrawLine(ink, x + 4, 12, x - 4, 20);
            }
            else
            {
                g.DrawArc(ink, x - 5, 11, 10, 10, 15, 300);
                g.DrawLines(ink, new PointF[] { new(x + 4, 9), new(x + 4, 13), new(x, 13) });
            }
        }
    }
}

partial class Browser
{
    readonly FrameBar head = new(), foot = new() { Footer = true };
    readonly Panel railLine = new();
    readonly AddressSurface address = new();
    bool editing;
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window, int msg, IntPtr w, IntPtr l);
    void BindCaption(Control surface, Func<Point, bool> isFree)
    {
        Rectangle? pending = null;
        surface.MouseDown += (_, e) =>
        {
            pending = null;
            if (e.Button != MouseButtons.Left || !isFree(e.Location)) return;
            if (e.Clicks == 2)
            {
                WindowAction(2);
                return;
            }
            // Preserve the first click for Windows double-click detection.
            var size = SystemInformation.DragSize;
            pending = new Rectangle(e.X - size.Width / 2, e.Y - size.Height / 2, size.Width, size.Height);
        };
        surface.MouseUp += (_, _) => pending = null;
        surface.MouseCaptureChanged += (_, _) => pending = null;
        surface.MouseMove += (_, e) =>
        {
            if (pending is not Rectangle box || box.Contains(e.Location) || e.Button != MouseButtons.Left) return;
            pending = null;
            var screen = surface.PointToScreen(e.Location);
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 2, (screen.Y << 16) | (screen.X & 0xffff)); // WM_NCLBUTTONDOWN, HTCAPTION
        };
    }
    void WindowAction(int n)
    {
        switch (n)
        {
            case 0: Close(); break;
            case 1: WindowState = FormWindowState.Minimized; break;
            case 2: WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; break;
            case 3: if (web?.CanGoBack == true) web.GoBack(); break;
            case 4: if (web?.CanGoForward == true) web.GoForward(); break;
            case 5: if(RetryInitialization(current)) break; if (active?.Loading == true) web?.Stop(); else web?.Reload(); break;
            case 6: MenuList(); break;
            case 7: Spaces(); break;
            case 9: Bookmarks(); break;
            case 8: ColumnMenu().Show(Cursor.Position); break;
        }
    }
    readonly FrameBar rightLights = new() { RightLights = true, NavigationElsewhere = true, Visible = false };
    void SetFrame()
    {
        FormBorderStyle = FormBorderStyle.None;
        DoubleBuffered = true;
        rightLights.Press += WindowAction;
        head.Press += WindowAction; foot.Press += WindowAction;
        tabs.AddPage += () => { if (IsEmpty(current)) FocusAddress(); else New(); };
        BindCaption(chrome, _ => true);
        foreach (var bar in new[] { head, foot, rightLights })
            BindCaption(bar, p => bar.At(p.X, p.Y) < 0);
        BindCaption(tabs, tabs.IsEmptyAt);
        tabs.EmptyMenu += () => ColumnMenu().Show(Cursor.Position);
        tabs.IsPlaying = p => live.GetValueOrDefault(p)?.Audible == true;
        tabs.IsLoading = p => live.GetValueOrDefault(p)?.Loading == true;
        tabs.ToggleAudio += ToggleTabAudio;
        tabs.IconFor = TabImage;
        address.Controls.Add(central);
        input.BorderStyle = BorderStyle.None;
        input.Font = Typography.UI(11.625f);
        input.Prompt = "Enter a web address";
        matches.BorderStyle = BorderStyle.None;
        matches.DrawMode = DrawMode.OwnerDrawFixed;
        Corners.Popup(matches,12);
        matches.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= matches.Items.Count) return;
            bool hot = e.State.HasFlag(DrawItemState.Selected);
            using var brush = new SolidBrush(paper);
            e.Graphics.FillRectangle(brush,e.Bounds);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            if(hot)Surface.Fill(e.Graphics,Rectangle.Inflate(e.Bounds,-Px(4),-Px(2)),Px(9),selected);
            var item=matches.Items[e.Index];
            var hit=item as AddressResult;
            var muted=Surface.Gray(paper.GetBrightness()<.5?169:108);
            Symbols.Draw(e.Graphics,hit?.Icon??"search",new Rectangle(Px(14),e.Bounds.Top+Px(10),Px(16),Px(16)),muted);
            const TextFormatFlags flags=TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter;
            string detail=hit?.Detail??"";
            int width=detail==""?0:Math.Min(e.Bounds.Width/3,InterfaceText.Width(e.Graphics,detail,Font)+Px(5));
            var line=new Rectangle(Px(41),e.Bounds.Top,e.Bounds.Width-Px(67)-width,e.Bounds.Height);
            InterfaceText.Draw(e.Graphics,item?.ToString(),Font,line,ink,flags);
            if(width>0)InterfaceText.Draw(e.Graphics,detail,Font,new Rectangle(line.Right+Px(10),line.Top,width,line.Height),muted,flags|TextFormatFlags.Right);
        };
        InstallFold();
        Controls.AddRange([matches, address, chrome, favorites, stage]);
        tip.SetToolTip(foot, "Favoritos   ·   Menu   ·   Espaços e perfis");
        head.AccessibleName = "Fechar, minimizar, maximizar, voltar, avançar e recarregar";
        foot.AccessibleName = "Favoritos, menu e espaços";
        input.AccessibleName = "Endereço";
        address.VisibleChanged += (_, _) => stage.Invalidate();
        stage.Paint += (_, e) =>
        {
            if (!address.Visible || SystemInformation.HighContrast) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = address.Bounds;
            box.Offset(-stage.Left, -stage.Top + Px(4));
            for (int i = 40; i > 0; i -= 4)
            {
                var shadow = Rectangle.Inflate(box, Px(i), Px(i));
                Surface.Fill(g, shadow, Px(14 + i), Color.FromArgb(1, 0, 0, 0));
            }
        };
        stage.MouseDown += (_, _) => DismissAddress();
        Shown += (_, _) => { RoundWindow(); Application.AddMessageFilter(this); };
        FormClosed += (_, _) => Application.RemoveMessageFilter(this);
    }
    public Control AddressGround => stage;
    void RoundWindow() => Corners.Window(this, !full && WindowState == FormWindowState.Normal);
    void DismissAddress()
    {
        ++query;
        completion = null;
        editing = editingTop = false;
        upperSurface.Hide();
        if (keysBar.Count > 3) keysBar[3].Show();
        matches.Hide();
        if (current == null) return;
        RestoreAddress(current.Url=="" ? current.AddressDraft ?? "" : current.Url);
        if (current.Url != "") address.Hide();
    }
    void PositionAddress()
    {
        if (editingTop && (!data.Toolbar || full)) DismissAddress();
        upperSurface.Visible = editingTop;
        if (editingTop) upperSurface.BringToFront();
        keysBar[3].Visible = !editingTop;
        if (current == null || full || (!editing && current.Url != ""))
        {
            address.Hide(); matches.Hide(); return;
        }
        int width = Math.Min(Px(560), Math.Max(Px(180), stage.Width - Px(28)));
        int left = stage.Left + (stage.Width - width) / 2;
        int top = stage.Top + Math.Max(Px(12), (stage.Height - Px(110)) / 2);
        address.SetBounds(left, top, width, Px(50));
        central.SetBounds(Px(22), (address.Height - central.PreferredHeight) / 2, width - Px(44), central.PreferredHeight);
        address.Visible = !editingTop || current.Url == "";
        if (address.Visible) address.BringToFront();
        PositionSuggestions();
        HomeLayout();
    }
    void PositionSuggestions()
    {
        var anchor = editingTop ? upperSurface.Bounds : address.Bounds;
        if (editingTop) anchor.Offset(toolbar.Location);
        matches.ItemHeight = Px(36);
        matches.SetBounds(anchor.Left,anchor.Bottom + Px(7),anchor.Width,matches.Height);
        if (matches.Visible) PlaceSuggestions();
    }
}

// Preserve Windows edge resizing despite using a client-drawn title area.
partial class Browser : IMessageFilter
{
    bool IMessageFilter.PreFilterMessage(ref Message m)
    {
        if(WalkMessage(m))return true;
        if (m.Msg is not (0x200 or 0x201) || full || !ContainsFocus || WindowState != FormWindowState.Normal || !Visible) return false;
        Point pos = PointToClient(Cursor.Position);
        if (!ClientRectangle.Contains(pos)) return false;
        int gap = Px(5);
        bool left = pos.X < gap, right = pos.X >= ClientSize.Width - gap, top = pos.Y < gap, bottom = pos.Y >= ClientSize.Height - gap;
        int edge = top ? (left ? 4 : right ? 5 : 3) : bottom ? (left ? 7 : right ? 8 : 6) : left ? 1 : right ? 2 : 0;
        if (edge == 0) return false;
        Cursor.Current = edge switch { 1 or 2 => Cursors.SizeWE, 3 or 6 => Cursors.SizeNS, 4 or 8 => Cursors.SizeNWSE, _ => Cursors.SizeNESW };
        if (m.Msg == 0x201) { ReleaseCapture(); SendMessage(Handle, 0x112, 0xF000 + edge, 0); }
        return true;
    }
}

// Unlike a native cue banner, the prompt remains visible while the empty field has focus.
sealed class PromptBox : TextBox
{
    public event Action? CharacterEntered;
    public string Prompt { get; set; } = "";
    protected override void WndProc(ref Message message)
    {
        base.WndProc(ref message);
        // Only complete typed characters after the native edit has moved the
        // caret. Deleting the selected suffix must leave the user's prefix.
        if (message.Msg == 0x102 && message.WParam >= 32 && message.WParam < 127)
            CharacterEntered?.Invoke();
        if (message.Msg is not (0xF or 0x317 or 0x318) || TextLength != 0 || !IsHandleCreated || Prompt.Length == 0) return;
        using var g = message.Msg == 0xF || message.WParam == IntPtr.Zero ? CreateGraphics() : Graphics.FromHdc(message.WParam);
        var box = ClientRectangle;
        box.Inflate(-2, 0);
        InterfaceText.Draw(g, Prompt, Font, box, SystemInformation.HighContrast ? ForeColor : Surface.Gray(BackColor.GetBrightness() > .5 ? 172 : 124),
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}
