using System.Drawing.Drawing2D;

namespace Search;

// SideIcons.swift: the column stays narrow on hover. Restore the user's
// expanded width without changing the position or the fold preference.
partial class Browser
{
    readonly Button compactButton = new()
    {
        FlatStyle = FlatStyle.Flat,
        Cursor = Cursors.Hand,
        TabStop = true,
        AccessibleRole = AccessibleRole.PushButton,
        UseVisualStyleBackColor = false
    };
    bool Compact => session.Side && session.SideIcons;
    void ToggleIcons()
    {
        session.SideIcons = !Compact;
        session.Side = true; session.Folded = false;
        Program.Dirty = true;
        LayoutFrame();
        if (input.Visible && editing) input.Focus();
        else if (own != null) ownSearch?.Focus();
        else active?.View.Focus();
    }
    void InstallCompact()
    {
        head.Controls.Add(compactButton);
        compactButton.BringToFront();
        compactButton.FlatAppearance.BorderSize = 0;
        compactButton.Click += (_, _) => ToggleIcons();
        compactButton.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(compactButton.Width / 2f, compactButton.Height / 2f);
            float scale = DeviceDpi / 96f;
            g.ScaleTransform(session.RightSide ? -scale : scale, scale);
            using var outline = Surface.Round(new RectangleF(-8, -6.5f, 16, 13), 2.7f);
            using var pen = new Pen(compactButton.ClientRectangle.Contains(compactButton.PointToClient(Cursor.Position)) ? ink : Surface.Gray(paper.GetBrightness() < .5 ? 168 : 113), 1.35f)
            { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawPath(pen, outline); g.DrawLine(pen, -3, -6, -3, 6);
            int d = Compact ? 1 : -1;
            g.DrawLines(pen, new PointF[] { new(2.5f - d, -2), new(2.5f + d, 0), new(2.5f - d, 2) });
        };
    }
    void LayoutCompact(int rail)
    {
        head.Compact = foot.Compact = Compact;
        compactButton.Visible = session.Side;
        if (!session.Side) return;
        string label = Compact ? "Show Tab Titles" : "Icons Only";
        if (compactButton.AccessibleName != label)
        {
            compactButton.AccessibleName = label;
            tip.SetToolTip(compactButton, label);
        }
        compactButton.BackColor = chrome.BackColor;
        compactButton.FlatAppearance.MouseOverBackColor = Surface.Gray(paper.GetBrightness() < .5 ? 52 : 228);
        compactButton.FlatAppearance.MouseDownBackColor = Surface.Gray(paper.GetBrightness() < .5 ? 62 : 215);
        int size = Px(28);
        bool top = data.Cards && rail >= Px(216);
        var parent = Compact || top ? head : foot;
        if (compactButton.Parent != parent) parent.Controls.Add(compactButton);
        int left = Compact || !top ? (rail - size) / 2 : rail - Px(38);
        int y = Compact ? Px(80) : top ? Px(12) : Px(2);
        compactButton.SetBounds(left, y, size, size);
        using var path = Surface.Round(compactButton.ClientRectangle, Px(7));
        var old = compactButton.Region;
        compactButton.Region = new Region(path); old?.Dispose();
        compactButton.Invalidate();
    }
}
