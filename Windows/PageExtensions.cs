using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Search;

partial class Browser
{
    static void MenuIcon(ToolStripItem item, Bitmap? icon)
    {
        if (icon == null) return;
        item.Tag = icon;
        item.Disposed += (_, _) => icon.Dispose();
    }

    // WebView2 also supplies icons for some native context commands. The
    // stream can contain SVG, which GDI+ cannot decode. Keep the label then.
    static void NativeIcon(CoreWebView2ContextMenuItem command, ToolStripItem item)
    {
        try
        {
            using var stream = command.Icon;
            if (stream == null || stream.Length is <= 0 or > 1048576) return;
            using var image = Image.FromStream(stream);
            MenuIcon(item,new Bitmap(image,32,32));
        }
        catch (Exception error) { System.Diagnostics.Debug.WriteLine(error.Message); }
    }

    async Task AddPageExtensions(ContextMenuStrip menu, WebView2 view, Page tab, Action<Action> queue)
    {
        if (tab.Private || !Address.Web(tab.Url) || view.IsDisposed || view.CoreWebView2 is not { } core) return;
        var profile = core.Profile;
        if (profile.IsInPrivateModeEnabled || !SameProfile(profile.ProfileName)) return;
        string address = tab.Url;
        var installed = await profile.GetBrowserExtensionsAsync();
        if (menu.IsDisposed || view.IsDisposed || tab != current || tab.Url != address || !SameProfile(profile.ProfileName)) return;
        var enabled = installed.Where(x => x.IsEnabled).OrderBy(x => x.Name).ToArray();

        Rule(menu);
        var lite = enabled.FirstOrDefault(x => x.Id == LiteId);
        if (lite != null && new Uri(address).HostNameType == UriHostNameType.Dns && PagesFor(profile,LiteId).Popup != null)
        {
            var block = Entry(menu, "Block element with uBlock Origin Lite…", () => queue(() => StartPicker(true)));
            block.Tag = "hand.raised";
            MenuIcon(block, ReadExtensionIcon(LiteId));
        }
        else
            Entry(menu, "Block element…", () => queue(() => StartPicker(false)), "Ctrl+Shift+H").Tag = "hand.raised";
        if (enabled.Length == 0) return;

        ToolStrip container = menu;
        if (enabled.Length > 5)
        {
            container = Branch(menu,"Extensions");
            menu.Items[^1].Tag = "puzzlepiece.extension";
        }
        foreach (var extension in enabled)
        {
            string id = extension.Id;
            var pages = PagesFor(profile,id);
            var child = Branch(container,extension.Name);
            var row = container.Items[^1];
            row.Tag = "puzzlepiece.extension";
            MenuIcon(row,ReadExtensionIcon(id));
            void Open(string title, Uri? uri, bool settings, bool side, string symbol)
            {
                if (uri == null) return;
                Entry(child,title, () => queue(() => ExtensionTask(() =>
                    ShowExtension(profile,extension,uri,settings,this,side)))).Tag = symbol;
            }
            Open("Open panel",pages.Popup,false,false,"window");
            Open("Open side panel",pages.Side,true,true,"square.on.square");
            Open("Options…",pages.Options,true,false,"gearshape");
            if (child.Items.Count > 0) Rule(child);
            bool pinned = library.ExtensionPins.ContainsKey(id);
            Entry(child,pinned ? "Unpin from Toolbar" : "Pin to Toolbar", () => queue(() =>
            {
                if (pinned) library.ExtensionPins.Remove(id);
                else { library.ExtensionPins[id] = extension.Name; data.Toolbar = true; }
                RefreshExtensionBars();
            }));
            Entry(child,"Manage extension…", () => queue(() =>
                ExtensionTask(() => OpenExtensions(this,id,true)))).Tag = "puzzlepiece.extension";
        }
    }
}
