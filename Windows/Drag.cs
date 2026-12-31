namespace Search;

partial class TabStrip
{
    int sourceIndex = -1, dropIndex = -1;
    bool dragging;
    Point anchor, mouse, grab;
    Rectangle carried;
    readonly Dictionary<int, PointF> shifts = [];
    readonly System.Windows.Forms.Timer glide = new() { Interval = 15 };
    long glideTime;
    Page? landing;
    Rectangle releaseBounds;
    long releasedAt;

    void StopLanding()
    {
        if (landing == null) return;
        landing = null;
        glide.Stop();
        Invalidate();
    }

    void SettleTab()
    {
        int index = pages.IndexOf(landing!);
        double elapsed = (Environment.TickCount64 - releasedAt) / 200d;
        if (index < 0 || elapsed >= 1 || !Motion)
        {
            StopLanding();
            return;
        }
        var target = Cell(index);
        // Damped spring with response 0.30s and damping ratio 0.86.
        double angle = 2 * Math.PI * elapsed * .2 / .30;
        double remaining = Math.Exp(-.86 * angle) * (Math.Cos(.51 * angle) + .86 / .51 * Math.Sin(.51 * angle));
        int Blend(int start, int end) => end + (int)Math.Round((start - end) * remaining);
        var dirty = Rectangle.Union(carried, target);
        carried = new Rectangle(Blend(releaseBounds.X,target.X), Blend(releaseBounds.Y,target.Y),
            Blend(releaseBounds.Width,target.Width), Blend(releaseBounds.Height,target.Height));
        dirty = Rectangle.Union(dirty, carried);
        dirty.Inflate(U(8), U(8));
        Invalidate(dirty);
    }
    void StartDrag(int i, Point pt)
    {
        if (i < 0 || i >= pages.Count || closeDown) return;
        StopLanding();
        sourceIndex = i; anchor = mouse = pt; var cell = Cell(i);
        grab = new(pt.X - cell.X, pt.Y - cell.Y);
    }
    bool MoveDrag(Point pt)
    {
        if (sourceIndex < 0 || pressed == null || sourceIndex >= pages.Count) return false;
        mouse = pt;
        if (!dragging)
        {
            if (Math.Abs(pt.X - anchor.X) < U(4) && Math.Abs(pt.Y - anchor.Y) < U(4)) return false;
            dragging = true; Capture = true; StopMotion(); HoverAt(-1);
            glideTime = Environment.TickCount64; glide.Start();
        }
        LocateDrop();
        Invalidate(); return true;
    }
    void LocateDrop()
    {
        var r = Cell(sourceIndex);
        r.X = Math.Clamp(mouse.X - grab.X, 0, Math.Max(0, Width - r.Width));
        r.Y = Math.Clamp(mouse.Y - grab.Y, 0, Math.Max(0, Height - r.Height));
        carried = r;
        int along = (vertical ? mouse.Y : mouse.X) + Offset;
        int n;
        if (vertical && along < rowsTop && pins > 0)
        {
            int col = Math.Clamp((mouse.X - U(10)) / U(38), 0, columns - 1);
            n = Math.Min(pins - 1, Math.Max(0, along / U(38)) * columns + col);
        }
        else if (!vertical && along < pins * U(38)) n = along / U(38);
        else n = pins + (along - rowsTop) / Math.Max(1, extent);
        dropIndex = Math.Clamp(n, 0, pages.Count - 1);
    }
    // Preview the same block permutation as Session.MovePinFolder. Child rows
    // slide into the new slots while the folder header follows the pointer.
    (int Count,int Destination) FolderDrop()
    {
        if (pages[sourceIndex] is not PinHeader source) return (0,sourceIndex);
        int count = Folded?.Invoke(source) == true ? 1 : 1 + source.Members.Count;
        var target = pages[dropIndex];
        if (!target.Pinned || !target.PinRow || target.Private || source.Group == target.Group ||
            !ClientRectangle.Contains(mouse)) return (count,sourceIndex);
        bool down = dropIndex > sourceIndex;
        int edge = dropIndex;
        if (target.Group != "")
        {
            int step = down ? 1 : -1;
            while (edge+step >= 0 && edge+step < pages.Count &&
                pages[edge+step] is { Pinned:true, PinRow:true } next && next.Group == target.Group)
                edge += step;
        }
        return (count, down ? edge-count+1 : edge);
    }

    void StepDrag()
    {
        if (landing != null)
        {
            SettleTab();
            return;
        }
        if (!dragging || sourceIndex >= pages.Count) { CancelDrag(); return; }
        long now = Environment.TickCount64;
        float t = Motion ? (float)(1 - Math.Exp(-(now - glideTime) / 47d)) : 1;
        int speed = (int)Math.Round(U(7) * Math.Clamp(now - glideTime, 1, 45) / 15d);
        glideTime = now;
        int axis = vertical ? mouse.Y : mouse.X;
        int delta = axis < U(18) ? -speed : axis > Length - U(18) ? speed : 0;
        int next = Math.Clamp(offset + delta, 0, maximum);
        if (next != offset) { offset = next; LocateDrop(); }
        // Only animate visible neighbours and those returning to their slots.
        int low = Math.Min(sourceIndex, dropIndex), high = Math.Max(sourceIndex, dropIndex);
        var (count, destination) = FolderDrop();
        if (count > 0)
        {
            low = Math.Min(sourceIndex,destination);
            high = Math.Max(sourceIndex,destination) + count - 1;
        }
        int start = Math.Min(low, shifts.Count == 0 ? low : shifts.Keys.Min());
        int end = Math.Max(high, shifts.Count == 0 ? high : shifts.Keys.Max());
        for (int i = start; i <= end && i < pages.Count; i++)
        {
            if (i == sourceIndex) continue;
            var from = Cell(i);
            if (!from.IntersectsWith(ClientRectangle) && !shifts.ContainsKey(i)) continue;
            int dest = pages[dropIndex] is PinHeader || i < low || i > high ? i : i + (dropIndex > sourceIndex ? -1 : 1);
            if (count > 0 && i >= low && i <= high)
                dest = i >= sourceIndex && i < sourceIndex+count
                    ? destination + (i-sourceIndex)
                    : i + (destination < sourceIndex ? count : -count);
            var to = Cell(dest);
            var prev = shifts.GetValueOrDefault(i);
            PointF shift = new(prev.X + (to.X - from.X - prev.X) * t, prev.Y + (to.Y - from.Y - prev.Y) * t);
            if (dest == i && Math.Abs(shift.X) + Math.Abs(shift.Y) < .5) shifts.Remove(i);
            else shifts[i] = shift;
        }
        Invalidate();
    }
    void CancelDrag()
    {
        glide.Stop(); shifts.Clear(); dragging = false; sourceIndex = dropIndex = -1;
        if (Capture) Capture = false; Invalidate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && dragging) { pressed = null; CancelDrag(); }
    }
    // The leading quarter is a separate insertion target, outside the folder.
    bool BeforeFolder(int index)
    {
        if (!dragging || pressed is not { Pinned:true, PinRow:true } || pressed is PinHeader ||
            index<0 || index>=pages.Count || pages[index] is not PinHeader) return false;
        var cell=Cell(index);
        return vertical ? mouse.Y<cell.Top+cell.Height/4 : mouse.X<cell.Left+cell.Width/4;
    }
    public event Action<Page,PinHeader>? InsertBeforeFolder;
    bool EndDrag(Point pt)
    {
        sourceIndex = dragging ? sourceIndex : -1;
        if (!dragging || pressed == null) return false;
        // A quick release can arrive ahead of the last mouse move.
        mouse = pt;
        LocateDrop();
        var from = pressed; var target = pages.ElementAtOrDefault(dropIndex);
        bool before=BeforeFolder(dropIndex);
        if (from is PinHeader && FolderDrop().Destination == sourceIndex) target = null;
        pressed = null; CancelDrag();
        if (from is not PinHeader && (vertical ? (RightColumn ? pt.X < 0 : pt.X > Width) : pt.Y > Height)) Divide?.Invoke(from);
        else
        {
            if (before && target is PinHeader header) InsertBeforeFolder?.Invoke(from,header);
            else if (target != null && target != from) Reorder?.Invoke(from, target);
            if (target is PinHeader && !pages.Contains(from) && pages.Contains(target)) from = target;
            int index = pages.IndexOf(from);
            if (!Motion || index < 0 || Cell(index) == carried || IsDisposed) return true;
            landing = from;
            releasedAt = Environment.TickCount64;
            releaseBounds = carried;
            glide.Start();
        }
        return true;
    }
#if SMOKE
    public bool IsLanding => landing != null;
    public void TestDrag(int from,int to,bool finish, int offsetPixels = 0){
        Point Center(int i){var c=Cell(i);return new(c.X+c.Width/2,c.Y+c.Height/2);}
        var dest=Center(to);
        dest.Offset(vertical ? 0 : offsetPixels, vertical ? offsetPixels : 0);
        if(!finish){
            OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,Center(from).X,Center(from).Y,0));
            OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,dest.X,dest.Y,0));
            if(!dragging||!carried.Contains(dest)||dropIndex!=to)throw new Exception("Tab did not follow pointer");
        }else OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,dest.X,dest.Y,0));
    }
#endif
}
