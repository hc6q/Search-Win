using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Search;

partial class Browser
{
    Form Dialog(string title, int height)
    {
        var dialog = Card(title, 600, height + 54);
        var headerFont = Typography.UI(12.75f, true);
        dialog.Disposed += (_, _) => headerFont.Dispose();
        var header = new Label
        {
            Text = title,
            UseMnemonic = false,
            AutoEllipsis = true,
            Font = headerFont,
            TextAlign = ContentAlignment.MiddleLeft
        };
        header.SetBounds(Px(22), Px(10), Px(528), Px(34));
        dialog.Controls.Add(header);
        return dialog;
    }
    void Field(Form f, TextBox box, int y, int height, bool search = false)
    {
        var field = new AddressSurface { BackColor = paper };
        field.SetBounds(Px(22), Px(y), Px(556), Px(height));
        box.BorderStyle = BorderStyle.None;
        box.Font = Font;
        int left = search ? 34 : 12;
        box.SetBounds(Px(left), box.Multiline ? Px(9) : (field.Height - box.PreferredHeight) / 2, field.Width - Px(left + 12), field.Height - Px(18));
        EditMenu(box);
        if (search) field.Paint += (_, e) =>
        {
            using var pen = new Pen(Surface.Gray(144), 1.4f * DeviceDpi / 96);
            e.Graphics.DrawEllipse(pen, Px(13), Px(11), Px(10), Px(10));
            e.Graphics.DrawLine(pen, Px(22), Px(20), Px(26), Px(24));
        };
        field.Controls.Add(box); f.Controls.Add(field);
    }
    string? Ask(string title, string initial = "", bool multi = false)
    {
        using var f = Dialog(title, multi ? 355 : 98);
        var box = new TextBox { Text = initial, Multiline = multi, ScrollBars = multi ? ScrollBars.Vertical : ScrollBars.None, ForeColor = ink, BackColor = paper };
        Field(f, box, 54, multi ? 290 : 36);
        var ok = Btn("OK", () => f.DialogResult = DialogResult.OK);
        ok.SetBounds(Px(478), f.ClientSize.Height - Px(48), Px(100), Px(32));
        var cancel = Btn("Cancel", () => f.DialogResult = DialogResult.Cancel);
        cancel.SetBounds(Px(363), ok.Top, Px(110), ok.Height);
        Pill(ok, true); Pill(cancel); f.Controls.AddRange([ok, cancel]); f.ActiveControl = box; f.CancelButton = cancel;
        if (!multi) f.AcceptButton = ok;
        return f.ShowDialog(this) == DialogResult.OK ? box.Text.Trim() : null;
    }
    void Pill(Button button, bool primary = false)
    {
        button.TabStop = true;
        button.BackColor = primary ? ink : selected;
        button.ForeColor = primary ? paper : ink;
        button.FlatAppearance.MouseOverBackColor = primary ? Surface.Gray(paper.GetBrightness() < .5 ? 210 : 55) : Surface.Gray(paper.GetBrightness() < .5 ? 62 : 224);
        button.FlatAppearance.MouseDownBackColor = Surface.Gray(paper.GetBrightness() < .5 ? 100 : 160);
        Corners.Finish(button, 20);
    }
    bool Confirm(string text)
    {
        const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
        int height = TextRenderer.MeasureText(text, Font, new Size(Px(396), int.MaxValue), flags).Height;
        using var f = Card("Search", 440, Math.Max(156, 116 + (int)Math.Ceiling(height * 96d / DeviceDpi)));
        using var captionFont = Typography.UI(12.75f, true);
        var title = new Label { Text = "Search", AutoSize = true, Font = captionFont, Location = new(Px(19), Px(14)) };
        var body = new Label { Text = text, UseMnemonic = false };
        body.SetBounds(Px(19), Px(48), Px(402), height + Px(6));
        var cancel = Btn("Cancel", () => f.DialogResult = DialogResult.Cancel);
        var accept = Btn("Continue", () => f.DialogResult = DialogResult.OK);
        cancel.SetBounds(Px(200), f.ClientSize.Height - Px(48), Px(100), Px(30));
        accept.SetBounds(Px(308), cancel.Top, Px(110), Px(30));
        Pill(cancel); Pill(accept, true);
        f.Controls.AddRange([title, body, cancel, accept]);
        f.ActiveControl = cancel; f.CancelButton = cancel;
        return f.ShowDialog(this) == DialogResult.OK;
    }
    void Pick<T>(string title, IEnumerable<T> source, Func<T, string> label, Action<T> choose, Action<T>? delete = null,
        params (string name, Action action)[] extras)
    {
        PickAt(0,title,source,label,choose,delete,extras);
    }
    void PickAt<T>(int initial,string title, IEnumerable<T> source, Func<T,string> label,Action<T> choose,Action<T>? delete=null,params (string name,Action action)[] extras)
    {
        const int rowHeight = 34, top = 104, area = 340;
        using var f = Dialog(title, top + area + 18);
        var search = new PromptBox { Prompt = "Search", ForeColor = ink, BackColor = paper };
        Field(f, search, 54, 36);
        var card = new AddressSurface { BackColor = paper };
        card.SetBounds(Px(22), Px(top), Px(556), Px(area + 12));
        var list = new ListBox { ForeColor = ink, BackColor = paper, IntegralHeight = false, BorderStyle = BorderStyle.None };
        list.SetBounds(Px(6), Px(6), Px(544), Px(area));
        list.DrawMode = DrawMode.OwnerDrawFixed; list.ItemHeight = Px(rowHeight);
        var muted = Surface.Gray(paper.GetBrightness() < .5 ? 148 : 140);
        var empty = new Label { Bounds = list.Bounds, ForeColor = muted, TextAlign = ContentAlignment.MiddleCenter };
        card.Controls.AddRange([list, empty]);
        List<T> filtered = [];
        list.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= list.Items.Count) return;
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var bg = new SolidBrush(paper); e.Graphics.FillRectangle(bg, e.Bounds);
            if (e.State.HasFlag(DrawItemState.Selected)) Surface.Fill(e.Graphics, e.Bounds, Px(9), selected);
            var rect = e.Bounds; rect.Inflate(-Px(11), 0);
            InterfaceText.Draw(e.Graphics, list.Items[e.Index]?.ToString(), Font, rect, ink, TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        };
        var buttons = new FlowLayoutPanel { BackColor = paper, WrapContents = false };
        buttons.SetBounds(Px(22), f.Height - Px(46), Px(556), Px(34));
        var actions = new List<Button>();
        void Filter()
        {
            filtered = source.Where(x => label(x).Contains(search.Text, StringComparison.CurrentCultureIgnoreCase)).ToList();
            list.BeginUpdate(); list.Items.Clear();
            list.Items.AddRange(filtered.Select(label).ToArray());
            if (filtered.Count > 0) list.SelectedIndex = search.TextLength==0 ? Math.Min(initial,filtered.Count-1) : 0;
            list.EndUpdate();
            empty.Text = search.TextLength > 0 ? "Nothing matches." : "Nothing yet.";
            empty.Visible = filtered.Count == 0; list.Visible = filtered.Count > 0;
            foreach (var action in actions) action.Enabled = filtered.Count > 0;
        }
        Action? next = null;
        void Finish(Action a) { next = a; f.Close(); }
        void SelectItem()
        {
            if (list.SelectedIndex < 0) return;
            T x = filtered[list.SelectedIndex]; Finish(() => choose(x));
        }
        void Remove()
        {
            if (delete == null || list.SelectedIndex < 0) return;
            delete(filtered[list.SelectedIndex]); Program.Dirty = true; Filter();
        }
        void Button(string name, Action a, bool needsItem = false)
        {
            var b = Btn(name, a); b.BackColor = selected; b.Size = new Size(Px(Math.Min(108, 530 / (extras.Length + (delete == null ? 1 : 2)))), Px(30));
            b.TabStop = true; b.Margin = new Padding(0, 0, Px(5), 0);
            Corners.Finish(b, 12);
            buttons.Controls.Add(b); if (needsItem) actions.Add(b);
        }
        Button("Select", SelectItem, true);
        if (delete != null) Button("Remove", Remove, true);
        foreach (var (name, a) in extras) Button(name, () => Finish(a));
        search.TextChanged += (_, _) => Filter();
        search.KeyDown += (_, e) => { if (e.KeyCode == Keys.Down) { list.Focus(); e.SuppressKeyPress = true; } };
        list.DoubleClick += (_, _) => SelectItem();
        list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) Remove(); };
        f.KeyPreview = true;
        f.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) f.Close();
            if (e.KeyCode == Keys.Enter && f.ActiveControl is not System.Windows.Forms.Button) { e.SuppressKeyPress = true; SelectItem(); }
        };
        f.Controls.AddRange([card, buttons]); Filter();
        f.ActiveControl = search;
        f.ShowDialog(this);
        next?.Invoke();
    }
    void Bookmark()
    {
        if (!Address.Web(current.Url)) return;
        if (Ask("Nome do favorito", current.Label) is not string name || Ask("Pasta (opcional)") is not string folder) return;
        library.Bookmarks.RemoveAll(x => x.Url == current.Url);
        library.Bookmarks.Insert(0, new(name, current.Url, folder)); RefreshFavorites(); Program.Dirty = true;
    }
    void Bookmarks() => OpenOwn("search://bookmarks");
    void History() => OpenOwn("search://history");
    void Downloads() => OpenOwn("search://downloads");
    void ImportLinks()
    {
        using var d = new OpenFileDialog { Filter = "Favoritos HTML|*.html;*.htm" };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        var imported = BookmarkFile.Parse(File.ReadAllText(d.FileName));
        library.Bookmarks = library.Bookmarks.Concat(imported).DistinctBy(x => x.Url).ToList();
        Program.Dirty = true; RefreshFavorites(); Bookmarks();
    }
    void ExportLinks(List<Link> links)
    {
        using var d = new SaveFileDialog { Filter = "HTML|*.html", FileName = "Search.html" };
        if (d.ShowDialog(this) == DialogResult.OK) File.WriteAllText(d.FileName, BookmarkFile.Render(links));
    }
    async void Screenshot()
    {
        if (web is not { } c) return;
        using var d = new SaveFileDialog { Filter = "PNG|*.png" };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        var source = current;
        using var stream = File.Create(d.FileName);
        await c.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
        if (data.KeepScreenshots && !source.Private)
        {
            data.Profiles[source.Profile].Downloads.Insert(0, new(Path.GetFileName(d.FileName), d.FileName));
            Program.Dirty = true;
        }
    }
    async void Pdf()
    {
        if (web is not { } c) return;
        using var d = new SaveFileDialog { Filter = "PDF|*.pdf" };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            if (!await PrintPdf(c,d.FileName)) MessageBox.Show(this,"Falha ao gerar PDF.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or IOException or ArgumentException or UnauthorizedAccessException)
        {
            if (!IsDisposed) MessageBox.Show(this,"Falha ao gerar PDF. Confira o destino e tente novamente.");
        }
    }

    void PrintViaWindows()
    {
        if (web is not {} page) return;
        try { page.ShowPrintUI(CoreWebView2PrintDialogKind.System); }
        catch (Exception ex) when (ex is InvalidOperationException or NotImplementedException or System.Runtime.InteropServices.COMException)
        {
            MessageBox.Show(this,"The Windows print dialog could not open. Try Print or Export as PDF.","Search");
        }
    }

    static Task<bool> PrintPdf(CoreWebView2 c,string path)
    {
        var settings=c.Environment.CreatePrintSettings();
        settings.MarginTop=settings.MarginBottom=settings.MarginLeft=settings.MarginRight=.25;
        return c.PrintToPdfAsync(path,settings);
    }
    void Hidden()
    {
        if (web == null) return;
        var r = Rules(current);
        Pick("Selecione para restaurar", r.Hidden, x => x, x => { r.Hidden.Remove(x); UpdateRules(); });
    }
    void SiteMenu()
    {
        if (web == null || current.Host == "") return;
        var r = Rules(current);
        var m = Popup();
        void Option(string name, bool on, Action a) => Entry(m, name, () => { a(); UpdateRules(); }, check: on);
        Option("Block Ads and Trackers", !r.NoShield, () => r.NoShield = !r.NoShield);
        if (data.LimitFingerprinting)
            Option("Allow Canvas and WebGL readback",r.AllowPixelReadback,()=> r.AllowPixelReadback = !r.AllowPixelReadback);
        if (data.LimitFontEnumeration)
            Option("Allow font enumeration",r.AllowFontEnumeration,()=> r.AllowFontEnumeration = !r.AllowFontEnumeration);
        PictureOption(m);
        Option("Keep Awake", r.Awake, () => r.Awake = !r.Awake);
        Option("Darken This Site", r.Darken, () => r.Darken = !r.Darken);
        Option("Allow Pop-ups", r.Popups, () => r.Popups = !r.Popups);
        Rule(m);
        if (!current.Private) Entry(m, "Open Links from This Site in Space…", () =>
        {
            string host = current.Host;
            Pick("Destino para " + host, SpaceNames(), x => x, x => { library.Routes[host] = x; Program.Dirty = true; }, null,
                ("Remover", () => { library.Routes.Remove(host); Program.Dirty = true; }
            ));
        });
        Entry(m, "Hidden Elements…", Hidden);
        Entry(m, "Custom CSS…", () => { if (Ask("CSS · " + current.Host, r.Css, true) is string css) { r.Css = css; UpdateRules(); } });
        Entry(m, "User Script…", () =>
        {
            if (Confirm("Scripts podem ler e alterar as páginas deste domínio. Continuar?") && Ask("JavaScript · " + current.Host, r.Script, true) is string js)
            { r.Script = js; UpdateRules(); }
        });
        Rule(m);
        Entry(m, "Clear Cookies for This Site…", () =>
        {
            if (Confirm("Limpar cookies de " + current.Host + "?")) { web?.CookieManager.DeleteCookies(null, current.Url); web?.Reload(); }
        });
        m.Show(Cursor.Position);
    }
    List<Choice> Choices()
    {
        List<Choice> items = [];
        void Item(int section, string title, Action run) => items.Add(new(section, title, run));
        void Toggle(int section, string title, bool on, Action run) => items.Add(new(section, title, run, on));
        Item(0, "Release notes", () => New("https://github.com/hc6q/Search-Win/releases"));
        Toggle(4, "Show Home bookmarks on new tabs", data.HomeGrid, () => data.HomeGrid = !data.HomeGrid);
        Item(5, "Site search shortcuts", SearchKeys);
        Item(4, "Switch tab bar position", () => { session.Side = !session.Side; session.Folded = false; });
        Toggle(6, "Live Folders · RSS and Atom", data.LiveFolders, () => { data.LiveFolders = !data.LiveFolders; if (data.LiveFolders) PopulateFeeds(); });
        Toggle(4, "Icons only", Compact, ToggleIcons);
        Toggle(4, "Sidebar on the right", session.RightSide, () => { session.RightSide = !session.RightSide; session.Side = true; session.Folded = false; LayoutFrame(); });
        Item(4, "Close inactive restored tabs · " + (data.CloseAfterHours == 0 ? "Never" : data.CloseAfterHours + " h"), ConfigureArchive);
        Item(4, "Reset sidebar width", () => session.SideWidth = 232);
        Toggle(6,"Space name above the tabs",data.SpaceNameAboveTabs,()=>data.SpaceNameAboveTabs=!data.SpaceNameAboveTabs);
        if (data.SpaceNameAboveTabs)
            Toggle(6,"Fold pins under the space’s name",data.CollapseSpacePins,()=>data.CollapseSpacePins=!data.CollapseSpacePins);
        Item(6, "Edit Space…", EditSpace);
        if (SpaceNames().Skip(1).Any())
            foreach (var space in SpaceNames()) Item(6,"Delete Space · "+space+"…",()=>DeleteSpace(space));
        Toggle(5,"Float a playing video when I scroll past it",data.FloatOnScroll,()=>{data.FloatOnScroll=!data.FloatOnScroll;RefreshVideoRules();});
        Toggle(5,"Smoother speed changes",data.SmoothSpeed,()=>data.SmoothSpeed=!data.SmoothSpeed);
        Item(6, "Spaces and profiles", Spaces);
        Item(9, "Manage extensions", Extensions);
        Item(9, "Restore extension preferences…", ImportPreferenceFiles);
        Item(9, "Open extension restore tools…", RestoreAddon);
        Item(11, $"Search for Windows · Alpha {Updates.Current} · hc6q", () => New("https://github.com/hc6q/Search-Win"));
        Toggle(11, "Automatic updates", data.AutoUpdates, Updates.Toggle);
        Item(11, Updates.Label, () => Updates.Check());
        Item(11, "Graphics and media test", HardwareTest);
        Item(5, "Search engine", () => Pick("Pesquisa", Address.Engines, x => Address.Host(x), x => { data.Engine = x; }, null, ("Personalizar", () =>
        {
            var s = Ask("URL HTTPS · use %s para a consulta", data.Engine)?.Replace("{searchTerms}", "%s");
            if (s != null && s.StartsWith("https://") && s.Contains("%s") && Address.Web(s.Replace("%s", "abc"))) data.Engine = s;
        }
        )));
        Toggle(5, "Suggestions from your search engine", data.Suggestions, () => data.Suggestions = !data.Suggestions);
        Toggle(8, "Strict tracking prevention",data.StrictTracking,()=>data.StrictTracking = !data.StrictTracking);
        Toggle(8, "Limit fingerprinting",data.LimitFingerprinting,()=> { data.LimitFingerprinting = !data.LimitFingerprinting; UpdateRules(false); });
        Toggle(8,"Limit font enumeration",data.LimitFontEnumeration,()=> { data.LimitFontEnumeration = !data.LimitFontEnumeration; UpdateRules(false); });
        Item(8, "Fingerprinting exceptions", () =>
        {
            var allowed = new List<(string label, Action remove)>();
            foreach (var (host,site) in library.Sites.OrderBy(pair=>pair.Key))
            {
                if (site.AllowPixelReadback) allowed.Add((host+" · Canvas and WebGL",()=>site.AllowPixelReadback=false));
                if (site.AllowFontEnumeration) allowed.Add((host+" · Fonts",()=>site.AllowFontEnumeration=false));
            }
            if (allowed.Count == 0) { MessageBox.Show(this,"No exceptions. Use Site Information on a website to add one.","Fingerprinting exceptions"); return; }
            Pick("Select an exception to remove",allowed,pair=>pair.label,pair=>
            {
                pair.remove();
                UpdateRules(false);
            });
        });
        Toggle(8, "Block ads and trackers", data.Shield, () => { data.Shield = !data.Shield; UpdateRules(); });
        Item(8, "Blocked domains", () =>
        {
            if (Ask("Um domínio por linha · reabra o navegador para aplicar", string.Join(Environment.NewLine, data.Blocked), true) is string s)
                data.Blocked = s.ToLowerInvariant().Split('\n').Select(x => x.Trim()).Where(x => Uri.CheckHostName(x) == UriHostNameType.Dns && x.Contains('.')).Distinct().ToList();
        });
        Toggle(2, "Window buttons on the right", data.WindowButtonsRight, () => data.WindowButtonsRight = !data.WindowButtonsRight);
        Toggle(2, "Show Toolbar", data.Toolbar, () => data.Toolbar = !data.Toolbar);
        Toggle(2, "Reduce animations", data.ReduceAnimations, () => data.ReduceAnimations = !data.ReduceAnimations);
        Toggle(2, "Show pages as cards", data.Cards, () => data.Cards = !data.Cards);
        Toggle(2, "Bookmarks in the column of icons", data.BookmarksInIcons, () => data.BookmarksInIcons=!data.BookmarksInIcons);
        Toggle(6, "Show pin folders in the horizontal tab bar", data.HorizontalPinFolders, () => data.HorizontalPinFolders=!data.HorizontalPinFolders);
        Toggle(2, "Bookmarks bar", data.BookmarksBar, () => { data.BookmarksBar = !data.BookmarksBar; foreach (var b in Program.Open) b.LayoutFrame(); });
        Item(2, "Appearance · " + data.Theme, () => Pick("Tema", new[] { "Sistema", "Claro", "Escuro" }, x => x, x => data.Theme = x));
        Item(3, "Choose a background image", () =>
        {
            using var d = new OpenFileDialog { Filter = "Imagens|*.png;*.jpeg;*.jpg;*.bmp" };
            if (d.ShowDialog(this) == DialogResult.OK) data.Wallpaper = d.FileName;
        });
        Item(3, "Background colour", () => { using var d = new ColorDialog(); if (d.ShowDialog(this) == DialogResult.OK) data.Wallpaper = $"#{d.Color.R:X2}{d.Color.G:X2}{d.Color.B:X2}"; });
        Item(3, "Reset background", () => data.Wallpaper = "");
        Item(4, "Sleep unused tabs · " + data.SleepMinutes + " min", () =>
        {
            if (int.TryParse(Ask("Minutos sem uso · 0 desativa", data.SleepMinutes.ToString()), out int mins) && mins >= 0) data.SleepMinutes = mins;
        });
        Toggle(7, "Offer to save passwords", data.Passwords, () => data.Passwords = !data.Passwords);
        Toggle(7, "Autofill forms", data.Forms, () => data.Forms = !data.Forms);
        Item(7, "Windows Hello and security keys…", CheckWindowsHello);
        if (HasPasskeySettings())
            Item(7, "Manage passkeys in Windows…", ()=>OpenSignInSettings(true));
        Item(1, "Resource controls · RAM, CPU and bandwidth", ResourcesPanel);
        Item(8, "Clear browsing data and cache", async () =>
        {
            try { await CleanProfile(); }
            catch (Exception error) { if (!IsDisposed) MessageBox.Show(this,error.Message,"Clear browsing data"); }
        });
        Item(10, "Text replacements…", TextReplacements);
        Item(10, "Shortcuts", () => Pick("Editar atalhos", commands.ToList(), x => x.Value.name + "    " + new KeysConverter().ConvertToString(x.Key), x =>
        {
            var converter = new KeysConverter();
            if (Ask("Atalho · exemplo Ctrl+Shift+G", converter.ConvertToString(x.Key) ?? "") is not string s) return;
            try
            {
                if (converter.ConvertFromString(s) is Keys k && !commands.ContainsKey(k) && (k & Keys.Modifiers) != 0)
                    data.Shortcuts[x.Value.name] = k.ToString();
            }
            catch { MessageBox.Show("Atalho inválido."); }
            foreach (var b in Program.Open) b.BindKeys();
        }, null, ("Restaurar", () => { data.Shortcuts.Clear(); foreach (var b in Program.Open) b.BindKeys(); }
        )));
        Item(1, "Set Search as default browser", () =>
        {
            if (Confirm("Registrar o Search para HTTP e HTTPS neste usuário e abrir os aplicativos padrão?")) Desktop.Register();
        });
        Item(1, "Email links open in", () =>
        {
            var menu = Popup();
            foreach (string client in Webmail.Clients)
                Entry(menu, client, () => { data.MailClient = client; Program.Dirty = true; if (own != null) RenderOwn(); }, check: data.MailClient == client);
            menu.Show(Cursor.Position);
        });
        Item(1, "Import from another browser", ImportBrowser);
        Item(1, "Save to", Folder);
        Toggle(1, "Ask where to save each file", data.AskDownload, () => data.AskDownload = !data.AskDownload);
        Item(8, "Site permissions", Permissions);
        Toggle(10, "New tab from any app · Ctrl+Alt+Space", data.GlobalKey, () => { data.GlobalKey = !data.GlobalKey; Program.Open[0].ActivateHotKey(); });
        Item(6, "Import and export Search data", () => Pick("JSON · Mac e Windows", new[] { "Importar espaços", "Exportar espaços", "Importar configurações", "Exportar configurações" }, x => x, x => TransferFile(x.EndsWith("espaços"), x.StartsWith("Exportar"))));
        if (data.AskDownload) Toggle(1, "Remember the last download folder", data.RememberDownloadFolder, () => data.RememberDownloadFolder = !data.RememberDownloadFolder);
        Toggle(1, "Confirm before quitting", data.ConfirmQuit, () => data.ConfirmQuit = !data.ConfirmQuit);
        Toggle(1, "Preview Markdown files", data.PreviewMarkdown, () => data.PreviewMarkdown = !data.PreviewMarkdown);
        Toggle(1, "Show screenshots in Downloads", data.KeepScreenshots, () => data.KeepScreenshots = !data.KeepScreenshots);
        Toggle(1, "Always on top", TopMost, () => TopMost = !TopMost);
        return items;
    }
}
