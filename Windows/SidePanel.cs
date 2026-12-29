namespace Search;

partial class Browser
{
    Page? companion;
    bool PanelOnLeft => session.Side && session.RightSide;
    bool CanPair(Page main, Page side) => main != side && main.Space == side.Space && main.Profile == side.Profile &&
        !main.Private && !main.Draft && Address.Internal(main.Url) == null && !side.Private && !side.Draft && Address.Web(side.Url);
    void Pair(Page main, Page side)
    {
        panes.Clear();
        if (PanelOnLeft) panes.Add(side);
        panes.Add(main);
        if (!PanelOnLeft) panes.Add(side);
        // Install the divider controls before restoring their saved position.
        Arrange();
        if (cuts.Count == 1)
        {
            var ratio = Math.Clamp(session.PanelRatio, .1, .8);
            cuts[0] = PanelOnLeft ? ratio : 1 - ratio;
        }
        Arrange();
        if (!live.ContainsKey(side)) _ = ShowPage(side);
    }
    void SetPanel(Page? side)
    {
        Page main = current;
        if (side == main || (main == companion && panes.Count > 1))
        {
            main = session.Visible.FirstOrDefault(p => CanPair(p, current)) ?? new Page { Profile = session.Profile, Space = session.Space };
            if (!session.Tabs.Contains(main)) session.Tabs.Add(main);
        }
        companion = side;
        panes.Clear();
        SelectPage(main);
    }
    void PanelMenu(ToolStrip parent)
    {
        if (current.Private) return;
        var menu = Branch(parent, "Side Panel", companion != null || library.PanelSites.Count > 0 || Address.Web(current.Url));
        if (companion != null) Entry(menu, "Close Side Panel", () => SetPanel(null));
        if (Address.Web(current.Url) && !current.Private && !current.Draft)
        {
            Entry(menu, "This Page", () => SetPanel(current), check: current == companion);
            Entry(menu, "Keep This Page in Side Panel", () =>
            {
                if (!library.PanelSites.Any(x => x.Url == current.Url)) library.PanelSites.Add(new(current.Label, current.Url));
                Program.Dirty = true; SetPanel(current);
            });
        }
        foreach (var site in library.PanelSites.ToArray())
        {
            var item = Branch(menu, site.Title);
            Entry(item, "Open in Side Panel", () =>
            {
                var page = session.Visible.FirstOrDefault(p => !p.Private && !p.Draft && p.Url == site.Url);
                if (page == null) { page = new Page { Space = session.Space, Profile = session.Profile, Url = site.Url, Title = site.Title }; session.Tabs.Add(page); }
                SetPanel(page);
            });
            Entry(item, "Remove from Side Panel", () =>
            {
                library.PanelSites.Remove(site); Program.Dirty = true;
                if (companion?.Url == site.Url) SetPanel(null);
            });
        }
    }
}
