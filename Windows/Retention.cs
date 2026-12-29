namespace Search;

partial class Browser
{
    void Archive(Page p)
    {
        if (p.Private || p.Draft || !Address.Web(p.Url) || !session.Tabs.Contains(p) || live.GetValueOrDefault(p)?.Downloads > 0) return;
        var lib = data.Profiles[p.Profile];
        lib.Archive.Insert(0, new(p.Label, p.Url, DateTime.UtcNow));
        lib.TrimArchive(DateTime.UtcNow);
        ClosePage(p);
    }
    void ArchiveDormant()
    {
        if (data.CloseAfterHours <= 0) return;
        var now = DateTime.UtcNow;
        foreach (var p in session.Tabs.ToArray())
        {
            // Only dormant restored pages can be closed without risking form input,
            // media, prompts or an active download in a live WebView.
            if (live.ContainsKey(p) || panes.Contains(p) || !p.CanArchive(now, data.CloseAfterHours)) continue;
            if (data.Profiles[p.Profile].Sites.GetValueOrDefault(p.Host)?.Awake == true) continue;
            Archive(p);
        }
    }
    void ArchivedTabs()
    {
        library.TrimArchive(DateTime.UtcNow);
        Pick("Archived Tabs", library.Archive, a => a.Title + " · " + a.Closed.ToLocalTime().ToShortDateString() + " · " + a.Url,
            a => New(a.Url), a => { library.Archive.Remove(a); Program.Dirty = true; });
    }
    void ConfigureArchive()
    {
        Pick("Close inactive restored tabs", new[] { 0, 12, 24, 168, 720 }, h => h == 0 ? "Never" : h < 24 ? h + " hours" : (h / 24) + " days",
            h => { data.CloseAfterHours = h; Program.Dirty = true; });
    }
}
