using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using System.Drawing.Drawing2D;
namespace Search;

partial class Browser
{
    Panel? own;
    TextBox? ownSearch;
    CoreWebView2? ProfileView => web ?? live.FirstOrDefault(pair =>
        pair.Key.Profile == session.Profile && !pair.Key.Private && pair.Value.Core != null).Value?.Core;
    void ClearOwn()
    {
        var old = own; own = null; ownSearch = null; old?.Dispose();
    }
    void Settings() => OpenOwn("search://settings/" + SectionIds[settingsSection]);
    void OpenOwn(string address)
    {
        if (Address.Internal(address) is not string title) return;
        var target = session.Visible.FirstOrDefault(p => Address.Internal(p.Url) == title && p.Private == current.Private);
        if (target == null)
        {
            if (IsEmpty(current) && panes.Count == 1) target = current;
            else
            {
                target = new Page { Profile = session.Profile, Space = session.Space, Private = current.Private };
                session.Tabs.Add(target);
            }
        }
        target.Url = address; target.Title = title;
        SelectPage(target);
    }
    void RenderOwn()
    {
        ClearOwn();
        if (Address.Internal(current.Url) is not string title) return;
        var host = own = new Panel { Dock = DockStyle.Fill, BackColor = paper, ForeColor = ink, AutoScroll = true };
        stage.Controls.Add(host);
        host.BringToFront();
        if (title == "Settings")
        {
            int section = Array.IndexOf(SectionIds, new Uri(current.Url).AbsolutePath.Trim('/'));
            settingsSection = section < 0 ? 1 : section;
            SettingsPage(host);
        }
        else LibraryPage(host, title);
    }
    static Font PageFont(Control owner, float size, bool strong = false, string? face = null)
    {
        var font = new Font(face ?? (strong ? "Segoe UI Semibold" : "Segoe UI"), size * .75f);
        owner.Disposed += (_, _) => font.Dispose();
        return font;
    }
    void LibraryPage(Panel host, string title)
    {
        bool downloads = title == "Downloads", bookmarks = title == "Bookmarks";
        var source = downloads ? library.Downloads : bookmarks ? library.Bookmarks : library.History;
        Color muted = Surface.Gray(paper.GetBrightness() < .5 ? 148 : 140);
        var line = Surface.Gray(paper.GetBrightness() < .5 ? 51 : 232);
        var heading = new Label { Text = title, Font = PageFont(host, 22, true), AutoSize = true };
        var field = new Panel { BackColor = selected, Visible = !downloads };
        var search = new PromptBox { BackColor = selected, ForeColor = ink, BorderStyle = BorderStyle.None, Prompt = bookmarks ? "Search bookmarks" : "Search everywhere you have been" };
        ownSearch = search; EditMenu(search);
        field.Controls.Add(search);
        field.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(muted, 1.35f * DeviceDpi / 96);
            e.Graphics.DrawEllipse(pen, Px(13), Px(11), Px(8), Px(8));
            e.Graphics.DrawLine(pen, Px(20), Px(18), Px(23), Px(21));
        };
        var card = new AddressSurface { BackColor = paper };
        var empty = new Label { ForeColor = muted, TextAlign = ContentAlignment.MiddleLeft };
        var list = new ListBox { BackColor = paper, ForeColor = ink, BorderStyle = BorderStyle.None, IntegralHeight = false, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = Px(46), AccessibleName = title };
        var rule = new Panel { BackColor = line };
        var count = new Label { ForeColor = muted, Font = PageFont(host, 12), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        var buttons = new List<Button>();
        var small = PageFont(host, 11.5f);
        void Add(string text, Action action)
        {
            var b = Btn(text, action);
            b.Font = small; b.AutoEllipsis = false; b.TabStop = true;
            b.Size = new Size(TextRenderer.MeasureText(text, small).Width + Px(14), Px(24));
            b.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = Surface.Round(new(.5f, .5f, b.Width - 1, b.Height - 1), Px(12));
                using var pen = new Pen(line);
                e.Graphics.DrawPath(pen, path);
            };
            host.Controls.Add(b); buttons.Add(b);
        }
        List<Link> visible = [];
        void Fit()
        {
            if (host.IsDisposed) return;
            int width = Math.Clamp(host.ClientSize.Width - Px(100), Px(300), Px(620));
            int left = Math.Max(Px(12), (host.ClientSize.Width - width) / 2);
            heading.Location = new Point(left - Px(5), Px(40));
            field.SetBounds(left, Px(90), width, Px(32));
            using var round = Surface.Round(field.ClientRectangle, Px(10));
            var old = field.Region; field.Region = new Region(round); old?.Dispose();
            search.SetBounds(Px(32), (field.Height - search.PreferredHeight) / 2, width - Px(44), search.PreferredHeight);
            int y = Px(downloads ? 90 : 136);
            int height = visible.Count == 0 ? Px(52) : Math.Min(Px(12) + list.ItemHeight * visible.Count, Math.Max(Px(64), host.ClientSize.Height - y - Px(100)));
            card.SetBounds(left, y, width, height);
            empty.SetBounds(Px(12), Px(2), width - Px(24), height - Px(4));
            list.SetBounds(Px(6), Px(6), width - Px(12), height - Px(12));
            rule.SetBounds(left, card.Bottom + Px(18), width, 1);
            int x = left + width;
            foreach (var b in buttons) { x -= b.Width; b.Location = new Point(x, rule.Bottom + Px(14)); x -= Px(8); }
            count.SetBounds(left, rule.Bottom + Px(14), Math.Max(0, x - left), Px(24));
        }
        void RefreshList()
        {
            if (host.IsDisposed) return;
            var term = search.Text;
            visible = term.Length == 0 ? source.ToList() : source.Where(x => x.Matches(term)).ToList();
            list.BeginUpdate(); list.Items.Clear(); list.Items.AddRange(visible.ToArray()); list.EndUpdate();
            empty.Text = search.TextLength > 0 ? "Nothing matches." : downloads ? "Nothing downloaded yet." : bookmarks ? "Nothing kept yet. Add this page with Ctrl+Shift+B, or bring yours in below." : "Nothing yet.";
            count.Text = downloads ? (source.Count == 0 ? "Files land in " + (library.DownloadFolder == "" ? "Downloads" : Path.GetFileName(library.DownloadFolder)) : "Clearing the list leaves the files where they are") : source.Count + (bookmarks ? " bookmarks" : source.Count == 1 ? " page" : " pages");
            list.Visible = visible.Count > 0; empty.Visible = !list.Visible; Fit();
        }
        void PickLink(Link link)
        {
            if (downloads)
            {
                if (File.Exists(link.Url)) Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { "/select,", link.Url } });
                else MessageBox.Show(this, "This file is no longer in its download folder.", "Search");
            }
            else if (ModifierKeys.HasFlag(Keys.Control)) New(link.Url, current.Private);
            else Go(link.Url);
        }
        void RemoveLink(Link link)
        {
            source.Remove(link); Program.Dirty = true; if (bookmarks) RefreshFavorites(); RefreshList();
        }
        if (bookmarks)
        {
            Add("New Bookmark…", () =>
            {
                if (Ask("Address") is not string raw || Address.Resolve(raw, data.Engine) is not string url || !Address.Web(url)) return;
                if (Ask("Name", Address.Host(url)) is not string label || Ask("Folder (optional)") is not string group) return;
                source.Insert(0, new(label, url, group)); Program.Dirty = true; RefreshFavorites(); RefreshList();
            });
            Add("File…", ImportLinks); Add("Export…", () => ExportLinks(source));
        }
        else
        {
            if (!downloads || source.Count > 0) Add(downloads ? "Clear list" : "Clear…", () =>
            {
                if (downloads || Confirm("Clear the history of this profile?")) { source.Clear(); if (!downloads) library.Archive.Clear(); Program.Dirty = true; RefreshList(); }
            });
            if (!downloads) Add("Export…", () => ExportLinks(source));
            else if (live.Any(kv => kv.Key.Profile == session.Profile && kv.Value.Downloads > 0)) Add("In progress", () =>
            {
                var page = live.FirstOrDefault(kv => kv.Key.Profile == session.Profile && kv.Value.Downloads > 0).Key;
                if (page != null) { SelectPage(page); web?.OpenDefaultDownloadDialog(); }
            });
        }
        list.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= visible.Count) return;
            var link = visible[e.Index];
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var bg = new SolidBrush(paper); e.Graphics.FillRectangle(bg, e.Bounds);
            if (e.State.HasFlag(DrawItemState.Selected)) Surface.Fill(e.Graphics, e.Bounds, Px(8), selected);
            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
            var box = e.Bounds; box.Inflate(-Px(10), 0); box.Height = Px(21); box.Y += Px(2);
            TextRenderer.DrawText(e.Graphics, link.Title.Length > 0 ? link.Title : link.Url, Font, box, ink, flags);
            box.Y += Px(19);
            TextRenderer.DrawText(e.Graphics, (link.Group.Length > 0 ? link.Group + "    " : "") + link.Url, small, box, muted, flags);
        };
        list.MouseDown += (_, e) =>
        {
            int i = list.IndexFromPoint(e.Location); if (i < 0) return;
            var link = visible[i]; list.SelectedIndex = i;
            if (e.Button != MouseButtons.Right) return;
            var menu = Popup();
            Entry(menu, downloads ? "Show in Folder" : "Open", () => PickLink(link));
            if (!downloads) Entry(menu, "Open in New Tab", () => New(link.Url, current.Private));
            Entry(menu, downloads ? "Copy Path" : "Copy Address", () => Copy(link.Url));
            Rule(menu); Entry(menu, "Remove", () => RemoveLink(link)); menu.Show(list, e.Location);
        };
        list.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left && list.IndexFromPoint(e.Location) >= 0 && list.SelectedItem is Link link) PickLink(link); };
        list.KeyDown += (_, e) => { if (list.SelectedItem is Link link) { if (e.KeyCode == Keys.Enter) PickLink(link); if (e.KeyCode == Keys.Delete) RemoveLink(link); } };
        search.TextChanged += (_, _) => RefreshList();
        search.KeyDown += (_, e) =>
        {
            if (visible.Count == 0) return;
            if (e.KeyCode == Keys.Down) { list.Focus(); list.SelectedIndex = 0; e.SuppressKeyPress = true; }
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; PickLink(visible[0]); }
        };
        card.Controls.AddRange([list, empty]); host.Controls.AddRange([heading, field, card, rule, count]);
        host.Resize += (_, _) => Fit(); RefreshList(); if (!downloads) search.Focus();
    }
}
