using System.Drawing.Drawing2D;
namespace Search;

static class Surface
{
    public static Color Gray(int value) => Color.FromArgb(value, value, value);
    public static GraphicsPath Round(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure(); return path;
    }
    public static void Fill(Graphics g, Rectangle r, float radius, Color color)
    {
        using var shape = Round(r, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, shape);
    }
}

// Design.swift, Side.swift: draw only visible tiles and rows in one native window.
sealed partial class TabStrip : Panel
{
    List<Page> pages = [];
    Page? selected, hover, pressed;
    public Func<Page, bool>? Folded;
    public bool Cards;
    public bool RightColumn;
    bool icons, closeVisible;
    Size lastSize;
    int hoverIndex = -1;
    readonly System.Windows.Forms.Timer dwell = new() { Interval = 500 };
    Font? normalFont, smallFont;
    int fontDpi;
    void DropFonts() { normalFont?.Dispose(); smallFont?.Dispose(); }
    void DirtyCell(int index)
    {
        if (index < 0 || index > pages.Count || extent == 0) return;
        var r = Cell(index); r.Inflate(2, 2);
        if (ClientRectangle.IntersectsWith(r)) Invalidate(r);
    }
    Rectangle CloseBox(int index)
    {
        var cell = Cell(index);
        return new Rectangle(cell.Left, cell.Top, U(14), U(14));
    }
    bool closeHot;
    Rectangle CloseTarget(Rectangle cell) => new(cell.Right - U(24), cell.Top + (cell.Height - U(20)) / 2, U(20), U(20));
    bool OnClose(int index, Point point)
    {
        if (index < 0 || index >= pages.Count) return false;
        if (pages[index] is PinHeader) return false;
        if (icons) return closeVisible && pages[index] == selected && CloseBox(index).Contains(point);
        if (index < pins) return false;
        var cell = Cell(index);
        return CloseTarget(cell).Contains(point);
    }
    long hoverStart;
    int fadeOut = -1;
    double hoverAmount = 1;
    void HoverAt(int index)
    {
        var next = pages.ElementAtOrDefault(index);
        if (index == hoverIndex && hover == next && plusHover == (index == pages.Count)) return;
        speakerHot = false;
        dwell.Stop(); closeVisible = false; closeHot = false;

        DirtyCell(fadeOut);
        fadeOut = -1; hoverAmount = 1; hoverStart = 0;
        if (Motion && !dragging && wheelStart == 0)
        {
            fadeOut = hoverIndex;
            hoverStart = System.Diagnostics.Stopwatch.GetTimestamp();
            hoverAmount = 0;
            pulse.Start();
        }
        DirtyCell(hoverIndex); hoverIndex = index; DirtyCell(index);
        hover = next; plusHover = index == pages.Count;
        if (icons && hover != null && !hover.Pinned && hover == selected) dwell.Start();
        string title = hover == null ? (plusHover ? "New Tab" : "") : hover.Label;
        if (hover != null)
        {
            string detail = hover.Private ? "Private" : hover.Draft ? "" : icons ? hover.Host : hover.Url;
            if (detail != "" && detail != title) title += "\n" + detail;
        }
        tooltip.SetToolTip(this, title);
        hintVersion++; if (hover != null && !hover.Private && Program.Data.MemoryHint) Hint(hover, title, hintVersion);
    }
    bool vertical, plusHover, plusDown, closeDown;
    int pins, columns, rowsTop, extent, offset, maximum;
    readonly ToolTip tooltip = new();
    public event Action<Page, MouseButtons>? Choose;
    public event Action<Page, Page>? Reorder;
    public event Action<Page>? Divide;
    public event Action? AddPage, DragFrame, EmptyMenu;
    public Func<Page, Image?>? IconFor;
    int U(int value) => (int)Math.Round(value * DeviceDpi / 96d);
    public bool GradientBackground { get; set; }
    bool Dark => BackColor.GetBrightness() < .5;
    public TabStrip()
    {
        rotation.Tick += (_, _) => Turn();
        glide.Tick += (_, _) => StepDrag();

        pulse.Tick += (_, _) => Animate();
        AutoScroll = false; DoubleBuffered = true; ResizeRedraw = true;
        MouseLeave += (_, _) => HoverAt(-1);
        dwell.Tick += (_, _) =>
        {
            dwell.Stop();
            if (icons && hover != null && hover == selected && !hover.Pinned && IndexAt(PointToClient(Cursor.Position)) == hoverIndex)
            { closeVisible = true; DirtyCell(hoverIndex); }
        };
        Scroll += (_, _) => Invalidate();
    }
    int Offset => offset;
    readonly System.Windows.Forms.Timer pulse = new() { Interval = 12 };
    Rectangle origin, destination, highlight;
    long started, wheelStart;
    int wheelFrom, wheelTarget;
    bool Motion => Program.MotionEnabled;
    void StopMotion()
    {
        pulse.Stop();
        hoverStart = 0; fadeOut = -1; hoverAmount = 1;
        highlight = Rectangle.Empty;
        wheelStart = 0;
    }
    void Animate()
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (wheelStart != 0)
        {
            double t = Math.Min(1, System.Diagnostics.Stopwatch.GetElapsedTime(wheelStart, now).TotalSeconds / .145);
            offset = wheelTarget + (int)Math.Round((wheelFrom - wheelTarget) * Math.Pow(1 - t, 3));
            if (t >= 1) wheelStart = 0;
            var point = PointToClient(Cursor.Position);
            int index = IndexAt(point);
            HoverAt(index);
            Invalidate();
        }
        if (!highlight.IsEmpty)
        {
            // Design.Motion.glideSpring. Solve the damped spring at the actual frame time.
            const double damping = .82;
            double t = System.Diagnostics.Stopwatch.GetElapsedTime(started, now).TotalSeconds;
            double omega = 2 * Math.PI / .34, w = omega * Math.Sqrt(1 - damping * damping);
            double remaining = Math.Exp(-damping * omega * t) * (Math.Cos(w * t) + damping * omega / w * Math.Sin(w * t));
            int Blend(int a, int b) => b + (int)Math.Round((a - b) * remaining);
            var old = highlight;
            int stretch = (int)(Math.Sin(Math.Min(1, t / .28) * Math.PI) * Math.Min(U(12), Math.Abs(vertical ? destination.Y - origin.Y : destination.X - origin.X) * .12));
            highlight = new(Blend(origin.X, destination.X), Blend(origin.Y, destination.Y), Blend(origin.Width, destination.Width), Blend(origin.Height, destination.Height));
            highlight.Inflate(vertical ? -stretch / 3 : stretch, vertical ? stretch : -stretch / 3);
            var dirty = Rectangle.Union(old, highlight);
            if (t >= .35) { dirty = Rectangle.Union(dirty, destination); highlight = Rectangle.Empty; }
            dirty.Inflate(2, 2);
            Invalidate(dirty);
        }
        if (hoverStart != 0)
        {
            double t = Math.Clamp(System.Diagnostics.Stopwatch.GetElapsedTime(hoverStart).TotalMilliseconds/140,0,1);
            hoverAmount = 1 - Math.Pow(1-t,3);
            DirtyCell(fadeOut); DirtyCell(hoverIndex);
            if (t >= 1) { fadeOut = -1; hoverStart = 0; }
        }
        if (wheelStart == 0 && highlight.IsEmpty && hoverStart == 0) pulse.Stop();
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        int goal = Math.Clamp((wheelStart == 0 ? offset : wheelTarget) - e.Delta * U(90) / 120, 0, maximum);
        StopMotion();
        HoverAt(-1);
        if (Motion && Math.Abs(e.Delta) >= 120 && goal != offset)
        {
            wheelFrom = offset; wheelTarget = goal;
            wheelStart = System.Diagnostics.Stopwatch.GetTimestamp();
            pulse.Start();
        }
        else
        {
            offset = goal; HoverAt(IndexAt(e.Location));

        }
        Invalidate();
        base.OnMouseWheel(e);
    }
    int Length => vertical ? ClientSize.Height : ClientSize.Width;
    Rectangle Cell(int i)
    {
        if (!vertical)
        {
            int x = i < pins ? i * U(38) : pins * U(38) + (i - pins) * extent;
            return new(x - Offset, U(3), i < pins ? U(34) : i == pages.Count ? U(30) : extent - U(2), U(28));
        }
        if (icons) return new((Width - U(32)) / 2, i * extent - Offset, U(32), U(32));
        if (i < pins) return new(U(10) + i % columns * U(38), i / columns * U(38) - Offset, U(34), U(34));
        return new(U(10), rowsTop + (i - pins) * extent - Offset, ClientSize.Width - U(20), U(28));
    }
    int IndexAt(Point pt)
    {
        if (extent == 0 || !ClientRectangle.Contains(pt)) return -1;
        int along = (vertical ? pt.Y : pt.X) + Offset;
        int i;
        if (vertical && along < rowsTop)
        {
            int col = (pt.X - U(10)) / U(38);
            if (col >= columns) return -1;
            i = along / U(38) * columns + col;
            if (i >= pins) return -1;
        }
        else if (!vertical && along < pins * U(38)) i = along / U(38);
        else i = pins + (along - rowsTop) / extent;
        return i <= pages.Count && Cell(i).Contains(pt) ? i : -1;
    }
    public void RedrawPage(Page page) => DirtyCell(pages.IndexOf(page));
    public void Display(List<Page> items, Page current, bool side, bool compact, bool cycling = false)
    {
        if (dragging && (sourceIndex >= items.Count || items[sourceIndex] != pressed || compact != icons || vertical != side)) CancelDrag();
        if (landing != null && (icons != compact || vertical != side || lastSize != ClientSize || !items.Contains(landing)))
            StopLanding();
        bool layoutChanged = icons != compact || vertical != side || lastSize != ClientSize;
        lastSize = ClientSize;
        bool reveal = selected != current || layoutChanged;
        bool hovering = hoverIndex >= 0;
        if (reveal || pages.Count != items.Count) HoverAt(-1);
        var previous = selected;
        int oldOffset = offset;
        int oldIndex = reveal && !layoutChanged && previous != null && vertical == side && pages.Count == items.Count ? pages.IndexOf(previous) : -1;
        var oldHighlight = highlight;
        var from = oldIndex < 0 ? Rectangle.Empty : highlight.IsEmpty ? Cell(oldIndex) : highlight;
        bool resized = vertical != side || pages.Count != items.Count;
        pages = items; selected = current; vertical = side;
        icons = compact;
        pins = 0;
        if (!icons) while (pins < items.Count && items[pins].Pinned && !items[pins].PinRow) pins++;
        extent = side ? U(icons ? 36 : 30) : Math.Clamp((ClientSize.Width - pins * U(38) - U(32)) / Math.Max(1, items.Count - pins), U(84), U(188));
        columns = Math.Max(1, (Width - U(20) + U(4)) / U(38));
        rowsTop = side ? (pins == 0 ? 0 : ((pins + columns - 1) / columns) * U(38) + U(6)) : pins * U(38);
        int length = rowsTop + extent * (items.Count - pins) + (side ? extent : U(32));
        maximum = Math.Max(0, length - Length);
        offset = Math.Clamp(offset, 0, maximum);
        if (reveal && Length > 0 && items.IndexOf(current) is int index && index >= 0)
        {
            var cell = Cell(index);
            int low = side ? cell.Top : cell.Left, high = side ? cell.Bottom : cell.Right;
            int target = Offset + (low < 0 ? low : Math.Max(0, high - Length));
            offset = Math.Clamp(target, 0, maximum);
        }
        if (reveal || resized || offset != oldOffset || (!highlight.IsEmpty && (items.IndexOf(current) is int pos && (pos < 0 || Cell(pos) != destination)))) StopMotion();
        if (oldIndex >= 0 && items[oldIndex] == previous && offset == oldOffset && from.IntersectsWith(ClientRectangle) && Motion)
        {
            int to = items.IndexOf(current);
            if (to >= 0 && Cell(to).IntersectsWith(ClientRectangle))
            {
                origin = highlight = from; destination = Cell(to);
                started = System.Diagnostics.Stopwatch.GetTimestamp();
                pulse.Start();
            }
        }
        if (hovering) HoverAt(IndexAt(PointToClient(Cursor.Position)));
        if (cycling && oldIndex >= 0 && offset == oldOffset && !layoutChanged)
        {
            DirtyCell(oldIndex); DirtyCell(items.IndexOf(current));
            if (!oldHighlight.IsEmpty) Invalidate(Rectangle.Inflate(oldHighlight, 2, 2));
        }
        else Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (extent <= 0) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        void Tile(Rectangle r, Color tone) => Surface.Fill(g, r, U(9), tone);
        var wash = Surface.Gray(Cards ? (Dark ? 39 : 229) : (Dark ? 45 : 239));
        var hoverFill = Surface.Gray(Cards ? (Dark ? 31 : 235) : (Dark ? 38 : 246));
        var muted = GradientBackground ? Surface.Gray(Dark ? 222 : 54) : Surface.Gray(Dark ? 155 : 135);
        var faint = GradientBackground ? Surface.Gray(Dark ? 206 : 70) : Surface.Gray(Dark ? 132 : 148);
        if (fontDpi != DeviceDpi)
        {
            DropFonts(); fontDpi = DeviceDpi;
            normalFont = Typography.Medium(13f * DeviceDpi / 96, GraphicsUnit.Pixel);
            smallFont = Typography.UI(9f * DeviceDpi / 96, true, GraphicsUnit.Pixel);
        }
        var font = normalFont!; var small = smallFont!;
        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        if (!highlight.IsEmpty) Tile(highlight, wash);
        void Draw(int i, bool lifted = false)
        {
            if (!lifted && dragging && i == sourceIndex) return;
            if (!lifted && landing != null && i < pages.Count && pages[i] == landing) return;
            var cell = lifted ? carried : Cell(i);
            if (dragging && !lifted && shifts.TryGetValue(i, out var shift)) cell.Offset(Point.Round(shift));
            if (lifted)
            {
                var shadow = cell; shadow.Offset(0, U(3));
                for (int d = 3; d >= 0; d--) Surface.Fill(g, Rectangle.Inflate(shadow, d, d), U(12), Color.FromArgb(19, Color.Black));
                Surface.Fill(g, cell, U(12), BackColor);
            }
            if (!cell.IntersectsWith(e.ClipRectangle)) return;
            bool plus = i == pages.Count, pin = i < pins;
            var p = plus ? null : pages[i];
            if (icons && p?.Pinned == true) pin = true;
            bool active = lifted || p != null && p == selected, hot = !dragging && (plus ? plusHover : hover == p);
            bool fading = !dragging && i == fadeOut && !hot;
            if ((pin && !active || active && highlight.IsEmpty || (hot || fading) && !active) && !cell.IntersectsWith(highlight))
            {
                var lens = cell;
                if (active || pin) Tile(lens,active ? wash : hoverFill);
                if (!active && (hot || fading))
                    Tile(lens,Color.FromArgb((int)(255 * (hot ? hoverAmount : 1-hoverAmount)),pin ? wash : hoverFill));
            }
            int mid = cell.Y + cell.Height / 2;
            int cx = icons || pin || (!vertical && plus) ? cell.X + cell.Width / 2 : cell.X + U(17);
            var color = active ? ForeColor : plus && !hot ? faint : muted;
            var icon = new Rectangle(cx - U(7), mid - U(7), U(15), U(15));
            if (icons) icon = new Rectangle(cx - U(9), mid - U(9), U(18), U(18));
            if (p is PinHeader header)
            {
                bool closed = Folded?.Invoke(header) == true;
                if (dragging && pressed is not PinHeader && i == dropIndex)
                {
                    if(BeforeFolder(i))
                    {
                        var line=vertical ? new Rectangle(cell.X+U(4),cell.Top,cell.Width-U(8),U(2))
                            : new Rectangle(cell.Left,cell.Top+U(3),U(2),cell.Height-U(6));
                        Surface.Fill(g,line,U(1),SystemColors.Highlight);
                    }
                    else Tile(cell, wash);
                }
                Symbols.Draw(g, "folder", icon, color);
                int right = cell.Right - U(14), d = U(3);
                using var pen = new Pen(color, Math.Max(1f, DeviceDpi / 80f));
                if (closed) g.DrawLines(pen, new Point[] {new(right-d/2,mid-d),new(right+d/2,mid),new(right-d/2,mid+d)});
                else g.DrawLines(pen, new Point[] {new(right-d,mid-d/2),new(right,mid+d/2),new(right+d,mid-d/2)});
                bool countVisible = cell.Width >= U(122);
                int textWidth = cell.Width - U(countVisible ? 82 : 53);
                if (textWidth >= U(22))
                    InterfaceText.Draw(g, header.Group, font, new Rectangle(cell.X+U(30),cell.Y,textWidth,cell.Height),color,flags);
                if (countVisible)
                    InterfaceText.Draw(g, header.Members.Count.ToString(), small, new Rectangle(right-U(34),cell.Y,U(24),cell.Height),muted,flags|TextFormatFlags.HorizontalCenter);
                return;
            }
            bool child = vertical && !icons && p is { Pinned:true, PinRow:true, Group.Length:>0 };
            if (child)
            {
                icon.Offset(U(16),0);
                Surface.Fill(g,new Rectangle(cx,cell.Top,U(1),cell.Height),1,Color.FromArgb(40,ForeColor));
            }
            bool loading = p != null && IsLoading?.Invoke(p)==true;
            bool tile = icons || pin;
            if (tile && loading)
                Ring(g,i,new Rectangle(cx-U(6),mid-U(6),U(12),U(12)),muted);
            else if (plus)
            {
                using var pen = new Pen(color, Math.Max(1, U(1)));
                g.DrawLine(pen, cx - U(4), mid, cx + U(4), mid);
                g.DrawLine(pen, cx, mid - U(4), cx, mid + U(4));
            }
            else if (Address.Internal(p!.Url) is string internalTitle)
            {
                Symbols.Draw(g, internalTitle switch { "Settings" => "gearshape", "Bookmarks" => "bookmark", "History" => "history", _ => "download" }, icon, color);
            }
            else if (icons && p.Url == "" && p.Title == "" && !p.Private)
            {
                using var pen = new Pen(color, Math.Max(1, DeviceDpi / 80f));
                using var shape = Surface.Round(icon, U(4));
                g.DrawPath(pen, shape); g.DrawLine(pen, icon.Left, icon.Top + U(5), icon.Right, icon.Top + U(5));
            }
            else if (Cards && p.Url == "" && p.Title == "" && !p.Private) { }
            else if (p.Private && (!icons || p.Url == ""))
            {
                InterfaceText.Draw(g, "◈", font, icon, color, flags | TextFormatFlags.HorizontalCenter);
            }
            else if (p.Pinned && !string.IsNullOrEmpty(p.PinLetter))
            {
                InterfaceText.Draw(g, p.PinLetter, font, pin || icons ? cell : icon, color, flags | TextFormatFlags.HorizontalCenter);
            }
            else if (IconFor?.Invoke(p) is Image image)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(image, icon);
            }
            else
            {
                if (!pin && !icons) Surface.Fill(g, icon, U(3), Surface.Gray(Dark ? 53 : 241));
                string initial = p.Initial;
                InterfaceText.Draw(g, initial, icons || pin ? font : small, icons || pin ? cell : icon, icons ? color : pin ? Surface.Gray(Dark ? 163 : 132) : muted, flags | TextFormatFlags.HorizontalCenter);
            }
            if (p != null && !loading && Audible(p))
                Speaker(g,SpeakerBox(cell,tile),p,hot && speakerHot,muted);
            if (icons)
            {
                if (p is { Private: true, Url.Length: > 0 })
                {
                    var privacy = new Rectangle(cell.Right - U(11), cell.Top, U(11), U(11));
                    Surface.Fill(g, privacy, U(6), ForeColor);
                    InterfaceText.Draw(g, "P", small, privacy, BackColor, flags | TextFormatFlags.HorizontalCenter);
                }
                if (active && hot && closeVisible && !pin)
                {
                    var box = CloseBox(i);
                    Surface.Fill(g, box, U(7), muted);
                    using var pen = new Pen(BackColor, Math.Max(1, DeviceDpi / 80f));
                    box.Inflate(-U(4), -U(4));
                    g.DrawLine(pen, box.Left, box.Top, box.Right, box.Bottom);
                    g.DrawLine(pen, box.Left, box.Bottom, box.Right, box.Top);
                }
                return;
            }
            if (pin || plus && !vertical) return;
            int indent = child ? 49 : Cards && !plus && p!.Url == "" && p.Title == "" && !p.Private ? 10 : 33;
            var label = new Rectangle(cell.X + U(indent), cell.Top, cell.Width - U(indent + (loading ? 28 : 10)), cell.Height);
            string text = plus ? "New tab" : Folded?.Invoke(p!) == true ? "›  " + p!.Group : (p!.Group == "" || p.Pinned ? "" : p.Group + "  /  ") + p.Label;
            InterfaceText.Draw(g, text, font, label, color, flags, hot && !plus && !loading ? U(16) : 0);
            if (loading && !hot) Ring(g,i,new Rectangle(cell.Right-U(20),mid-U(5),U(10),U(10)),muted);
            if (hot && !plus)
            {
                var target = CloseTarget(cell);
                if (closeHot) Surface.Fill(g, target, U(6), Color.FromArgb(closeDown ? 48 : 24, ForeColor));
                var inset = U(3);
                Symbols.Draw(g, "stop", Rectangle.Inflate(target, -inset, -inset), closeHot ? ForeColor : muted);
            }
        }
        if (maximum > 0 && (hover != null || plusHover))
        {
            int size = Math.Max(U(20), Length * Length / (Length + maximum));
            int start = (int)((Length - size) * (double)offset / maximum);
            Surface.Fill(g, vertical ? new Rectangle(icons ? (RightColumn ? U(2) : Width - U(5)) : RightColumn ? U(6) : Width - U(8), start, U(3), size) : new Rectangle(start, Height - U(3), size, U(2)), U(1), faint);
        }
        int firstPin = Offset / U(38) * (vertical ? columns : 1);
        int lastPin = Math.Min(pins, ((Offset + Length) / U(38) + 1) * (vertical ? columns : 1));
        for (int i = firstPin; i < lastPin; i++) Draw(i);
        int first = pins + Math.Max(0, (Offset - rowsTop) / extent);
        for (int i = first; i <= pages.Count && (i - pins) * extent + rowsTop < Offset + Length; i++) Draw(i);
        if (dragging)
        {
            if (pressed is PinHeader && FolderDrop().Destination is int slot && slot != sourceIndex)
            {
                var hint = Cell(slot);
                Surface.Fill(g, hint, U(9), Color.FromArgb(32, ForeColor));
                using var outline = new Pen(Color.FromArgb(115, ForeColor), Math.Max(1,U(1))) { DashStyle = DashStyle.Dot };
                using var shape = Surface.Round(hint, U(9));
                g.DrawPath(outline,shape);
            }
            Draw(sourceIndex, true);
        }
        else if (landing != null && pages.IndexOf(landing) is int index && index >= 0)
            Draw(index, true);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int i = IndexAt(e.Location);
        speakerPress = null;
        if (e.Button == MouseButtons.Left && OnSpeaker(i,e.Location))
        {
            speakerPress = pages[i]; pressed = null; plusDown = closeDown = false;
            DirtyCell(i); return;
        }
        pressed = pages.ElementAtOrDefault(i); plusDown = i == pages.Count;
        closeDown = e.Button == MouseButtons.Left && OnClose(i, e.Location);
        if (closeDown) DirtyCell(i);
        if (wheelStart != 0) { StopMotion(); HoverAt(i); }
        if (e.Button == MouseButtons.Left) StartDrag(i, e.Location);
        if (i < 0 && e.Button == MouseButtons.Left) DragFrame?.Invoke();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (e.Button == MouseButtons.Left && MoveDrag(e.Location)) return;
        int index = IndexAt(e.Location);
        HoverAt(index);
        bool audio = OnSpeaker(index,e.Location);
        if (audio != speakerHot)
        {
            speakerHot = audio;
            tooltip.SetToolTip(this,audio ? (pages[index].Muted ? "Unmute Tab" : "Mute Tab") : hover?.Label ?? "");
            DirtyCell(index);
        }
        bool next = OnClose(index, e.Location);
        if (next != closeHot) { closeHot = next; DirtyCell(index); }
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (speakerPress is {} audio && e.Button == MouseButtons.Left)
        {
            speakerPress = null;
            int i = IndexAt(e.Location);
            RedrawPage(audio);
            if (pages.ElementAtOrDefault(i)==audio && OnSpeaker(i,e.Location)) ToggleAudio?.Invoke(audio);
            return;
        }
        if (EndDrag(e.Location)) return;
        int index = IndexAt(e.Location);
        if (closeDown && e.Button == MouseButtons.Left)
        {
            var original = pressed;
            pressed = null; closeDown = false; DirtyCell(hoverIndex);
            if (original != null && pages.ElementAtOrDefault(index) == original && OnClose(index, e.Location))
                Choose?.Invoke(original, MouseButtons.Middle);
            return;
        }
        if (e.Button == MouseButtons.Right && pressed == null) { EmptyMenu?.Invoke(); return; }
        if (plusDown && index == pages.Count && e.Button == MouseButtons.Left) AddPage?.Invoke();
        plusDown = false;
        if (pressed is not Page source) return;
        pressed = null;
        var p = pages.ElementAtOrDefault(index);
        if (source is PinHeader && source != p) return;
        if (p == null)
        {
            if (e.Button == MouseButtons.Left && (vertical ? (RightColumn ? e.X < 0 : e.X > Width) : e.Y > Height)) Divide?.Invoke(source);
            return;
        }
        if (p != source) { if (e.Button == MouseButtons.Left) Reorder?.Invoke(source, p); return; }
        Choose?.Invoke(p, e.Button);
    }
#if SMOKE
    public void TestCloseHover(int index){
        if(index<0){OnMouseLeave(EventArgs.Empty);return;}
        var cell=Cell(index);
        OnMouseMove(new MouseEventArgs(MouseButtons.None,0,cell.Right-U(14),cell.Top+cell.Height/2,0));
        if(!closeHot)throw new Exception("Close hover not visible");
    }
    public void TestCancelClose(int index){
        var c=Cell(index);
        int y=c.Top+c.Height/2;
        OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,c.Right-U(14),y,0));
        if(!closeDown)throw new Exception("Close target missed");
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,c.Left+U(30),y,0));
    }
#endif
    protected override void Dispose(bool disposing)
    {
        if (disposing) { rotation.Dispose(); glide.Dispose(); pulse.Dispose(); dwell.Dispose(); tooltip.Dispose(); DropFonts(); }
        base.Dispose(disposing);
    }
}
