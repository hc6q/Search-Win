using System.Drawing.Drawing2D;
namespace Search;

partial class Browser
{
    void ToggleTabAudio(Page page)
    {
        page.Muted = !page.Muted;
        if (live.GetValueOrDefault(page)?.Core is { } core) core.IsMuted = page.Muted;
        Program.Dirty = true;
        tabs.RedrawPage(page);
    }
}

partial class TabStrip
{
    public Func<Page,bool>? IsLoading, IsPlaying;
    public event Action<Page>? ToggleAudio;
    Page? speakerPress;
    bool speakerHot;
    readonly HashSet<int> rings = [];
    readonly System.Windows.Forms.Timer rotation = new() { Interval = 25 };

    // Queue only rows painted with a ring. A hidden or finished row drops
    // out after the next paint without scanning all open tabs.
    void Turn()
    {
        rotation.Stop();
        foreach (var i in rings) DirtyCell(i);
        rings.Clear();
    }
    void Ring(Graphics g, int index, Rectangle bounds, Color muted)
    {
        float stroke = DeviceDpi / 96f * 1.4f;
        using var arc = new Pen(Color.FromArgb(179, muted), stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float angle = -90;
        if (Motion && Visible)
        {
            angle += Environment.TickCount64 % 850 * (360f / 850);
            rings.Add(index);
            if (!rotation.Enabled) rotation.Start();
        }
        g.DrawArc(arc,bounds.X+stroke/2,bounds.Y+stroke/2,bounds.Width-stroke,bounds.Height-stroke,angle,360*.78f);
    }
    bool Audible(Page page) => page.Muted || IsPlaying?.Invoke(page) == true;
    Rectangle SpeakerBox(Rectangle cell, bool tile)
    {
        int size = U(tile ? 13 : 11);
        int x = tile ? cell.Left+cell.Width/2+U(11) : cell.Left+U(27);
        return new(x-size,cell.Top+cell.Height/2+U(11)-size,size,size);
    }
    bool OnSpeaker(int index, Point point)
    {
        if (index<0 || index>=pages.Count || !Audible(pages[index]) || IsLoading?.Invoke(pages[index])==true) return false;
        var box=SpeakerBox(Cell(index),icons || index<pins);
        int x=2*(point.X-box.Left)-box.Width, y=2*(point.Y-box.Top)-box.Height;
        return x*x+y*y<=box.Width*box.Width;
    }
    void Speaker(Graphics g, Rectangle r, Page page, bool hot, Color muted)
    {
        bool down = hot && speakerPress == page;
        if (hot) r.Inflate(down ? -U(1) : U(1),down ? -U(1) : U(1));
        var state = g.Save();
        g.TranslateTransform(r.X,r.Y);
        g.ScaleTransform(r.Width/16f,r.Height/16f);
        using var ground = new SolidBrush(BackColor);
        g.FillEllipse(ground,0,0,16,16);
        using var tint = new SolidBrush(Color.FromArgb(down ? 41 : hot ? 20 : 0,ForeColor));
        g.FillEllipse(tint,0,0,16,16);
        using var rim = new Pen(Color.FromArgb(hot ? 50 : 27,ForeColor),.85f);
        g.DrawEllipse(rim,.4f,.4f,15.2f,15.2f);
        using var fill = new SolidBrush(hot ? ForeColor : muted);
        using var pen = new Pen(fill.Color,1.3f){StartCap=LineCap.Round,EndCap=LineCap.Round};
        g.FillPolygon(fill,new PointF[]{new(3,6.5f),new(5,6.5f),new(8,4),new(8,12),new(5,9.5f),new(3,9.5f)});
        if(page.Muted)g.DrawLine(pen,4,3.5f,12,12);
        else {g.DrawArc(pen,7,5.5f,3,5,-55,110);g.DrawArc(pen,6,3.5f,6.5f,9,-52,104);}
        g.Restore(state);
    }
#if SMOKE
    public void TestSpeaker(int index)
    {
        var r=SpeakerBox(Cell(index),icons || index<pins);
        var click=new MouseEventArgs(MouseButtons.Left,1,r.X+r.Width/2,r.Y+r.Height/2,0);
        OnMouseMove(click);OnMouseDown(click);OnMouseUp(click);
    }
#endif
}
