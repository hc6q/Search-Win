namespace Search;

partial class Browser
{
    static async void RefreshFeed(Feed feed)
    {
        await feed.Refresh();
        Program.Dirty = true;
    }
    static void PopulateFeeds()
    {
        if (!Program.Data.LiveFolders) return;
        foreach (var folder in Program.Data.Profiles.Values.SelectMany(profile => profile.Feeds)) RefreshFeed(folder);
    }
    public static void ScheduleFeeds(System.Windows.Forms.Timer timer)
    {
        timer.Interval = 5000;
        timer.Tick += (_, _) => { timer.Interval = 1800000; PopulateFeeds(); };
        timer.Start();
    }
    void FeedMenu(ToolStrip menu)
    {
        if (!data.LiveFolders || current.Private) return;
        var profile = library;
        Entry(menu, "New Live Folder…", () =>
        {
            string url = Ask("Feed RSS ou Atom · HTTPS")?.Trim() ?? "";
            if (url == "") return;
            if (!Address.Web(url) || new Uri(url).Scheme != "https") { MessageBox.Show("Informe um endereço HTTPS válido."); return; }
            if (Ask("Nome da pasta", Address.Host(url))?.Trim() is not { Length: > 0 } name) return;
            var folder = new Feed { Name = name, Url = url, Space = session.Space };
            profile.Feeds.Add(folder); RefreshFeed(folder); Program.Dirty = true;
        });
        foreach (var f in profile.Feeds.Where(f => f.Space == session.Space))
        {
            var list = Branch(menu, f.Name + (f.Updating ? " …" : f.Failed ? " ⚠" : ""));
            foreach (var item in f.Posts) Entry(list, item.Title, () => New(item.Url));
            if (f.Posts.Count != 0) Rule(list);
            if (f.Failed) Entry(list, "Could not update feed", enabled: false);
            Entry(list, "Refresh", () => RefreshFeed(f), enabled: !f.Updating);
            Entry(list, "Rename…", () => { if (Ask("Nome", f.Name)?.Trim() is { Length: > 0 } name) { f.Name = name; Program.Dirty = true; } });
            Entry(list, "Remove Live Folder", () => { if (Confirm("Remover " + f.Name + "?")) { profile.Feeds.Remove(f); Program.Dirty = true; } });
        }
    }
}
