using System.Drawing.Drawing2D;

namespace Search;

partial class Browser
{
    sealed record Choice(int Section, string Title, Action Run, bool? On = null);
    int settingsSection = 1;
    bool advancedOpen;
    static readonly string[] Sections = ["What's New", "General", "Appearance", "Themes", "Tabs", "Browsing", "Spaces & Pins", "Passwords", "Privacy", "Extensions", "Keyboard & Mouse", "About"];
    Form Card(string name, int width, int height)
    {
        var f = new Form
        {
            Text = name,
            StartPosition = FormStartPosition.CenterParent,
            Font = Font,
            ShowInTaskbar = false,
            FormBorderStyle = FormBorderStyle.None,
            KeyPreview = true,
            ForeColor = ink,
            BackColor = paper,
            ClientSize = new(Px(width), Px(height))
        };
        Corners.Popup(f, 16);
        f.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var border = Surface.Round(new RectangleF(.5f, .5f, f.ClientSize.Width - 1, f.ClientSize.Height - 1), Px(16));
            using var pen = new Pen(Surface.Gray(paper.GetBrightness() < .5 ? 61 : 226));
            e.Graphics.DrawPath(pen, border);
        };
        f.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) f.Close(); };
        var close = Btn("×", f.Close, "Close");
        close.SetBounds(f.ClientSize.Width - Px(38), Px(9), Px(26), Px(26));
        f.Controls.Add(close);
        return f;
    }

    static readonly string[] SectionIds = ["whatsNew", "general", "appearance", "themes", "tabs", "browsing", "spaces", "passwords", "privacy", "extensions", "keyboard", "about"];
    void SettingsPage(Panel dialog)
    {
        bool dark = paper.GetBrightness() < .5;
        var rail = Surface.Gray(dark ? 35 : 248);
        var muted = Surface.Gray(dark ? 155 : 135);
        var line = Surface.Gray(dark ? 51 : 232);
        var side = new BufferedPanel { BackColor = rail, AutoScroll = true };
        var divider = new Panel { BackColor = line };
        var body = new BufferedPanel { AutoScroll = true, BackColor = paper };
        var heading = PageFont(dialog, 16.75f, true);
        var bold = PageFont(dialog, 13, true);
        var medium = Typography.Medium(9.75f);
        dialog.Disposed += (_, _) => medium.Dispose();
        var detail = Typography.Medium(8.625f);
        dialog.Disposed += (_, _) => detail.Dispose();
        var captionFont = PageFont(dialog, 11f, true);

        var title = new InterfaceLabel { BackColor = Color.Transparent, AutoSize = true, Font = heading, UseMnemonic = false };
        string filterIcon = Symbols.Sections[settingsSection];
        var mark = new Panel { Size = new(Px(21), Px(21)), BackColor = Color.Transparent };
        mark.Paint += (_, e) => Symbols.Draw(e.Graphics, filterIcon, mark.ClientRectangle, ink);
        var caption = new InterfaceLabel { BackColor = Color.Transparent, Text = "Settings", Font = bold, AutoSize = true, Location = new(Px(15), Px(22)) };
        var filter = new PromptBox { Prompt = "Find a setting", BorderStyle = BorderStyle.None, ForeColor = ink, BackColor = paper };
        ownSearch = filter; EditMenu(filter);
        var field = new AddressSurface { BackColor = paper, ShowFocusBorder = true };
        field.MouseDown += (_, _) => filter.Focus();
        field.SetBounds(Px(8), Px(50), Px(180), Px(28)); field.Radius = 8; filter.SetBounds(Px(27), Px(6), Px(105), filter.PreferredHeight);
        field.Paint += (_, e) =>
        {
            Symbols.Draw(e.Graphics, "search", new(Px(8), Px(7), Px(14), Px(14)), muted);
            if (filter.TextLength == 0) InterfaceText.Draw(e.Graphics, "Ctrl F", captionFont, new Rectangle(Px(134), 0, Px(36), field.Height), muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        };
        var clear = new SettingButton(() => { filter.Clear(); filter.Focus(); }) { Visible = false, AccessibleName = "Clear settings search", BackColor = paper, Cursor = Cursors.Hand };
        clear.SetBounds(Px(151), Px(3), Px(22), Px(22));
        clear.Render += (_, e) =>
        {
            using var circle = new SolidBrush(clear.Hot ? ink : muted);
            e.Graphics.FillEllipse(circle, Px(4), Px(4), Px(14), Px(14));
            Symbols.Draw(e.Graphics, "stop", new(Px(5), Px(5), Px(12), Px(12)), paper);
        };
        filter.TextChanged += (_, _) => { clear.Visible = filter.TextLength > 0; field.Invalidate(); };
        filter.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape && filter.TextLength > 0) { filter.Clear(); e.SuppressKeyPress = true; } };
        field.Controls.Add(clear);
        field.Controls.Add(filter); side.Controls.AddRange([caption, field]); dialog.Controls.AddRange([side, divider, body, title, mark]);
        var rows = new List<Button>();
        void Fit()
        {
            if (dialog.IsDisposed) return;
            // Fit to the physical viewport, not the scrollable area left by
            // the previous window size. Only narrow layouts need outer scroll.
            bool narrow = dialog.Width < Px(570);
            if (dialog.AutoScroll != narrow)
            {
                dialog.AutoScrollPosition = Point.Empty;
                dialog.AutoScroll = narrow;
            }
            int fullWidth = Math.Max(Px(570), dialog.Width);
            int width = Math.Min(Px(632), fullWidth - Px(252));
            int left = Px(196) + (fullWidth - Px(196) - width) / 2;
            int h = dialog.ClientSize.Height;
            side.SetBounds(0, 0, Px(196), h);
            divider.SetBounds(Px(196), 0, 1, h);
            mark.Location = new Point(left - Px(2), Px(43));
            title.Location = new Point(left + Px(26), Px(44));
            // Resize the rows and viewport in one layout pass. A wide row left
            // over from fullscreen can otherwise trigger both scrollbars.
            body.SuspendLayout();
            try
            {
                body.SetBounds(left, Px(80), width, Math.Max(1, h - Px(98)));
                foreach (var row in rows) row.Width = Math.Max(1, body.ClientSize.Width);
            }
            finally { body.ResumeLayout(true); }
        }
        void Build()
        {
            body.SuspendLayout(); rows.Clear();
            while (body.Controls.Count > 0) body.Controls[0].Dispose();
            body.AutoScrollPosition = Point.Empty;
            string term = filter.Text.Trim();
            filterIcon = term == "" ? Symbols.Sections[settingsSection] : "search"; mark.Invalidate();
            title.Text = term == "" ? Sections[settingsSection] : "Search results";
            int y = 0;
            var choices = Choices().Where(x => term == "" ? x.Section == settingsSection : (Sections[x.Section] + " " + x.Title).Contains(term, StringComparison.CurrentCultureIgnoreCase));
            string Group(Choice x) => x.Section != 1 ? Sections[x.Section] : x.Title switch { "Save to" or "Ask where to save each file" or "Remember the last download folder" => "Downloads", "Always on top" or "Confirm before quitting" or "Preview Markdown files" or "Show screenshots in Downloads" => "Advanced", _ => "Your browser" };
            foreach (var group in choices.GroupBy(Group))
            {
                var label = new InterfaceLabel { BackColor = Color.Transparent, Text = group.Key.ToUpperInvariant(), Font = captionFont, AutoSize = true, ForeColor = muted, UseMnemonic = false, Location = new(Px(18), y + Px(2)) };
                string role = group.Key == "Your browser" ? "globe" : group.Key == "Downloads" ? "download" : group.Key == "Advanced" ? advancedOpen ? "down" : "next" : Symbols.Sections[group.First().Section];
                var symbol = new Panel { BackColor = Color.Transparent, Size = new(Px(14), Px(14)), Location = new(Px(1), y + Px(2)) };
                symbol.Paint += (_, e) => Symbols.Draw(e.Graphics, role, symbol.ClientRectangle, muted);
                body.Controls.AddRange([symbol, label]); y += Px(24);
                if (group.Key == "Advanced" && term == "")
                {
                    label.Text += "  " + group.Count();
                    label.Cursor = symbol.Cursor = Cursors.Hand;
                    void Reveal(object? sender, EventArgs args) { advancedOpen = !advancedOpen; Build(); }
                    label.Click += Reveal; symbol.Click += Reveal;
                    if (!advancedOpen) continue;
                }
                var items = group.ToArray();
                foreach (var item in items)
                {
                    var (captionText, description, actionText) = item.Title switch
                    {
                        "Set Search as default browser" => ("Open links from other apps", "Make Search the browser Mail, Slack and the rest send links to", "Make default"),
                        "Email links open in" => ("Email links open in", "Write in Gmail or another webmail, in a tab, instead of your mail app", data.MailClient),
                        "Import from another browser" => ("Import from another browser", "Bookmarks, history, tabs, settings and extensions", "Import…"),
                        "Save to" => ("Save to", library.DownloadFolder.Length > 0 ? library.DownloadFolder : "Downloads", "Change…"),
                        "Strict tracking prevention" => (item.Title, "Use WebView2 Strict instead of Balanced. Some sites may break.", ""),
                        "Limit font enumeration" => (item.Title, "Limit bulk font measurements after reload. Editors may need an exception.", ""),
                        "Text replacements…" => (item.Title,"Use Space or Enter in fields with spell check off. Stored locally per profile.", ""),
                        "Smoother speed changes" => (item.Title,"Change playback speed gradually from the Media menu.", ""),
                        "Float a playing video when I scroll past it" => (item.Title,"Requires a recent interaction with the page.", ""),
                        "Automatic updates" => (item.Title,"Check GitHub on startup and every six hours. Restart when ready.", ""),
                        "Limit fingerprinting" => (item.Title, "Restrict Canvas and WebGL after reload. Allow exceptions in Site Information.", ""),
                        _ => (item.Title, "", "")
                    };
                    bool appearance = item.Title.StartsWith("Appearance · ", StringComparison.Ordinal);
                    string value = appearance ? data.Theme switch { "Escuro" => "Dark", "Claro" => "Light", _ => "System" } : "";
                    if (appearance) captionText = "Appearance";
                    var row = new SettingButton(() =>
                    {
                        if (item.Title == "Email links open in" || item.Section==11 && item.On==null) { item.Run(); return; }
                        item.Run(); Program.Dirty = true;
                        foreach (var b in Program.Open.ToArray()) { b.Theme(); b.LayoutFrame(); }
                    });
                    row.AccessibleName = appearance ? captionText + " · " + value : captionText;
                    row.TabStop = true;
                    int rowHeight = item.Title == "Ask where to save each file" ? 28 : description == "" ? 40 : 52;
                    row.SetBounds(0, y, body.ClientSize.Width, Px(rowHeight) + (item != items[^1] ? 1 : 0));
                    row.AnimateHover = true;
                    row.Render += (_, e) =>
                    {
                        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                        using var pen = new Pen(line);
                        bool first = item == items[0], last = item == items[^1];
                        using var path = Surface.Round(new RectangleF(.5f, first ? .5f : -Px(12), row.Width - 1, row.Height - 1 + (first ? 0 : Px(12)) + (last ? 0 : Px(12))), Px(11));
                        using var background = new SolidBrush(paper);
                        g.FillPath(background, path);
                        if (row.HoverAmount > 0)
                        {
                            using var tint = new SolidBrush(Color.FromArgb((int)(255*row.HoverAmount),selected));
                            g.FillPath(tint,path);
                        }
                        g.DrawPath(pen, path);
                        if (!last) g.DrawLine(pen, 1, row.Height - 1, row.Width - 1, row.Height - 1);
                        int mid = row.Height / 2;
                        if (item.Title != "Ask where to save each file") Surface.Fill(g, new Rectangle(Px(14), mid - Px(13), Px(26), Px(26)), Px(6), selected);
                        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                        if (item.Title != "Ask where to save each file") Symbols.Draw(g, Symbols.Row(item.Title, item.Section), new(Px(19), mid - Px(8), Px(16), Px(16)), ink);
                        bool mail = item.Title == "Email links open in";
                        var actionFont = mail ? medium : detail;
                        int width = appearance ? Px(90) : actionText == "" ? Px(42) : InterfaceText.Width(g, actionText, actionFont) + Px(mail ? 46 : 20);
                        int remaining = Math.Max(Px(20), row.Width - width - Px(78));
                        InterfaceText.Draw(g, captionText, medium, new Rectangle(Px(53), description == "" ? 0 : -Px(9), remaining, row.Height), ink, flags);
                        if (description != "") InterfaceText.Draw(g, description, detail, new Rectangle(Px(53), Px(8), remaining, row.Height), muted, flags);
                        if (appearance) InterfaceText.Draw(g, value, medium, new Rectangle(row.Width - Px(124), 0, Px(91), row.Height), muted, flags | TextFormatFlags.Right);
                        if (item.On is bool on)
                        {
                            var r = new Rectangle(row.Width - Px(44), mid - Px(9), Px(30), Px(18));
                            Surface.Fill(g, r, Px(9), on ? ink : Surface.Gray(dark ? 84 : 207));
                            if (!dark)
                            {
                                using var shadow = new SolidBrush(Color.FromArgb(32, Color.Black));
                                g.FillEllipse(shadow, r.Left + Px(on ? 14 : 2), r.Top + Px(3), Px(14), Px(14));
                            }
                            using var dot = new SolidBrush(on ? paper : dark ? Surface.Gray(35) : Color.White);
                            g.FillEllipse(dot, r.Left + Px(on ? 14 : 2), r.Top + Px(2), Px(14), Px(14));
                        }
                        else if (actionText != "")
                        {
                            var r = new Rectangle(row.Width - width - Px(14), mid - Px(12), width, Px(24));
                            bool primary = actionText == "Make default";
                            using var pill = Surface.Round(r, Px(12));
                            if (primary) Surface.Fill(g, r, Px(12), ink); else if (item.Title == "Email links open in") Surface.Fill(g, r, Px(6), selected); else g.DrawPath(pen, pill);
                            if (item.Title == "Email links open in")
                            {
                                int x = r.Right - Px(13);
                                using var arrows = new Pen(ink, 1.2f * DeviceDpi / 96f);
                                foreach (int d in new[] { -1, 1 }) g.DrawLines(arrows, new Point[] { new(x - Px(3), mid + d * Px(2)), new(x, mid + d * Px(5)), new(x + Px(3), mid + d * Px(2)) });
                                r.Width -= Px(16);
                            }
                            InterfaceText.Draw(g, actionText, actionFont, r, primary ? paper : ink, flags | TextFormatFlags.HorizontalCenter);
                        }
                        else Symbols.Draw(g, "next", new(row.Width - Px(26), mid - Px(6), Px(12), Px(12)), muted);
                    };
                    body.Controls.Add(row); rows.Add(row); y += row.Height;
                }
                y += Px(20);
            }
            if (y == 0) body.Controls.Add(new InterfaceLabel { BackColor = Color.Transparent, Text = "No results", AutoSize = true, ForeColor = muted });
            body.ResumeLayout(true); side.Invalidate(true); Fit();
        }
        int top = 90;
        for (int index = 0; index < Sections.Length; index++)
        {
            int section = index;
            if (index is 7 or 11)
            {
                var rule = new Panel { BackColor = line }; rule.SetBounds(Px(18), Px(top + 7), Px(160), 1); side.Controls.Add(rule); top += 17;
            }
            var b = new SettingButton(() =>
            {
                settingsSection = section; current.Url = "search://settings/" + SectionIds[section]; Program.Dirty = true;
                if (filter.TextLength == 0) Build(); else filter.Clear();
            });
            b.AnimateHover = true; b.AccessibleName = Sections[section]; b.BackColor = rail;
            b.SetBounds(Px(8), Px(top), Px(180), Px(30));
            b.Render += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                bool active = section == settingsSection && filter.Text.Length == 0;
                if (active || b.HoverAmount > 0)
                {
                    var rect = Rectangle.Inflate(b.ClientRectangle, -1, -1);
                    if (active)
                    {
                        var shadow = rect; shadow.Offset(0, 1);
                        Surface.Fill(e.Graphics, shadow, Px(9), Color.FromArgb(dark ? 30 : 14, Color.Black));
                    }
                    Surface.Fill(e.Graphics, rect, Px(9), active ? paper : Color.FromArgb((int)((dark ? 19 : 12)*b.HoverAmount), ink));
                }
                var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
                Symbols.Draw(e.Graphics, Symbols.Sections[section], new(Px(10), Px(7), Px(16), Px(16)), active ? ink : muted);
                InterfaceText.Draw(e.Graphics, Sections[section], active ? bold : medium, new Rectangle(Px(35), 0, Px(145), b.Height), active ? ink : muted, flags);
            };
            side.Controls.Add(b); top += 32;
        }
        dialog.Resize += (_, _) => Fit();
        filter.TextChanged += (_, _) => Build(); Fit(); Build();
    }
}
