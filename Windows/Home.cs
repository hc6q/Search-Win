using Microsoft.Web.WebView2.Core;
using System.Text.Json;

namespace Search;

partial class Browser
{
    readonly MaterialPanel tiles = new() { Visible = false, AutoScroll = true };
    void SetupHome()
    {
        stage.Controls.Add(tiles);
        input.TextChanged += (_, _) => { if (current?.Url == "") HomeLayout(); };
        address.VisibleChanged += (_, _) => HomeLayout();
    }
    void HomeLayout()
    {
        if (current == null || !data.HomeGrid || current.Private || current.Url != "" || !address.Visible || input.TextLength != 0 || full || panes.Count > 1)
        {
            tiles.Hide(); return;
        }
        var sites = library.Bookmarks.Where(l => l.Group.Equals("Home", StringComparison.OrdinalIgnoreCase) && Address.Web(l.Url)).ToArray();
        if (sites.Length == 0) { tiles.Hide(); return; }
        int y = address.Bottom - stage.Top + Px(12), h = Math.Min(stage.Height - y - Px(10), Px(58) * ((sites.Length + 3) / 4));
        if (h < Px(42)) { tiles.Hide(); return; }
        tiles.SuspendLayout(); tiles.BackColor = stage.BackColor;
        tiles.SetBounds(address.Left - stage.Left, y, address.Width, h);
        int gap = Px(8), cols = tiles.Width >= Px(400) ? 4 : 2;
        int w = (tiles.Width - (cols - 1) * gap - (Px(58) * ((sites.Length + cols - 1) / cols) > h ? SystemInformation.VerticalScrollBarWidth : 0)) / cols;
        while (tiles.Controls.Count > sites.Length) tiles.Controls[tiles.Controls.Count - 1].Dispose();
        Color[] shades = [Color.FromArgb(100, 164, 246), Color.FromArgb(139, 123, 232), Color.FromArgb(69, 183, 173), Color.FromArgb(212, 135, 169)];
        for (int i = 0; i < sites.Length; i++)
        {
            if (i == tiles.Controls.Count)
            {
                var tile = new ToolKey { LocationKey = true };
                tile.Click += (_, _) => { if (tile.Tag is Link site) Go(site.Url); };
                tile.MouseUp += (_, e) =>
                {
                    if (e.Button != MouseButtons.Right || tile.Tag is not Link site) return;
                    var menu = Popup();
                    Entry(menu, "Open in New Tab", () => New(site.Url));
                    Entry(menu, "Remove from New Tabs", () => { library.Bookmarks.Remove(site); Program.Dirty = true; RefreshFavorites(); });
                    menu.Show(Cursor.Position);
                };
                tiles.Controls.Add(tile);
            }
            var button = (ToolKey)tiles.Controls[i];
            var link = sites[i]; button.Tag = link; button.Text = link.Title == "" ? Address.Host(link.Url) : link.Title;
            button.AccessibleName = button.Text; tip.SetToolTip(button, link.Url);
            button.Reflection = shades[i % 4];
            button.Frost = Frost; button.BackColor = tiles.BackColor; button.ForeColor = ink;
            button.SetBounds(i % cols * (w + gap), i / cols * Px(58) + tiles.AutoScrollPosition.Y, w, Px(50));
        }
        tiles.ResumeLayout(); tiles.Show(); tiles.BringToFront();
    }
    void AddHome()
    {
        if (!Address.Web(current.Url)) return;
        if (Ask("Add This Page to New Tabs", current.Label) is not string title) return;
        library.Bookmarks.RemoveAll(l => l.Group == "Home" && l.Url == current.Url);
        library.Bookmarks.Insert(0, new(title, current.Url, "Home")); Program.Dirty = true; RefreshFavorites();
    }
    void SearchKeys()
    {
        Pick("Site Search", library.SearchKeys.ToArray(), p => p.Key + "    " + p.Value, p => EditKey(p.Key, p.Value),
            p => { library.SearchKeys.Remove(p.Key); Program.Dirty = true; }, ("Add", () => EditKey("", "")));
    }
    void EditKey(string key, string template)
    {
        if (Ask("Atalho · exemplo wiki", key)?.Trim().ToLowerInvariant() is not { Length: > 0 } alias || alias.Any(char.IsWhiteSpace)) return;
        if (Ask("URL de pesquisa HTTPS com %s", template)?.Trim() is not string url) return;
        if (!url.Contains("%s") || !Address.Web(url) || !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Exemplo · https://pt.wikipedia.org/w/index.php?search=%s"); return;
        }
        if (alias != key && library.SearchKeys.ContainsKey(alias) && !Confirm("Substituir o atalho " + alias + "?")) return;
        library.SearchKeys.Remove(key); library.SearchKeys[alias] = url; Program.Dirty = true;
    }
    static async Task<byte[]> FullPng(CoreWebView2 core)
    {
        using var layout = JsonDocument.Parse(await core.CallDevToolsProtocolMethodAsync("Page.getLayoutMetrics", "{}"));
        var size = layout.RootElement.GetProperty("cssContentSize");
        var width = Math.Ceiling(size.GetProperty("width").GetDouble());
        var height = Math.Ceiling(size.GetProperty("height").GetDouble());
        if (width < 1 || height < 1 || width > 16000 || height > 16000 || width * height > 32000000) throw new InvalidOperationException("Página grande demais para captura integral. Use Export as PDF.");
        var request = JsonSerializer.Serialize(new { format = "png", captureBeyondViewport = true, clip = new { x = 0, y = 0, width, height, scale = 1 } });
        using var result = JsonDocument.Parse(await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", request));
        return result.RootElement.GetProperty("data").GetBytesFromBase64();
    }
    async void CaptureWhole()
    {
        if (web is not { } core) return;
        var source = current;
        using var dialog = new SaveFileDialog { Filter = "PNG|*.png", FileName = "Search.png", AddToRecent = !source.Private };
        if (dialog.ShowDialog(this) != DialogResult.OK || source != current) return;
        try
        {
            byte[] png = await FullPng(core);
            await File.WriteAllBytesAsync(dialog.FileName, png);
            if (data.KeepScreenshots && !source.Private)
            {
                data.Profiles[source.Profile].Downloads.Insert(0, new(Path.GetFileName(dialog.FileName), dialog.FileName));
                Program.Dirty = true;
            }
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Capture"); }
    }
}
