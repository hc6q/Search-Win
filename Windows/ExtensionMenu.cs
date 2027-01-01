using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
namespace Search;

partial class Browser
{
    readonly Dictionary<(string profile, string id, bool settings, bool side), Form> extensionWindows = [];
    Form? extensionPopup;
    Page? popupTab;
    string? popupAddress;

    Page? actionOwner;
    string? actionUrl;
    void CheckPopupTab()
    {
        if (actionOwner != null && (current != actionOwner || current.Url != actionUrl))
        {
            actionOwner = null;
            actionUrl = null;
            foreach (var button in pinKeys)
            {
                inactiveActions.Remove(button);
                tip.SetToolTip(button,button.AccessibleName);
                SetPinBadge(button,null,default,default);
            }
        }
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
        var owner = library;
        var saved = settings || side ? null : owner.PopupSizes.GetValueOrDefault(id);
        var size = settings || side
            ? new Size(Math.Min(Px(side ? 390 : 950), area.Width - Px(36)), Math.Min(Px(680), area.Height - Px(84)))
            : PopupGeometry.Fit(saved?.Width ?? (lite ? 280 : 360), saved?.Height ?? (lite ? 300 : 240), area, anchor.DeviceDpi);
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
            PopupGeometry.Anchor(area,host.Size,point.X,point.Y + Px(4));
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
        // Keep the declared panel out of sight until the action has been checked.
        if (!settings && !lite) host.Opacity=0;
        bool manual = saved?.Manual == true, dragging = false;
        int generation = 0;
        void Remember(PopupSize value)
        {
            if (owner.PopupSizes.GetValueOrDefault(id) == value) return;
            owner.PopupSizes[id] = value;
            Program.Dirty = true;
        }
        if (!settings && !side)
        {
            Size before = default;
            host.ResizeBegin += (_,_) => { dragging = true; before = host.ClientSize; };
            host.ResizeEnd += (_,_) =>
            {
                dragging = false;
                if (before == host.ClientSize || host.WindowState != FormWindowState.Normal) return;
                manual = true;
                int Logical(int n) => (int)Math.Round(n * 96d / host.DeviceDpi);
                Remember(new PopupSize(Logical(host.ClientSize.Width), Logical(host.ClientSize.Height), true));
            };
        }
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
                bool measured = false, grew = false;
                async Task FitOverflow()
                {
                    // At most one late adjustment per document. Viewport-relative
                    // layouts can otherwise keep growing in response to a resize.
                    if (!measured || manual || dragging || grew) return;
                    grew = true;
                    await Measure(true);
                }
                if (!lite)
                {
                    try
                    {
                        var url = source?.Source;
                        var unique = url == popupAddress && !session.Tabs.Any(t=>t!=popupTab && !t.Private && t.Url==url) &&
                            !Program.Open.Any(window => window!=this &&
                            !window.IsDisposed && window.session.Profile.Equals(name,StringComparison.OrdinalIgnoreCase) &&
                            window.session.Tabs.Any(t=>t!=popupTab && !t.Private && t.Url==url));
                        var tabId = unique
                            ? await ActionTab(view.CoreWebView2,id,url) : null;
                        if (host.IsDisposed || extensionPopup!=host || !SameProfile(name)) return;
                        var readAction = ReadAction(tabId);
                        var info = await ExtensionValue(view.CoreWebView2,id,readAction);
                        if (host.IsDisposed || !SameProfile(name)) return;
                        actionOwner = current;
                        actionUrl = current.Url;
                        if (!ShowAction(host,id,extension.Name,info)) return;
                        if (info.GetProperty("popup").GetString() is {} path &&
                            ActionTarget(id,path) is {} updated && updated != page)
                        {
                            if (!await NavigateAction(host,view.CoreWebView2,updated))
                            {
                                if (!host.IsDisposed) host.Close();
                                return;
                            }
                        }
                        if (host.IsDisposed || extensionPopup!=host || !SameProfile(name)) return;
                        WatchAction(host,view.CoreWebView2,name,id,extension.Name,info,FitOverflow,readAction);
                    }
                    catch (Exception) when (!host.IsDisposed) { /* Keep the declared popup on older runtimes. */ }
                }
                if (host.IsDisposed) return;
                if (!lite) host.Opacity=1;
                if (lite) await LitePanel(view.CoreWebView2, page, source);
                if (host.IsDisposed) return;
                async Task Measure(bool growOnly = false)
                {
                    if (!growOnly) { measured = false; grew = false; }
                    int ticket = ++generation;
                    for (int attempt = 0; attempt < (lite ? 12 : 1); attempt++)
                    {
                        if (attempt > 0) await Task.Delay(120);
                        if (host.IsDisposed || manual || dragging || ticket != generation) return;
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
                        if (host.IsDisposed || manual || dragging || ticket != generation) return;
                        if (System.Text.Json.JsonSerializer.Deserialize<int[]>(raw) is [var w, var h] && w > 0 && h > 0)
                        {
                            if (growOnly)
                            {
                                w = Math.Max(w,(int)Math.Round(host.ClientSize.Width * 96d / host.DeviceDpi));
                                h = Math.Max(h,(int)Math.Round(host.ClientSize.Height * 96d / host.DeviceDpi));
                            }
                            measured = true;
                            var edge = host.Right;
                            var bounds = Screen.FromControl(host).WorkingArea;
                            host.ClientSize = PopupGeometry.Fit(w,h,bounds,host.DeviceDpi);
                            host.Location = PopupGeometry.Anchor(bounds,host.Size,edge,host.Top);
                            Remember(new PopupSize(Math.Clamp(w,260,800), Math.Clamp(h,150,600), false));
                        }
                        if (raw != "null") break;
                    }
                }
                if (!lite) view.NavigationCompleted += async (_,e) =>
                {
                    if (!e.IsSuccess || host.IsDisposed) return;
                    try { await Measure(); }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
                };
                await Measure();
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
            if (owner.PopupSizes.GetValueOrDefault(id)?.Manual == true)
                Entry(sub, "Reset panel size", () => { owner.PopupSizes.Remove(id); Program.Dirty = true; });
            if ((pages.Popup ?? pages.Side ?? pages.Options) != null)
                ExtensionShortcuts(sub,owner,id,enabled);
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
            if (enabled) Entry(sub, "Restart extension…", () => ExtensionTask(async () =>
            {
                if (!SameProfile(name) || !ext.IsEnabled) return;
                if (!Confirm($"Restart {ext.Name} in this profile? Its panels and options will close in all windows of this profile. Save any edits first.")) return;
                if (SameProfile(name)) await RestartExtension(profile,ext);
            }));
            Entry(sub, enabled ? "Disable in this profile" : "Enable in this profile", () => ExtensionTask(async () =>
            {
                await ext.EnableAsync(!enabled); ClosePanels(name, id);
                if (enabled) { owner.ExtensionShortcuts.Remove(id); Program.Dirty=true; }
            }));
            Entry(sub, "Remove…", () => ExtensionTask(async () =>
            {
                if (await RemoveExtension(profile, ext))
                {
                    owner.PopupSizes.Remove(id); owner.ExtensionFolders.Remove(id); owner.ExtensionPins.Remove(id); owner.ExtensionShortcuts.Remove(id);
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
    static readonly HashSet<(string Profile,string Id)> restartingExtensions = [];
    static async Task RestartExtension(CoreWebView2Profile profile, CoreWebView2BrowserExtension extension)
    {
        var key = (profile.ProfileName,extension.Id);
        if (!extension.IsEnabled || !restartingExtensions.Add(key)) return;
        try
        {
            ClosePanels(key.ProfileName,key.Id);
            await extension.EnableAsync(false);
            try { await extension.EnableAsync(true); }
            catch (Exception error)
            {
                var current = (await profile.GetBrowserExtensionsAsync()).FirstOrDefault(e=>e.Id==key.Id);
                if (current==null) throw;
                if (!current.IsEnabled)
                {
                    try { await current.EnableAsync(true); }
                    catch { throw new IOException("Restart failed. Open Extensions and choose Enable in this profile.",error); }
                }
            }
        }
        finally { restartingExtensions.Remove(key); }
    }

    static void ClosePanels(string name, string id)
    {
        foreach (var browser in Program.Open.ToArray())
        {
            if (browser.SameProfile(name) && browser.pinKeys.FirstOrDefault(pin=>Equals(pin.Tag,id)) is {} button)
            {
                browser.inactiveActions.Remove(button);
                browser.SetPinBadge(button,null,default,default);
                browser.tip.SetToolTip(button,button.AccessibleName);
            }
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
