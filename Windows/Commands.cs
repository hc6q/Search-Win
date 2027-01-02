using System.Diagnostics;
using System.Text.Json;
using System.Net.Http;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;

namespace Search;

partial class Browser
{
    static readonly HttpClient http = new(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
    { Timeout = TimeSpan.FromSeconds(4), MaxResponseContentBufferSize = 64000 };
    int query;
    readonly FrequentSites frequent = new();
    SiteCompletion? completion;
    bool insertingCompletion;

    void CompleteSite()
    {
        if (!input.Focused || input.SelectionLength != 0 || input.SelectionStart != input.TextLength) return;
        string prefix = input.Text;
        if (prefix.ToLowerInvariant() is "settings" or "downloads" or "history" or "bookmarks" or "favoritos") return;
        completion = frequent.Match(prefix, library, current.Private);
        if (completion == null) return;
        ++query;
        insertingCompletion = true;
        try
        {
            input.SelectedText = completion.Display[prefix.Length..];
            input.Select(prefix.Length, input.TextLength - prefix.Length);
        }
        finally { insertingCompletion = false; }
    }
    void ToggleTabPosition()
    {
        session.Side = !session.Side; session.Folded = false; LayoutFrame(); Changed();
    }
    void FocusToolbar() => EditAddress(data.Toolbar);
    void FocusAddress() => EditAddress(false);
    bool restoringAddress;
    void RestoreAddress(string text)
    {
        // Do not submit restored words to the suggestions service. Invalidate
        // pending results even when the two tabs happen to contain equal text.
        ++query;
        completion=null;
        matches.Hide();
        restoringAddress=true;
        try
        {
            var other=editingTop ? central : upper;
            other.Clear();
            other.ClearUndo();
            input.Text=text;
            input.ClearUndo();
        }
        finally { restoringAddress=false; }
    }
    void ConsumeAddress()
    {
        current.AddressDraft=null;
        DismissAddress();
    }
    void EditAddress(bool top)
    {
        if (full) FullScreen();
        if (top != editingTop || !editing)
        {
            editingTop=top;
            RestoreAddress(current.AddressDraft ?? current.Url);
        }
        editing = true;
        PositionAddress();
        input.Focus();
        input.SelectAll();
    }
    async void Suggest()
    {
        int token = ++query;
        string s = input.Text.Trim();
        matches.Items.Clear();
        matches.Hide();
        if (s.Length == 0 || s == current.Url) return;
        if (library.SearchSite(s) is string target)
        {
            matches.Items.Add(new Link(Address.Host(target), target));
            PlaceSuggestions(); return;
        }
        if(s.StartsWith("move",StringComparison.OrdinalIgnoreCase) || s.StartsWith("group",StringComparison.OrdinalIgnoreCase) || s.StartsWith("remove",StringComparison.OrdinalIgnoreCase))
        {
            var words=s.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            foreach(var option in GroupChoices(current).Where(x=>words.All(w=>x.Text.Contains(w,StringComparison.OrdinalIgnoreCase))))
                matches.Items.Add(option);
            if(matches.Items.Count>0){ PlaceSuggestions(); return; }
        }
        var results = AddressResult.Find(s,session,current,library);
        matches.Items.AddRange(results);
        PlaceSuggestions();
        if (current.Private || !data.Suggestions || !Address.Suggestible(s)) return;
        string? endpoint = Array.IndexOf(Address.Engines, data.Engine) switch
        {
            0 => "https://suggestqueries.google.com/complete/search?client=firefox&q=",
            1 => "https://duckduckgo.com/ac/?type=list&q=",
            2 => "https://api.bing.com/osjson.aspx?query=",
            _ => null
        };
        if (endpoint == null) return;
        try
        {
            await Task.Delay(250);
            if (token != query || !input.Focused || current.Private || !data.Suggestions) return;
            using var response = JsonDocument.Parse(await http.GetStringAsync(endpoint + Uri.EscapeDataString(s)));
            if (token != query || !input.Focused || current.Private || !data.Suggestions) return;
            foreach (var item in response.RootElement[1].EnumerateArray().Take(5))
                if (item.GetString() is string term) matches.Items.Add(term);
            PlaceSuggestions();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or IndexOutOfRangeException) { }
    }
    void PlaceSuggestions()
    {
        matches.Height = Math.Min(Math.Max(0,ClientSize.Height-matches.Top-Px(8)),matches.ItemHeight * Math.Min(7,matches.Items.Count));
        matches.Visible = matches.Items.Count > 0;
        matches.BringToFront();
    }
    void InputKeys(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter) Accept();
        else if (e.KeyCode == Keys.Escape) { DismissAddress(); active?.View.Focus(); }
        else if (matches.Visible && e.KeyCode is Keys.Up or Keys.Down)
            matches.SelectedIndex = Math.Clamp(matches.SelectedIndex + (e.KeyCode == Keys.Up ? -1 : 1), -1, matches.Items.Count - 1);
        else return;
        e.SuppressKeyPress = true;
    }
    void Accept()
    {
        ++query;
        var item = matches.Visible ? matches.SelectedItem : null;
        var typed=input.Text;
        var completed=completion;
        if(item==null && string.IsNullOrWhiteSpace(typed))return;
        ConsumeAddress();
        if(item is ShortcutChoice choice){choice.Run();return;}
        if (item is AddressResult result)
        {
            if (result.Tab is not {} tab) Go(result.Link.Url);
            else if (tab.Private == current.Private && session.Visible.Contains(tab)) SelectPage(tab);
            return;
        }
        if (item is Link x) { Go(x.Url); return; }
        if (item is string term) { Go(data.Engine.Replace("%s", Uri.EscapeDataString(term))); return; }
        if (!current.Private && completed is { } site && site.Display.Equals(typed, StringComparison.OrdinalIgnoreCase))
        {
            Go(site.Destination);
            return;
        }
        if (library.SearchSite(typed) is string target) { Go(target); return; }
        switch (typed.Trim().ToLowerInvariant())
        {
            case "send feedback": case "give feedback": case "enviar feedback": Feedback(); break;
            case "settings": case "configurações": Settings(); break;
            case "new tab": case "nova aba": New(); break;
            case "new private tab": case "aba privada": New("", true); break;
            case "bookmarks": case "favoritos": Bookmarks(); break;
            case "downloads": Downloads(); break;
            case "history": case "histórico": History(); break;
            case "new space": case "novo espaço": NewSpace(); break;
            default: Go(typed); break;
        }
    }

    readonly Dictionary<Keys, (string name, Action action)> commands = [];
    void BindKeys()
    {
        commands.Clear();
        const Keys C = Keys.Control, S = C | Keys.Shift, A = C | Keys.Alt;
        void Bind(Keys key, string name, Action action)
        {
            if (data.Shortcuts.TryGetValue(name, out string? custom) && Enum.TryParse<Keys>(custom, out var k)) key = k;
            commands[key] = (name, action);
        }
        Bind(C | Keys.N, "Nova janela", () => Program.Window());
        Bind(C | Keys.T, "Nova aba", () => New());
        Bind(S | Keys.N, "Nova aba privada", () => New("", true));
        Bind(C | Keys.W, "Fechar aba", () => ClosePage(current));
        Bind(S | Keys.W, "Fechar janela", Close);
        Bind(S | Keys.T, "Reabrir aba", () => { if (closed.TryPop(out var p)) { session.Tabs.Add(p); SelectPage(p); } });
        Bind(C | Keys.L, "Endereço", FocusToolbar);
        Bind(C | Keys.K, "Localizar aba", SearchTabs);
        Bind(S | Keys.E, "Extensions", StartExtensionWalk);
        Bind(C | Keys.D, "Duplicar aba", () => New(current.Url, current.Private));
        Bind(A | Keys.S, "Icons Only", ToggleIcons);
        Bind(C | Keys.Tab, "Próxima aba", () => Cycle(1));
        Bind(S | Keys.Tab, "Aba anterior", () => Cycle(-1));
        Bind(S | Keys.S, "Alternar posição das abas", ToggleTabPosition);
        Bind(C | Keys.S, "Ocultar ou mostrar abas", () => { session.Folded = !session.Folded; LayoutFrame(); Changed(); });
        Bind(A | Keys.N, "Dividir ou separar", () => { if (panes.Count == 1) Split(); else { companion = null; panes.Clear(); SelectPage(current); } });
        Bind(A | Keys.Left, "Painel anterior", () => MovePane(-1));
        Bind(A | Keys.Right, "Próximo painel", () => MovePane(1));
        Bind(Keys.Alt | Keys.Left, "Voltar", () => web?.GoBack());
        Bind(Keys.Alt | Keys.Right, "Avançar", () => web?.GoForward());
        Bind(C | Keys.R, "Recarregar", () => { if(!RetryInitialization(current)) web?.Reload(); });
        Bind(A | Keys.R, "Recarregar sem cache", () => web?.CallDevToolsProtocolMethodAsync("Page.reload", "{\"ignoreCache\":true}"));
        Bind(S | Keys.C, "Copiar endereço", () => Copy(current.Url));
        Bind(S | Keys.V, "Colar e abrir", () => Go(Clipboard.GetText()));
        Bind(S | Keys.B, "Adicionar favorito", Bookmark);
        Bind(C | Keys.B, "Favoritos", Bookmarks);
        Bind(C | Keys.Y, "Histórico", History);
        Bind(S | Keys.J, "Downloads", Downloads);
        Bind(S | Keys.R, "Leitura", Reader);
        Bind(S | Keys.H, "Ocultar elemento", () => StartPicker(false));
        Bind(S | Keys.U, "Elementos ocultos", Hidden);
        Bind(S | Keys.P, "Vídeo flutuante", () => { if (web!=null && !Rules(current).DisablePiP) _=web.ExecuteScriptAsync("""
          (async()=>{const v=[...document.querySelectorAll('video')].find(v=>!v.paused)||document.querySelector('video');
          if(document.pictureInPictureElement)await document.exitPictureInPicture();
          else if(v) await v.requestPictureInPicture()})()
          """); });
        Bind(C | Keys.P, "Imprimir", () => web?.ShowPrintUI());
        Bind(C | Keys.O, "Abrir arquivo", OpenFile);
        Bind(C | Keys.Oemcomma, "Configurações", Settings);
        Bind(Keys.F11, "Tela cheia", FullScreen);
        Bind(Keys.F12, "Ferramentas de desenvolvedor", () => web?.OpenDevToolsWindow());
        Bind(C | Keys.Oemplus, "Ampliar", () => Zoom(.1));
        Bind(C | Keys.OemMinus, "Reduzir", () => Zoom(-.1));
        Bind(C | Keys.D0, "Zoom padrão", () => Zoom(0));
        Bind(C | Keys.F, "Buscar na página", Find);
        Bind(Keys.F3, "Resultado seguinte", () => web?.Find.FindNext());
        Bind(Keys.Shift | Keys.F3, "Resultado anterior", () => web?.Find.FindPrevious());
    }
    void Zoom(double change)
    {
        var page = current;
        if (active is not { } l) return;
        l.View.ZoomFactor = change == 0 ? 1 : Math.Clamp(l.View.ZoomFactor + change, .25, 5);
        // Programmatic changes do not always raise ZoomFactorChanged.
        page.Zoom = l.View.ZoomFactor;
        Program.Dirty = true;
    }
    async void Find()
    {
        if (web is not { } c) return;
        c.Find.Stop();
        if (Ask("Buscar na página · F3 para avançar") is { Length: > 0 } s)
        { var opt = c.Environment.CreateFindOptions(); opt.FindTerm = s; await c.Find.StartAsync(opt); }
    }
    bool Command(Keys key, out Action action)
    {
        action = () => { };
        if (current == null) return false;
        if (key==Keys.Escape && fullscreenDocument is {} owner)
        {
            action=()=> { if (fullscreenDocument==owner) LeaveDocumentFullscreen(); };
            return true;
        }
        if((key==(Keys.Control|Keys.B) || key==(Keys.Control|Keys.Y) ||
            key==(Keys.Control|Keys.Shift|Keys.V)) &&
            (ActiveControl is TextBoxBase || active is {EditorFocused:true} editor && editor.View.ContainsFocus))
            return false;
        if(key==(Keys.Control|Keys.Z) && undoGroup!=null && !input.Focused && !central.Focused && own==null && active?.View.ContainsFocus!=true)
        { action=UndoGroup;return true; }
        if (commands.TryGetValue(key, out var entry)) { action = entry.action; return true; }
        int digit = (int)(key & Keys.KeyCode) - (int)Keys.D1;
        if (digit is >= 0 and < 9)
        {
            if (!current.Private && key == ExtensionChord(digit+1) &&
                library.ExtensionShortcuts.FirstOrDefault(p=>p.Value==digit+1).Key is {} extensionId)
            {
                var tab = current;
                action = () => ExtensionTask(()=>OpenShortcut(tab,extensionId));
                return true;
            }
            if ((key & Keys.Modifiers) == Keys.Control && session.Visible.ElementAtOrDefault(digit) is Page p) { action = () => SelectPage(p); return true; }
            if ((key & Keys.Modifiers) == Keys.Alt && SpaceNames().ElementAtOrDefault(digit) is string name) { action = () => Switch(name, session.Profile); return true; }
        }
        return false;
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F) && own != null) { ownSearch?.Focus(); ownSearch?.SelectAll(); return true; }
        if (!Command(keyData, out var action)) return base.ProcessCmdKey(ref msg, keyData);
        action(); return true;
    }
    void Cycle(int delta)
    {
        var pages = session.Visible;
        if (pages.Count < 2) return;
        SelectPage(pages[(pages.IndexOf(current) + delta + pages.Count) % pages.Count], pages);
    }
    void MovePane(int d) => SelectPage(panes[(panes.IndexOf(current) + d + panes.Count) % panes.Count]);
    static void Copy(string text) { if (text.Length > 0) Clipboard.SetText(text); }
    WindowPlacement beforeFullScreen;
    bool fitting;
    // WM_GETMINMAXINFO expects a monitor-relative maximize position.
    static Rectangle MaxArea(Screen screen, bool entire)
    {
        var area = entire ? screen.Bounds : screen.WorkingArea;
        area.Offset(-screen.Bounds.X,-screen.Bounds.Y);
        return area;
    }
    void FitFullScreen()
    {
        if (!full || fitting || !IsHandleCreated || WindowState==FormWindowState.Minimized) return;
        fitting=true;
        BeginInvoke(() => {
            try
            {
                if (IsDisposed || !full || WindowState!=FormWindowState.Maximized) return;
                var screen=Screen.FromControl(this);
                var target=MaxArea(screen,true);
                if (MaximizedBounds==target && Bounds==screen.Bounds) return;
                WindowState=FormWindowState.Normal;
                MaximizedBounds=target;
                Bounds=screen.Bounds;
                WindowState=FormWindowState.Maximized;
                LayoutFrame();
            }
            finally { fitting=false; }
        });
    }
    CoreWebView2? fullscreenDocument;
    bool fullscreenBeforeDocument;

    void DocumentFullscreenChanged(Page page, CoreWebView2 core)
    {
        if (!core.ContainsFullScreenElement)
        {
            if (fullscreenDocument==core) LeaveDocumentFullscreen(false);
            return;
        }
        if (page!=current || web!=core)
        {
            _ = ExitDocument(core);
            return;
        }
        if (fullscreenDocument==core) return;
        fullscreenBeforeDocument=full;
        fullscreenDocument=core;
        if (!full) ToggleWindowFullscreen();
    }

    static async Task ExitDocument(CoreWebView2 core)
    {
        try { await core.ExecuteScriptAsync("if(document.fullscreenElement) document.exitFullscreen().catch(()=>{});"); }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        { /* The outgoing WebView may have already closed. */ }
    }

    void LeaveDocumentFullscreen(bool requestExit=true)
    {
        if (fullscreenDocument is not {} core) return;
        fullscreenDocument=null;
        if (requestExit) _ = ExitDocument(core);
        if (!fullscreenBeforeDocument && full) ToggleWindowFullscreen();
    }

    void FullScreen()
    {
        bool wasFull=full;
        LeaveDocumentFullscreen();
        if (wasFull==full) ToggleWindowFullscreen();
    }

    void ToggleWindowFullscreen()
    {
        var screen = Screen.FromControl(this);
        if (!full)
        {
            previous = WindowState;
            var normal = previous==FormWindowState.Normal ? Bounds : RestoreBounds;
            beforeFullScreen = new(normal,screen.WorkingArea,DeviceDpi);
        }
        full = !full;
        var target = MaxArea(screen,full);
        if (WindowState==FormWindowState.Maximized && (!full || MaximizedBounds!=target))
            WindowState=FormWindowState.Normal;
        MaximizedBounds=target;
        if (!full)
        {
            var normal = beforeFullScreen.Restore(screen.WorkingArea,DeviceDpi,MinimumSize);
            if (normal.Width>0 && normal.Height>0 && Bounds!=normal) Bounds=normal;
        }
        WindowState=full ? FormWindowState.Maximized : previous;
        RoundWindow();
        LayoutFrame();
        if (own is SettingsHost settings)
        {
            settings.PerformLayout();
            settings.Invalidate(true);
            settings.Update();
        }
    }
    void OpenFile()
    {
        using var dlg = new OpenFileDialog();
        if (dlg.ShowDialog(this) == DialogResult.OK && !new Uri(dlg.FileName).IsUnc) Navigate(new Uri(dlg.FileName).AbsoluteUri);
    }
    void TabMenu(Page p)
    {
        var menu = Popup();
        PopulateTabMenu(menu, p);
        menu.Show(Cursor.Position);
    }
    IEnumerable<string> PinFolders() => session.Visible.Where(t => t.Pinned && t.Group != "").Select(t => t.Group).Distinct();
    void PinFolder(Page p)
    {
        if (Ask("New Folder", p.Group)?.Trim() is not { Length: > 0 } name) return;
        if (!p.Pinned) p.Home = p.Url;
        p.PinRow = p.Pinned = true; p.Group = name; Changed();
    }
    void PopulateTabMenu(ToolStrip menu, Page p)
    {
        void Item(string title, Action action, bool enabled = true) => Entry(menu, title, () =>
        {
            if (!session.Tabs.Contains(p)) return;
            action(); Changed();
        }, enabled: enabled);
        bool page = p.Url != "";
        if (!p.Pinned)
        {
            if (p.Group != "") Item(FoldedGroup(p) ? "Unfold Group" : "Fold Group", () => ToggleGroup(p));
            var group = Branch(menu, "Move to Group");
            Entry(group, "New Group…", () => { if (Ask("New Group", p.Group) is { Length: > 0 } name) { MoveGroup(p,name); } });
            foreach (string g in session.Visible.Where(t=>!t.Pinned && t.Private==p.Private).Select(t => t.Group).Where(g => g != "").Distinct())
                Entry(group, g, () => { MoveGroup(p,g); }, check: p.Group == g);
            if (p.Group != "") { Rule(group); Entry(group, "Remove from Group", () => MoveGroup(p,"")); }
            if (!p.Private)
            {
                Item("Pin Tab", () => { p.Pinned = true; p.PinRow = false; p.Home = p.Url; }, page);
                Item("Pin Tab as Row", () => { p.Pinned = p.PinRow = true; p.Home = p.Url; }, page);
            }
        }
        else
        {
            if(IsFolderPin(p))Item(FoldedGroup(p)?"Unfold Folder":"Fold Folder",()=>ToggleGroup(p));
            if (p.Home != "" && p.Home != p.Url) Item("Back to Pinned Page", () => { SelectPage(p); Navigate(p.Home); });
            Item("Replace Pinned Page with Current URL", () => p.Home = p.Url, p.Home != p.Url);
            Item(p.PinRow ? "Show Pin as Square" : "Show Pin as Row", () => p.PinRow = !p.PinRow);
            Item("Change Letter…", () =>
            {
                if (Ask("Change Letter", p.PinLetter) is string letter)
                    p.PinLetter = System.Globalization.StringInfo.GetNextTextElement(letter.Trim());
            });
            var folders = Branch(menu, "Move to Folder");
            Entry(folders, "New Folder…", () => PinFolder(p));
            foreach (var folder in PinFolders()) Entry(folders, folder, () => { p.Group = folder; p.PinRow = true; Changed(); }, check: p.Group == folder);
            if (p.Group != "") Entry(folders, "Remove from Folder", () => { p.Group = ""; Changed(); });
            Item("Unpin", () => { p.Pinned = p.PinRow = false; p.Home = ""; p.PinLetter = ""; });
        }
        var move = Branch(menu, "Move to Space");
        void MovePage(string name) { p.Space = name; panes.Clear(); SelectPage(p); }
        foreach (string name in SpaceNames().Where(n => n != p.Space)) Entry(move, name, () => MovePage(name));
        Rule(move);
        Entry(move, "New Space…", () => { if (Ask("New Space") is { Length: > 0 } name) MovePage(name); });
        if (panes.Contains(p) && panes.Count > 1)
        {
            Item("Swap Pages", () => { int i = panes.IndexOf(p), j = (i + 1) % panes.Count; (panes[i], panes[j]) = (panes[j], panes[i]); Arrange(); });
            if (panes.Count > 2) Item("Remove from Split View", () => { panes.Remove(p); SelectPage(panes[0]); });
            Item("Separate Split Tabs", () => { companion = null; panes.Clear(); SelectPage(p); });
        }
        else Item(panes.Count > 1 ? "Add to Split View" : "Open in Split View", () => Split(p == current ? null : p), panes.Count < 4);
        if (!p.Private && !p.Pinned) Item("Move to New Window", () =>
        {
            Program.Window(new Session { Tabs = [p.Copy()], Profile = p.Profile, Space = p.Space, Side = session.Side, SideIcons = session.SideIcons, RightSide = session.RightSide, SideWidth = session.SideWidth });
            ClosePage(p, false);
        }, page && (live.GetValueOrDefault(p)?.Downloads ?? 0) == 0);
        Rule(menu);
        Item("Rename…", () => p.Alias = Ask("Rename", p.Label) ?? p.Alias);
        Item("Open in Small Window", () =>
        {
            Program.Window(new Session { Tabs = [new Page { Url = p.Url, Profile = p.Profile, Space = p.Space, Private = p.Private }], Profile = p.Profile, Space = p.Space, Side = true, SideIcons = true });
            var small = Program.Open.Last();
            small.ClientSize = new Size(small.Px(680), small.Px(490));
        }, Address.Web(p.Url));
        Item("Duplicate", () => New(p.Url, p.Private), page);
        Item("Bookmark This Tab", () => { SelectPage(p); Bookmark(); }, Address.Web(p.Url));
        Item("Site Information…", () => { SelectPage(p); SiteMenu(); }, live.GetValueOrDefault(p)?.Core != null && p.Host != "");
        Item("Copy Address", () => Copy(p.Url), page);
        Item("Copy as Markdown Link", () => Copy("[" + p.Label.Replace("]", "\\]") + "](" + p.Url.Replace(")", "%29") + ")"), page);
        Item("Copy Clean Link", () => Copy(Address.Clean(p.Url)), page);
        Item(p.Muted ? "Unmute Tab" : "Mute Tab", () => ToggleTabAudio(p));
        if (live.TryGetValue(p, out var l) && l.Core is { } c)
        {
            Item("Put to Sleep", async () => await SuspendTab(p, l), CanSleep(p, l));
        }
        Rule(menu);
        if (!p.Private && !p.Draft && Address.Web(p.Url)) Item("Archive Tab", () => Archive(p), (live.GetValueOrDefault(p)?.Downloads ?? 0) == 0);
        Item("Close Tab", () => ClosePage(p));
        var order = session.Visible;
        int at = order.IndexOf(p);
        void CloseRange(string label, IEnumerable<Page> range)
        {
            Page[] targets = range.Where(t => t != p && !t.Pinned).ToArray();
            Item(label, () => { SelectPage(p); foreach (var t in targets) ClosePage(t); }, targets.Length > 0);
        }
        CloseRange("Close Other Tabs", order);
        CloseRange(session.Side ? "Close Tabs Above" : "Close Tabs to the Left", order.Take(at));
        CloseRange(session.Side ? "Close Tabs Below" : "Close Tabs to the Right", order.Skip(at + 1));
        CommandItem(menu, "Reopen Closed Tab", "Reabrir aba", closed.Count > 0);
    }
    IEnumerable<string> SpaceNames() => library.OrderedSpaces(session);
    void NewSpace() { if (Ask("New Space") is { Length: > 0 } s) Switch(s, session.Profile); }
    void Spaces() { var m = Popup(); PopulateSpaces(m); m.Show(Cursor.Position); }
    void PopulateSpaces(ToolStrip m)
    {
        int index = 0;
        foreach (var name in SpaceNames())
        {
            var item = Entry(m, name, () => Switch(name, session.Profile), index < 9 ? $"Alt+{index+1}" : "", check: name == session.Space);
            item.Tag = library.SpaceLooks.GetValueOrDefault(name);
            index++;
        }
        Rule(m);
        Entry(m, "Edit Space…", EditSpace).Tag = "paintbrush";
        Entry(m, "New Space…", NewSpace);
        if(index>1)
        {
            var remove=Branch(m,"Delete Space…");
            foreach(var name in SpaceNames())Entry(remove,name,()=>DeleteSpace(name));
        }
        Entry(m, "Export Space…", ExportSpace);
        Entry(m, "Import Space…", ImportSpace);
        Rule(m);
        foreach (var name in data.Profiles.Keys) Entry(m, name, () => Switch(session.Tabs.FirstOrDefault(t => t.Profile == name)?.Space ?? "Principal", name), check: name == session.Profile);
        Entry(m, "New Profile…", () =>
        {
            if (Ask("Profile · letters, numbers, _ or -") is not string name || !Regex.IsMatch(name, "^[a-zA-Z0-9_-]{1,48}$") ||
               data.Profiles.Keys.Contains(name, StringComparer.OrdinalIgnoreCase)) return;
            data.Profiles.Add(name, new()); Switch("Principal", name);
        });
    }
}
