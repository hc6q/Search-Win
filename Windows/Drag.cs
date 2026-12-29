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
    void StartDrag(int i, Point pt)
    {
        if (i < 0 || i >= pages.Count || closeDown) return;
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
    void StepDrag()
    {
        if (!dragging || sourceIndex >= pages.Count) { CancelDrag(); return; }
        long now = Environment.TickCount64;
        float t = Motion ? (float)(1 - Math.Exp(-(now - glideTime) / 47d)) : 1;
        glideTime = now;
        int axis = vertical ? mouse.Y : mouse.X;
        int delta = axis < U(18) ? -U(7) : axis > Length - U(18) ? U(7) : 0;
        int next = Math.Clamp(offset + delta, 0, maximum);
        if (next != offset) { offset = next; LocateDrop(); }
        // Only animate visible neighbours and those returning to their slots.
        int low = Math.Min(sourceIndex, dropIndex), high = Math.Max(sourceIndex, dropIndex);
        int start = Math.Min(low, shifts.Count == 0 ? low : shifts.Keys.Min());
        int end = Math.Max(high, shifts.Count == 0 ? high : shifts.Keys.Max());
        for (int i = start; i <= end && i < pages.Count; i++)
        {
            if (i == sourceIndex) continue;
            var from = Cell(i);
            if (!from.IntersectsWith(ClientRectangle) && !shifts.ContainsKey(i)) continue;
            int dest = i < low || i > high ? i : i + (dropIndex > sourceIndex ? -1 : 1);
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
    bool EndDrag(Point pt)
    {
        sourceIndex = dragging ? sourceIndex : -1;
        if (!dragging || pressed == null) return false;
        var from = pressed; var target = pages.ElementAtOrDefault(dropIndex);
        pressed = null; CancelDrag();
        if (vertical ? (RightColumn ? pt.X < 0 : pt.X > Width) : pt.Y > Height) Divide?.Invoke(from);
        else if (target != null && target != from) Reorder?.Invoke(from, target);
        return true;
    }
#if SMOKE
    public void TestDrag(int from,int to,bool finish){
        Point Center(int i){var c=Cell(i);return new(c.X+c.Width/2,c.Y+c.Height/2);}
        var dest=Center(to);
        if(!finish){
            OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,Center(from).X,Center(from).Y,0));
            OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,dest.X,dest.Y,0));
            if(!dragging||!carried.Contains(dest)||dropIndex!=to)throw new Exception("Tab did not follow pointer");
        }else OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,dest.X,dest.Y,0));
    }
#endif
}
