namespace Search;

// Display-only rows never enter the session or own a WebView.
sealed class PinHeader : Page
{
    public List<Page> Members = [];
}

partial class Browser
{
    readonly HashSet<(string Profile, string Space, string Group)> foldedGroups = [];
    (string, string, string) GroupId(Page p) => (p.Profile, p.Space, p.Group);
    readonly HashSet<(string Profile,string Space,string Group)> foldedPins=[];
    readonly Dictionary<(string,string,string),PinHeader> headers = [];
    bool IsFolderPin(Page p)=>(session.Side ? !Compact : data.HorizontalPinFolders) && p.Pinned && p.PinRow && p.Group!="";
    bool FoldedGroup(Page page) => page.Pinned ? IsFolderPin(page) && foldedPins.Contains(GroupId(page)) :
        page.Group != "" && foldedGroups.Contains(GroupId(page));
    List<Page> DisplayGroups(List<Page> pages)
    {
        if (headers.Count == 0 && foldedGroups.Count == 0 && !pages.Exists(IsFolderPin)) return pages;
        var folders = pages.Where(IsFolderPin).ToLookup(GroupId);
        foreach (var key in headers.Keys.Where(k => !folders.Contains(k)).ToArray()) headers.Remove(key);
        if (foldedGroups.Count == 0 && folders.Count == 0) return pages;
        var seen = new HashSet<(string,string,string)>();
        var shown = new List<Page>();
        foreach (var page in pages)
        {
            var key = GroupId(page);
            if (IsFolderPin(page))
            {
                var members = folders[key];
                if (members.First() != page) continue;
                if (!headers.TryGetValue(key, out var header))
                    headers[key] = header = new PinHeader { Profile = page.Profile, Space = page.Space,
                        Group = page.Group, Title = page.Group, Pinned = true, PinRow = true };
                header.Members = members.ToList();
                shown.Add(header);
                if (!FoldedGroup(page)) shown.AddRange(header.Members);
            }
            else if (!FoldedGroup(page)) shown.Add(page);
            else if (seen.Add(key)) shown.Add(!current.Pinned && GroupId(current) == key ? current : page);
        }
        return shown;
    }
    void FolderMenu(PinHeader header)
    {
        var menu = Popup();
        Entry(menu, FoldedGroup(header) ? "Unfold Folder" : "Fold Folder", () => ToggleGroup(header));
        Entry(menu, "Rename Folder…", () =>
        {
            if (Ask("Rename Folder", header.Group)?.Trim() is not { Length: > 0 } name) return;
            if (foldedPins.Remove(GroupId(header))) foldedPins.Add((header.Profile, header.Space, name));
            foreach (var member in header.Members) member.Group = name;
            Changed();
        });
        Entry(menu, "Ungroup Pins", () =>
        {
            foldedPins.Remove(GroupId(header));
            foreach (var member in header.Members) member.Group = "";
            Changed();
        });
        Rule(menu);
        foreach (var member in header.Members)
            Entry(menu, member.Label, () => {
                foldedPins.Remove(GroupId(header));
                SelectPage(member);
                RefreshTabs();
            }, check: member == current);
        menu.Show(Cursor.Position);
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
