using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Reflection;

namespace Search;

partial class Browser
{
    static string Resource(string name)
    {
        using var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Search." + name)!);
        return r.ReadToEnd();
    }
    static readonly Dictionary<string, string[]> shield = JsonSerializer.Deserialize<Dictionary<string, string[]>>(Resource("shield.json"))!;
    Site Rules(Page p) => p.Private ? live[p].Temporary.For(p.Host) : data.Profiles[p.Profile].For(p.Host);
    Page? picking;
    void Configure(Page p, CoreWebView2 c)
    {
        var protection = data.StrictTracking ? CoreWebView2TrackingPreventionLevel.Strict : CoreWebView2TrackingPreventionLevel.Balanced;
        if (c.Profile.PreferredTrackingPreventionLevel != protection)
            c.Profile.PreferredTrackingPreventionLevel = protection;
        c.Profile.PreferredColorScheme = data.Theme switch
        {
            "Escuro" => CoreWebView2PreferredColorScheme.Dark,
            "Claro" => CoreWebView2PreferredColorScheme.Light,
            _ => CoreWebView2PreferredColorScheme.Auto
        };
        if (!p.Private)
        {
            var folder = data.Profiles[p.Profile].DownloadFolder;
            if (Directory.Exists(folder)) c.Profile.DefaultDownloadFolderPath = folder;
            c.Profile.IsPasswordAutosaveEnabled = data.Passwords;
            c.Profile.IsGeneralAutofillEnabled = data.Forms;
        }
    }

    async Task ShowPage(Page p, Page? opener = null, CoreWebView2NewWindowRequestedEventArgs? popup = null, bool canRetry=true)
    {
        if (live.TryGetValue(p, out var old)) { old.View.Focus(); return; }
        var view = new WebView2 { DefaultBackgroundColor = paper, AllowExternalDrop = false };
        var l = live[p] = new Live { View = view, Opener = opener };
        stage.Controls.Add(view);
        Arrange();
        var engine=Program.Engine;
        bool handedOff=false;
        try
        {
            var env = await engine.Value;
            if (view.IsDisposed) return;
            if(opener!=null && live.GetValueOrDefault(opener)?.Core==null)
            {
                live.Remove(p);
                view.Dispose();
                return;
            }
#if SMOKE
            TestInitialization?.Invoke(p);
#endif
            var options = env.CreateCoreWebView2ControllerOptions();
            options.ProfileName = opener != null ? live[opener].Core!.Profile.ProfileName : p.Private ? "Private" + Guid.NewGuid().ToString("N") : p.Profile;
            options.IsInPrivateModeEnabled = p.Private;
            await view.EnsureCoreWebView2Async(env, options);
            if (view.IsDisposed) return;
            var c = view.CoreWebView2;
            Configure(p, c);
            await ApplyLimits(l);
            if (view.IsDisposed) return;
            view.ZoomFactor = p.Zoom;
            c.IsMuted = p.Muted;
            c.IsDocumentPlayingAudioChanged += (_, _) =>
            {
                if (view.IsDisposed) return;
                l.Audible = c.IsDocumentPlayingAudio;
                tabs.RedrawPage(p);
            };
            c.Settings.AreHostObjectsAllowed = false;
            c.Settings.IsBuiltInErrorPageEnabled = false;
            GuardResubmission(p,l,c,env);
            string requested = "";
            bool plainGet = false;
            int redirects = 0;
            view.ZoomFactorChanged += (_, _) => { p.Zoom = view.ZoomFactor; Program.Dirty = true; };
            view.GotFocus += (_, _) =>
            {
                if (panes.Contains(p) && p != current) { LeaveDocumentFullscreen(); current = p; DismissAddress(); Arrange(); Changed(); }
            };
            view.KeyDown += (_, e) =>
            {
                if (Command(e.KeyData, out var action)) { e.Handled = true; e.SuppressKeyPress = true; BeginInvoke(action); }
            };
            int restoreY = 0;
            void Mail(string uri, bool gesture)
            {
                if (!gesture || p != current || Webmail.Compose(uri, data.MailClient) is not string target) return;
                BeginInvoke(() =>
                {
                    if (p != current) return;
                    if (target.StartsWith("mailto:"))
                    {
                        if (!Confirm("Open this email link in your mail app?")) return;
                        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true }); }
                        catch (System.ComponentModel.Win32Exception ex) { MessageBox.Show(this, ex.Message, "Search"); }
                    }
                    else
                    {
                        var draft = new Page { Url = target, Private = p.Private, Space = p.Space, Profile = p.Profile, Draft = true };
                        session.Tabs.Add(draft); SelectPage(draft);
                    }
                });
            }
            c.LaunchingExternalUriScheme += (_, e) =>
            {
                if (!e.Uri.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) return;
                e.Cancel = true; Mail(e.Uri, e.IsUserInitiated);
            };
            c.NavigationStarting += (_, e) =>
            {
#if SMOKE
                File.AppendAllText("trace.log","Start "+e.Uri[..Math.Min(85,e.Uri.Length)]+"\n");
#endif
                if (e.Uri.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) { e.Cancel = true; Mail(e.Uri, e.IsUserInitiated); return; }
                if (l.Preview && l.StartingPreview && (e.Uri == "about:blank" || e.Uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase)))
                {
                    l.StartingPreview = false;
                    l.Navigation = e.NavigationId; l.Loading = true; tabs.RedrawPage(p);
                    return;
                }
                if (l.Preview && e.Uri != "about:blank")
                {
                    e.Cancel = true;
                    if (Address.Web(e.Uri)) { string target = e.Uri; BeginInvoke(() => New(target, p.Private)); }
                    return;
                }
                if (!Allowed(e.Uri)) { e.Cancel = true; return; }
                // Consume the exact browser-issued GET once. Redirects, form
                // submissions and page-initiated navigations never inherit it.
                redirects = e.IsRedirected && e.NavigationId==l.Navigation ? redirects+1 : 0;
                plainGet=!e.IsRedirected && l.PendingGet==e.Uri;
                l.PendingGet=null;
                requested = e.Uri;
                if (l.Failure is { } failed)
                {
                    l.Failure = null;
                    Arrange();
                    failed.Dispose();
                }
                restoreY = e.Uri == p.Url ? p.ScrollY : 0;
                if (p == picking) picking = null;
                l.Navigation = e.NavigationId; l.Loading = true; l.Reading = false; tabs.RedrawPage(p);
                if (p == current) { head.Loading = true; head.Invalidate(); ToolbarState(); }
            };
            c.HistoryChanged += (_, _) =>
            {
                l.CanBack = c.CanGoBack;
                l.CanForward = c.CanGoForward;
                if (p != current) return;
                head.CanBack = l.CanBack; head.CanForward = l.CanForward; head.Invalidate(); ToolbarState();
            };
            c.SourceChanged += (_, change) =>
            {
                if(change.IsNewDocument) l.EditorFocused=false;
                if (!Allowed(c.Source) || l.Preview && c.Source == "about:blank") return;
                if (opener != null && Address.Host(c.Source) == "accounts.google.com") p.Draft = true;
                if (p.Url != c.Source) p.ScrollY = 0;
                if(p.Host!=Address.Host(c.Source))
                {
                    DropIcon(p);
                    l.Favicon?.Dispose(); l.Favicon=null;
                    tabs.RedrawPage(p);
                }
                p.Url = c.Source;
                if (current == p) CheckPopupTab();
                if (current == p && (storeButton.Visible || StorePackage.ParseId(p.Url) != null)) Arrange();
                if (current == p && !input.Focused) RestoreAddress(p.Url);
                if (current == p) ToolbarState();
                Program.Dirty = true;
            };
            c.DOMContentLoaded += (_, _) =>
            {
                if (!Address.Web(c.Source) || !live.ContainsKey(p)) return;
                var sites = p.Private ? l.Temporary.Sites : data.Profiles[p.Profile].Sites;
                if (sites.TryGetValue(Address.Host(c.Source), out var rules) && rules.Script.Length > 0)
                    _ = c.ExecuteScriptAsync("if(location.hostname===" + JsonSerializer.Serialize(Address.Host(c.Source)) + "){(()=>{\n" + rules.Script + "\n})()}");
            };
            c.FaviconChanged += async (_, _) =>
            {
                try
                {
                    var source=c.Source;
                    using var png = await c.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
                    if (png == null || view.IsDisposed || c.Source!=source) return;
                    var old = l.Favicon;
                    l.Favicon = null;
                    old?.Dispose();
                    if (png.Length is > 0 and < 1048576)
                    {
                        using var icon = Image.FromStream(png);
                        l.Favicon = new Bitmap(icon, 32, 32);
                        SaveIcon(p,l.Favicon);
                    }
                    tabs.RedrawPage(p);
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Runtime.InteropServices.COMException or NotSupportedException) { }
            };
            c.DocumentTitleChanged += (_, _) =>
            {
                if (l.Failure != null) return;
                p.Title = c.DocumentTitle;
                Program.Dirty = true;
                if (current == p) Text = p.Label + " — Search" + (p.Private ? " · Privada" : "");
                tabs.RedrawPage(p);
            };
            c.NavigationCompleted += (_, e) =>
            {
#if SMOKE
                File.AppendAllText("trace.log","Finished "+c.DocumentTitle+" "+e.WebErrorStatus+"\n");
#endif
                if (l.Navigation == e.NavigationId && !view.IsDisposed)
                {
                    l.Loading = false; tabs.RedrawPage(p);
                    // Chromium stops at 20 hops. WebView2 can report this as an
                    // abort, just like a download or a 204 with no new document.
                    if (!e.IsSuccess && !l.Preview && Address.Web(requested) &&
                        (e.WebErrorStatus == CoreWebView2WebErrorStatus.RedirectFailed ||
                        (redirects >= 19 && e.WebErrorStatus == CoreWebView2WebErrorStatus.ConnectionAborted &&
                         c.Source == requested)))
                        ShowConnectionError(p,l,requested,CoreWebView2WebErrorStatus.RedirectFailed);
                    else if (!e.IsSuccess && !l.Preview && Address.Web(requested) && e.HttpStatusCode == 0 &&
                        // WebView2 also reports ConnectionAborted for a superseded URL or download.
                        e.WebErrorStatus is not (CoreWebView2WebErrorStatus.OperationCanceled or CoreWebView2WebErrorStatus.ConnectionAborted or
                            CoreWebView2WebErrorStatus.ValidAuthenticationCredentialsRequired or
                            CoreWebView2WebErrorStatus.ValidProxyAuthenticationRequired))
                    {
                        ShowConnectionError(p,l,requested,e.WebErrorStatus);
                        if (plainGet && e.WebErrorStatus is CoreWebView2WebErrorStatus.HostNameNotResolved
                            or CoreWebView2WebErrorStatus.ConnectionReset or CoreWebView2WebErrorStatus.Disconnected)
                            ScheduleRetry(l,requested);
                    }
                }
                if (e.IsSuccess && !p.Private && !p.Draft && Address.Web(c.Source))
                {
                    if (restoreY > 0 && p.Url == c.Source)
                    {
                        int target = restoreY;
                        restoreY = 0;
                        _ = c.ExecuteScriptAsync($"requestAnimationFrame(()=>requestAnimationFrame(()=>{{ if(scrollY===0 && location.href==={JsonSerializer.Serialize(p.Url)}) window.scrollTo(0,{target}); }}))");
                    }
                    var list = data.Profiles[p.Profile].History;
                    var visited = c.Source;
                    var previous = list.Find(x => x.Url == visited);
                    int visits = previous == null ? 1 : Math.Clamp(previous.Visits, 1, int.MaxValue - 1) + 1;
                    list.RemoveAll(x => x.Url == visited);
                    list.Insert(0, new(c.DocumentTitle, visited, DateTime.Now.ToString("g")) { Visits = visits });
                    if (list.Count > 5000) list.RemoveRange(5000, list.Count - 5000);
                }
                Changed();
            };
            c.ContextMenuRequested += (_, e) =>
            {
#if SMOKE
                File.AppendAllText("trace.log","Context request "+e.MenuItems.Count+"\n");
                File.AppendAllText("compatibility.log","Context selected="+e.ContextMenuTarget.HasSelection+" commands="+string.Join(",",e.MenuItems.Select(x=>x.Name))+"\n");
#endif
                var target = e.ContextMenuTarget;
                if (!target.HasLinkUri || !Address.Web(target.LinkUri)) { PageMenu(view, e); return; }
                var url = target.LinkUri;
                void Add(string title, Action action)
                {
                    var item = env.CreateContextMenuItem(title, null, CoreWebView2ContextMenuItemKind.Command);
                    item.CustomItemSelected += (_, _) => BeginInvoke(action);
                    e.MenuItems.Add(item);
                }
                Add("Copy Clean Link", () => Copy(Address.Clean(url)));
                Add("Open Link in Private Tab", () => New(url, true));
                if (panes.Count < 4) Add("Open Link in Split View", () =>
                {
                    var tab = new Page { Profile = p.Profile, Space = p.Space, Url = url, Private = p.Private };
                    session.Tabs.Add(tab); Split(tab);
                });
                Add("Open Link in Background", () =>
                {
                    session.Tabs.Add(new Page { Profile = p.Profile, Space = p.Space, Url = url, Private = p.Private }); Changed();
                });
                PageMenu(view, e);
            };
            c.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                if (e.Uri.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) { Mail(e.Uri, e.IsUserInitiated); return; }
                if (p != current || !(e.IsUserInitiated || Rules(p).Popups)) return;
                var url = e.Uri;
                bool blank = url == "about:blank";
                if (!blank && !Address.Web(url)) return;
                bool google = !blank && Address.Host(url) == "accounts.google.com";
                if (!blank && !e.WindowFeatures.HasSize && !google)
                {
                    BeginInvoke(() => { if (p.Private) New(url, true); else OpenLink(url); });
                    return;
                }
                // Hand the original window.open request a fresh controller. Replaying
                // its URL would discard the opener, target name and POST body.
                var hold = e.GetDeferral();
                BeginInvoke(new Action(async () =>
                {
                    try
                    {
                        if (view.IsDisposed || current != p) return;
                        var child = new Page { Url = url, Draft = google, Private = p.Private, Profile = p.Profile, Space = p.Space };
                        session.Tabs.Add(child);
                        await ShowPage(child,p,e);
                        if (!live.ContainsKey(child)) session.Tabs.Remove(child);
                    }
                    finally { hold.Complete(); }
                }));
            };
            c.DownloadStarting += (_, e) =>
            {
                if (data.AskDownload)
                {
                    var folders = data.Profiles[p.Profile].LastDownloadFolders;
                    var directory = Path.GetDirectoryName(e.ResultFilePath);
                    bool remember = data.RememberDownloadFolder && !p.Private;
                    if (remember && folders.TryGetValue(p.Space, out var previous) && Directory.Exists(previous)) directory = previous;
                    using var pick = new SaveFileDialog { FileName = Path.GetFileName(e.ResultFilePath), InitialDirectory = directory, RestoreDirectory = true, AddToRecent = !p.Private };
                    if (pick.ShowDialog(this) != DialogResult.OK) { e.Cancel = true; return; }
                    e.ResultFilePath = pick.FileName;
                    if (remember && Path.GetDirectoryName(pick.FileName) is string destination) { folders[p.Space] = destination; Program.Dirty = true; }
                }
                var op = e.DownloadOperation;
                if (!l.Transfers.Add(op)) return;
                RefreshDownloads(p);
                op.StateChanged += ChangedDownload;
                void ChangedDownload(object? sender,object args)
                {
                    if(l.View.IsDisposed || live.GetValueOrDefault(p)!=l) return;
                    RefreshDownloads(p);
                    var state=op.State;
                    l.Resumable.Remove(op);
                    if (state==CoreWebView2DownloadState.InProgress)
                    {
                        l.Transfers.Add(op);
                        return;
                    }
                    bool tracked=l.Transfers.Remove(op);
                    if (state==CoreWebView2DownloadState.Completed)
                    {
                        op.StateChanged-=ChangedDownload;
                        if(!tracked) return;
                    }
                    // WebView2 can issue a second DownloadStarting on resume
                    // and only a single subsequent state change. Compare final paths here:
                    // concurrent downloads of the same URL can be renamed.
                    string target=op.ResultFilePath;
                    if (target.Length!=0)
                    {
                        bool Duplicate(CoreWebView2DownloadOperation other) => other.Uri==op.Uri &&
                            string.Equals(other.ResultFilePath,target,StringComparison.OrdinalIgnoreCase);
                        l.Transfers.RemoveWhere(Duplicate);
                        l.Resumable.RemoveWhere(Duplicate);
                    }
                    if (state==CoreWebView2DownloadState.Interrupted)
                    {
                        if(op.CanResume) l.Resumable.Add(op);
                        return;
                    }
                    if (!p.Private)
                    {
                        data.Profiles[p.Profile].Downloads.Insert(0,new(Path.GetFileName(target),target));
                        Program.Dirty=true;
                    }
                }
            };
            c.ContainsFullScreenElementChanged += (_, _) =>
            {
                DocumentFullscreenChanged(p,c);
            };
            c.ProcessFailed += (_, e) =>
            {
                if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) BeginInvoke(() => { if (!view.IsDisposed) c.Reload(); });
            };
            c.WebMessageReceived += (_, e) =>
            {
                const string prefix = "\"search-scroll:";
                var payload = e.WebMessageAsJson;
                // An advisory focus hint can only defer editing shortcuts.
                // Never use messages from a document to invoke a command.
                if(e.Source==c.Source && payload is "\"search-editor:on\"" or "\"search-editor:off\"")
                {
                    l.EditorFocused=payload=="\"search-editor:on\"";
                    return;
                }
                if (payload == "\"search-store-install\"" && !p.Private && p == current && e.Source == c.Source && StorePackage.ParseId(e.Source) != null)
                {
                    string listing = e.Source;
                    BeginInvoke(() => RequestStoreInstall(p, c, listing, true));
                    return;
                }
                if (!p.Private && !l.Loading && !l.Reading && e.Source == p.Url && e.Source == c.Source && payload.Length < 48
                   && payload.StartsWith(prefix, StringComparison.Ordinal) && payload.EndsWith('"')
                   && int.TryParse(payload.AsSpan(prefix.Length..^1), out int y) && y is >= 0 and <= 40000000)
                {
                    if (p.ScrollY != y)
                    {
                        p.ScrollY = y; Program.Dirty = true;
                    }
                    return;
                }
                if (picking != p || p != current || e.Source != c.Source || e.WebMessageAsJson.Length > 1024) return;
                string? css;
                try { css = JsonSerializer.Deserialize<string>(e.WebMessageAsJson); } catch { return; }
                if (css == null || !Regex.IsMatch(css, @"^(?:#[a-zA-Z_][\w-]*|[a-z][\w-]*:nth-child\(\d+\))(?:>[a-z][\w-]*:nth-child\(\d+\))*$")) return;
                picking = null;
                if (pickingForLite)
                {
                    pickingForLite = false;
                    string address = c.Source;
                    BeginInvoke(() => ExtensionTask(() => BlockWithLite(p,address,css)));
                    return;
                }
                Rules(p).Hidden.Add(css); UpdateRules(false);
                _ = c.ExecuteScriptAsync("document.querySelector(" + JsonSerializer.Serialize(css) + ")?.style.setProperty('display','none','important')");
            };
            if (popup == null) InstallShield(p, c, env);
            await c.AddScriptToExecuteOnDocumentCreatedAsync(Resource("editor-focus.js"));
            if (!p.Private) await c.AddScriptToExecuteOnDocumentCreatedAsync(Resource("store.js") + "\n;" + Resource("scroll.js"));
            await InstallStyles(p, c);
            if (!view.IsDisposed) await InstallReplacements(p,l);
            if (view.IsDisposed) return;
#if SMOKE
            TestAfterScripts?.Invoke(p);
#endif
            if (popup != null && opener != null)
            {
                if (!live.ContainsKey(opener) || !session.Tabs.Contains(p))
                {
                    ClosePage(p,false);
                    return;
                }
#if SMOKE
                // Register the local test origin before assigning the pending navigation.
                c.SetVirtualHostNameToFolderMapping("identity.test",Path.Combine(Program.Root,"fixture"),CoreWebView2HostResourceAccessKind.DenyCors);
#endif
                popup.NewWindow = c;
                handedOff=true;
                InstallShield(p,c,env);
                c.WindowCloseRequested += (_,_) => BeginInvoke(() =>
                {
                    if (!live.ContainsKey(p)) return;
                    if (current == p && session.Visible.Contains(opener)) SelectPage(opener);
                    ClosePage(p,false);
                });
                if (current == opener) SelectPage(p);
            }
            else
            {
                LoadDocument(c, l, p.Url);
                handedOff=true;
            }
            if (current == p) view.Focus();
        }
        catch(Exception error) when(InitializationAborted(error))
        {
            Program.ResetAbortedEngine(engine);
            if(IsDisposed || Disposing || view.IsDisposed || live.GetValueOrDefault(p)!=l || handedOff) return;
            if(popup!=null || !session.Tabs.Contains(p))
            {
                // Never replay a pending window.open (it may carry a POST).
                live.Remove(p);
                scripts.Remove(p);
                view.Dispose();
                return;
            }
            await RecoverInitialization(p,l,canRetry && l.Navigation==0);
        }
        catch (Exception e)
        {
            if (view.IsDisposed) return;
            live.Remove(p); view.Dispose();
            MessageBox.Show("Verifique o Microsoft Edge WebView2 Runtime.\n" + e.Message, "Search");
        }
    }

    static bool Allowed(string s) => Address.Web(s) || s == "about:blank" ||
        Uri.TryCreate(s, UriKind.Absolute, out var url) && url.IsFile && !url.IsUnc;
    void Go(string raw)
    {
        if (Address.Internal(raw.Trim()) != null) { ConsumeAddress(); OpenOwn(raw.Trim()); return; }
        var url = Address.Resolve(raw, data.Engine);
        if (url == "" || !Address.Web(url)) { System.Media.SystemSounds.Beep.Play(); return; }
        Navigate(url);
    }
    void Navigate(string url)
    {
        if (Address.Internal(current.Url) != null) { ClearOwn(); current.Title = ""; }
        current.AddressDraft=null;
        if (current.Url != url) current.ScrollY = 0;
        current.Url = url; DismissAddress();
        if (storeButton.Visible) Arrange();
        if(RetryInitialization(current)) { Changed(); return; }
        if (web is { } c) { active!.View.Focus(); LoadDocument(c, active, url); }
        else _ = ShowPage(current);
        Changed();
    }
    void InstallShield(Page p, CoreWebView2 c, CoreWebView2Environment env)
    {
        // Only matching hosts cross the native request boundary.
        var domains = shield["domains"].Concat(data.Blocked).Distinct().ToArray();
        foreach (var d in domains) foreach (string pat in new[] { "*://" + d + "/*", "*://*." + d + "/*" })
                c.AddWebResourceRequestedFilter(pat, CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        c.WebResourceRequested += (_, e) =>
        {
            if (!data.Shield || Rules(p).NoShield || e.ResourceContext == CoreWebView2WebResourceContext.Document) return;
            string host = Address.Host(e.Request.Uri);
            if (domains.Any(d => Address.Matches(host, d) && !Address.Matches(p.Host, d)))
                e.Response = env.CreateWebResourceResponse(null, 403, "Blocked", "");
        };
    }
    readonly Dictionary<Page, string> scripts = [];
    async Task InstallStyles(Page p, CoreWebView2 c)
    {
        if (!live.TryGetValue(p,out var tab)) return;
        await tab.ScriptLock.WaitAsync();
        try
        {
            if (tab.Core != c) return;
            var rules=DocumentRules(p);
            var fingerprint=System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(rules));
            if (tab.InstalledRules!=null && fingerprint.AsSpan().SequenceEqual(tab.InstalledRules) && scripts.ContainsKey(p)) return;
            var id = await c.AddScriptToExecuteOnDocumentCreatedAsync(rules);
            if (tab.Core != c) return;
            if (scripts.Remove(p,out var old)) c.RemoveScriptToExecuteOnDocumentCreated(old);
            scripts[p] = id;
            tab.InstalledRules=fingerprint;
        }
        catch (Exception) when (tab.View.IsDisposed) { }
        finally { tab.ScriptLock.Release(); }
    }
    string DocumentRules(Page p)
    {
        var sites = p.Private ? live[p].Temporary.Sites : data.Profiles[p.Profile].Sites;
        var code = new System.Text.StringBuilder("if(window===top && /^https?:$/.test(location.protocol)){let css='',shield=true;switch(location.hostname){");
        foreach (var (host, r) in sites)
        {
            if (!r.Darken && !r.NoShield && r.Hidden.Count == 0 && r.Css == "" && r.Script == "") continue;
            string css = r.Css + (r.Hidden.Count > 0 ? "\n" + string.Join(',', r.Hidden) + "{display:none!important}" : "");
            if (r.Darken) css += "\nhtml{background:white!important;filter:invert(.93) hue-rotate(180deg)!important}img,video,picture>img,canvas,iframe,svg image{filter:invert(1) hue-rotate(180deg)!important}";
            code.Append("case " + JsonSerializer.Serialize(host) + ":css=" + JsonSerializer.Serialize(css) + ";shield=" + (r.NoShield ? "false" : "true") + ";");
            code.Append("break;");
        }
        code.Append("}");
        if (data.Shield) code.Append("if(shield)css+=" + JsonSerializer.Serialize("\n" + string.Join(',', shield["slots"]) + "{display:none!important}") + ";");
        code.Append("""
            if(css){
              // Inserting a style before <head> changes :first-child and sibling selectors.
              const attach=()=>{
                if (!css.includes('@import') && 'adoptedStyleSheets' in document) {
                  try {
                    const sheet=new CSSStyleSheet();
                    sheet.replaceSync(css);
                    document.adoptedStyleSheets=[...document.adoptedStyleSheets,sheet];
                    return;
                  } catch {}
                }
                const s=document.createElement('style');
                s.textContent=css;
                (document.head||document.documentElement).append(s);
              };
              if(document.documentElement) attach();
              else {const o=new MutationObserver(()=>{if(document.documentElement){o.disconnect();attach()}});o.observe(document,{childList:true})}
            }}
            """);
        if (data.LimitFingerprinting || data.LimitFontEnumeration)
        {
            var exceptions = new
            {
                pixels = data.LimitFingerprinting ? sites.Where(e=>e.Value.AllowPixelReadback).Select(e=>e.Key).ToArray() : null,
                fonts = data.LimitFontEnumeration ? sites.Where(e=>e.Value.AllowFontEnumeration).Select(e=>e.Key).ToArray() : null
            };
            code.Append(";").Append(Resource("fingerprint.js")).Append("(").Append(JsonSerializer.Serialize(exceptions)).Append(");");
        }
        string[] blocked = sites.Where(pair=>pair.Value.DisablePiP).Select(pair=>pair.Key).ToArray();
        if (blocked.Length>0 || data.FloatOnScroll)
            code.Append(";").Append(Resource("video.js")).Append("(").Append(JsonSerializer.Serialize(blocked))
                .Append(".includes(location.hostname),").Append(JsonSerializer.Serialize(data.FloatOnScroll)).Append(");");
        return code.ToString();
    }
    async void UpdateRules(bool reloadPage = true)
    {
        Program.Dirty = true;
        var original = web;
        var updates = new List<Task>();
        foreach (var b in Program.Open.ToArray())
            foreach (var (p, l) in b.live.ToArray())
                if (l.Core is { } c) updates.Add(b.InstallStyles(p, c));
        try { await Task.WhenAll(updates); }
        catch (Exception error)
        {
            if (!IsDisposed) MessageBox.Show(this,"Some tabs could not update their rules. Reopen them.\n"+error.Message,"Site Information");
            return;
        }
        if (reloadPage && !IsDisposed && web == original) original?.Reload();
    }
    bool scanningTabs;

    bool CanSleep(Page p, Live l) =>
        live.GetValueOrDefault(p) == l && !panes.Contains(p) && !l.Suspended && !l.Suspending &&
        !l.Loading && l.Downloads == 0 && l.Resumable.Count == 0 && l.Core is { IsDocumentPlayingAudio: false } &&
        !live.Values.Any(child => child.Opener == p);

    async Task<bool> SuspendTab(Page p, Live l)
    {
        try
        {
            if (!CanSleep(p, l) || l.Core is not { } core) return false;
            l.Suspending = true;
            try
            {
                if (!await core.TrySuspendAsync() || l.View.IsDisposed) return false;
                if (panes.Contains(p) || l.Loading || l.Downloads > 0 || l.Resumable.Count>0 || core.IsDocumentPlayingAudio ||
                    live.Values.Any(child => child.Opener == p))
                {
                    core.Resume();
                    return false;
                }
                return l.Suspended = true;
            }
            finally { l.Suspending = false; }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException) { return false; }
    }

    async void Sleep() => await SleepEligible(MemoryMiB);

    async Task SleepEligible(Func<long> memory)
    {
        if (scanningTabs || IsDisposed) return;
        scanningTabs = true;
        try
        {
            bool pressure = data.RamMiB > 0 && memory() > data.RamMiB;
            if (!pressure && data.SleepMinutes <= 0) return;
            foreach (var (p, l) in live.OrderBy(pair => pair.Value.Last).ToArray())
            {
                if (IsDisposed) break;
                bool expired = data.SleepMinutes > 0 && (DateTime.UtcNow - l.Last).TotalMinutes >= data.SleepMinutes;
                if (!expired && !pressure) continue;
                if (p.Pinned || panes.Contains(p) || l.Suspended || live.GetValueOrDefault(p) != l || Rules(p).Awake) continue;
                if (await SuspendTab(p, l) && pressure)
                {
                    // Allow the renderer to trim its working set before deciding on another tab.
                    await Task.Delay(250);
                    pressure = !IsDisposed && data.RamMiB > 0 && memory() > data.RamMiB;
                }
            }
        }
        finally { scanningTabs = false; }
    }
    async void Reader()
    {
        if (web is not { } c || active is not { } l) return;
        if (l.Reading) { c.Reload(); return; }
        l.Reading = await c.ExecuteScriptAsync(Resource("reader.js")) == "\"read\"";
        if (!l.Reading) MessageBox.Show("Nenhum artigo encontrado.");
    }
}
