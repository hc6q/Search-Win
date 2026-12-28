using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;
using System.Diagnostics;

namespace Search;

static class Program
{
#if SMOKE
    public static readonly string Root = Directory.CreateTempSubdirectory("SearchTest").FullName;
#else
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SearchWin");
#endif
    static readonly string FileName = Path.Combine(Root, "session.json");
    public static State Data = new();
    public static readonly List<Browser> Open = [];
    public static readonly Lazy<Task<CoreWebView2Environment>> Engine = new(() =>
        CoreWebView2Environment.CreateAsync(null, Path.Combine(Root, "Web"), new CoreWebView2EnvironmentOptions { AreBrowserExtensionsEnabled = true }));
    public static bool Dirty;
    public static void Save()
    {
        Data.Windows = Open.Select(b => b.Snapshot()).ToList();
        try { Data.Save(FileName); Dirty = false; }
        catch (Exception e) { Dirty = false; MessageBox.Show(e.Message, "Falha ao salvar sessão"); }
    }
    public static void Window(Session? saved = null)
    {
        var b = new Browser(saved ?? new());
        Open.Add(b);
        b.FormClosing += (_, e) =>
        {
            if (e.Cancel) return;
            if (Open.Count == 1) Save();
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
        b.Show();
    }

    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Directory.CreateDirectory(Root);
        using var mutex = new Mutex(true, @"Local\hc6q.SearchWin", out var acquired);
        if (!acquired) { Desktop.Send(args.FirstOrDefault()); return; }
        try { Data = State.Load(FileName); }
        catch (Exception e) { MessageBox.Show(e.Message + "\n" + FileName, "Sessão inválida"); return; }
        Application.ThreadException += (_, e) => MessageBox.Show(e.Exception.Message, "Search");
        foreach (var s in Data.Windows.ToArray()) Window(s);
        if (Open.Count == 0) Window();
        if (args.FirstOrDefault() is string url && Address.Web(url)) Open[0].BeginInvoke(() => Open[0].OpenLink(url));
        _ = Desktop.Listen();
        using var tick = new System.Windows.Forms.Timer { Interval = 2500 };
        tick.Tick += (_, _) => { if (Dirty && Open.Count > 0) Save(); };
        tick.Start();
#if SMOKE
        Open[0].BeginInvoke(async () => {
            try { await Open[0].Smoke(); Open[0].Close(); }
            catch (Exception ex) { File.WriteAllText("failure.log",ex.ToString()); Environment.Exit(1); }
        });
#endif
        Application.Run();
    }
}

sealed class Live
{
    public required WebView2 View;
    public DateTime Last = DateTime.UtcNow;
    public bool Suspended, Loading, Reading, Preview, StartingPreview;
    public Library Temporary = new();
    public int Downloads;
    public CoreWebView2? Core => View.IsDisposed ? null : View.CoreWebView2;
}

partial class Browser : Form
{
    readonly Session session;
    readonly Dictionary<Page, Live> live = [];
    readonly Stack<Page> closed = [];
    readonly List<Page> panes = [];
    readonly TabStrip tabs = new();
    readonly Panel stage = new();
    readonly TextBox input = new() { BorderStyle = BorderStyle.FixedSingle, PlaceholderText = "Pesquisar ou digitar endereço" };
    readonly ListBox matches = new() { IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle };
    readonly Button menu, add, back, forward, reload, space;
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
        Font = new Font("Segoe UI", 10);
        MinimumSize = new Size(660, 420);
        Size = new Size(1220, 820);
        Text = "Search";
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        menu = Btn("☰", MenuList, "Menu");
        add = Btn("+", () => New(), "Nova aba");
        back = Btn("‹", () => web?.GoBack(), "Voltar");
        forward = Btn("›", () => web?.GoForward(), "Avançar");
        reload = Btn("↻", () => { if (active?.Loading == true) web?.Stop(); else web?.Reload(); }, "Recarregar / parar");
        space = Btn("", Spaces);
        Controls.AddRange([matches, input, menu, add, back, forward, reload, space, tabs, favorites, stage]);
        input.Enter += (_, _) => input.SelectAll();
        input.GotFocus += (_, _) => LayoutFrame();
        input.LostFocus += (_, _) => { LayoutFrame(); if (current != null && !matches.Visible) input.Text = current.Url; };
        input.MouseClick += (_, _) => { if (input.SelectionLength == 0 && input.Text == current.Url) input.SelectAll(); };
        input.TextChanged += (_, _) => { if (input.Focused) Suggest(); };
        input.KeyDown += InputKeys;
        input.Leave += (_, _) => BeginInvoke(() => { if (!matches.Focused && !input.Focused) { matches.Hide(); if (current != null) input.Text = current.Url; } });
        matches.MouseClick += (_, _) => Accept();
        matches.Hide();
        tabs.Choose += (p, button) =>
        {
            if (button == MouseButtons.Middle) ClosePage(p);
            else if (button == MouseButtons.Right) TabMenu(p);
            else SelectPage(p);
        };
        tabs.Divide += p => Split(p);
        tabs.Reorder += (from, to) =>
        {
            int destination = session.Tabs.IndexOf(to);
            session.Tabs.Remove(from); from.Pinned = to.Pinned;
            session.Tabs.Insert(destination, from); Changed();
        };
        stage.Resize += (_, _) => Arrange();
        Resize += (_, _) => LayoutFrame();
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
                foreach (var t in panes.Where(t => t != page && t.Url != "").ToArray()) _ = ShowPage(t);
            }
            else Switch(session.Space, session.Profile);
        };
        sleep.Tick += (_, _) => Sleep();
        sleep.Start();
        FormClosing += (_, e) =>
        {
            if (live.Values.Any(l => l.Downloads > 0) && !Confirm("Há downloads em andamento. Fechar mesmo assim?")) e.Cancel = true;
        };
        FormClosed += (_, _) => { sleep.Dispose(); tip.Dispose(); stage.BackgroundImage?.Dispose(); };
        BindKeys();
    }

    public void Theme()
    {
        bool dark = data.Theme == "Escuro" || data.Theme == "Sistema" &&
            (int?)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) == 0;
        paper = dark ? Color.FromArgb(29, 29, 31) : Color.White;
        ink = dark ? Color.WhiteSmoke : Color.FromArgb(45, 45, 48);
        selected = dark ? Color.FromArgb(62, 62, 66) : Color.FromArgb(235, 235, 237);
        foreach (Control c in Controls)
        {
            c.BackColor = paper; c.ForeColor = ink;
            if (c is Button b) b.FlatAppearance.MouseOverBackColor = selected;
        }
        BackColor = paper;
        stage.BackgroundImage?.Dispose();
        stage.BackgroundImage = null;
        stage.BackgroundImageLayout = ImageLayout.Zoom;
        if (File.Exists(data.Wallpaper))
        {
            try { using var src = Image.FromFile(data.Wallpaper); stage.BackgroundImage = new Bitmap(src); }
            catch { data.Wallpaper = ""; }
        }
        else if (data.Wallpaper.StartsWith('#')) stage.BackColor = ColorTranslator.FromHtml(data.Wallpaper);
        foreach (var (p, l) in live) if (l.Core is { } c) Configure(p, c);
        if (current != null) RefreshTabs();
    }

    void LayoutFrame()
    {
        int w = ClientSize.Width, h = ClientSize.Height, u = Px(34);
        bool side = session.Side && !session.Folded;
        foreach (var c in new Control[] { menu, back, forward, reload, input, add, space, tabs }) c.Visible = !full;
        favorites.Visible = data.BookmarksBar && !full;
        if (full) { matches.Hide(); stage.Bounds = ClientRectangle; return; }
        int rail = side ? Math.Min(Px(252), w / 3) : w;
        menu.SetBounds(0, 0, u, u); back.SetBounds(u, 0, u, u); forward.SetBounds(2 * u, 0, u, u);
        reload.SetBounds(3 * u, 0, u, u); add.SetBounds(rail - u, 0, u, u);
        space.Visible = tabs.Visible = !session.Folded;
        space.SetBounds(side ? 4 * u : 0, side ? 0 : u, side ? rail - 5 * u : 4 * u, u);
        bool wide = side && input.Focused;
        int x = side ? Px(7) : 4 * u, y = side ? u + Px(4) : Px(4);
        input.SetBounds(x, y, side ? (wide ? Math.Min(w - Px(14), Px(670)) : rail - Px(14)) : w - 5 * u, input.PreferredHeight);
        matches.SetBounds(x, input.Bottom, input.Width, Math.Min(Px(270), matches.ItemHeight * matches.Items.Count + 4));

        tabs.SetBounds(side ? 0 : 4 * u, side ? 2 * u : u, side ? rail : w - 4 * u, side ? h - 2 * u : u + Px(18));
        int top = side ? 0 : session.Folded ? u : u * 2 + Px(18);
        if (data.BookmarksBar)
        {
            favorites.SetBounds(side ? rail : 0, top, w - (side ? rail : 0), Px(29));
            top += Px(29);
            BuildFavorites();
        }
        stage.SetBounds(side ? rail : 0, top, w - (side ? rail : 0), h - top);
        if (current != null) RefreshTabs();
    }

    void RefreshTabs()
    {
        if (IsDisposed || current == null) return;
        Text = current.Label + " — Search" + (current.Private ? " · Privada" : "");
        if (data.BookmarksBar) BuildFavorites();
        space.Text = session.Space;
        tip.SetToolTip(space, session.Profile + " / " + session.Space);
        back.Enabled = web?.CanGoBack == true; forward.Enabled = web?.CanGoForward == true;
        reload.Text = active?.Loading == true ? "×" : "↻";
        tabs.Display(session.Visible, current, session.Side);
    }

    void Changed() { Program.Dirty = true; RefreshTabs(); }
    public void New(string url = "", bool secret = false)
    {
        var p = new Page { Url = url, Private = secret, Profile = session.Profile, Space = session.Space };
        session.Tabs.Add(p); SelectPage(p);
    }
    void Switch(string spaceName, string profile)
    {
        session.Space = spaceName; session.Profile = profile;
        if (session.Visible.FirstOrDefault() is Page next) SelectPage(next);
        else New();
    }
    void SelectPage(Page p)
    {
        if (!session.Tabs.Contains(p)) return;
        session.Profile = p.Profile; session.Space = p.Space;
        if (!panes.Contains(p)) { panes.Clear(); panes.Add(p); }
        current = p;
        input.Text = p.Url;
        Arrange(); Changed();
        if (p.Url == "") FocusAddress();
        else { stage.Focus(); _ = ShowPage(p); }
        matches.Hide();
    }
    void ClosePage(Page p)
    {
        if (!p.Private && p.Url != "") closed.Push(p);
        int index = session.Visible.IndexOf(p);
        session.Tabs.Remove(p); panes.Remove(p);
        scripts.Remove(p);
        if (live.Remove(p, out var l))
        {
            if (p.Private) l.Core?.Profile.Delete();
            l.View.Dispose();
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
        if (panes.Count >= 4) return;
        other ??= session.Visible.FirstOrDefault(t => !panes.Contains(t));
        if (other == null)
        {
            other = new Page { Space = session.Space, Profile = session.Profile, Private = current.Private };
            session.Tabs.Add(other);
        }
        if (!panes.Contains(other)) panes.Add(other);
        SelectPage(other);
    }
    void Arrange()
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
                    Program.Dirty = true;
                    Arrange();
                };
                dividers.Add(d); stage.Controls.Add(d);
            }
        }
        foreach (var (p, l) in live) if (!panes.Contains(p) && l.View.Visible) { l.Last = DateTime.UtcNow; l.View.Hide(); }
        int left = 0;
        for (int i = 0; i < panes.Count; i++)
        {
            int right = i < cuts.Count ? (int)(stage.Width * cuts[i]) : stage.Width;
            if (live.TryGetValue(panes[i], out var l))
            {
                l.View.SetBounds(left, 0, Math.Max(1, right - left), stage.Height);
                if (l.Suspended) { l.Core?.Resume(); l.Suspended = false; }
                l.View.Show();
            }
            if (i < cuts.Count) dividers[i].SetBounds(right, 0, Px(5), stage.Height);
            left = right + Px(5);
        }
    }
}
