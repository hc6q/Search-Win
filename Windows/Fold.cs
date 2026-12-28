using System.Diagnostics;
namespace Search;

partial class Browser
{
    // Slide one native container over the page. Never resize the web content per frame.
    readonly Panel chrome = new();
    readonly System.Windows.Forms.Timer edgeTimer = new();
    double shownFraction, startFraction;
    long movingSince, atEdge, away;
    bool showing, trackingFold;
    int openPopups;
    void InstallFold()
    {
        chrome.Controls.AddRange([head,foot,railLine,tabs]);
        chrome.MouseDown += (_,e) => { if(e.Button==MouseButtons.Left) DragFrame(); };
        edgeTimer.Tick += (_,_) => TrackEdge();
        FormClosed += (_,_) => edgeTimer.Dispose();
        Activated += (_,_) => { if(trackingFold) edgeTimer.Start(); };
        Deactivate += (_,_) => { if(openPopups==0) { edgeTimer.Stop(); ResetFold(); } };
    }
    void ResetFold()
    {
        movingSince = atEdge = away = 0;
        showing = false;
        shownFraction = 0;
        if(trackingFold) PositionFold();
    }
    void SetFold(bool enabled)
    {
        if(trackingFold!=enabled)
        {
            trackingFold=enabled;
            ResetFold();
            edgeTimer.Interval=32;
            edgeTimer.Enabled=enabled && ActiveForm==this;
        }
        if (full) { chrome.Hide(); return; }
        if(enabled) PositionFold();
        else { chrome.Location=Point.Empty; chrome.Show(); }
    }
    void PositionFold()
    {
        int distance = (int)Math.Round((1-shownFraction)*(session.Side?chrome.Width:chrome.Height));
        chrome.Location = session.Side ? new Point(-distance,0) : new Point(0,-distance);
        chrome.Visible = shownFraction>0;
        if(chrome.Visible && Controls.GetChildIndex(chrome)!=0) chrome.BringToFront();
    }
    void Slide(bool reveal)
    {
        if(showing==reveal) return;
        showing=reveal;
        startFraction=shownFraction;
        movingSince=Stopwatch.GetTimestamp();
        edgeTimer.Interval=15;
        if(!SystemInformation.IsMenuAnimationEnabled || SystemInformation.HighContrast)
        {
            movingSince=0;
            shownFraction=showing?1:0;
            edgeTimer.Interval=32;
            PositionFold();
        }
    }
    void TrackEdge()
    {
        if(!trackingFold || !Visible || WindowState==FormWindowState.Minimized)return;
        long now=Stopwatch.GetTimestamp();
        double Seconds(long stamp)=>Stopwatch.GetElapsedTime(stamp,now).TotalSeconds;
        Point p=PointToClient(Cursor.Position);
        int axis=session.Side?p.X:p.Y;
        bool inside=ClientRectangle.Contains(p);
        if(openPopups>0 || tabs.Capture || head.Capture || foot.Capture) away=0;
        else if(!showing)
        {
            if(inside && axis<Px(session.Side?6:12) && MouseButtons==MouseButtons.None)
            {
                if(atEdge==0)atEdge=now;
                if(session.Side || Seconds(atEdge)>=.05) Slide(true);
            }
            else atEdge=0;
        }
        else if(inside && axis<(session.Side?chrome.Width:chrome.Height)) away=0;
        else
        {
            if(away==0) away=now;
            if(Seconds(away)>=.065) { Slide(false); atEdge=away=0; }
        }
        if(movingSince==0)return;
        double t=Seconds(movingSince);
        double x=2*Math.PI*t/(showing?.14:.13);
        double w=Math.Sqrt(1-.86*.86);
        double rest=showing?Math.Exp(-.86*x)*(Math.Cos(w*x)+.86/w*Math.Sin(w*x)):Math.Exp(-x)*(1+x);
        double goal=showing?1:0;
        shownFraction=Math.Clamp(goal+(startFraction-goal)*rest,0,1);
        if(t>=.21)
        {
            movingSince=0;
            shownFraction=goal;
            edgeTimer.Interval=32;
        }
        PositionFold();
    }
}
