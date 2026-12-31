using System.Drawing.Drawing2D;

namespace Search;

partial class Browser
{
    readonly SettingButton spaceHeader = new() { AnimateHover=true, Cursor=Cursors.Hand };
    bool HeaderVisible => session.Side && !Compact && data.SpaceNameAboveTabs;
    bool PinsCollapsed => HeaderVisible && data.CollapseSpacePins && library.FoldedSpaces.Contains(session.Space);
    bool layoutFold;
    void InstallSpaceHeader()
    {
        chrome.Controls.Add(spaceHeader);
        spaceHeader.Click += (_,_) =>
        {
            if (!data.CollapseSpacePins) { Spaces(); return; }
            if (!library.FoldedSpaces.Remove(session.Space)) library.FoldedSpaces.Add(session.Space);
            Program.Dirty=true;
            foreach (var b in Program.Open.ToArray())
                if (b.session.Profile==session.Profile && b.session.Space==session.Space) b.LayoutFrame();
        };
        spaceHeader.Render += (_,e) =>
        {
            var g=e.Graphics;
            g.Clear(chrome.BackColor);
            var tile=spaceHeader.ClientRectangle;
            if(spaceHeader.HoverAmount>0 || PinsCollapsed && current?.Pinned==true)
                Surface.Fill(g,tile,Px(8),Color.FromArgb(24,ink));
            var mid=tile.Height/2;
            var d=Px(3);
            bool fold=data.CollapseSpacePins;
            if(fold)
            {
                using var pen=new Pen(ink, Math.Max(1,DeviceDpi/75f)){StartCap=LineCap.Round,EndCap=LineCap.Round};
                int x=Px(15);
                if(PinsCollapsed)g.DrawLines(pen,new Point[]{new(x-d/2,mid-d),new(x+d/2,mid),new(x-d/2,mid+d)});
                else g.DrawLines(pen,new Point[]{new(x-d,mid-d/2),new(x,mid+d/2),new(x+d,mid-d/2)});
            }
            using var font=Typography.UI(10,true);
            int left=Px(fold?29:10);
            InterfaceText.Draw(g,session.Space,font,new Rectangle(left,0,Math.Max(1,tile.Width-left-Px(8)),tile.Height),ink,
                TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        };
    }
    void RefreshSpaceHeader()
    {
        if(!HeaderVisible)return;
        string hint = session.Space + (data.CollapseSpacePins ? PinsCollapsed ? " · Show pins and bookmarks" : " · Hide pins and bookmarks" : " · Spaces");
        if (spaceHeader.AccessibleName!=hint)
        {
            spaceHeader.AccessibleName=hint;
            tip.SetToolTip(spaceHeader,hint);
        }
        spaceHeader.Invalidate();
    }
}
