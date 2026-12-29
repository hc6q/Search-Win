using Microsoft.Web.WebView2.Core;

namespace Search;

partial class Browser
{
    readonly Button storeButton = new() { Text = "Adicionar extensão ao Search", FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(25, 94, 195), ForeColor = Color.White, Visible = false, Cursor = Cursors.Hand };
    void InstallStoreButton()
    {
        storeButton.FlatAppearance.BorderSize = 0;
        stage.Controls.Add(storeButton);
        storeButton.Click += (_, _) => { if (web is { } core) RequestStoreInstall(current, core, core.Source, false); };
    }
    void RequestStoreInstall(Page page, CoreWebView2 core, string source, bool fromSite)
    {
        // Never accept a package ID, URL or profile from a page message.
        if (page != current || page.Private || core != web || core.Source != source || StorePackage.ParseId(source) is not string id) return;
        if (fromSite && !Confirm("Baixar a extensão " + id + " da Chrome Web Store para revisar as permissões?")) return;
        if (current == page && web == core && core.Source == source) _ = InstallFromStore(core.Profile, source);
    }
    static readonly HashSet<string> Installing = [];
    async Task InstallFromStore(CoreWebView2Profile profile, string? listing = null)
    {
        var source = listing ?? Ask("Link da Chrome Web Store ou ID da extensão", StorePackage.ParseId(current.Url) == null ? "" : current.Url);
        if (source == null) return;
        string? id = StorePackage.ParseId(source);
        if (id == null) { MessageBox.Show("Use o endereço HTTPS da página da extensão ou o ID de 32 letras."); return; }
        string profileName = profile.ProfileName;
        string request = profileName + "/" + id;
        if (!Installing.Add(request)) { MessageBox.Show("O download desta extensão já está em andamento."); return; }
        StorePackage? package = null;
        bool keep = false;
        try
        {
            var installed = await profile.GetBrowserExtensionsAsync();
            if (installed.Any(x => x.Id == id))
            {
                MessageBox.Show("Esta extensão já está instalada neste perfil. Remova-a antes de instalar outra cópia."); return;
            }
            using var cancellation = new CancellationTokenSource();
            using (var wait = Card("Chrome Web Store", 620, 110))
            {
                var info = new Label { Text = "Baixando e verificando a assinatura…", AutoSize = true, Location = new Point(Px(20), Px(18)) };
                var cancel = Btn("Cancelar", wait.Close);
                cancel.SetBounds(Px(460), Px(54), Px(135), Px(34));
                wait.Controls.AddRange([info, cancel]);
                wait.FormClosing += (_, _) => cancellation.Cancel();
                wait.Show(this);
                package = await StorePackage.Fetch(id, Path.Combine(Program.Root, "Extensions", profileName), cancellation.Token);
                if (cancellation.IsCancellationRequested || IsDisposed) return;
            }
            if (!Review(package, profileName)) return;
            var extension = await profile.AddBrowserExtensionAsync(package.DirectoryPath);
            if (extension.Id != package.Id)
            {
                await extension.RemoveAsync();
                throw new InvalidDataException("O WebView2 retornou outro ID. A instalação foi cancelada.");
            }
            keep = true;
            MessageBox.Show(this, extension.Name + " foi instalada no perfil " + profileName + ". Recarregue as páginas abertas para aplicar a extensão.", "Search");
        }
        catch (OperationCanceledException) { if (!IsDisposed) MessageBox.Show("Download cancelado ou tempo esgotado."); }
        catch (Exception ex) { if (!IsDisposed) MessageBox.Show(this, ex.Message, "Falha ao instalar a extensão"); }
        finally
        {
            Installing.Remove(request);
            if (!keep && package != null) DeleteStoreFolder(package.DirectoryPath);
        }
    }

    bool Review(StorePackage package, string profileName)
    {
        using var dialog = Card("Confirmar instalação · " + profileName, 620, 410);
        var summary = new TextBox { ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, BackColor = paper, ForeColor = ink };
        summary.SetBounds(Px(15), Px(14), Px(555), Px(325));
        summary.Text = string.Join(Environment.NewLine, new[]{
            "Perfil · "+profileName,"ID verificado · "+package.Id,
            "Instale apenas extensões de confiança. Elas podem ler ou modificar páginas.",
            "A compatibilidade depende das APIs disponíveis no WebView2.",
            "",package.Name+" · "+package.Version,"","Permissões e sites declarados"
        }.Concat(package.Permissions.Length == 0 ? new[] { "Nenhuma permissão obrigatória listada." } : package.Permissions));
        summary.Select(0, 0);
        var cancel = Btn("Cancelar", () => dialog.DialogResult = DialogResult.Cancel);
        var install = Btn("Instalar", () => dialog.DialogResult = DialogResult.OK);
        cancel.SetBounds(Px(330), Px(354), Px(130), Px(35));
        install.SetBounds(Px(470), Px(354), Px(130), Px(35));
        Pill(cancel); Pill(install, true);
        dialog.CancelButton = cancel;
        dialog.Controls.AddRange([summary, cancel, install]);
        return dialog.ShowDialog(this) == DialogResult.OK;
    }

    static void DeleteStoreFolder(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    async Task<bool> RemoveExtension(CoreWebView2Profile profile, CoreWebView2BrowserExtension extension)
    {
        if (!Confirm("Remover " + extension.Name + "?")) return false;
        string id = extension.Id, name = profile.ProfileName;
        await extension.RemoveAsync();
        if (StorePackage.ParseId(id) == id && !Installing.Contains(name + "/" + id))
            DeleteStoreFolder(Path.Combine(Program.Root, "Extensions", name, id));
        return true;
    }
}
