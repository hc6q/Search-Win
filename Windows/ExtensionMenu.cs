using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
namespace Search;

partial class Browser
{
    readonly Dictionary<(string profile, string id, bool settings, bool side), Form> extensionWindows = [];
    Form? extensionPopup;
    Page? popupTab;
    string? popupAddress;

    void CheckPopupTab()
    {
        if (extensionPopup != null && (current != popupTab || current.Private || current.Url != popupAddress))
            extensionPopup.Close();
    }
    async void ExtensionTask(Func<Task> run)
    {
        try { await run(); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (!IsDisposed) MessageBox.Show(this, ex.Message, "Extensions"); }
    }
    string ExtensionDirectory(string profileName, string id)
    {
        if (StorePackage.ParseId(id) != id) throw new InvalidDataException("Invalid extension ID");
        if (library.ExtensionFolders.TryGetValue(id, out var folder)) return folder;
        return Directory.EnumerateDirectories(Path.Combine(Program.Root, "Extensions", profileName, id)).OrderByDescending(Directory.GetLastWriteTimeUtc).First();
    }
    Bitmap? ReadExtensionIcon(string id)
    {
        try
        {
            var dir = ExtensionDirectory(session.Profile, id);
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir, "manifest.json")));
            var root = doc.RootElement;
            System.Text.Json.JsonElement icons = default;
            foreach (var kind in new[] {"action","browser_action","page_action"})
                if (root.TryGetProperty(kind,out var action) && action.TryGetProperty("default_icon",out icons)) break;
            if (icons.ValueKind == System.Text.Json.JsonValueKind.Undefined && !root.TryGetProperty("icons",out icons)) return null;
            var file = icons.ValueKind == System.Text.Json.JsonValueKind.String ? icons.GetString() : icons.EnumerateObject().OrderBy(x => int.TryParse(x.Name, out var size) ? Math.Abs(size - 32) : int.MaxValue).First().Value.GetString();
            if (string.IsNullOrWhiteSpace(file) || !file.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return null;
            string path = dir;
            foreach (var part in file.TrimStart('/').Split('/'))
            {
                if (part is "" or "." or ".." || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
                path = Path.Combine(path, part);
                if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) return null;
            }
            if (new FileInfo(path).Length > 1048576) return null;
            using var image = Image.FromFile(path);
            return new Bitmap(image, new Size(48, 48));
        }
        catch (Exception) { return null; }
    }
    ExtensionPages PagesFor(CoreWebView2Profile profile, string id)
    {
        try
        {
            return ExtensionPages.Read(id, ExtensionDirectory(profile.ProfileName, id));
        }
        catch (Exception) { return new(null, null); }
    }
    bool SameProfile(string profile) => !IsDisposed && !current.Private && session.Profile.Equals(profile, StringComparison.OrdinalIgnoreCase);
    async Task ShowExtension(CoreWebView2Profile profile, CoreWebView2BrowserExtension extension, Uri page, bool settings, Control anchor, bool side = false)
    {
        string name = profile.ProfileName, id = extension.Id;
        if (!SameProfile(name) || !extension.IsEnabled) return;
        var source = web;
        var key = (name, id, settings, side);
        extensionPopup?.Close();
        if (settings && extensionWindows.TryGetValue(key, out var old))
        {
            if (old.WindowState == FormWindowState.Minimized) old.WindowState = FormWindowState.Normal;
            old.Activate();
            return;
        }
        var area = Screen.FromControl(anchor).WorkingArea;
        var lite = !settings && id == LiteId && page.AbsolutePath == "/popup.html";
        var size = new Size(Math.Min(Px(side ? 390 : settings ? 950 : lite ? 280 : 410), area.Width - Px(36)), Math.Min(Px(settings ? 680 : lite ? 300 : 535), area.Height - Px(84)));
        var host = new Form
        {
            Text = extension.Name,
            ShowInTaskbar = false,
            BackColor = paper,
            StartPosition = FormStartPosition.Manual,
            FormBorderStyle = settings ? FormBorderStyle.Sizable : FormBorderStyle.SizableToolWindow,
            ClientSize = size,
            KeyPreview = true
        };
        var point = anchor == this ? Cursor.Position : anchor.PointToScreen(new Point(anchor.Width, anchor.Height));
        host.Location = settings ? new Point(area.Left + (area.Width - host.Width) / 2, area.Top + (area.Height - host.Height) / 2) :
            new Point(Math.Clamp(point.X - host.Width, area.Left, Math.Max(area.Left, area.Right - host.Width)), Math.Clamp(point.Y + Px(4), area.Top, Math.Max(area.Top, area.Bottom - host.Height)));
        if (side)
        {
            host.Height = Math.Min(Height, area.Height);
            host.Location = new Point(Math.Clamp(Right - host.Width,area.Left,area.Right-host.Width),
                Math.Clamp(Top,area.Top,area.Bottom-host.Height));
        }
        extensionWindows[key] = host;
        if (!settings)
        {
            extensionPopup = host;
            popupTab = current;
            popupAddress = current.Url;
        }
        host.FormClosed += (_, _) =>
        {
            extensionWindows.Remove(key);
            if (extensionPopup != host) return;
            extensionPopup = null;
            popupTab = null;
            popupAddress = null;
        };
        host.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) host.Close(); };
        host.Show(this);
        try
        {
            var optionsPage = settings && !side ? null : PagesFor(profile, id).Options;
            bool OpenOptions(Uri target)
            {
                if (optionsPage == null || target.AbsolutePath != optionsPage.AbsolutePath) return false;
                // Leave the WebView2 navigation callback before closing its host.
                BeginInvoke(() =>
                {
                    if (!host.IsDisposed && (side || extensionPopup == host) && SameProfile(name))
                        ExtensionTask(() => ShowExtension(profile, extension, target, true, this));
                });
                return true;
            }
            var view = await LoadExtensionPage(host, name, id, page, OpenOptions);
            if (host.IsDisposed) return;
            view.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) host.BeginInvoke(host.Close); };
            view.Focus();
            if (!settings) host.Deactivate += (_, _) => { if (!host.IsDisposed) host.BeginInvoke(() => { if (!host.IsDisposed && !host.ContainsFocus) host.Close(); }); };
            if (!settings)
            {
                if (!lite)
                {
                    try
                    {
                        var info = await ExtensionValue(view.CoreWebView2,id,"""
                            const action = chrome.action ?? chrome.browserAction;
                            const read = async key => {
                                try { return (await action?.[key]?.({})) || ''; } catch { return ''; }
                            };
                            return {popup:await read('getPopup'), title:await read('getTitle'), badge:await read('getBadgeText'),background:await read('getBadgeBackgroundColor')};
                            """);
                        if (host.IsDisposed || !SameProfile(name)) return;
                        var title = info.GetProperty("title").GetString()?.Trim();
                        var badge = info.GetProperty("badge").GetString();
                        if (title is { Length: >0 and <=128 } && !title.Any(char.IsControl))
                            host.Text = title == extension.Name ? title : extension.Name+" · "+title;
                        if (pinKeys.FirstOrDefault(b=>Equals(b.Tag,id)) is {} pin)
                        {
                            tip.SetToolTip(pin,host.Text);
                            SetPinBadge(pin,badge,info.GetProperty("background"));
                        }
                        var popup = info.GetProperty("popup");
                        if (!host.IsDisposed && !string.IsNullOrWhiteSpace(popup.GetString()) &&
                            Uri.TryCreate(new Uri($"chrome-extension://{id}/"),popup.GetString(),out var updated) &&
                            updated != page && ExtensionPages.Owns(updated,id))
                        {
                            var core = view.CoreWebView2;
                            var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                            void Loaded(object? sender,CoreWebView2NavigationCompletedEventArgs e) => ready.TrySetResult(e.IsSuccess);
                            core.NavigationCompleted += Loaded;
                            try
                            {
                                core.Navigate(updated.AbsoluteUri);
                                if (!await ready.Task.WaitAsync(TimeSpan.FromSeconds(8)) || host.IsDisposed) return;
                            }
                            finally { if (!host.IsDisposed) core.NavigationCompleted -= Loaded; }
                        }
                    }
                    catch (Exception) when (!host.IsDisposed) { /* Keep the declared popup on older runtimes. */ }
                }
                if (lite) await LitePanel(view.CoreWebView2, page, source);
                if (host.IsDisposed) return;
                var resized = false;
                host.ResizeBegin += (_, _) => resized = true;
                for (int attempt = 0; attempt < (lite ? 12 : 1); attempt++)
                {
                    if (attempt > 0) await Task.Delay(120);
                    if (host.IsDisposed || resized) return;
                    // Keep the popup inside its monitor. Measure only layout dimensions
                    // and leave a resizable window for asynchronous content.
                    var raw = await view.CoreWebView2.ExecuteScriptAsync("""
                        (()=>{const body=document.body;if(!body)return null;
                        const main=body.querySelector(':scope > main:only-of-type');
                        if (main && location.hostname==='ddkjiahejlhfcafbddmgiahcphecmpfh') {
                            if (body.classList.contains('loading') || (body.classList.contains('nodata') && !document.getElementById('search-site'))) return null;
                            const rect=main.getBoundingClientRect();
                            return [Math.ceil(rect.right),Math.ceil(rect.bottom)];
                        }
                        const r=body.getBoundingClientRect();
                        return [Math.ceil(Math.max(body.scrollWidth,r.width)+2*r.left),
                                Math.ceil(Math.max(body.scrollHeight,r.height)+2*r.top)]})()
                        """);
                    if (host.IsDisposed) return;
                    if (System.Text.Json.JsonSerializer.Deserialize<int[]>(raw) is [var w, var h] && w > 0 && h > 0)
                    {
                        var edge = host.Right;
                        host.ClientSize = new Size(Math.Min(area.Width - Px(36), Px(Math.Clamp(w, 260, 800))),
                            Math.Min(area.Height - Px(84), Px(Math.Clamp(h, 150, 600))));
                        host.Location = new Point(Math.Max(area.Left, edge - host.Width), Math.Max(area.Top, Math.Min(host.Top, area.Bottom - host.Height)));
                    }
                    if (raw != "null") break;
                }
            }
        }
        catch (Exception) { if (!host.IsDisposed) { host.Close(); throw; } }
    }
    void Extensions() => ExtensionTask(() => OpenExtensions(keysBar[6].Visible ? keysBar[6] : this));
    // Only initialize a blank controller on explicit request when the profile
    // has no live tab. Normal startup and empty tabs remain renderer-free.
    CoreWebView2Controller? extensionController;
    async Task<CoreWebView2Profile> ExtensionProfile(string name)
    {
        if (ProfileView is { } activeView && activeView.Profile.ProfileName.Equals(name, StringComparison.OrdinalIgnoreCase)) return activeView.Profile;
        if (extensionController is { } existing && existing.CoreWebView2.Profile.ProfileName.Equals(name, StringComparison.OrdinalIgnoreCase)) return existing.CoreWebView2.Profile;
        var env = await Program.Engine.Value;
        if (!SameProfile(name)) throw new OperationCanceledException();
        var options = env.CreateCoreWebView2ControllerOptions();
        options.ProfileName = name;
        var controller = await env.CreateCoreWebView2ControllerAsync(Handle, options);
        if (!SameProfile(name)) { controller.Close(); throw new OperationCanceledException(); }
        controller.IsVisible = false;
        extensionController?.Close();
        extensionController = controller;
        return controller.CoreWebView2.Profile;
    }
    static void MoveExtensionPin(Library owner, string id, int delta)
    {
        var list = owner.ExtensionPins.ToList();
        int from = list.FindIndex(item => item.Key == id), to = from + delta;
        if (from < 0 || to < 0 || to >= list.Count) return;
        (list[from], list[to]) = (list[to], list[from]);
        owner.ExtensionPins = list.ToDictionary(item => item.Key, item => item.Value);
        RefreshExtensionBars();
    }
    async Task<ContextMenuStrip?> OpenExtensions(Control anchor, string? shortcut = null, bool manage = false, int? walk = null)
    {
        if (current.Private) { MessageBox.Show(this, "Extensões indisponíveis em abas privadas.", "Extensions"); return null; }
        var tab = current;
        var profile = await ExtensionProfile(session.Profile);
        var name = profile.ProfileName;
        var all = await profile.GetBrowserExtensionsAsync();
        if (tab != current || !SameProfile(name) || anchor.IsDisposed || (walk!=null && walk!=walkGeneration)) return null;
        var menu = Popup();
        foreach (var ext in all.OrderBy(e => e.Name))
        {
            var id = ext.Id;
            if (shortcut != null && shortcut != id) continue;
            var pages = PagesFor(profile, id);
            var enabled = ext.IsEnabled;
            if (shortcut != null && !manage && enabled && (pages.Popup ?? pages.Side ?? pages.Options) is { } target)
            {
                menu.Dispose();
                await ShowExtension(profile, ext, target, pages.Popup == null, anchor, pages.Popup == null && pages.Side != null); return null;
            }
            ToolStrip sub = shortcut == null ? Branch(menu, ext.Name + (enabled ? "" : " · Off")) : menu;
            if(shortcut==null && enabled && (pages.Popup ?? pages.Side ?? pages.Options)!=null)
            {
                var row=menu.Items[^1];
                row.AccessibleName=ext.Name;
                row.AccessibleDescription=pages.Popup!=null ? "Open panel" : pages.Side!=null ? "Open side panel" : "Options";
                if(walk!=null)walkTargets.Add((row,id));
            }
            if (shortcut != null) { Entry(sub, ext.Name, enabled: false); Rule(sub); }
            void Open(Uri? uri, bool options) { if (uri != null) ExtensionTask(() => ShowExtension(profile, ext, uri, options, anchor)); }
            Entry(sub, "Open panel", () => Open(pages.Popup, false), enabled: enabled && pages.Popup != null).Tag = "window";
            Entry(sub, "Options…", () => Open(pages.Options, true), enabled: enabled && pages.Options != null).Tag = "gearshape";
            if (pages.Side is { } sidePage)
                Entry(sub, "Open side panel", () => ExtensionTask(() => ShowExtension(profile,ext,sidePage,true,anchor,true)), enabled: enabled);
            if ((pages.Options ?? pages.Popup ?? pages.Side) is { } storagePage && (pages.Storage || id == LiteId))
            {
                Entry(sub,"Export preferences…", () => ExtensionTask(() => TransferPreferences(profile,ext,storagePage,false)),enabled:enabled);
                Entry(sub,"Import preferences…", () => ExtensionTask(() => TransferPreferences(profile,ext,storagePage,true)),enabled:enabled);
            }
            if (pages.Popup == null && pages.Options == null && pages.Side == null) Entry(sub, "No declared panel or options", enabled: false);
            Rule(sub);
            var owner = library;
            bool pinned = owner.ExtensionPins.ContainsKey(id);
            Entry(sub, pinned ? "Unpin from Toolbar" : "Pin to Toolbar", () =>
            {
                if (pinned) owner.ExtensionPins.Remove(id);
                else { owner.ExtensionPins[id] = ext.Name; data.Toolbar = true; }
                RefreshExtensionBars();
            });
            if (pinned && owner.ExtensionPins.Count > 1)
            {
                Entry(sub, "Move left", () => MoveExtensionPin(owner, id, -1), enabled: owner.ExtensionPins.Keys.First() != id);
                Entry(sub, "Move right", () => MoveExtensionPin(owner, id, 1), enabled: owner.ExtensionPins.Keys.Last() != id);
            }
            Rule(sub);
            Entry(sub, enabled ? "Disable in this profile" : "Enable in this profile", () => ExtensionTask(async () =>
            {
                await ext.EnableAsync(!enabled); ClosePanels(name, id);
            }));
            Entry(sub, "Remove…", () => ExtensionTask(async () =>
            {
                if (await RemoveExtension(profile, ext))
                {
                    owner.ExtensionFolders.Remove(id); owner.ExtensionPins.Remove(id);
                    ClosePanels(name, id); RefreshExtensionBars();
                }
            }));
        }
        if (menu.Items.Count == 0) Entry(menu, "No extensions installed", enabled: false);
        if (shortcut == null)
        {
            Rule(menu);
            Entry(menu, "Chrome Web Store", () => New("https://chromewebstore.google.com/"));
            Entry(menu, "Install by link or ID…", () => _ = InstallFromStore(profile));
            Entry(menu, "Load unpacked…", () => ExtensionTask(async () =>
            {
                using var dialog = new FolderBrowserDialog();
                if (dialog.ShowDialog(this) != DialogResult.OK || !Confirm("A extensão poderá acessar seus sites. Confiar nesta pasta?")) return;
                var owner = library;
                var installed = await profile.AddBrowserExtensionAsync(dialog.SelectedPath);
                owner.ExtensionFolders[installed.Id] = dialog.SelectedPath; Program.Dirty = true;
            }));
        }
        else if (!all.Any(e => e.Id == shortcut)) Entry(menu, "Unpin", () => { library.ExtensionPins.Remove(shortcut); RefreshExtensionBars(); });
        if (anchor == this && walk!=null)
            menu.Show(this,new Point(ClientSize.Width-Px(12),Px(40)),ToolStripDropDownDirection.BelowLeft);
        else if (anchor == this) menu.Show(this, PointToClient(Cursor.Position));
        else menu.Show(anchor, new Point(anchor.Width, anchor.Height), ToolStripDropDownDirection.BelowLeft);
        return menu;
    }
    static void ClosePanels(string name, string id)
    {
        foreach (var browser in Program.Open.ToArray())
        {
            if (browser.extensionWindows.TryGetValue((name, id, false, false), out var panel)) panel.Close();
            if (browser.extensionWindows.TryGetValue((name, id, true, false), out var options)) options.Close();
            if (browser.extensionWindows.TryGetValue((name, id, true, true), out var side)) side.Close();
        }
    }
    static void RefreshExtensionBars()
    {
        Program.Dirty = true;
        foreach (var window in Program.Open.ToArray()) window.LayoutFrame();
    }
}
