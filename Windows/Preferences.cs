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
        // WM_SYSCOLORCHANGE, WM_SETTINGCHANGE and WM_THEMECHANGED can arrive in a burst.
        if (m.Msg is 0x15 or 0x1A or 0x031A && own is LibraryHost libraryHost)
            libraryHost.QueueColors();
        if (m.Msg == 0x007E) FitFullScreen(); // WM_DISPLAYCHANGE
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

    const string SpaceFiles = "Search spaces (JSON)|*.json|Bookmarks (HTML)|*.html;*.htm";
    void ExportSpace()
    {
        using var d = new SaveFileDialog { FileName = "Search-space", Filter = SpaceFiles };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        var pages = session.Visible.Where(t=>!t.Private && !t.Draft).ToArray();
        if(d.FilterIndex==1) SaveTransfer(d.FileName,Transfer.Spaces(pages,data));
        else SaveTransfer(d.FileName,BookmarkFile.Render(pages.Where(t=>Address.Web(t.Url)).Select(t=>new Link(t.Label,t.Url,t.Group))));
    }
    void ImportSpace()
    {
        using var d = new OpenFileDialog { Filter = SpaceFiles };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        if (d.FilterIndex==1) { ReadTransfer(d.FileName,true); return; }
        if (Ask("Nome do espaço") is not { Length: > 0 } spaceName) return;
        try
        {
            var links = BookmarkFile.Parse(File.ReadAllText(d.FileName)).ToArray();
            if (links.Length == 0 || !Confirm("Abrir " + links.Length + " abas neste espaço?")) return;
            foreach (var x in links) session.Tabs.Add(new Page { Space = spaceName, Profile = session.Profile, Title = x.Title, Url = x.Url, Group = x.Group });
            Switch(spaceName, session.Profile);
        }
        catch (Exception e) { MessageBox.Show(this,e.Message,"Importação"); }
    }
    void SaveTransfer(string path,string content)
    {
        try { File.WriteAllText(path,content); }
        catch (Exception e) { MessageBox.Show(this,e.Message,"Exportação"); }
    }
    void TransferFile(bool spaces, bool export)
    {
        if (export)
        {
            using var d = new SaveFileDialog { FileName = spaces ? "Search-spaces.json" : "Search-settings.json", Filter = "JSON|*.json" };
            if (d.ShowDialog(this) == DialogResult.OK) SaveTransfer(d.FileName, spaces ? Transfer.Spaces(session.Tabs,data) : Transfer.Settings(data, session));
            return;
        }
        using var file = new OpenFileDialog { Filter = "JSON|*.json" };
        if (file.ShowDialog(this) != DialogResult.OK) return;
        ReadTransfer(file.FileName,spaces);
    }
    void ReadTransfer(string path,bool spaces)
    {
        try
        {
            if (new FileInfo(path).Length > (spaces ? 16 : 1) * 1024 * 1024) throw new InvalidDataException("Arquivo muito grande.");
            var json = File.ReadAllText(path);
            if (spaces)
            {
                var bundle = Transfer.ReadBundle(json);
                if (bundle.Count==0) { MessageBox.Show(this,"Nenhum espaço encontrado.","Search"); return; }
                if (!Confirm($"Adicionar {bundle.Count} espaço(s) e {bundle.Sum(x=>x.Pages.Count)} aba(s)? Espaços repetidos receberão um sufixo. Perfis de mesmo nome compartilharão dados locais.")) return;
                var pages = Transfer.AddSpaces(data,Program.Open.SelectMany(b=>b.session.Tabs.Concat(b.closed)),bundle);
                session.Tabs.AddRange(pages); SelectPage(pages[0]);
            }
            else if (Confirm("Aplicar tema, abas, suspensão e bloqueio do arquivo?"))
            {
                Transfer.Apply(json, data, session);
                foreach(var window in Program.Open.ToArray()) { window.Theme(); window.LayoutFrame(); }
                UpdateRules();
            }
            Program.Dirty = true;
        }
        catch (Exception e) { MessageBox.Show(e.Message, "Importação"); }
    }
}
