using System.Diagnostics;
namespace Search;

partial class Browser
{
    // Slide one native container over the page. Never resize the web content per frame.
    readonly BufferedPanel chrome = new();
    readonly System.Windows.Forms.Timer edgeTimer = new();
    double shownFraction, startFraction;
    long movingSince, atEdge, away;
    bool showing, trackingFold;
    int openPopups;
    int SideX => session.RightSide ? ClientSize.Width - chrome.Width : 0;
    readonly Panel grip = new() { Cursor = Cursors.VSplit };
    bool pulling;
    void InstallFold()
    {
        InstallSpaceHeader();
        chrome.Controls.AddRange([grip, head, foot, railLine, tabs]);
        grip.Paint += (_, e) =>
        {
            using var pen = new Pen(railLine.BackColor);
            int x = session.RightSide ? 0 : grip.Width - 1;
            e.Graphics.DrawLine(pen, x, 0, x, grip.Height);
        };
        grip.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            if (e.Clicks == 2) { session.SideWidth = 232; LayoutFrame(); Program.Dirty = true; return; }
            pulling = grip.Capture = true;
        };
        grip.MouseCaptureChanged += (_, _) => { if (!grip.Capture) pulling = false; };
        grip.MouseMove += (_, e) =>
        {
            if (!pulling || e.Button != MouseButtons.Left) return;
            int x = PointToClient(Cursor.Position).X;
            int width = Math.Clamp((int)Math.Round((session.RightSide ? ClientSize.Width - x : x) * 96d / DeviceDpi), 120, 440);
            if (session.SideWidth == width) return;
            session.SideWidth = width;
            LayoutFrame(); Program.Dirty = true;
        };
        chrome.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) DragFrame(); };
        edgeTimer.Tick += (_, _) => TrackEdge();
        FormClosed += (_, _) => edgeTimer.Dispose();
        Activated += (_, _) => { if (trackingFold) edgeTimer.Start(); };
        Deactivate += (_, _) => { if (openPopups == 0) { edgeTimer.Stop(); ResetFold(); } };
    }
    void ResetFold()
    {
        movingSince = atEdge = away = 0;
        showing = false;
        shownFraction = 0;
        if (trackingFold) PositionFold();
    }
    int RailTop => session.Side && data.WindowButtonsRight && !full ? Px(32) : 0;
    void SetFold(bool enabled)
    {
        if (trackingFold != enabled)
        {
            trackingFold = enabled;
            ResetFold();
            edgeTimer.Interval = 32;
            edgeTimer.Enabled = enabled && ActiveForm == this;
        }
        if (full) { chrome.Hide(); return; }
        if (enabled) PositionFold();
        else { chrome.Location = session.Side ? new Point(SideX, RailTop) : Point.Empty; chrome.Show(); }
    }
    void PositionFold()
    {
        int distance = (int)Math.Round((1 - shownFraction) * (session.Side ? chrome.Width : chrome.Height));
        chrome.Location = session.Side ? new Point(SideX + (session.RightSide ? distance : -distance), RailTop) : new Point(0, -distance);
        chrome.Visible = shownFraction > 0;
        if (chrome.Visible && Controls.GetChildIndex(chrome) != 0) chrome.BringToFront();
    }
    void Slide(bool reveal)
    {
        if (showing == reveal) return;
        showing = reveal;
        startFraction = shownFraction;
        movingSince = Stopwatch.GetTimestamp();
        edgeTimer.Interval = 15;
        if (!Program.MotionEnabled)
        {
            movingSince = 0;
            shownFraction = showing ? 1 : 0;
            edgeTimer.Interval = 32;
            PositionFold();
        }
    }
    void TrackEdge()
    {
        if (!trackingFold || !Visible || WindowState == FormWindowState.Minimized) return;
        long now = Stopwatch.GetTimestamp();
        double Seconds(long stamp) => Stopwatch.GetElapsedTime(stamp, now).TotalSeconds;
        Point p = PointToClient(Cursor.Position);
        int axis = session.Side ? (session.RightSide ? ClientSize.Width - 1 - p.X : p.X) : p.Y;
        bool inside = ClientRectangle.Contains(p) && !Program.Open.Any(b=>b!=this && b.Visible && b.ContainsFocus && b.Bounds.Contains(Cursor.Position));
        if (pulling || openPopups > 0 || tabs.Capture || head.Capture || foot.Capture) away = 0;
        else if (!showing)
        {
            if (inside && axis < Px(session.Side ? 6 : 12) && MouseButtons == MouseButtons.None)
            {
                if (atEdge == 0) atEdge = now;
                if (Seconds(atEdge) >= .05) Slide(true);
            }
            else atEdge = 0;
        }
        else if (inside && axis < (session.Side ? chrome.Width : chrome.Height)) away = 0;
        else
        {
            if (away == 0) away = now;
            if (Seconds(away) >= .065) { Slide(false); atEdge = away = 0; }
        }
        if (movingSince == 0) return;
        double t = Seconds(movingSince);
        double x = 2 * Math.PI * t / (showing ? .14 : .13);
        double w = Math.Sqrt(1 - .86 * .86);
        double rest = showing ? Math.Exp(-.86 * x) * (Math.Cos(w * x) + .86 / w * Math.Sin(w * x)) : Math.Exp(-x) * (1 + x);
        double goal = showing ? 1 : 0;
        shownFraction = Math.Clamp(goal + (startFraction - goal) * rest, 0, 1);
        if (t >= .21)
        {
            movingSince = 0;
            shownFraction = goal;
            edgeTimer.Interval = 32;
        }
        PositionFold();
    }
}
