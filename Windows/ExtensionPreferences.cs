using Microsoft.Web.WebView2.Core;
using System.Text.Json;
namespace Search;

partial class Browser
{
    // Only portable UI settings. Never bulk-copy a storage database, credentials,
    // or another extension's data. Unknown keys stay with the source extension.
    static readonly string[] PortableKeys = [
        "theme", "darkMode", "colorScheme", "language", "locale", "fontSize", "zoom",
        "enabled", "showBadge", "showIcon", "notifications", "showNotifications",
        "compactMode", "autoUpdate", "autoReload", "accentColor", "sidebarPosition"
    ];

    static async Task<JsonElement> ExtensionValue(CoreWebView2 core, string id, string code)
    {
        if (!ExtensionPages.Owns(new Uri(core.Source),id)) throw new InvalidOperationException("Extension page changed.");
        string expression = $$"""
            (async () => {
                if (location.protocol !== 'chrome-extension:' || location.host !== '{{id}}' ||
                    chrome.runtime.id !== '{{id}}') throw Error('Unexpected extension');
                {{code}}
            })()
            """;
        var command = JsonSerializer.Serialize(new { expression, awaitPromise = true, returnByValue = true });
        string response = await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",command).WaitAsync(TimeSpan.FromSeconds(15));
        using var doc = JsonDocument.Parse(response);
        if (doc.RootElement.TryGetProperty("exceptionDetails",out _) ||
            !doc.RootElement.GetProperty("result").TryGetProperty("value",out var value))
            throw new InvalidOperationException("This extension does not support this operation. Use its own Options page.");
        return value.Clone();
    }

    static void ValidatePreferences(string id, JsonElement json)
    {
        if (json.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Expected an extension settings object.");
        if (id == LiteId)
        {
            if (!json.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.String ||
                !json.TryGetProperty("filteringModes",out var modes) || modes.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Choose a my-ubol-settings.json backup from uBlock Origin Lite.");
            return;
        }
        if (!json.TryGetProperty("extensionId",out var identity) || identity.GetString() != id ||
            !json.TryGetProperty("preferences",out var values) || values.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Choose a Search settings backup for this extension.");
        int count = 0;
        foreach (var pair in values.EnumerateObject())
        {
            if (!PortableKeys.Contains(pair.Name) ||
                pair.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False) ||
                pair.Value.GetRawText().Length > 256)
                throw new InvalidDataException("Unsupported preference: "+pair.Name);
            count++;
        }
        if (count == 0) throw new InvalidDataException("No portable preferences found. Use this extension’s own backup tools.");
    }

    static async Task<JsonElement> ReadPreferences(CoreWebView2 core, string id)
    {
        string code = id == LiteId ? """
            for(let n=0;n<60 && !self.cachedRulesetData?.enabledRulesets;n++)
                await new Promise(resolve=>setTimeout(resolve,50));
            const api = await import(chrome.runtime.getURL('js/backup-restore.js'));
            return await api.backupToObject(self.cachedRulesetData);
            """ : $$"""
            const values = await chrome.storage.local.get({{JsonSerializer.Serialize(PortableKeys)}});
            const preferences = Object.fromEntries(Object.entries(values).filter(([,v]) =>
                ['string','number','boolean'].includes(typeof v) && JSON.stringify(v).length <= 256));
            return {extensionId:chrome.runtime.id,preferences};
            """;
        var json = await ExtensionValue(core,id,code);
        ValidatePreferences(id,json);
        return json;
    }

    static async Task WritePreferences(CoreWebView2 core, string id, JsonElement json)
    {
        ValidatePreferences(id,json);
        string code = "const data = JSON.parse(" + JsonSerializer.Serialize(json.GetRawText()) + ");\n";
        code += id == LiteId ? """
            const api = await import(chrome.runtime.getURL('js/backup-restore.js'));
            await api.restoreFromObject(data);
            return true;
            """ : """
            await chrome.storage.local.set(data.preferences);
            const actual = await chrome.storage.local.get(Object.keys(data.preferences));
            return Object.entries(data.preferences).every(([key,value])=>actual[key]===value);
            """;
        if ((await ExtensionValue(core,id,code)).ValueKind != JsonValueKind.True)
            throw new IOException("The extension did not save all selected settings.");
    }

    static JsonElement ReadBackup(string path)
    {
        if (new FileInfo(path).Length > 4*1024*1024) throw new InvalidDataException("Backup exceeds 4 MB.");
        return JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(path));
    }

    void ImportPreferenceFiles() => ExtensionTask(async () =>
    {
        if (current.Private) { MessageBox.Show(this,"Open a regular tab to restore preferences."); return; }
        using var files = new OpenFileDialog { Filter = "Extension backups|*.json", Multiselect = true };
        if (files.ShowDialog(this) != DialogResult.OK) return;
        string profileName = session.Profile;
        var profile = await ExtensionProfile(profileName);
        var extensions = await profile.GetBrowserExtensionsAsync();
        foreach (string path in files.FileNames)
        {
            if (!SameProfile(profileName)) return;
            try
            {
                var json = ReadBackup(path);
                string id = json.TryGetProperty("extensionId",out var key) ? key.GetString() ?? "" : LiteId;
                ValidatePreferences(id,json);
                var extension = extensions.FirstOrDefault(x => x.Id == id && x.IsEnabled);
                if (extension == null) throw new InvalidDataException("Install and enable the matching extension first.");
                var pages = PagesFor(profile,id);
                var destination = pages.Options ?? pages.Popup ?? pages.Side;
                if (destination == null || (!pages.Storage && id != LiteId))
                    throw new InvalidDataException("Use the extension’s own restore tools.");
                await TransferPreferences(profile,extension,destination,true,json);
            }
            catch (Exception error)
            {
                if (IsDisposed) return;
                MessageBox.Show(this,Path.GetFileName(path) + Environment.NewLine + error.Message,"Restore preferences");
            }
        }
    });

    async Task TransferPreferences(CoreWebView2Profile profile, CoreWebView2BrowserExtension extension, Uri page, bool restore, JsonElement incoming = default)
    {
        string id = extension.Id, name = profile.ProfileName;
        if (!SameProfile(name) || !extension.IsEnabled) return;
        if (restore && incoming.ValueKind == JsonValueKind.Undefined)
        {
            using var file = new OpenFileDialog { Filter = "Extension preferences|*.json" };
            if (file.ShowDialog(this) != DialogResult.OK) return;
            incoming = ReadBackup(file.FileName);
        }
        if (restore)
        {
            ValidatePreferences(id,incoming);
            if (!Confirm($"Restore settings for {extension.Name} in {name}? This overwrites the corresponding preferences.")) return;
        }
        if (!SameProfile(name)) return;
        using var host = new Form { Text = extension.Name, StartPosition = FormStartPosition.CenterParent,
            ClientSize = new(Px(680),Px(460)), BackColor = paper, ShowInTaskbar = false };
        host.Show(this);
        var view = await LoadExtensionPage(host,name,id,page);
        var core = view.CoreWebView2;
        if (!SameProfile(name) || !extension.IsEnabled) return;
        if (restore)
        {
            // Lite restores a full configuration. Save the prior one for rollback.
            JsonElement prior = id == LiteId ? await ReadPreferences(core,id) : default;
            if (!SameProfile(name)) return;
            try { await WritePreferences(core,id,incoming); }
            catch
            {
                if (id == LiteId && !host.IsDisposed) await WritePreferences(core,id,prior);
                throw;
            }
            host.Close();
            MessageBox.Show(this,"Settings restored. Reopen the extension to see the changes.",extension.Name);
        }
        else
        {
            var json = await ReadPreferences(core,id);
            host.Close();
            if (!SameProfile(name)) return;
            using var file = new SaveFileDialog { Filter = "Extension preferences|*.json",
                FileName = id == LiteId ? "my-ubol-settings.json" : id+"-preferences.json" };
            if (file.ShowDialog(this) == DialogResult.OK)
                File.WriteAllText(file.FileName,JsonSerializer.Serialize(json,new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
