using System.Drawing.Drawing2D;

namespace Search;

partial class Browser
{
    sealed record Choice(int Section, string Title, Action Run, bool? On = null);
    int settingsSection = 1;
    static readonly string[] Sections = ["What's New", "General", "Appearance", "Themes", "Tabs", "Browsing", "Spaces & Pins", "Passwords", "Privacy", "Extensions", "Keyboard & Mouse", "About"];
    static readonly string[] SectionIcons = ["\ue734", "\ue713", "\ue790", "\ueb9f", "\ue8a7", "\ue774", "\ue8f1", "\ue72e", "\ue72e", "\ue74c", "\ue765", "\ue946"];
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
        using var path = Surface.Round(f.ClientRectangle, Px(16));
        f.Region = new Region(path);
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

    void Settings()
    {
        using var dialog = Card("Settings", 720, 540);
        bool dark = paper.GetBrightness() < .5;
        var rail = Surface.Gray(dark ? 34 : 247);
        var muted = Surface.Gray(dark ? 148 : 140);
        var line = Surface.Gray(dark ? 51 : 232);
        var side = new Panel { BackColor = rail };
        side.SetBounds(1, 1, Px(196) - 1, Px(540) - 2);
        var divider = new Panel { BackColor = line };
        divider.SetBounds(Px(196), 1, 1, Px(540) - 2);
        var body = new Panel { AutoScroll = true };
        body.SetBounds(Px(220), Px(60), Px(476), Px(456));
        using var heading = new Font("Segoe UI", 12.75f, FontStyle.Bold);
        using var bold = new Font("Segoe UI", 9.75f, FontStyle.Bold);
        using var icons = new Font("Segoe MDL2 Assets", 9f);
        var title = new Label { AutoSize = true, Font = heading, Location = new(Px(220), Px(18)), UseMnemonic = false };
        var caption = new Label { Text = "Settings", Font = bold, AutoSize = true, Location = new(Px(18), Px(19)) };
        var filter = new PromptBox { Prompt = "Find a setting", BorderStyle = BorderStyle.None, ForeColor = ink, BackColor = paper };
        EditMenu(filter);
        var field = new AddressSurface { BackColor = paper };
        field.SetBounds(Px(8), Px(48), Px(180), Px(28)); filter.SetBounds(Px(10), Px(5), Px(160), filter.PreferredHeight);
        field.Controls.Add(filter); side.Controls.AddRange([caption, field]);
        dialog.Controls.AddRange([side, divider, body, title]);
        Action? after = null;
        void Build()
        {
            body.SuspendLayout();
            while (body.Controls.Count > 0) body.Controls[0].Dispose();
            string term = filter.Text.Trim();
            title.Text = term == "" ? Sections[settingsSection] : "Search results";
            int y = 0, last = -1;
            foreach (var item in Choices().Where(x => term == "" ? x.Section == settingsSection : (Sections[x.Section] + " " + x.Title).Contains(term, StringComparison.CurrentCultureIgnoreCase)))
            {
                if (term != "" && last != item.Section)
                {
                    var group = new Label { Text = Sections[item.Section], AutoSize = true, ForeColor = muted, UseMnemonic = false, Location = new(Px(4), y) };
                    body.Controls.Add(group); y += Px(26); last = item.Section;
                }
                var row = Btn(item.Title, () =>
                {
                    if (item.On == null) { after = item.Run; dialog.Close(); return; }
                    item.Run(); Program.Dirty = true;
                    foreach (var b in Program.Open) b.Theme();
                    Build();
                });
                row.TextAlign = ContentAlignment.MiddleLeft;
                row.Padding = new Padding(Px(14), 0, Px(58), 0);
                row.SetBounds(0, y, Px(454), Px(48));
                row.Paint += (_, e) =>
                {
                    var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                    using var outline = Surface.Round(new RectangleF(.5f, .5f, row.Width - 1, row.Height - 1), Px(11));
                    using var pen = new Pen(line); g.DrawPath(pen, outline);
                    if (item.On is bool on)
                    {
                        var r = new Rectangle(row.Width - Px(47), Px(15), Px(32), Px(18));
                        Surface.Fill(g, r, Px(9), on ? ink : Surface.Gray(dark ? 76 : 215));
                        using var dot = new SolidBrush(on ? paper : Color.White);
                        g.FillEllipse(dot, r.Left + Px(on ? 16 : 2), r.Top + Px(2), Px(14), Px(14));
                    }
                    else TextRenderer.DrawText(g, "›", heading, new Point(row.Width - Px(26), Px(11)), muted);
                };
                body.Controls.Add(row); y += Px(54);
            }
            if (y == 0) body.Controls.Add(new Label { Text = "No results", AutoSize = true, ForeColor = muted });
            body.ResumeLayout(true); side.Invalidate(true);
        }
        int top = 86;
        for (int index = 0; index < Sections.Length; index++)
        {
            int section = index;
            if (index is 7 or 11)
            {
                var rule = new Panel { BackColor = line }; rule.SetBounds(Px(18), Px(top + 6), Px(160), 1); side.Controls.Add(rule); top += 14;
            }
            var b = Btn("", () => { settingsSection = section; filter.Clear(); Build(); });
            b.AccessibleName = Sections[section]; b.BackColor = rail;
            b.SetBounds(Px(8), Px(top), Px(180), Px(30));
            b.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                bool active = section == settingsSection && filter.Text.Length == 0;
                if (active) Surface.Fill(e.Graphics, b.ClientRectangle, Px(8), paper);
                var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
                TextRenderer.DrawText(e.Graphics, SectionIcons[section], icons, new Rectangle(Px(10), 0, Px(18), b.Height), active ? ink : muted, flags);
                TextRenderer.DrawText(e.Graphics, Sections[section], Font, new Rectangle(Px(34), 0, Px(145), b.Height), ink, flags);
            };
            side.Controls.Add(b); top += 32;
        }
        filter.TextChanged += (_, _) => Build(); Build(); dialog.ActiveControl = filter;
#if SMOKE
        dialog.Shown+=(_,_)=>dialog.BeginInvoke(()=>{
            using var picture=new Bitmap(dialog.Width,dialog.Height);
            dialog.DrawToBitmap(picture,dialog.ClientRectangle);
            picture.Save("settings.png",System.Drawing.Imaging.ImageFormat.Png);
            dialog.Close();
        });
#endif
        dialog.ShowDialog(this);
        if (after != null)
        {
            after(); Program.Dirty = true;
            foreach (var b in Program.Open) { b.Theme(); b.LayoutFrame(); }
        }
    }
}
