using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;
using System.Diagnostics;

namespace Search;

static class Program
{
#if SMOKE
    public static readonly string Root = Guid.TryParseExact(Environment.GetEnvironmentVariable("SEARCH_RECOVERY_TEST"),"N",out var testId)
        ? Path.Combine(Path.GetTempPath(),"SearchTest-"+testId.ToString("N"))
        : Directory.CreateTempSubdirectory("SearchTest").FullName;
#elif LAB
    public static readonly string Root = Directory.CreateTempSubdirectory("SearchTest").FullName;
#else
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SearchWin");
#endif
    static readonly string FileName = Path.Combine(Root, "session.json");
    public static State Data = new();
    public static bool MotionEnabled => !Data.ReduceAnimations && SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast;
    public static readonly List<Browser> Open = [];
    public static Lazy<Task<CoreWebView2Environment>> Engine { get; private set; } = CreateEngine();
    static Lazy<Task<CoreWebView2Environment>> CreateEngine() => new(async () => await
        CoreWebView2Environment.CreateAsync(null, Path.Combine(Root, "Web"), new CoreWebView2EnvironmentOptions { AreBrowserExtensionsEnabled = true }));
    public static void ResetAbortedEngine(Lazy<Task<CoreWebView2Environment>> source)
    {
        if(Engine==source && source.IsValueCreated && (source.Value.IsCanceled || source.Value.IsFaulted))
            Engine=CreateEngine();
    }
    public static bool Dirty;
    static Browser? lastActive;
    static List<Session> SnapshotWindows() => Open.OrderBy(b=>b==lastActive).Select(b=>b.Snapshot()).ToList();
    static Task pendingWrite = Task.CompletedTask;
    static bool reportedWriteError;
    public static async void AutoSave()
    {
        if (!Dirty || Open.Count == 0 || !pendingWrite.IsCompleted) return;
        try
        {
            Data.Windows = SnapshotWindows();
            pendingWrite = Data.SaveAsync(FileName);
            Dirty = false;
            await pendingWrite;
            reportedWriteError = false;
        }
        catch (Exception e)
        {
            Dirty = true;
            if (reportedWriteError || Open.Count == 0) return;
            reportedWriteError = true;
            MessageBox.Show(e.Message, "Falha ao salvar sessão");
        }
    }
    public static bool Save()
    {
        // Closing the last window must commit the newest state after any queued write.
        try { pendingWrite.GetAwaiter().GetResult(); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); } // Retry with the latest snapshot below.
        Data.Windows = SnapshotWindows();
        try { Data.Save(FileName); Dirty = false; return true; }
        catch (Exception e) { Dirty = true; MessageBox.Show(e.Message, "Falha ao salvar sessão"); return false; }
    }
    public static void Window(Session? saved = null)
    {
        var b = new Browser(saved ?? new());
        Open.Add(b);
        b.Activated += (_,_)=>{ lastActive=b; Dirty=true; };
        b.FormClosed += (_,_)=>{ if(lastActive==b)lastActive=null; };
        b.FormClosing += (_, e) =>
        {
            if (e.Cancel) return;
            if (!Updates.Restarting && (Open.Count==1 || e.CloseReason==CloseReason.ApplicationExitCall)) Save();
        };
        b.FormClosed += (_,_) =>
        {
            bool first = Open[0] == b;
            Open.Remove(b);
            if (first && Open.Count > 0)
            {
                b.Unbind();
                Open[0].ActivateHotKey();
            }
            Dirty = true;
        };
        b.FormClosed += (_, _) => { if (Open.Count == 0) Application.ExitThread(); };
        try { b.Show(); }
        catch
        {
            Open.Remove(b);
            b.Dispose();
            throw;
        }
    }

    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Typography.Load();
        Directory.CreateDirectory(Root);
        using var mutex = new Mutex(true, @"Local\hc6q.SearchWin", out var acquired);
        if (!acquired) { Desktop.Send(args.FirstOrDefault()); return; }
        try { Data = State.Load(FileName); }
        catch (Exception e) { MessageBox.Show(e.Message + "\n" + FileName, "Sessão inválida"); return; }
#if SMOKE
        CpuBudget.Apply(80);
        CpuBudget.Apply(0);
#endif
        try { CpuBudget.Apply(Data.CpuPercent); }
        catch (Exception error)
        {
            Data.CpuPercent = 0;
            Dirty = true;
            MessageBox.Show("Windows could not enable the CPU cap. " + error.Message,"Resource controls");
        }
        Application.ThreadException += (_, e) => MessageBox.Show(e.Exception.Message, "Search");
        foreach (var s in Data.Windows.ToArray()) Window(s);
        if (Open.Count == 0) Window();
        if (args.FirstOrDefault() is string url && Address.Web(url)) Open[0].BeginInvoke(() => Open[0].OpenLink(url));
        _ = Desktop.Listen();
        using var feedTimer = new System.Windows.Forms.Timer(); Browser.ScheduleFeeds(feedTimer);
        using var tick = new System.Windows.Forms.Timer { Interval = 2500 };
        tick.Tick += (_, _) => AutoSave();
        tick.Start();
#if SMOKE
        Open[0].BeginInvoke(async () => {
            try
            {
                if (Environment.GetEnvironmentVariable("SEARCH_RECOVERY_TEST")!=null)
                    await Open[0].RecoverySmoke(args.Single());
                else if(args is ["contrast-test"]) { await Open[0].ContrastSmoke(); Open[0].Close(); }
                else { await Open[0].Smoke(); Open[0].Close(); }
            }
            catch (Exception ex) { File.WriteAllText("failure.log",ex.ToString()); Environment.Exit(1); }
        });
#endif
#if LAB
        Open[0].BeginInvoke(async () => { await Open[0].Lab(args[0]); Environment.Exit(0); });
#endif
#if !SMOKE && !LAB
        Updates.Start();
#endif
        Application.Run();
        mutex.Dispose();
        Updates.Finish();
    }
}

sealed class Live
{
    public required WebView2 View;
    public ConnectionPage? Failure;
    public string? PendingGet;
    public int Attempts;
    public Page? Opener;
    public Bitmap? Favicon;
    public DateTime Last = DateTime.UtcNow;
    public ulong Navigation;
    public bool StartAborted, EditorFocused;
    public bool Audible, CanBack, CanForward, Suspending, Suspended, Loading, Reading, Preview, StartingPreview;
    public Library Temporary = new();
    public string? ReplacementScript;
    public byte[]? InstalledRules;
    public readonly SemaphoreSlim ScriptLock = new(1,1);
    public readonly SemaphoreSlim LimitLock = new(1,1);
    public int CpuRate = 1, NetworkKbps;
    public readonly HashSet<CoreWebView2DownloadOperation> Transfers = [];
    public readonly HashSet<CoreWebView2DownloadOperation> Resumable = [];
    public int Downloads => Transfers.Count;
    public CoreWebView2? Core => View.IsDisposed ? null : View.CoreWebView2;
}

partial class Browser : Form
{
    readonly Session session;
    readonly Dictionary<Page, Live> live = [];
    readonly Stack<Page> closed = [];
    readonly List<Page> panes = [];
    readonly TabStrip tabs = new();
    readonly BufferedPanel stage = new();
    readonly PromptBox central = new(), upper = new();
    bool editingTop;
    PromptBox input => editingTop ? upper : central;
    readonly ListBox matches = new() { IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle };

    readonly ToolTip tip = new();
    readonly System.Windows.Forms.Timer sleep = new() { Interval = 30000 };
    readonly List<Panel> dividers = [];
    readonly List<double> cuts = [];
    Page current = null!;
    State data => Program.Data;
    Library library => data.Profiles[session.Profile];
    Live? active => live.GetValueOrDefault(current);
    CoreWebView2? web => active?.Core;
    bool full;
    FormWindowState previous;
    Color ink, paper, selected;
    int Px(int n) => (int)Math.Round(n * DeviceDpi / 96d);
    public bool Downloading => live.Values.Any(l => l.Downloads > 0);
    public Session Snapshot() => session.Snapshot(current, panes, cuts);

    Button Btn(string label, Action action, string hint = "")
    {
        var b = new Button
        {
            Text = label,
            FlatStyle = FlatStyle.Flat,
            TabStop = false,
            ForeColor = ink,
            BackColor = paper,
            Margin = new Padding(1),
            UseMnemonic = false,
            AutoEllipsis = true
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = selected;
        b.Click += (_, _) => action();
        if (hint != "") tip.SetToolTip(b, hint);
        return b;
    }

    public Browser(Session s)
    {
        session = s;
#if SMOKE
        if(Environment.GetEnvironmentVariable("SEARCH_RECOVERY_TEST")!=null &&
           Environment.GetCommandLineArgs().LastOrDefault() is "upgrade" or "upgrade-manual" or "upgrade-close")
            ArmUpgradeTest(Environment.GetCommandLineArgs().Last()!="upgrade");
#endif
        Font = Typography.UI(9.75f);
        MinimumSize = new Size(660, 420);
        ClientSize = new Size(1180, 780);
        Text = "Search";
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        Controls.AddRange(corners);
        SetFrame();
        SetupToolbar(); SetupHome(); InstallWash();
        FormClosed += (_, _) => extensionController?.Close();
        InstallCompact();
        InstallStoreButton();
        foreach (var field in new[] { central, upper })
        {
            EditMenu(field);
            field.Enter += (_, _) =>
            {
                if (field == central && editingTop) FocusAddress();
                field.SelectAll();
            };
            field.MouseClick += (_, _) => { if (field.SelectionLength == 0 && field.Text == current.Url) field.SelectAll(); };
            field.CharacterEntered += CompleteSite;
            field.TextChanged += (_, _) =>
            {
                if (field != input || restoringAddress || insertingCompletion) return;
                completion = null;
                if (!field.Focused || current==null) return;
                current.AddressDraft=field.TextLength==0 || field.Text==current.Url ? null : field.Text;
                Suggest();
            };
            field.KeyDown += InputKeys;
            field.Leave += (_, _) => BeginInvoke(() => { if (!matches.Focused && !input.Focused) DismissAddress(); });
        }
        matches.Leave += (_, _) => BeginInvoke(() => { if (!input.Focused && !matches.Focused) DismissAddress(); });
        matches.MouseClick += (_, _) => Accept();
        matches.Hide();
        tabs.Folded = FoldedGroup;
        tabs.Details = HeapSize;
        Deactivate += (_,_)=>StopWalk();
        tabs.Choose += (p, button) =>
        {
            if (p is PinHeader header)
            {
                if (button == MouseButtons.Right) FolderMenu(header);
                else if (button == MouseButtons.Left) ToggleGroup(header);
                return;
            }
            if (button == MouseButtons.Middle) ClosePage(p);
            else if (button == MouseButtons.Right) TabMenu(p);
            else if (FoldedGroup(p)) ToggleGroup(p);
            else if (p == current) FocusAddress();
            else SelectPage(p);
        };
        tabs.Divide += p => Split(p);
        tabs.InsertBeforeFolder += (from,header) =>
        {
            if (from.Private || !from.Pinned || !from.PinRow) return;
            var first=header.Members.FirstOrDefault(member=>member!=from);
            int original=session.Tabs.IndexOf(from);
            if (first==null || original<0 || !session.Tabs.Contains(first)) return;
            var group=from.Group;
            session.Tabs.RemoveAt(original);
            session.Tabs.Insert(session.Tabs.IndexOf(first),from);
            from.Group="";
            undoGroup=()=>{
                if(!session.Tabs.Remove(from))return;
                from.Group=group;
                session.Tabs.Insert(Math.Min(original,session.Tabs.Count),from);
                Changed();
            };
            Changed();
        };
        tabs.Reorder += (from, to) =>
        {
            if (from is PinHeader folder)
            {
                var target = to is PinHeader row ? row.Members[0] : to;
                if (session.MovePinFolder(GroupId(folder),target) is { } undo)
                {
                    undoGroup = () => { undo(); Changed(); };
                    Changed();
                }
                return;
            }
            if(from.Private && to.Pinned)return;
            bool intoFolder = to is PinHeader;
            if (to is PinHeader header) to = header.Members[0];
            int destination = session.Tabs.IndexOf(to);
            if (destination < 0 || from == to || !session.Tabs.Contains(from)) return;
            if (IsFolderPin(from) || IsFolderPin(to))
            {
                int index=session.Tabs.IndexOf(from);
                var previous=(from.Pinned,from.PinRow,from.Group);
                if (intoFolder && index < destination) destination--;
                from.Group=IsFolderPin(to)?to.Group:"";
                undoGroup=()=>{
                    if(!session.Tabs.Remove(from))return;
                    (from.Pinned,from.PinRow,from.Group)=previous;
                    session.Tabs.Insert(Math.Min(index,session.Tabs.Count),from); Changed();
                };
            }
            session.Tabs.Remove(from); from.Pinned = to.Pinned; from.PinRow = to.PinRow;
            session.Tabs.Insert(destination, from); Changed();
        };
        stage.Resize += (_, _) => Arrange();
        Resize += (_, _) => { LayoutFrame(); RoundWindow(); };
        LocationChanged += (_,_) => FitFullScreen();
        DpiChanged += (_,_) => FitFullScreen();
        Shown += (_, _) =>
        {
            Theme();
            LayoutFrame();
            ActivateHotKey();
            foreach (int i in session.SplitTabs.Distinct().Take(4))
                if (session.Tabs.ElementAtOrDefault(i) is Page t && session.Visible.Contains(t)) panes.Add(t);
            if (session.Tabs.ElementAtOrDefault(session.Selected) is Page page && session.Visible.Contains(page))
            {
                SelectPage(page);
                if (Session.ValidDividers(session.Dividers, panes.Count))
                {
                    cuts.Clear(); cuts.AddRange(session.Dividers); Arrange();
                }
                foreach (var t in panes.Where(t => t != page && t.Url != "" && Address.Internal(t.Url) == null).ToArray()) _ = ShowPage(t);
            }
            else Switch(session.Space, session.Profile);
        };
        sleep.Tick += (_, _) => { ArchiveDormant(); Sleep(); };
        sleep.Start();
        FormClosing += (_, e) =>
        {
            if (live.Values.Any(l => l.Downloads > 0)) e.Cancel = !Confirm("Downloads are still running. Close this window?");
            else if (data.ConfirmQuit && Program.Open.Count == 1 && e.CloseReason == CloseReason.UserClosing) e.Cancel = !Confirm("Quit Search?");
        };
        FormClosed += (_, _) => { foreach(var icon in restoredIcons.Values)icon.Dispose(); foreach (var item in live.Values) item.Favicon?.Dispose(); sleep.Dispose(); tip.Dispose(); stage.BackgroundImage?.Dispose(); };
        BindKeys();
    }

    public void Theme()
    {
        bool dark = data.Theme == "Escuro" || data.Theme == "Sistema" &&
            (int?)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) == 0;
        paper = dark ? Surface.Gray(28) : Color.White;
        ink = dark ? Surface.Gray(237) : Surface.Gray(23);
        selected = dark ? Surface.Gray(45) : Surface.Gray(239);
        foreach (Control c in Controls.Cast<Control>().Concat(chrome.Controls.Cast<Control>()))
        {
            c.BackColor = paper; c.ForeColor = ink;
            if (c is Button b) b.FlatAppearance.MouseOverBackColor = selected;
        }
        renderedProfile = null;
        if (favorites.Visible) BuildFavorites();
        railLine.BackColor = Surface.Gray(dark ? 51 : 232);
        central.BackColor = paper; central.ForeColor = upper.ForeColor = ink;
        upper.BackColor = upperSurface.BackColor = selected;
        ApplySpaceTint(library.SpaceLooks.GetValueOrDefault(session.Space));
        head.Inset = data.Cards;
        tabs.Cards = data.Cards;
        stage.BackgroundImage?.Dispose();
        stage.BackgroundImage = null;
        stage.BackgroundImageLayout = ImageLayout.Zoom;
        if (File.Exists(data.Wallpaper))
        {
            try { using var src = Image.FromFile(data.Wallpaper); stage.BackgroundImage = new Bitmap(src); }
            catch { data.Wallpaper = ""; }
        }
        else if (data.Wallpaper.StartsWith('#')) stage.BackColor = ColorTranslator.FromHtml(data.Wallpaper);
        foreach (var (p, l) in live) if (l.Core is { } c)
            {
                l.View.DefaultBackgroundColor = paper;
                if (l.Failure is { } error) { error.BackColor=paper; error.ForeColor=ink; error.Invalidate(true); }
                Configure(p, c);
            }
        Invalidate(true);
        if (current != null) { RefreshTabs(); if (own != null) RenderOwn(); }
    }

    void LayoutFrame()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        if (w < 1 || h < 1) return;
        bool side = session.Side;
        int column = Compact ? Px(52) : Math.Min(Px(Math.Clamp(session.SideWidth, 120, 440)), Math.Max(Px(120), w - Px(240)));
        tabs.RightColumn = side && session.RightSide;
        bool rightButtons = data.WindowButtonsRight;
        int title = side && rightButtons && !full ? Px(32) : 0;
        h -= title;
        head.HideLights = rightButtons;
        var owner = side ? (Control)this : chrome;
        if (rightLights.Parent != owner) owner.Controls.Add(rightLights);
        rightLights.BackColor = BackColor;
        rightLights.Visible = rightButtons && !full;
        rightLights.SetBounds(side ? 0 : w-Px(84),side ? 0 : Px(3),side ? w : Px(84),Px(32));
        rightLights.BringToFront();
        chrome.Size = side ? new Size(column, h) : new Size(w, Px(40));
        SetFold(session.Folded && !full);
        if (full) toolbar.Visible = false;
        layoutFold=PinsCollapsed;
        spaceHeader.Visible=HeaderVisible;
        bool showBookmarks=!layoutFold && data.BookmarksBar && (!Compact || data.BookmarksInIcons);
        favorites.Visible = showBookmarks && !full;
        if (full) { matches.Hide(); address.Hide(); stage.Bounds = ClientRectangle; PageEdges(); return; }
        int pad = data.Cards ? Px(8) : 0;
        int rail = side ? column : 0;
        int inset = side && session.RightSide ? 1 : 0;
        LayoutCompact(rail);
        grip.Visible = side && !Compact;
        if (side) grip.SetBounds(session.RightSide ? 0 : rail - Px(5), 0, Px(5), h);
        int top = side ? title : Px(40);
        bool shortcut = rightButtons && (side || data.Toolbar);
        head.SetBounds(inset, !side && shortcut ? Px(4) : 0, side ? rail - 1 : Px(shortcut ? 44 : rightButtons ? 90 : 174), Px(32) + (side && data.Cards ? Px(10) : 0));
        var toggleParent = side ? rightLights : head;
        if (tabPosition.Parent != toggleParent) toggleParent.Controls.Add(tabPosition);
        tabPosition.Visible = shortcut;
        tabPosition.SetBounds(Px(7),0,Px(32),Px(32));
        tabPosition.BackColor = BackColor;
        tabPosition.ForeColor = ink;
        tabPosition.AccessibleName = side ? "Use horizontal tabs" : "Use vertical tabs";
        if (tip.GetToolTip(tabPosition) != tabPosition.AccessibleName) tip.SetToolTip(tabPosition,tabPosition.AccessibleName);
        foot.ShowSpaces = rightButtons && !side;
        foot.Invalidate();
        foot.SetBounds(side ? inset : w - Px(rightButtons ? 152 : 68), side ? h - Px(32) : Px(3), side ? rail - 1 : Px(68), Px(32));
        if (side)
        {
            int start = Px(Compact ? rightButtons ? 128 : 202 : data.Cards ? 52 : 42);
            if (Compact)
            {
                head.SetBounds(0, 0, rail, start);
                foot.SetBounds(0, h - Px(66), rail, Px(66));
            }
            if (HeaderVisible)
            {
                spaceHeader.SetBounds(Px(10),start,rail-Px(20),Px(28));
                start+=Px(32);
            }
            tabs.SetBounds(inset, start, rail - (data.Cards ? 0 : 1), Math.Max(1, h - start - Px(Compact ? 66 : 32)));
            railLine.SetBounds(session.RightSide ? 0 : rail - 1, 0, 1, h);
        }
        else
        {
            tabs.SetBounds(head.Right, Px(3), Math.Max(1, foot.Left - head.Right), Px(36));
            railLine.SetBounds(0, top - 1, w, 1);
        }
        if (session.Folded) { rail = 0; top = title; }
        ToolbarLayout(side && !session.RightSide ? rail : pad, top, w - rail - (rail == 0 ? 2 : 1) * pad);
        if (data.Toolbar) top += Px(40);
        if (showBookmarks)
        {
            favorites.SetBounds(side && !session.RightSide ? rail : 0, top, w - (side ? rail : 0), Px(29));
            top += Px(29);
            BuildFavorites();
        }
        int left = rail > 0 && !session.RightSide ? rail : pad;
        int right = rail > 0 && session.RightSide ? rail : pad;
        if (top == 0) top = pad;
        stage.SetBounds(left, top, Math.Max(1, w - left - right), Math.Max(1, ClientSize.Height - top - pad));
        PageEdges();
        PositionAddress();
        if (current != null) RefreshTabs();
    }

    void RefreshTabs(List<Page>? cycleOrder = null)
    {
        if (IsDisposed || current == null) return;
        if(!full && layoutFold!=PinsCollapsed) { LayoutFrame(); return; }
        RefreshSpaceHeader();
        CheckPopupTab();
        Text = current.Label + " — Search" + (current.Private ? " · Privada" : "");
        if (data.BookmarksBar) BuildFavorites();
        var look = library.SpaceLooks.GetValueOrDefault(session.Space);
        if (foot.Look != look) { foot.Look = look; ApplySpaceTint(look); foot.Invalidate(); }
        var hint = "Menu    ·    " + session.Profile + " / " + session.Space;
        if (tip.GetToolTip(foot) != hint) tip.SetToolTip(foot, hint);
        var view = active;
        ToolbarState(); HomeLayout();
        var state = (view?.CanBack == true, view?.CanForward == true, view?.Loading == true);
        if ((head.CanBack, head.CanForward, head.Loading) != state)
        {
            (head.CanBack, head.CanForward, head.Loading) = state; head.Invalidate();
        }
        var visible = cycleOrder ?? session.Visible;
        if (PinsCollapsed) visible=visible.Where(p=>!p.Pinned).ToList();
        if (!Compact && !data.Cards && visible.Count == 1 && IsEmpty(current)) visible.Clear();
        var rows = DisplayGroups(visible);
        Page selection = current;
        if (current.Pinned && FoldedGroup(current) && headers.TryGetValue(GroupId(current), out var folder))
            selection = folder;
        tabs.Display(rows, selection, session.Side, Compact, cycleOrder != null);
    }

    void Changed() { Program.Dirty = true; RefreshTabs(); }
    static bool IsEmpty(Page p) => !p.Private && !p.Pinned && p.Url == "" && p.Title == "" && p.Alias == "" && p.Group == "";
    void HardwareTest() => New(new Uri(Path.Combine(AppContext.BaseDirectory, "hardware.html")).AbsoluteUri);
    public void New(string url = "", bool secret = false)
    {
        var p = new Page { Url = url, Draft = current != null && current.Draft && current.Url == url, Private = secret, Profile = session.Profile, Space = session.Space };
        session.Tabs.Add(p); SelectPage(p);
    }
    void Switch(string spaceName, string profile)
    {
        session.Space = spaceName; session.Profile = profile;
        if (session.Visible.FirstOrDefault() is Page next) SelectPage(next);
        else New();
    }
    readonly List<Page> visitedTabs = [];
    int visitIndex = -1;
    int VisitTarget(int direction)
    {
        for (int i = visitIndex + direction; i >= 0 && i < visitedTabs.Count; i += direction)
        {
            var p = visitedTabs[i];
            if (p != current && p.Profile == session.Profile && p.Space == session.Space && session.Tabs.Contains(p)) return i;
        }
        return -1;
    }
    void Visit(int direction)
    {
        int i = VisitTarget(direction);
        if (i < 0) return;
        visitIndex = i; SelectPage(visitedTabs[i]);
    }
    void SelectPage(Page p) => SelectPage(p, null);
    void SelectPage(Page p, List<Page>? cycleOrder)
    {
        if (!session.Tabs.Contains(p)) return;
        if (p!=current) LeaveDocumentFullscreen();
        if(walkTab!=null && walkTab!=p)StopWalk();
        if (!p.Private && (visitIndex < 0 || visitedTabs[visitIndex] != p))
        {
            visitedTabs.RemoveRange(visitIndex + 1, visitedTabs.Count - visitIndex - 1);
            visitedTabs.Add(p);
            if (visitedTabs.Count > 128) visitedTabs.RemoveAt(0);
            visitIndex = visitedTabs.Count - 1;
        }
        if (current != null && current != p) { current.Touched = DateTime.UtcNow; EndMorph(); }
        p.Touched = DateTime.UtcNow;
        session.Profile = p.Profile; session.Space = p.Space;
        current = p;
        if (companion != null && CanPair(p, companion) && !panes.Contains(p)) Pair(p, companion);
        if (!panes.Contains(p)) { panes.Clear(); panes.Add(p); }
        if (Address.Internal(p.Url) != null || panes.Any(t => Address.Internal(t.Url) != null)) { panes.Clear(); panes.Add(p); }
        // Cover the outgoing view before hiding it, including split panes.
        bool internalPage = Address.Internal(p.Url) != null;
        if (internalPage) RenderOwn();
        if (p.Url == "")
        {
            editingTop=false;
            RestoreAddress(p.AddressDraft ?? "");
            if (!address.Visible || !input.Focused || !editing) FocusAddress();
            else input.SelectAll();
        }
        else DismissAddress();
        Arrange(focusPage: p.Url != "");
        Program.Dirty = true;
        RefreshTabs(cycleOrder);
        if (!internalPage) ClearOwn();
        if (!internalPage && p.Url != "" && !live.ContainsKey(p)) { stage.Focus(); _ = ShowPage(p); }
        matches.Hide();
    }
    void ClosePage(Page p, bool remember = true)
    {
        if (current==p) LeaveDocumentFullscreen(false);
        p.AddressDraft=null;
        if (remember && !p.Private && !p.Draft && p.Url != "") closed.Push(p);
        if (companion == p) companion = null;
        int index = session.Visible.IndexOf(p);
        if(restoredIcons.Remove(p,out var image)) image.Dispose();
        session.Tabs.Remove(p); panes.Remove(p);
        scripts.Remove(p);
        if (live.Remove(p, out var l))
        {
            if (p.Private && l.Core is {} core && !live.Values.Any(other => other.Core?.Profile.ProfileName == core.Profile.ProfileName))
                core.Profile.Delete();
            l.Failure?.Dispose(); l.Favicon?.Dispose(); l.View.Dispose();
            RefreshDownloads(p);
        }
        if (current == p)
        {
            var list = session.Visible;
            if (list.Count == 0) New();
            else SelectPage(panes.FirstOrDefault() ?? list[Math.Clamp(index - 1, 0, list.Count - 1)]);
        }
        else { Arrange(); Changed(); }
    }
    void Split(Page? other = null)
    {
        companion = null;
        if (panes.Count >= 4 || Address.Internal(current.Url) != null || other != null && Address.Internal(other.Url) != null) return;
        other ??= session.Visible.FirstOrDefault(t => !panes.Contains(t) && Address.Internal(t.Url) == null);
        if (other == null)
        {
            other = new Page { Space = session.Space, Profile = session.Profile, Private = current.Private };
            session.Tabs.Add(other);
        }
        if (!panes.Contains(other)) panes.Add(other);
        SelectPage(other);
    }
    void Arrange(bool focusPage = false)
    {
        if (panes.Count == 0 || stage.ClientSize.Width < 1) return;
        if (cuts.Count != panes.Count - 1)
        {
            foreach (var d in dividers) d.Dispose();
            dividers.Clear(); cuts.Clear();
            for (int i = 1; i < panes.Count; i++)
            {
                int k = i - 1;
                cuts.Add((double)i / panes.Count);
                var d = new Panel { Cursor = Cursors.VSplit, BackColor = selected };
                d.MouseMove += (_, e) =>
                {
                    if (e.Button != MouseButtons.Left) return;
                    cuts[k] = Math.Clamp((double)(d.Left + e.X) / stage.Width,
                        (k == 0 ? 0 : cuts[k - 1]) + .09, (k == cuts.Count - 1 ? 1 : cuts[k + 1]) - .09);
                    if (companion != null && panes.Count == 2 && panes.Contains(companion))
                        session.PanelRatio = Math.Clamp(panes[0] == companion ? cuts[0] : 1 - cuts[0], .1, .8);
                    Program.Dirty = true;
                    Arrange();
                };
                dividers.Add(d); stage.Controls.Add(d);
            }
        }

        storeButton.Hide();
        int left = 0;
        for (int i = 0; i < panes.Count; i++)
        {
            int right = i < cuts.Count ? (int)(stage.Width * cuts[i]) : stage.Width;
            if (live.TryGetValue(panes[i], out var l))
            {
                var bounds = new Rectangle(left, 0, Math.Max(1, right - left), stage.Height);
                if (panes[i] == current && !current.Private && !full && StorePackage.ParseId(current.Url) != null && l.Core != null)
                {
                    int height = Px(38);
                    storeButton.SetBounds(left, 0, bounds.Width, height);
                    storeButton.Show();
                    bounds.Y = height; bounds.Height = Math.Max(1, bounds.Height - height);
                }
                if (l.View.Bounds != bounds) l.View.Bounds = bounds;
                if (l.Suspended) { l.Core?.Resume(); l.Suspended = false; _ = ApplyLimits(l); }
                if (l.Failure is { } error)
                {
                    error.Bounds=bounds;
                    error.Show(); error.BringToFront();
                    l.View.Hide();
                    if (focusPage && panes[i]==current) error.Retry.Focus();
                }
                else
                {
                    if (!l.View.Visible)
                    {
                        l.View.BringToFront();
                        l.View.Show();
                    }
                    if (focusPage && panes[i] == current && !l.View.ContainsFocus) l.View.Focus();
                }
            }
            if (i < cuts.Count) dividers[i].SetBounds(right, 0, Px(5), stage.Height);
            left = right + Px(5);
        }
        // Keep the outgoing renderer behind the new page until the focus handoff.
        foreach (var (p, l) in live) if (!panes.Contains(p) && (l.View.Visible || l.Failure?.Visible == true))
        {
            l.Last = DateTime.UtcNow;
            l.Failure?.Hide();
            l.View.Hide();
        }
    }
}
