using Microsoft.Web.WebView2.Core;
using System.Runtime.InteropServices;

namespace Search;

partial class Browser
{
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr window, int id);
    const int HotKeyId = 131;
    public void Unbind() => UnregisterHotKey(Handle, HotKeyId);
    public void ActivateHotKey()
    {
        if (Program.Open.FirstOrDefault() != this) return;
        UnregisterHotKey(Handle, HotKeyId);
        if (data.GlobalKey && !RegisterHotKey(Handle, HotKeyId, 0x4003, (uint)Keys.Space))
        {
            data.GlobalKey = false;
            MessageBox.Show("Ctrl+Alt+Espaço está em uso por outro aplicativo.");
        }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312 && m.WParam.ToInt32() == HotKeyId)
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate(); New(); return;
        }
        base.WndProc(ref m);
    }
    void Folder()
    {
        using var d = new FolderBrowserDialog { Description = "Destino dos downloads" };
        if (d.ShowDialog(this) == DialogResult.OK) library.DownloadFolder = d.SelectedPath;
    }
    async void Permissions()
    {
        if (ProfileView is not { } c) { MessageBox.Show("Abra uma página neste perfil primeiro."); return; }
        var profile = c.Profile;
        var entries = await profile.GetNonDefaultPermissionSettingsAsync();
        Pick("Permissões · selecione para voltar a perguntar", entries,
            x => $"{x.PermissionOrigin} · {x.PermissionKind} · {x.PermissionState}",
            async x => await profile.SetPermissionStateAsync(x.PermissionKind, x.PermissionOrigin, CoreWebView2PermissionState.Default));
    }

    void ExportSpace()
    {
        using var d = new SaveFileDialog { FileName = "Search.html", Filter = "HTML|*.html" };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        var links = session.Visible.Where(t => !t.Private && !t.Draft && Address.Web(t.Url)).Select(t => new Link(t.Label, t.Url, t.Group));
        File.WriteAllText(d.FileName, BookmarkFile.Render(links));
    }
    void ImportSpace()
    {
        using var d = new OpenFileDialog { Filter = "HTML|*.html;*.htm" };
        if (d.ShowDialog(this) != DialogResult.OK || Ask("Nome do espaço") is not { Length: > 0 } spaceName) return;
        var links = BookmarkFile.Parse(File.ReadAllText(d.FileName)).ToArray();
        if (links.Length == 0 || !Confirm("Abrir " + links.Length + " abas neste espaço?")) return;
        foreach (var x in links) session.Tabs.Add(new Page { Space = spaceName, Profile = session.Profile, Title = x.Title, Url = x.Url, Group = x.Group });
        Switch(spaceName, session.Profile);
    }
}

partial class Browser
{
    void TransferFile(bool spaces, bool export)
    {
        if (export)
        {
            using var d = new SaveFileDialog { FileName = spaces ? "Search-spaces.json" : "Search-settings.json", Filter = "JSON|*.json" };
            if (d.ShowDialog(this) == DialogResult.OK) File.WriteAllText(d.FileName, spaces ? Transfer.Spaces(session.Tabs) : Transfer.Settings(data, session));
            return;
        }
        using var file = new OpenFileDialog { Filter = "JSON|*.json" };
        if (file.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            if (new FileInfo(file.FileName).Length > (spaces ? 16 : 1) * 1024 * 1024) throw new InvalidDataException("Arquivo muito grande.");
            var json = File.ReadAllText(file.FileName);
            if (spaces)
            {
                var pages = Transfer.ReadSpaces(json);
                if (pages.Count == 0 || !Confirm("Adicionar " + pages.Count + " abas aos perfis correspondentes? Perfis de mesmo nome compartilharão os dados locais.")) return;
                foreach (var p in pages)
                {
                    p.Profile = data.Profiles.Keys.FirstOrDefault(x => StringComparer.OrdinalIgnoreCase.Equals(x, p.Profile)) ?? p.Profile;
                    data.Profiles.TryAdd(p.Profile, new Library());
                }
                session.Tabs.AddRange(pages); SelectPage(pages[0]);
            }
            else if (Confirm("Aplicar tema, abas, suspensão e bloqueio do arquivo?"))
            {
                Transfer.Apply(json, data, session); LayoutFrame(); UpdateRules();
            }
            Program.Dirty = true;
        }
        catch (Exception e) { MessageBox.Show(e.Message, "Importação"); }
    }
}
