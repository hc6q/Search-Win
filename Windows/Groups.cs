namespace Search;

partial class Browser
{
    readonly HashSet<(string Profile, string Space, string Group)> foldedGroups = [];
    (string, string, string) GroupId(Page p) => (p.Profile, p.Space, p.Group);
    readonly HashSet<(string Profile,string Space,string Group)> foldedPins=[];
    bool HorizontalFolder(Page p)=>!session.Side && data.HorizontalPinFolders && p.Pinned && p.PinRow && p.Group!="";
    bool FoldedGroup(Page page) => page.Pinned ? HorizontalFolder(page) && foldedPins.Contains(GroupId(page)) :
        page.Group != "" && foldedGroups.Contains(GroupId(page));
    List<Page> DisplayGroups(List<Page> pages)
    {
        if (foldedGroups.Count == 0 && foldedPins.Count==0) return pages;
        var seen = new HashSet<(bool,string)>();
        var shown = new List<Page>();
        foreach (var page in pages)
        {
            if (!FoldedGroup(page)) { shown.Add(page); continue; }
            if (seen.Add((page.Pinned,page.Group))) shown.Add(page.Pinned==current.Pinned && FoldedGroup(current) && current.Group == page.Group ? current : page);
        }
        return shown;
    }
    void ToggleGroup(Page page)
    {
        var set=page.Pinned ? foldedPins : foldedGroups;
        if (!set.Remove(GroupId(page))) set.Add(GroupId(page));
        RefreshTabs();
    }
    void GroupCommands(ToolStrip parent)
    {
        var groups = session.Visible.Where(t => !t.Pinned && t.Group != "").GroupBy(p => p.Group).ToList();
        if (groups.Count == 0) return;
        var menu = Branch(parent, "Tab Groups");
        Entry(menu, "Fold All Groups", () => { foreach (var g in groups) foldedGroups.Add(GroupId(g.First())); RefreshTabs(); });
        Entry(menu, "Unfold All Groups", () => { foreach (var g in groups) foldedGroups.Remove(GroupId(g.First())); RefreshTabs(); });
        Rule(menu);
        foreach (var g in groups)
        {
            var group = Branch(menu, g.Key);
            Entry(group, FoldedGroup(g.First()) ? "Unfold Group" : "Fold Group", () => ToggleGroup(g.First()));
            Entry(group, "Rename Group…", () =>
            {
                if (Ask("Rename Group", g.Key)?.Trim() is not { Length: > 0 } name) return;
                if (foldedGroups.Remove(GroupId(g.First()))) foldedGroups.Add((session.Profile, session.Space, name));
                foreach (var p in g) p.Group = name; Changed();
            });
            Entry(group, "Ungroup", () => { foldedGroups.Remove(GroupId(g.First())); foreach (var p in g) p.Group = ""; Changed(); });
            Rule(group);
            foreach (var p in g) Entry(group, p.Label, () => SelectPage(p), check: p == current);
        }
    }
}
