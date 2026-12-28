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
        var dialog = Card(title, 620, height + 42);
        var header = new Label
        {
            Text = title,
            UseMnemonic = false,
            AutoEllipsis = true,
            Font = new Font("Segoe UI Semibold", 10.5f),
            TextAlign = ContentAlignment.MiddleLeft
        };
        header.SetBounds(Px(18), Px(6), Px(548), Px(34));
        dialog.Controls.Add(header);
        return dialog;
    }
    string? Ask(string title, string initial = "", bool multi = false)
    {
        using var f = Dialog(title, multi ? 355 : 98);
        var box = new TextBox { Text = initial, Multiline = multi, ScrollBars = multi ? ScrollBars.Vertical : ScrollBars.None, ForeColor = ink, BackColor = paper };
        box.SetBounds(Px(16), Px(57), Px(588), Px(multi ? 280 : 32));
        var ok = Btn("OK", () => f.DialogResult = DialogResult.OK);
        ok.SetBounds(Px(505), f.ClientSize.Height - Px(45), Px(100), Px(32));
        var cancel = Btn("Cancelar", () => f.DialogResult = DialogResult.Cancel);
        cancel.SetBounds(Px(390), ok.Top, Px(110), ok.Height);
        f.Controls.AddRange([box, ok, cancel]); f.ActiveControl = box; f.CancelButton = cancel;
        if (!multi) f.AcceptButton = ok;
        return f.ShowDialog(this) == DialogResult.OK ? box.Text.Trim() : null;
    }
    bool Confirm(string text) => MessageBox.Show(this, text, "Search", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    void Pick<T>(string title, IEnumerable<T> source, Func<T, string> label, Action<T> choose, Action<T>? delete = null,
        params (string name, Action action)[] extras)
    {
        using var f = Dialog(title, 465);
        var search = new TextBox { PlaceholderText = "Pesquisar", ForeColor = ink, BackColor = paper };
        search.SetBounds(Px(14), Px(56), Px(592), Px(30));
        var list = new ListBox { ForeColor = ink, BackColor = paper, IntegralHeight = false, HorizontalScrollbar = true, BorderStyle = BorderStyle.None };
        list.SetBounds(Px(14), Px(98), Px(592), Px(342));
        list.DrawMode = DrawMode.OwnerDrawFixed; list.ItemHeight = Px(34);
        list.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= list.Items.Count) return;
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var bg = new SolidBrush(paper); e.Graphics.FillRectangle(bg, e.Bounds);
            if (e.State.HasFlag(DrawItemState.Selected)) Surface.Fill(e.Graphics, e.Bounds, Px(9), selected);
            var rect = e.Bounds; rect.Inflate(-Px(11), 0);
            TextRenderer.DrawText(e.Graphics, list.Items[e.Index]?.ToString(), Font, rect, ink, TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Px(48), Padding = new Padding(Px(10), 0, 0, 0) };
        List<T> filtered = [];
        void Filter()
        {
            filtered = source.Where(x => label(x).Contains(search.Text, StringComparison.CurrentCultureIgnoreCase)).ToList();
            list.BeginUpdate(); list.Items.Clear();
            list.Items.AddRange(filtered.Select(label).ToArray());
            if (filtered.Count > 0) list.SelectedIndex = 0;
            list.EndUpdate();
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
        void Button(string name, Action a)
        {
            var b = Btn(name, a); b.BackColor = selected; b.Size = new Size(Px(110), Px(34)); buttons.Controls.Add(b);
        }
        Button("Selecionar", SelectItem);
        if (delete != null) Button("Excluir", Remove);
        foreach (var (name, a) in extras) Button(name, () => Finish(a));
        search.TextChanged += (_, _) => Filter();
        search.KeyDown += (_, e) => { if (e.KeyCode == Keys.Down) { list.Focus(); e.SuppressKeyPress = true; } };
        list.DoubleClick += (_, _) => SelectItem();
        list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) Remove(); };
        f.KeyPreview = true;
        f.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) f.Close();
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SelectItem(); }
        };
        f.Controls.AddRange([search, list, buttons]); f.ActiveControl = search; Filter(); f.ShowDialog(this);
        next?.Invoke();
    }
    void Bookmark()
    {
        if (!Address.Web(current.Url)) return;
        if (Ask("Nome do favorito", current.Label) is not string name || Ask("Pasta (opcional)") is not string folder) return;
        library.Bookmarks.RemoveAll(x => x.Url == current.Url);
        library.Bookmarks.Insert(0, new(name, current.Url, folder)); RefreshFavorites(); Program.Dirty = true;
    }
    void Bookmarks() => Pick("Favoritos", library.Bookmarks, x => x.ToString(), x => Go(x.Url), x => { library.Bookmarks.Remove(x); RefreshFavorites(); },
        ("Adicionar", Bookmark), ("Importar", ImportLinks), ("Exportar", () => ExportLinks(library.Bookmarks)));
    void History() => Pick("Histórico", library.History, x => x.ToString(), x => Go(x.Url), x => library.History.Remove(x),
        ("Limpar", () => { if (Confirm("Limpar histórico deste perfil?")) { library.History.Clear(); Program.Dirty = true; } }
    ),
        ("Exportar", () => ExportLinks(library.History)));
    void Downloads() => Pick("Downloads concluídos", library.Downloads, x => x.ToString(), x =>
    {
        if (File.Exists(x.Url)) Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { "/select,", x.Url } });
    }, x => library.Downloads.Remove(x), ("Em andamento", () => web?.OpenDefaultDownloadDialog()));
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
        using var stream = File.Create(d.FileName);
        await c.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
    }
    async void Pdf()
    {
        if (web is not { } c) return;
        using var d = new SaveFileDialog { Filter = "PDF|*.pdf" };
        if (d.ShowDialog(this) == DialogResult.OK && !await c.PrintToPdfAsync(d.FileName)) MessageBox.Show("Falha ao gerar PDF.");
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
        var m = new ContextMenuStrip();
        void Option(string name, bool on, Action a) => m.Items.Add((on ? "✓   " : "     ") + name, null, (_, _) => { a(); UpdateRules(); });
        Option("Bloquear anúncios", !r.NoShield, () => r.NoShield = !r.NoShield);
        Option("Manter ativo", r.Awake, () => r.Awake = !r.Awake);
        Option("Permitir pop-ups", r.Popups, () => r.Popups = !r.Popups);
        if (!current.Private) m.Items.Add("Abrir links deste site no espaço…", null, (_, _) =>
        {
            string host = current.Host;
            Pick("Destino para " + host, SpaceNames(), x => x, x => { library.Routes[host] = x; Program.Dirty = true; }, null,
                ("Remover", () => { library.Routes.Remove(host); Program.Dirty = true; }
            ));
        });
        m.Items.Add("Elementos ocultos", null, (_, _) => Hidden());
        m.Items.Add("CSS personalizado", null, (_, _) => { if (Ask("CSS · " + current.Host, r.Css, true) is string css) { r.Css = css; UpdateRules(); } });
        m.Items.Add("Script do usuário", null, (_, _) =>
        {
            if (Confirm("Scripts podem ler e alterar as páginas deste domínio. Continuar?") && Ask("JavaScript · " + current.Host, r.Script, true) is string js)
            { r.Script = js; UpdateRules(); }
        });
        m.Items.Add("Limpar cookies deste site", null, (_, _) =>
        {
            if (Confirm("Limpar cookies de " + current.Host + "?")) { web?.CookieManager.DeleteCookies(null, current.Url); web?.Reload(); }
        });
        m.Show(Cursor.Position);
    }
    async void Extensions()
    {
        if (web is not { } c || current.Private) { MessageBox.Show("Abra uma página em uma aba normal."); return; }
        var profile = c.Profile;
        var all = await profile.GetBrowserExtensionsAsync();
        Pick("Extensões · selecione para ativar/desativar", all, x => (x.IsEnabled ? "✓  " : "    ") + x.Name, async x => await x.EnableAsync(!x.IsEnabled),
            null, ("Loja Chrome", () => _ = InstallFromStore(profile)), ("Pasta local", async () =>
            {
                using var d = new FolderBrowserDialog();
                if (d.ShowDialog(this) == DialogResult.OK && Confirm("A extensão poderá acessar seus sites. Confiar nesta pasta?"))
                    await profile.AddBrowserExtensionAsync(d.SelectedPath);
            }
        ), ("Remover", () => Pick("Remover", all, x => x.Name, async x => await RemoveExtension(profile, x))));
    }
    List<Choice> Choices()
    {
        List<Choice> items = [];
        void Item(int section, string title, Action run) => items.Add(new(section, title, run));
        void Toggle(int section, string title, bool on, Action run) => items.Add(new(section, title, run, on));
        Item(0, "Release notes", () => New("https://github.com/hc6q/Search-Win/releases"));
        Item(4, "Switch tab bar position", () => { session.Side = !session.Side; session.Folded = false; });
        Item(6, "Spaces and profiles", Spaces);
        Item(9, "Manage extensions", Extensions);
        Item(11, "Search for Windows · hc6q", () => New("https://github.com/hc6q/Search-Win"));
        Item(5, "Search engine", () => Pick("Pesquisa", Address.Engines, x => Address.Host(x), x => { data.Engine = x; }, null, ("Personalizar", () =>
        {
            var s = Ask("URL HTTPS · use %s para a consulta", data.Engine)?.Replace("{searchTerms}", "%s");
            if (s != null && s.StartsWith("https://") && s.Contains("%s") && Address.Web(s.Replace("%s", "abc"))) data.Engine = s;
        }
        )));
        Toggle(5, "Suggestions from your search engine", data.Suggestions, () => data.Suggestions = !data.Suggestions);
        Toggle(8, "Block ads and trackers", data.Shield, () => { data.Shield = !data.Shield; UpdateRules(); });
        Item(8, "Blocked domains", () =>
        {
            if (Ask("Um domínio por linha · reabra o navegador para aplicar", string.Join(Environment.NewLine, data.Blocked), true) is string s)
                data.Blocked = s.ToLowerInvariant().Split('\n').Select(x => x.Trim()).Where(x => Uri.CheckHostName(x) == UriHostNameType.Dns && x.Contains('.')).Distinct().ToList();
        });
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
        Item(8, "Clear browsing data", async () =>
        {
            if (web is { } c && !current.Private && Confirm("Excluir cookies, cache, senhas e histórico do perfil atual?"))
            {
                library.History.Clear(); library.Downloads.Clear(); await c.Profile.ClearBrowsingDataAsync();
            }
        });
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
        Item(1, "Downloads folder", Folder);
        Item(8, "Site permissions", Permissions);
        Toggle(10, "New tab from any app · Ctrl+Alt+Space", data.GlobalKey, () => { data.GlobalKey = !data.GlobalKey; Program.Open[0].ActivateHotKey(); });
        Item(6, "Import and export Search data", () => Pick("JSON · Mac e Windows", new[] { "Importar espaços", "Exportar espaços", "Importar configurações", "Exportar configurações" }, x => x, x => TransferFile(x.EndsWith("espaços"), x.StartsWith("Exportar"))));
        Toggle(1, "Always on top", TopMost, () => TopMost = !TopMost);
        return items;
    }
}
