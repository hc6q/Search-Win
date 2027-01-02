using System.Drawing.Drawing2D;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Search;

// Keep the platform's menu tracking, keyboard navigation and accessibility tree.
// Each popup draws the same inset selection, checks and separators as the parent.
sealed class MenuSurface(bool dark) : ToolStripRenderer
{
    readonly Color ground = Surface.Gray(dark ? 43 : 248);
    readonly Color outline = Surface.Gray(dark ? 80 : 204);
    readonly Color text = Surface.Gray(dark ? 241 : 28);
    readonly Color subtle = Surface.Gray(dark ? 174 : 119);
    readonly Color focus = dark ? Color.FromArgb(41, 100, 186) : Color.FromArgb(24, 102, 206);
    static int U(ToolStrip? strip, int value) => (int)Math.Round(value * (strip?.DeviceDpi ?? 96) / 96d);
    static bool Lit(ToolStripItem? i) => i is { Enabled: true, Selected: true } || i is ToolStripMenuItem { Pressed: true };
    Color Ink(ToolStripItem? item) => Lit(item) ? Color.White : item?.Enabled == false ? Surface.Gray(dark ? 119 : 169) : text;
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        e.Graphics.Clear(e.ToolStrip is MenuStrip ? e.ToolStrip.BackColor : ground);
        if(e.ToolStrip is MenuStrip strip && strip.FindForm() is Browser window)window.PaintWash(strip,e.Graphics);
    }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        var m = e.ToolStrip;
        using var pen = new Pen(outline);
        if (m is MenuStrip) { g.DrawLine(pen, 0, m.Height - 1, m.Width, m.Height - 1); return; }
        using var path = Surface.Round(new(.5f, .5f, m.Width - 1, m.Height - 1), U(m, 11));
        g.DrawPath(pen, path);
    }
    ToolStripItem? highlighted;
    long started;
    Color Highlight(ToolStripItem item)
    {
        if (highlighted != item)
        {
            highlighted = item;
            started = Environment.TickCount64;
            var pulse = new System.Windows.Forms.Timer { Interval = 15 };
            pulse.Tick += (_, _) =>
            {
                if (item.IsDisposed || highlighted != item || item.Owner?.Visible != true)
                {
                    pulse.Dispose();
                    return;
                }
                if (Environment.TickCount64 - started >= 105) pulse.Dispose();
                item.Invalidate();
            };
            pulse.Start();
        }
        double left = Math.Max(0, 1 - (Environment.TickCount64 - started) / 105d);
        return Color.FromArgb(255 - (int)(72 * left * left), focus);
    }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!Lit(e.Item))
        {
            if (highlighted == e.Item) highlighted = null;
            return;
        }
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(Point.Empty, e.Item.Size);
        if (e.ToolStrip is ToolStripDropDown drop) r.Width = Math.Min(r.Width, drop.ClientSize.Width - e.Item.Bounds.Left);
        // Keep the antialiased outline within the per-item paint clip.
        r.Inflate(-U(e.ToolStrip, 5), -U(e.ToolStrip, 1));
        bool animate = e.ToolStrip is ToolStripDropDown && Program.MotionEnabled;
        if (r.Width < 2 || r.Height < 2) return;
        using var shape = Surface.Round(new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1), U(e.ToolStrip, 7));
        using var brush = new SolidBrush(animate ? Highlight(e.Item) : focus);
        g.FillPath(brush, shape);
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        bool shortcut = e.Item is ToolStripMenuItem item && e.Text == item.ShortcutKeyDisplayString;
        if (!shortcut && e.Item is ToolStripMenuItem { Checked: false, Tag: Bitmap icon })
        {
            int size = U(e.ToolStrip, 16);
            e.Graphics.DrawImage(icon, U(e.ToolStrip, 9), (e.Item.Height-size)/2, size, size);
        }
        if (!shortcut && e.Item is ToolStripMenuItem { Checked: false, Tag: SpaceLook look })
        {
            int size = U(e.ToolStrip, 16);
            var color = look.Rgb == 0 || Lit(e.Item) ? Ink(e.Item) : Color.FromArgb(255,Color.FromArgb(look.Rgb));
            Symbols.Draw(e.Graphics, look.Symbol, new Rectangle(U(e.ToolStrip,9),(e.Item.Height-size)/2,size,size),color);
        }
        if (!shortcut && e.Item is ToolStripMenuItem { Checked: false, Tag: string symbol })
        {
            int size = U(e.ToolStrip, 16);
            Symbols.Draw(e.Graphics, symbol, new Rectangle(U(e.ToolStrip, 9), (e.Item.Height - size) / 2, size, size), Ink(e.Item));
        }
        // WinForms positions the text in the unpadded content box. Align
        // the label with the icon and keycap using the whole row instead.
        if (e.ToolStrip is ToolStripDropDown && !shortcut)
            e.TextRectangle = new Rectangle(e.TextRectangle.X, 0, e.TextRectangle.Width, e.Item.Height);
        e.TextColor = shortcut && !Lit(e.Item) && e.Item.Enabled ? subtle : Ink(e.Item);
        if (e.TextFont == null || e.TextDirection != ToolStripTextDirection.Horizontal || (e.Text?.Replace("&&", "").Contains('&') ?? false))
        {
            base.OnRenderItemText(e); return;
        }
        if (shortcut && !string.IsNullOrWhiteSpace(e.Text) && e.ToolStrip is ToolStripDropDown)
        {
            int pad = U(e.ToolStrip,4);
            int width = InterfaceText.Width(e.Graphics,e.Text,e.TextFont);
            var cap = new Rectangle(e.TextRectangle.Right - width - pad, U(e.ToolStrip,5),
                width + 2 * pad, e.Item.Height - U(e.ToolStrip,10));
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Surface.Fill(e.Graphics,cap,pad,Lit(e.Item) ? Color.FromArgb(32,Color.White) : Surface.Gray(dark ? 28 : 231));
            InterfaceText.Draw(e.Graphics,e.Text,e.TextFont,cap,e.TextColor,TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            return;
        }
        InterfaceText.Draw(e.Graphics, e.Text?.Replace("&&", "&"), e.TextFont, e.TextRectangle, e.TextColor, e.TextFormat | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        float x = U(e.ToolStrip, 14), y = e.Item.Height / 2f, k = U(e.ToolStrip, 4);
        var checkColor = e.Item.Tag is SpaceLook { Rgb: not 0 } look && !Lit(e.Item) ? Color.FromArgb(255,Color.FromArgb(look.Rgb)) : Ink(e.Item);
        using var pen = new Pen(checkColor, k * .42f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, new PointF[] { new(x - k, y), new(x - k * .25f, y + k * .75f), new(x + k, y - k) });
    }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        float x = e.ArrowRectangle.Left + e.ArrowRectangle.Width / 2f, y = e.ArrowRectangle.Top + e.ArrowRectangle.Height / 2f;
        int d = U(e.Item?.Owner, 3);
        using var pen = new Pen(Ink(e.Item), d * .48f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, new PointF[] { new(x - d, y - d), new(x, y), new(x - d, y + d) });
    }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        int gap = U(e.ToolStrip, 12);
        using var pen = new Pen(Surface.Gray(dark ? 70 : 220));
        e.Graphics.DrawLine(pen, gap, e.Item.Height / 2, e.Item.Width - gap, e.Item.Height / 2);
    }
}

partial class Browser
{
    void StyleMenu(ToolStripDropDown menu)
    {
        menu.Font = Font;
        // A native class shadow follows the rectangular HWND even when clipped.
        menu.DropShadowEnabled = SystemInformation.HighContrast;
        menu.ShowItemToolTips = false;
        if (SystemInformation.HighContrast) return;
        menu.Renderer = new MenuSurface(paper.GetBrightness() < .5);
        menu.Opening += (_, _) => menu.Padding = new Padding(0, Px(6), 0, Px(6));
        menu.BackColor = Surface.Gray(paper.GetBrightness() < .5 ? 43 : 248);
        Corners.Popup(menu, 11);
    }
    void EditMenu(TextBox box)
    {
        var menu = new ContextMenuStrip { ShowCheckMargin = true, ShowImageMargin = false };
        StyleMenu(menu);
        var undo = Entry(menu, "Undo", box.Undo, "Ctrl+Z");
        Rule(menu);
        var cut = Entry(menu, "Cut", box.Cut, "Ctrl+X");
        var copy = Entry(menu, "Copy", box.Copy, "Ctrl+C");
        var paste = Entry(menu, "Paste", () => box.Paste(), "Ctrl+V");
        var clear = Entry(menu, "Delete", () => box.SelectedText = "");
        Rule(menu);
        var all = Entry(menu, "Select All", box.SelectAll, "Ctrl+A");
        menu.Opening += (_, _) =>
        {
            if (!SystemInformation.HighContrast) menu.Renderer = new MenuSurface(box.BackColor.GetBrightness() < .5);
            undo.Enabled = box.CanUndo;
            cut.Enabled = copy.Enabled = clear.Enabled = box.SelectionLength > 0;
            paste.Enabled = Clipboard.ContainsText();
            all.Enabled = box.TextLength > 0;
        };
        box.ContextMenuStrip = menu;
        box.Disposed += (_, _) => menu.Dispose();
    }
    ContextMenuStrip Popup()
    {
        var menu = new ContextMenuStrip { ShowCheckMargin = true, ShowImageMargin = false };
        StyleMenu(menu);
        menu.Opened += (_, _) => openPopups++;
        menu.Closed += (_, _) => openPopups--;
        menu.Closed += (_, _) => { if (IsHandleCreated) BeginInvoke(menu.Dispose); else menu.Dispose(); };
        return menu;
    }
    ToolStripMenuItem Entry(ToolStrip menu, string title, Action? run = null, string shortcut = "", bool enabled = true, bool check = false)
    {
        var item = new ToolStripMenuItem(title.Replace("&", "&&"))
        {
            Enabled = enabled,
            Checked = check,
            ShortcutKeyDisplayString = shortcut,
            Padding = new Padding(Px(2), Px(4), Px(8), Px(4))
        };
        if (run != null) item.Click += (_, _) => run();
        menu.Items.Add(item);
        return item;
    }
    ToolStripDropDown Branch(ToolStrip parent, string title, bool enabled = true)
    {
        var item = Entry(parent, title, enabled: enabled);
        var child = new ToolStripDropDownMenu { ShowImageMargin = false, ShowCheckMargin = true };
        StyleMenu(child); item.DropDown = child;
        return child;
    }
    static void Rule(ToolStrip menu)
    {
        if (menu.Items.Count > 0 && menu.Items[^1] is not ToolStripSeparator) menu.Items.Add(new ToolStripSeparator());
    }
    void CommandItem(ToolStrip m, string title, string name, bool enabled = true)
    {
        var entry = commands.FirstOrDefault(pair => pair.Value.name == name);
        if (entry.Value.action == null) return;
        Entry(m, title, entry.Value.action, ShortcutLabel(entry.Key), enabled);
    }

    static string ShortcutLabel(Keys key)
    {
        string name = new KeysConverter().ConvertToString(key) ?? "";
        return name.Replace("Oemcomma", ",", StringComparison.OrdinalIgnoreCase)
            .Replace("Oemplus", "+", StringComparison.OrdinalIgnoreCase)
            .Replace("OemMinus", "−", StringComparison.OrdinalIgnoreCase);
    }

    ContextMenuStrip AppMenu()
    {
        var menu = Popup();
        CommandItem(menu, "New Tab", "Nova aba");
        CommandItem(menu, "New Private Tab", "Nova aba privada");
        CommandItem(menu, "New Window", "Nova janela");
        CommandItem(menu, "Reopen Closed Tab", "Reabrir aba", closed.Count > 0);
        Rule(menu);
        CommandItem(menu, "Open Location…", "Endereço");
        CommandItem(menu, "Switch Tab…", "Localizar aba");
        Entry(menu, "All Commands…", () => Pick("Commands", commands.ToList(), x => x.Value.name + "    " + ShortcutLabel(x.Key), x => x.Value.action()));
        var edit = Branch(menu, "Edit");
        CommandItem(edit, "Copy Address", "Copiar endereço", current.Url != "");
        Entry(edit, "Copy Clean Link", () => Copy(Address.Clean(current.Url)), enabled: Address.Web(current.Url));
        CommandItem(edit, "Paste and Go", "Colar e abrir");
        Rule(edit);
        CommandItem(edit, "Find on Page…", "Buscar na página", web != null || own != null);
        CommandItem(edit, "Find Next", "Resultado seguinte", web != null);
        CommandItem(edit, "Find Previous", "Resultado anterior", web != null);
        var view = Branch(menu, "View");
        PanelMenu(view); GroupCommands(view);
        Entry(view,"Undo Group Move",UndoGroup,enabled:undoGroup!=null);
        CommandItem(view,"Extensions…","Extensions");
        MediaMenu(view);
        Entry(view, "Show JavaScript Memory on Hover", () => { data.MemoryHint = !data.MemoryHint; Program.Dirty = true; }, check: data.MemoryHint);
        if (web != null && current.Host != "")
        {
            var rule = Rules(current);
            Entry(view, "Darken This Site", () => { rule.Darken = !rule.Darken; UpdateRules(); }, check: rule.Darken);
        }
        Entry(view, "Show Toolbar", () => ChangeLook(() => data.Toolbar = !data.Toolbar), check: data.Toolbar);
        Entry(view, "Toggle Dark Mode", () => ChangeLook(() => data.Theme = paper.GetBrightness() < .5 ? "Claro" : "Escuro"));
        Rule(view);
        CommandItem(view, session.Folded ? "Show Sidebar" : "Hide Sidebar", "Ocultar ou mostrar abas");
        CommandItem(view, session.Side ? "Show Tabs Across the Top" : session.RightSide ? "Show Tabs on the Right" : "Show Tabs on the Left", "Alternar posição das abas");
        if (session.Side) CommandItem(view, Compact ? "Show Tab Titles" : "Icons Only", "Icons Only");
        if (session.Side) Entry(view, "Sidebar on the Right", () => { session.RightSide = !session.RightSide; LayoutFrame(); Program.Dirty = true; }, check: session.RightSide);
        Entry(view, "Show Bookmarks Bar", () => { data.BookmarksBar = !data.BookmarksBar; Program.Dirty = true; foreach (var b in Program.Open) b.LayoutFrame(); }, check: data.BookmarksBar);
        Rule(view);
        CommandItem(view, "Zoom In", "Ampliar", web != null);
        CommandItem(view, "Zoom Out", "Reduzir", web != null);
        CommandItem(view, "Actual Size", "Zoom padrão", web != null);
        CommandItem(view, "Full Screen", "Tela cheia");
        Rule(view);
        CommandItem(view, "Developer Tools", "Ferramentas de desenvolvedor", web != null);
        Rule(view);
        Entry(view, "Edit Site Style…", () => { var r = Rules(current); if (Ask("CSS · " + current.Host, r.Css, true) is string css) { r.Css = css; UpdateRules(); } }, enabled: web != null && current.Host != "");
        CommandItem(view, "Reload Page", "Recarregar", web != null);
        CommandItem(view, "Reload Page From Origin", "Recarregar sem cache", web != null);
        CommandItem(view, "Hidden on This Site…", "Elementos ocultos", web != null);
        var tabsMenu = Branch(menu, "Tabs");
        CommandItem(tabsMenu, "Back", "Voltar", active?.CanBack == true);
        CommandItem(tabsMenu, "Forward", "Avançar", active?.CanForward == true);
        CommandItem(tabsMenu, "Next Tab", "Próxima aba");
        CommandItem(tabsMenu, "Previous Tab", "Aba anterior");
        Entry(tabsMenu, "Previous Visited Tab", () => Visit(-1), enabled: !current.Private && VisitTarget(-1) >= 0);
        Entry(tabsMenu, "Next Visited Tab", () => Visit(1), enabled: !current.Private && VisitTarget(1) >= 0);
        CommandItem(tabsMenu, "Search Tabs…", "Localizar aba");
        if (panes.Count > 1)
        {
            CommandItem(tabsMenu, "Focus Left Page", "Painel anterior");
            CommandItem(tabsMenu, "Focus Right Page", "Próximo painel");
        }
        Rule(tabsMenu);
        PopulateTabMenu(tabsMenu, current);
        var spaces = Branch(menu, "Spaces & Profiles");
        PopulateSpaces(spaces);
        Rule(menu);
        var marks = Branch(menu, "Bookmarks");
        Entry(marks, "Add This Page to New Tabs", AddHome, enabled: !current.Private && Address.Web(current.Url));
        FeedMenu(marks);
        CommandItem(marks, "Show Bookmarks…", "Favoritos");
        CommandItem(marks, "Bookmark This Tab", "Adicionar favorito", Address.Web(current.Url));
        Entry(marks, "Bookmark All Tabs…", BookmarkSpace, enabled: session.Visible.Any(p => !p.Private && !p.Draft && Address.Web(p.Url)));
        if (library.Bookmarks.Count > 0) Rule(marks);
        foreach (var link in library.Bookmarks.Take(12)) Entry(marks, link.Title, () => New(link.Url, current.Private));
        var past = Branch(menu, "History");
        CommandItem(past, "Show History…", "Histórico");
        CommandItem(past, "Downloads…", "Downloads");
        CommandItem(past, "Reopen Closed Tab", "Reabrir aba", closed.Count > 0);
        if (!current.Private) Entry(past, "Archived Tabs…", ArchivedTabs);
        Entry(past, "Clear History…", () => { if (Confirm("Apagar o histórico local deste perfil?")) { library.History.Clear(); library.Archive.Clear(); Program.Dirty = true; if (own != null) RenderOwn(); } }, enabled: !current.Private && library.History.Count > 0);
        if (!current.Private && library.History.Count > 0)
        {
            Rule(past);
            foreach (var link in library.History.Take(10)) Entry(past, link.Title.Length > 0 ? link.Title : link.Url, () => New(link.Url));
        }

        CommandItem(menu, "Downloads", "Downloads");

        Rule(menu);
        Entry(menu, "Site Information…", SiteMenu, enabled: web != null && current.Host != "");
        CommandItem(menu, active?.Reading == true ? "Exit Reader" : "Show Reader", "Leitura", web != null);
        CommandItem(menu, "Picture in Picture", "Vídeo flutuante", web != null);
        CommandItem(menu, "Hide Something…", "Ocultar elemento", web != null);
        var file = Branch(menu, "File");
        CommandItem(file, "Open File…", "Abrir arquivo");
        var bring = Branch(file, "Bring Things Over…");
        Entry(bring, "From another browser…", ImportBrowser, enabled: !current.Private);
        Entry(bring, "Bookmarks…", ImportLinks);
        Entry(bring, "Spaces…", () => TransferFile(true, false));
        Entry(bring, "Settings…", () => TransferFile(false, false));
        Entry(file, "Export Spaces…", () => TransferFile(true, true));
        Entry(file, "Export Bookmarks…", () => ExportLinks(library.Bookmarks));
        Entry(file, "Export History…", () => ExportLinks(library.History), enabled: !current.Private);
        Rule(file);
        CommandItem(file, "Close Tab", "Fechar aba");
        CommandItem(file, "Close Window", "Fechar janela");
        Rule(file);
        Entry(file, "Save Page As…", async () => { if (web is { } c) try { await c.ShowSaveAsUIAsync(); } catch (Exception ex) { MessageBox.Show(ex.Message); } }, enabled: web != null);
        Entry(file, "Take Screenshot…", Screenshot, enabled: web != null);
        Entry(file, "Capture Full Page…", CaptureWhole, enabled: web != null);
        Entry(file, "Export as PDF…", Pdf, enabled: web != null);
        CommandItem(file, "Print…", "Imprimir", web != null);
        Entry(file, "Print via Windows…", PrintViaWindows, enabled: web != null);
        Rule(menu);
        if (!current.Private && web is { } storeView && StorePackage.ParseId(storeView.Source) != null)
        {
            string listing = storeView.Source;
            var profile = storeView.Profile;
            Entry(menu, "Add Extension…", () => _ = InstallFromStore(profile, listing));
        }
        var window = Branch(menu, "Window");
        Entry(window, "Keep Window on Top", () => TopMost = !TopMost, check: TopMost);
        Entry(window, "Minimize", () => WindowAction(1));
        Entry(window, "Zoom", () => WindowAction(2));
        Rule(window);
        foreach (var b in Program.Open.ToArray()) Entry(window, b.Text, () => { if (b.IsDisposed) return; if (b.WindowState == FormWindowState.Minimized) b.WindowState = FormWindowState.Normal; b.Activate(); }, check: b == this);
        var help = Branch(menu, "Search");
        Entry(help, "About Search", () => { settingsSection = 11; Settings(); });
        Entry(help, "What's New…", () => { settingsSection = 0; Settings(); });
        Entry(help, "Passwords…", () => { settingsSection = 7; Settings(); });
        Entry(help, "Send Feedback…", Feedback);
        Entry(help, Updates.Label, () => Updates.Check());
        Entry(help, "Quit Search", () => { if (!data.ConfirmQuit || Confirm("Quit Search?")) Application.Exit(); });
        Entry(menu, "Extensions…", Extensions);
        CommandItem(menu, "Settings…", "Configurações");
        foreach (var item in menu.Items.OfType<ToolStripMenuItem>())
            item.Tag = item.Text switch
            {
                "New Tab" => "plus",
                "New Private Tab" => "lock",
                "New Window" or "Window" => "window",
                "Reopen Closed Tab" => "reload",
                "Open Location…" => "link",
                "Switch Tab…" => "search",
                "All Commands…" => "keyboard",
                "Edit" => "paintbrush",
                "View" => "toolbar",
                "Tabs" => "square.on.square",
                "Spaces && Profiles" => "square.stack",
                "Bookmarks" => "bookmark",
                "History" => "history",
                "Downloads" => "download",
                "Site Information…" => "info.circle",
                "Show Reader" or "Exit Reader" => "reader",
                "Picture in Picture" => "inset",
                "Hide Something…" => "hide",
                "File" => "folder",
                "Extensions…" or "Add Extension…" => "puzzlepiece.extension",
                "Settings…" => "gearshape",
                "Search" => "globe",
                _ => null
            };
        return menu;
    }
    void BookmarkSpace()
    {
        if (Ask("Bookmark All Tabs", session.Space) is not string folder) return;
        var links = session.Visible.Where(p => !p.Private && !p.Draft && Address.Web(p.Url)).DistinctBy(p => p.Url).Select(p => new Link(p.Label, p.Url, folder)).ToList();
        var urls = links.Select(l => l.Url).ToHashSet();
        library.Bookmarks.RemoveAll(b => urls.Contains(b.Url) && b.Group == folder);
        library.Bookmarks.InsertRange(0, links); Program.Dirty = true; RefreshFavorites();
    }
    void MenuList()
    {
        var m = AppMenu();
        if (session.Side) m.Show(foot, new Point(Px(8), 0), ToolStripDropDownDirection.AboveRight);
        else m.Show(foot, new Point(foot.Width, foot.Height), ToolStripDropDownDirection.BelowLeft);
    }
    ContextMenuStrip ColumnMenu()
    {
        var menu = Popup();
        CommandItem(menu, "New Tab", "Nova aba");
        CommandItem(menu, "Reopen Closed Tab", "Reabrir aba", closed.Count > 0);
        if (session.Side)
        {
            Entry(menu, "New Folder…", () => PinFolder(current), enabled: !current.Private && Address.Web(current.Url));
            FeedMenu(menu);
            foreach (var folder in PinFolders())
            {
                var folderMenu = Branch(menu, folder);
                foreach (var p in session.Visible.Where(t => t.Pinned && t.Group == folder)) Entry(folderMenu, p.Label, () => SelectPage(p));
            }
        }
        try
        {
            string s = Clipboard.GetText().Trim();
            if (s.Length is > 0 and < 4096 && !s.Any(char.IsWhiteSpace) && (Address.Web(s) ||
                !s.Contains("://") && !s.StartsWith('.') && !s.EndsWith('.') &&
                Uri.TryCreate("https://" + s, UriKind.Absolute, out var candidate) && candidate.Host.Contains('.')))
            {
                var address = Address.Web(s) ? s : "https://" + s;
                if (Address.Web(address)) { Rule(menu); Entry(menu, "Paste and Go", () => New(address, current.Private)); }
            }
        }
        catch (System.Runtime.InteropServices.ExternalException) { }
        Rule(menu);
        if (session.Side) CommandItem(menu, Compact ? "Show Tab Titles" : "Icons Only", "Icons Only");
        if (session.Side) CommandItem(menu, session.Folded ? "Show Sidebar" : "Hide Sidebar", "Ocultar ou mostrar abas");
        Entry(menu, session.Side ? "Sidebar Settings…" : "Tab Settings…", () => { settingsSection = 4; Settings(); });
        return menu;
    }

    // WebView2 owns the commands. Keep its selection, spelling, media and editing
    // operations intact and deliver the selected id before completing the deferral.
    void PageMenu(WebView2 view, CoreWebView2ContextMenuRequestedEventArgs request)
    {
        if (SystemInformation.HighContrast) return;
        var menu = Popup();
        static bool Flag(Func<bool> getter, bool fallback)
        {
            try { return getter(); }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or ArgumentException or InvalidOperationException) { return fallback; }
        }
        void Populate(ToolStrip parent, IList<CoreWebView2ContextMenuItem> source)
        {
            for (int i = 0; i < source.Count; i++)
            {
                var command = source[i];
                if (command == null) continue;
                if (command.Kind == CoreWebView2ContextMenuItemKind.Separator) { Rule(parent); continue; }
                string label = (command.Label ?? command.Name ?? "").Replace("&&", "\u0001").Replace("&", "").Replace("\u0001", "&");
                if (command.Kind == CoreWebView2ContextMenuItemKind.Submenu)
                {
                    // OwnerItem is assigned when the submenu opens, not at construction.
                    var children = command.Children;
                    if (children == null || children.Count == 0) continue;
                    var child = Branch(parent, label, Flag(() => command.IsEnabled, true));
                    NativeIcon(command, parent.Items[^1]);
                    Populate(child, children);
                }
                else
                {
                    int id = command.CommandId;
                    bool tick = (command.Kind is CoreWebView2ContextMenuItemKind.CheckBox or CoreWebView2ContextMenuItemKind.Radio) && Flag(() => command.IsChecked, false);
                    var item = Entry(parent, label, () => request.SelectedCommandId = id, command.ShortcutKeyDescription ?? "", Flag(() => command.IsEnabled, true), tick);
                    if (!tick) NativeIcon(command,item);
                }
            }
        }
        var tab = current;
        Action? afterClose = null;
        int? inspectId=null;
        bool inspectEnabled=false;
        bool selection=false;
        try
        {
            var target=request.ContextMenuTarget;
            selection=target.HasSelection && !target.IsEditable && !string.IsNullOrWhiteSpace(target.SelectionText);
            if(selection)
            {
                SelectionActions(menu,request,tab,action=>afterClose=action);
                var inspect=request.MenuItems.FirstOrDefault(c=>c.Name is "inspectElement" or "inspect");
                inspectId=inspect?.CommandId;
                inspectEnabled=inspect!=null && Flag(()=>inspect.IsEnabled,true);
                var extra=request.MenuItems.Where(c=>c.Name is "extension" or "custom" ||
                    target.HasLinkUri && c.Name.Contains("Link",StringComparison.OrdinalIgnoreCase) &&
                    c.Name!="copyLinkToHighlight").ToList();
                if(extra.Count>0) { Rule(menu); Populate(menu,extra); }
            }
            else Populate(menu,request.MenuItems);
        }
        catch (Exception ex)
        {
            menu.Dispose();
#if SMOKE
            File.AppendAllText("trace.log","Menu construction: "+ex+"\n");
#endif
            System.Diagnostics.Debug.WriteLine(ex);
            return; // Leave Handled false so WebView2 can show its built-in menu.
        }
        if (menu.Items.Count == 0) { menu.Dispose(); return; }
        Point location = view.PointToScreen(request.Location);
        var hold = request.GetDeferral(); request.Handled = true;
        string address = tab.Url;
        PageMenuShield? shield = null;
        bool done = false;
        bool SameTab() => !IsDisposed && !view.IsDisposed && view.Visible && current == tab &&
            tab.Url == address && active?.View == view;
        void Finish()
        {
            if (done) return; done = true; view.Disposed -= Cancel;
            view.SizeChanged -= Cancel;
            view.VisibleChanged -= Cancel;
            Deactivate -= Cancel;
            LocationChanged -= Cancel;
            shield?.Dispose();
            try { hold.Complete(); } catch (System.Runtime.InteropServices.COMException) { }
            if (afterClose != null && SameTab()) afterClose();
        }
        void Cancel(object? sender, EventArgs e) { menu.Close(); Finish(); }
        view.Disposed += Cancel;
#if SMOKE
        menu.Opened += (_,_)=>{
            using var shot=new Bitmap(menu.Width,menu.Height);
            menu.DrawToBitmap(shot,menu.ClientRectangle);
            shot.Save("menu-page.png",System.Drawing.Imaging.ImageFormat.Png);
            if (testOutsideClick)
            {
                if(selection)
                {
                    shot.Save("menu-selection.png",System.Drawing.Imaging.ImageFormat.Png);
                    var rows=menu.Items.OfType<ToolStripMenuItem>().ToArray();
                    File.AppendAllText("trace.log","Selection: "+string.Join(",",rows.Select(r=>r.Text+"="+r.Enabled))+"\n");
                    if(rows.Length>=7 && rows[0].Text=="Pesquisar" && rows[0].Enabled &&
                       rows[1].Text=="Pesquisar com" && rows[1].DropDownItems.Count>=Address.Engines.Length &&
                       rows[2].Text=="Copiar" && rows[2].Enabled && rows[3].Text=="Ir ao endereço da web" &&
                       rows[4].Text=="Copiar link para destacar" && rows[5].Text=="Imprimir…" && rows[5].Enabled &&
                       rows[^1].Text=="Inspecionar elemento" && rows[^1].Enabled)
                        selectionMenuAllowsUrl=rows[3].Enabled;
                }
                return;
            }
            BeginInvoke(new Action(async () =>
            {
                var extension = menu.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "Search fixture");
                File.AppendAllText("compatibility.log","Native contextMenus command: "+
                    menu.Items.OfType<ToolStripMenuItem>().Any(i => i.Text == "Fixture page command")+Environment.NewLine);
                if (File.Exists("menu-page-extension.png"))
                {
                    menu.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "Fixture page command").PerformClick();
                    menu.Close();
                    return;
                }
                extension.Select();
                extension.ShowDropDown();
                var options = extension.DropDownItems.OfType<ToolStripMenuItem>().Single(i => i.Text == "Options…");
                options.Select();
                await Task.Delay(160);
                var bounds = Rectangle.Union(menu.Bounds,extension.DropDown.Bounds);
                using var image = new Bitmap(bounds.Width,bounds.Height);
                using (var graphics = Graphics.FromImage(image))
                    graphics.CopyFromScreen(bounds.Location,Point.Empty,bounds.Size);
                image.Save("menu-page-extension.png",System.Drawing.Imaging.ImageFormat.Png);
                options.PerformClick();
                menu.Close();
            }));
        };
#endif
        menu.Closed += (_, _) => { if (IsHandleCreated) BeginInvoke(Finish); else Finish(); };
        // Allow the WebView2 event to unwind before WinForms takes mouse capture.
        BeginInvoke(new Action(async () =>
        {
            if (done || view.IsDisposed || !view.Visible) { menu.Dispose(); Finish(); return; }
            try
            {
                if (SameTab())
                {
                    try { await AddPageExtensions(menu,view,tab,action => afterClose = action); }
                    catch (Exception error) { System.Diagnostics.Debug.WriteLine(error); }
                }
                if (done || view.IsDisposed || !view.Visible || current != tab || address != tab.Url)
                {
                    menu.Dispose();
                    Finish();
                    return;
                }
                if(selection)
                {
                    Rule(menu);
                    Entry(menu,"Inspecionar elemento",()=>request.SelectedCommandId=inspectId!.Value,
                          "Ctrl+Shift+C",inspectEnabled);
                }
                shield = new PageMenuShield(view, menu);
                view.SizeChanged += Cancel;
                view.VisibleChanged += Cancel;
                Deactivate += Cancel;
                LocationChanged += Cancel;
                menu.Show(location);
                if (!menu.Visible) Finish();
            }
            catch (Exception error)
            {
                menu.Dispose(); Finish();
#if SMOKE
                File.AppendAllText("trace.log","Menu display: "+error+"\n");
#endif
                System.Diagnostics.Debug.WriteLine(error);
            }
        }));
    }
}

partial class Browser
{
    void ChangeLook(Action change)
    {
        change(); Program.Dirty = true;
        foreach (var window in Program.Open.ToArray()) { window.Theme(); window.LayoutFrame(); }
    }
}
