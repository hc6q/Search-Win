using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using System.Drawing.Drawing2D;
namespace Search;

partial class Browser
{
    // Compose the settings children together before exposing the frame.
    // Scope WS_EX_COMPOSITED to this tree so WebView2 stays on its own surface.
    sealed class SettingsHost : BufferedPanel
    {
        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= 0x02000000;
                return parameters;
            }
        }
    }
    sealed class LibraryHost : BufferedPanel
    {
        public Action? UpdateColors;
        bool pending;
        public void QueueColors()
        {
            if(pending || !IsHandleCreated || Disposing || IsDisposed) return;
            pending=true;
            BeginInvoke(new Action(()=>
            {
                pending=false;
                if(!IsDisposed && !Disposing) UpdateColors?.Invoke();
            }));
        }
    }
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
            if (IsEmpty(current) && current.AddressDraft==null && panes.Count == 1) target = current;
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
        if (Address.Internal(current.Url) is not string title) { ClearOwn(); return; }
        // Keep the previous surface intact while building the new control tree.
        var previous = own;
        ownSearch = null;
        BufferedPanel host = title == "Settings" ? new SettingsHost() : new LibraryHost();
        host.Visible = false;
        host.Size = stage.ClientSize;
        host.Dock = DockStyle.Fill;
        host.BackColor = paper;
        host.ForeColor = ink;
        host.AutoScroll = title != "Settings";
        stage.Controls.Add(host);
        if (title == "Settings")
        {
            int section = Array.IndexOf(SectionIds, new Uri(current.Url).AbsolutePath.Trim('/'));
            settingsSection = section < 0 ? 1 : section;
            SettingsPage(host);
        }
        else LibraryPage(host, title, SystemInformation.HighContrast);
        own = host;
        host.BringToFront();
        host.Show();
        if (ownSearch?.CanFocus == true) ownSearch.Focus();
        host.Refresh();
        previous?.Dispose();
    }
    static Font PageFont(Control owner, float size, bool strong = false, string? face = null)
    {
        var font = strong && size >= 16 && face == null ? Typography.Heading(size * .75f) : face == null ? Typography.UI(size * .75f, strong) : new Font(face, size * .75f);
        owner.Disposed += (_, _) => font.Dispose();
        return font;
    }
    void LibraryPage(Panel host, string title, bool highContrast)
    {
        bool downloads = title == "Downloads", bookmarks = title == "Bookmarks";
        var source = downloads ? library.Downloads : bookmarks ? library.Bookmarks : library.History;
        Color paper,ink,selected,fieldColor,muted,line;
        void Palette()
        {
            paper=highContrast ? SystemColors.Window : this.paper;
            ink=highContrast ? SystemColors.WindowText : this.ink;
            selected=highContrast ? SystemColors.Highlight : this.selected;
            fieldColor=highContrast ? paper : selected;
            muted=highContrast ? ink : Surface.Gray(paper.GetBrightness()<.5 ? 148 : 105);
            line=highContrast ? ink : Surface.Gray(paper.GetBrightness()<.5 ? 51 : 232);
            host.BackColor=paper;
            host.ForeColor=ink;
        }
        Palette();
        var heading = new InterfaceLabel { Text = title, Font = PageFont(host, 22, true), AutoSize = true };
        var field = new Panel { BackColor = fieldColor, Visible = !downloads };
        var search = new PromptBox { BackColor = fieldColor, ForeColor = ink, BorderStyle = BorderStyle.None, Prompt = bookmarks ? "Search bookmarks" : "Search everywhere you have been" };
        search.AccessibleName=search.Prompt;
        ownSearch = search; EditMenu(search);
        field.Controls.Add(search);
        field.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(muted, 1.35f * DeviceDpi / 96);
            if(highContrast)
            {
                using var outline=Surface.Round(new(.5f,.5f,field.Width-1,field.Height-1),Px(10));
                e.Graphics.DrawPath(pen,outline);
            }
            e.Graphics.DrawEllipse(pen, Px(13), Px(11), Px(8), Px(8));
            e.Graphics.DrawLine(pen, Px(20), Px(18), Px(23), Px(21));
        };
        Corners.Finish(field, 10);
        var card = new AddressSurface { BackColor = paper, Radius = 11 };
        var empty = new InterfaceLabel { ForeColor = muted, TextAlign = ContentAlignment.MiddleLeft };
        var list = new ListBox { Name = "LibraryItems", BackColor = paper, ForeColor = ink, BorderStyle = BorderStyle.None, IntegralHeight = false, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = Px(46), AccessibleName = title };
        var rule = new Panel { BackColor = line };
        var count = new InterfaceLabel { ForeColor = muted, Font = PageFont(host, 12), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        var buttons = new List<Button>();
        var bring = new InterfaceLabel { Text = "Bring in from", ForeColor = muted, Font = count.Font, TextAlign = ContentAlignment.MiddleLeft, Visible = bookmarks };
        host.Controls.Add(bring);
        var small = Typography.Medium(8.625f);
        var bodyFont = Typography.Medium(9.75f);
        empty.Font = bodyFont;
        host.Disposed += (_, _) => { small.Dispose(); bodyFont.Dispose(); };
        SettingButton Add(string text, Action action)
        {
            var b = new SettingButton(action) { Text = text, AccessibleName = text, BackColor = paper, ForeColor = ink };
            b.Font = small; b.AutoEllipsis = false; b.TabStop = true;
            using var metrics = host.CreateGraphics();
            b.Size = new Size(InterfaceText.Width(metrics, text, small) + Px(19), Px(24));
            b.Render += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = Surface.Round(new(.5f, .5f, b.Width - 1, b.Height - 1), Px(12));
                using var pen = new Pen(line);
                if (b.Hot) Surface.Fill(e.Graphics, b.ClientRectangle, Px(12), selected);
                e.Graphics.DrawPath(pen, path);
                InterfaceText.Draw(e.Graphics, text, small, b.ClientRectangle, highContrast && b.Hot ? SystemColors.HighlightText : ink, TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            };
            host.Controls.Add(b); buttons.Add(b); return b;
        }
        List<Link> visible = [];
        void Fit()
        {
            if (host.IsDisposed) return;
            int width = Math.Clamp(host.ClientSize.Width - Px(100), Px(300), Px(620));
            int left = Math.Max(Px(12), (host.ClientSize.Width - width) / 2);
            heading.Location = new Point(left - Px(4), Px(44));
            field.SetBounds(left, Px(90), width, Px(32));
            search.SetBounds(Px(32), (field.Height - search.PreferredHeight) / 2, width - Px(44), search.PreferredHeight);
            int y = Px(downloads ? 90 : 136);
            int height = visible.Count == 0 ? Px(52) : Math.Min(Px(12) + list.ItemHeight * visible.Count, Math.Max(Px(64), host.ClientSize.Height - y - Px(100)));
            card.SetBounds(left, y, width, height);
            empty.SetBounds(Px(14), Px(2), width - Px(24), height - Px(4));
            list.SetBounds(Px(6), Px(6), width - Px(12), height - Px(12));
            rule.SetBounds(left, card.Bottom + Px(18), width, 1);
            int x = left + width, bottom = rule.Bottom + Px(14);
            if (bookmarks)
            {
                bring.SetBounds(left, bottom, Px(80), Px(24));
                int cursor = bring.Right;
                foreach (var button in buttons.Take(2)) { button.Location = new(cursor, bottom); cursor = button.Right + Px(8); }
                int reserved = Math.Max(Px(76), TextRenderer.MeasureText(count.Text, count.Font).Width);
                if (x - cursor < reserved + buttons.Skip(2).Sum(b => b.Width + Px(8))) bottom += Px(34);
                count.SetBounds(x - reserved, bottom, reserved, Px(24));
                count.TextAlign = ContentAlignment.MiddleRight;
                x -= reserved + Px(5);
            }
            foreach (var button in buttons.Skip(bookmarks ? 2 : 0))
            {
                if (x - button.Width < left) { bottom += Px(34); x = left + width; }
                x -= button.Width; button.Location = new(x, bottom); x -= Px(8);
            }
            if (!bookmarks) count.SetBounds(left, bottom, Math.Max(0, x - left), Px(24));
        }
        void RefreshList()
        {
            if (host.IsDisposed) return;
            var term = search.Text;
            visible = term.Length == 0 ? source.ToList() : source.Where(x => x.Matches(term)).ToList();
            if (bookmarks)
            {
                // Folder placeholders are local to this view, never navigable URLs.
                var occupied = source.Select(link => link.Group).ToHashSet(StringComparer.OrdinalIgnoreCase);
                visible.InsertRange(0, library.BookmarkFolders.Where(name => !occupied.Contains(name) && name.Contains(term, StringComparison.CurrentCultureIgnoreCase)).Select(name => new Link(name, "", name)));
            }
            list.BeginUpdate(); list.Items.Clear(); list.Items.AddRange(visible.ToArray()); list.EndUpdate();
            empty.Text = search.TextLength > 0 ? "Nothing matches." : downloads ? "No completed downloads yet." : bookmarks ? "Nothing kept yet. Add this page with Ctrl+Shift+B, or bring yours in below." : "Nothing yet.";
            count.Text = downloads ? (source.Count == 0 ? "Files land in " + (library.DownloadFolder == "" ? "Downloads" : Path.GetFileName(library.DownloadFolder)) : "Clearing the list leaves the files where they are") : source.Count + (bookmarks ? " bookmarks" : source.Count == 1 ? " page" : " pages");
            list.Visible = visible.Count > 0; empty.Visible = visible.Count == 0; Fit();
        }
        bool EmptyFolder(Link link) => bookmarks && link.Url == "" && link.Group != "";
        void NewBookmark(string? folder = null)
        {
            if (Ask("Address") is not string raw || Address.Resolve(raw, data.Engine) is not string url || !Address.Web(url)) return;
            if (Ask("Name", Address.Host(url)) is not string label || (folder ?? Ask("Folder (optional)")) is not string group) return;
            source.Insert(0, new(label, url, group)); Program.Dirty = true; RefreshFavorites(); RefreshList();
        }
        void PickLink(Link link)
        {
            if (EmptyFolder(link)) { NewBookmark(link.Group); return; }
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
            if (EmptyFolder(link)) library.BookmarkFolders.Remove(link.Group); else source.Remove(link); Program.Dirty = true; if (bookmarks) RefreshFavorites(); RefreshList();
        }
        if (bookmarks)
        {
            Add("Bring in…", () =>
            {
                var menu = Popup();
                Entry(menu, "Bookmarks from HTML…", ImportLinks);
                Entry(menu, "Spaces…", () => TransferFile(true, false));
                Entry(menu, "Search settings…", () => TransferFile(false, false));
                menu.Show(buttons[0], new Point(0, buttons[0].Height));
            });
            Add("File…", ImportLinks);
            Add("New Folder…", () =>
            {
                if (Ask("New Folder") is not { Length: > 0 } name) return;
                if (!library.BookmarkFolders.Contains(name, StringComparer.OrdinalIgnoreCase)) library.BookmarkFolders.Add(name);
                Program.Dirty = true; search.Clear(); RefreshList();
            });
            Add("New Bookmark…", () => NewBookmark());
        }
        else
        {
            if (!downloads || source.Count > 0) Add(downloads ? "Clear list" : "Clear…", () =>
            {
                if (downloads || Confirm("Clear the history of this profile?")) { source.Clear(); if (!downloads) library.Archive.Clear(); Program.Dirty = true; RefreshList(); }
            });
            if (!downloads) Add("Export…", () => ExportLinks(source));
            else if (live.Any(kv => SameDownloads(kv.Key) && kv.Value.Downloads > 0)) Add("In progress", () =>
            {
                var page = live.FirstOrDefault(kv => SameDownloads(kv.Key) && kv.Value.Downloads > 0).Key;
                if (page == null) return;
                SelectPage(page);
                if (active is not { Core: {} core } owner) return;
                // Opening synchronously races the focus change from the library
                // to WebView2, which immediately dismisses the native flyout.
                BeginInvoke(new Action(async () =>
                {
                    await Task.Delay(150);
#if SMOKE
                    if (beforeDownloadOpen!=null) await beforeDownloadOpen();
#endif
                    if (IsDisposed || Disposing || !ContainsFocus || current!=page ||
                        active!=owner || owner.View.IsDisposed || !owner.View.ContainsFocus ||
                        owner.Downloads==0 || owner.Core!=core) return;
                    core.OpenDefaultDownloadDialog();
                }));
            });
        }
        if(downloads) AddResumeControl(Add);
        list.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= visible.Count) return;
            var link = visible[e.Index];
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var bg = new SolidBrush(paper); e.Graphics.FillRectangle(bg, e.Bounds);
            bool highlighted=e.State.HasFlag(DrawItemState.Selected);
            var primary=highContrast && highlighted ? SystemColors.HighlightText : ink;
            var secondary=highContrast ? primary : muted;
            if (highlighted) Surface.Fill(e.Graphics, e.Bounds, Px(8), selected);
            if(e.State.HasFlag(DrawItemState.Focus) && list.Focused)
            {
                using var focus=Surface.Round(Rectangle.Inflate(e.Bounds,-2,-2),Px(7));
                using var pen=new Pen(secondary,Px(2));
                e.Graphics.DrawPath(pen,focus);
            }
            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
            var box = e.Bounds; box.Inflate(-Px(10), 0); box.Height = Px(21); box.Y += Px(2);
            if (EmptyFolder(link))
            {
                Symbols.Draw(e.Graphics, "folder", new(box.X, box.Y + Px(10), Px(19), Px(19)), secondary);
                box.X += Px(28); box.Width -= Px(28);
                InterfaceText.Draw(e.Graphics, link.Group, Font, box, primary, flags);
                box.Y += Px(19); InterfaceText.Draw(e.Graphics, "Add a bookmark…", small, box, secondary, flags);
                return;
            }
            InterfaceText.Draw(e.Graphics, link.Title.Length > 0 ? link.Title : link.Url, Font, box, primary, flags);
            box.Y += Px(19);
            InterfaceText.Draw(e.Graphics, (link.Group.Length > 0 ? link.Group + "    " : "") + link.Url, small, box, secondary, flags);
        };
        list.MouseDown += (_, e) =>
        {
            int i = list.IndexFromPoint(e.Location); if (i < 0) return;
            var link = visible[i]; list.SelectedIndex = i;
            if (e.Button != MouseButtons.Right) return;
            var menu = Popup();
            if (EmptyFolder(link))
            {
                Entry(menu, "New Bookmark…", () => NewBookmark(link.Group));
                Entry(menu, "Remove Empty Folder", () => RemoveLink(link));
                menu.Show(list, e.Location); return;
            }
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
        // Recolor the existing controls so keyboard focus, filter, caret and
        // scroll position survive a Windows contrast change.
        if(host is LibraryHost libraryHost)
            libraryHost.UpdateColors=()=>
            {
                highContrast=SystemInformation.HighContrast;
                Palette();
                field.BackColor=search.BackColor=fieldColor;
                search.ForeColor=list.ForeColor=ink;
                list.BackColor=card.BackColor=paper;
                empty.ForeColor=count.ForeColor=bring.ForeColor=muted;
                rule.BackColor=line;
                foreach(var button in buttons)
                {
                    button.BackColor=paper;
                    button.ForeColor=ink;
                }
                host.Invalidate(true);
            };
        host.Resize += (_, _) => Fit(); RefreshList();
    }
}
