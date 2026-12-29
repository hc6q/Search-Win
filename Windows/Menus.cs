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
    readonly Color focus = dark ? Color.FromArgb(28, 105, 202) : Color.FromArgb(0, 112, 233);
    static int U(ToolStrip? strip, int value) => (int)Math.Round(value * (strip?.DeviceDpi ?? 96) / 96d);
    static bool Lit(ToolStripItem? i) => i is { Enabled: true, Selected: true } || i is ToolStripMenuItem { Pressed: true };
    Color Ink(ToolStripItem? item) => Lit(item) ? Color.White : item?.Enabled == false ? Surface.Gray(dark ? 119 : 169) : text;
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        e.Graphics.Clear(e.ToolStrip is MenuStrip ? e.ToolStrip.BackColor : ground);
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
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!Lit(e.Item)) return;
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(Point.Empty, e.Item.Size);
        if (e.ToolStrip is ToolStripDropDown drop) r.Width = Math.Min(r.Width, drop.ClientSize.Width - e.Item.Bounds.Left);
        r.Inflate(-U(e.ToolStrip, 4), 0);
        if (r.Width > 1) Surface.Fill(g, r, U(e.ToolStrip, 5), focus);
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        bool shortcut = e.Item is ToolStripMenuItem item && e.Text == item.ShortcutKeyDisplayString;
        e.TextColor = shortcut && !Lit(e.Item) && e.Item.Enabled ? subtle : Ink(e.Item);
        base.OnRenderItemText(e);
    }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        float x = U(e.ToolStrip, 14), y = e.Item.Height / 2f, k = U(e.ToolStrip, 4);
        using var pen = new Pen(Ink(e.Item), k * .42f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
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
        menu.DropShadowEnabled = true;
        menu.ShowItemToolTips = false;
        if (SystemInformation.HighContrast) return;
        menu.Renderer = new MenuSurface(paper.GetBrightness() < .5);
        menu.Padding = new Padding(0, Px(5), 0, Px(5));
        menu.SizeChanged += (_, _) =>
        {
            if (menu.Width <= 2 || menu.Height <= 2) return;
            using var shape = Surface.Round(menu.ClientRectangle, Px(11));
            var old = menu.Region;
            menu.Region = new Region(shape); old?.Dispose();
        };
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
            Padding = new Padding(Px(2), Px(3), Px(8), Px(3))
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
        var view = Branch(menu, "View");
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
        var tabsMenu = Branch(menu, "Tabs");
        PopulateTabMenu(tabsMenu, current);
        var spaces = Branch(menu, "Spaces & Profiles");
        PopulateSpaces(spaces);
        Rule(menu);
        CommandItem(menu, "Bookmarks", "Favoritos");
        CommandItem(menu, "History", "Histórico");
        CommandItem(menu, "Downloads", "Downloads");
        CommandItem(menu, "Bookmark This Tab", "Adicionar favorito", Address.Web(current.Url));
        Rule(menu);
        Entry(menu, "Site Information…", SiteMenu, enabled: web != null && current.Host != "");
        CommandItem(menu, active?.Reading == true ? "Exit Reader" : "Show Reader", "Leitura", web != null);
        CommandItem(menu, "Picture in Picture", "Vídeo flutuante", web != null);
        CommandItem(menu, "Hide Something…", "Ocultar elemento", web != null);
        var file = Branch(menu, "File");
        CommandItem(file, "Open File…", "Abrir arquivo");
        Entry(file, "Take Screenshot…", Screenshot, enabled: web != null);
        Entry(file, "Export as PDF…", Pdf, enabled: web != null);
        CommandItem(file, "Print…", "Imprimir", web != null);
        Rule(menu);
        if (!current.Private && web is { } storeView && StorePackage.ParseId(storeView.Source) != null)
        {
            string listing = storeView.Source;
            var profile = storeView.Profile;
            Entry(menu, "Add Extension…", () => _ = InstallFromStore(profile, listing));
        }
        Entry(menu, "Extensions…", Extensions);
        CommandItem(menu, "Settings…", "Configurações");
        return menu;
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
                    Populate(child, children);
                }
                else
                {
                    int id = command.CommandId;
                    bool tick = (command.Kind is CoreWebView2ContextMenuItemKind.CheckBox or CoreWebView2ContextMenuItemKind.Radio) && Flag(() => command.IsChecked, false);
                    Entry(parent, label, () => request.SelectedCommandId = id, command.ShortcutKeyDescription ?? "", Flag(() => command.IsEnabled, true), tick);
                }
            }
        }
        try { Populate(menu, request.MenuItems); }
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
        bool done = false;
        void Finish()
        {
            if (done) return; done = true; view.Disposed -= Cancel;
            try { hold.Complete(); } catch (System.Runtime.InteropServices.COMException) { }
        }
        void Cancel(object? sender, EventArgs e) { menu.Close(); Finish(); }
        view.Disposed += Cancel;
#if SMOKE
        menu.Opened += (_,_)=>{
            using var shot=new Bitmap(menu.Width,menu.Height);
            menu.DrawToBitmap(shot,menu.ClientRectangle);
            shot.Save("menu-page.png",System.Drawing.Imaging.ImageFormat.Png);
            BeginInvoke(()=>menu.Close());
        };
#endif
        menu.Closed += (_, _) => { if (IsHandleCreated) BeginInvoke(Finish); else Finish(); };
        // Allow the WebView2 event to unwind before WinForms takes mouse capture.
        BeginInvoke(() =>
        {
            if (done || view.IsDisposed || !view.Visible) { menu.Dispose(); Finish(); return; }
            try
            {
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
        });
    }
}
