namespace Search;

partial class Browser
{
    readonly MenuStrip favorites = new() { Dock = DockStyle.None, AutoSize = false, GripStyle = ToolStripGripStyle.Hidden, CanOverflow = true };
    string? renderedProfile;
    void RefreshFavorites()
    {
        foreach (var window in Program.Open)
        {
            window.renderedProfile = null;
            window.BuildFavorites(); window.HomeLayout();
        }
    }
    void BuildFavorites()
    {
        if (renderedProfile == session.Profile) return;
        renderedProfile = session.Profile;
        if (!SystemInformation.HighContrast) favorites.Renderer = new MenuSurface(paper.GetBrightness() < .5);
        while (favorites.Items.Count > 0) favorites.Items[0].Dispose();
        var folders = new Dictionary<string, ToolStripMenuItem>();
        foreach (var link in library.Bookmarks)
        {
            var items = favorites.Items;
            if (link.Group != "")
            {
                if (!folders.TryGetValue(link.Group, out var folder))
                {
                    folder = new ToolStripMenuItem(link.Group.Replace("&", "&&"));
                    folders[link.Group] = folder;
                    items.Add(folder);
                    StyleMenu(folder.DropDown);
                }
                items = folder.DropDownItems;
            }
            string title = link.Title == "" ? Address.Host(link.Url) : link.Title;
            var item = new ToolStripMenuItem((title.Length > 32 ? title[..32] + "…" : title).Replace("&", "&&")) { ToolTipText = link.Url };
            item.Click += (_, _) => Go(link.Url);
            items.Add(item);
        }
        favorites.Items.Add("+ Bookmark", null, (_, _) => Bookmark());
    }
}
