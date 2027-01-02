using static Search.PortableSettings;
using Microsoft.Web.WebView2.Core;
using System.Text.Json;
namespace Search;

partial class Browser
{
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
            if (json.TryGetProperty("extensionId",out var supplied) && supplied.GetString()!=id) throw new InvalidDataException("Extension ID mismatch.");
            if (!json.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.String ||
                !json.TryGetProperty("filteringModes",out var modes) || modes.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Choose a my-ubol-settings.json backup from uBlock Origin Lite.");
            return;
        }
        if (!json.TryGetProperty("extensionId",out var identity) || identity.GetString() != id ||
            !json.TryGetProperty("preferences",out var values) || values.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Choose a Search settings backup for this extension.");
        if (BackupKeys(json).Count() == 0) throw new InvalidDataException("No portable preferences found. Use this extension’s own backup tools.");
    }

    static async Task<JsonElement> ReadPreferences(CoreWebView2 core, string id)
    {
        string code = id == LiteId ? """
            for(let n=0;n<60 && !self.cachedRulesetData?.enabledRulesets;n++)
                await new Promise(resolve=>setTimeout(resolve,50));
            const api = await import(chrome.runtime.getURL('js/backup-restore.js'));
            return await api.backupToObject(self.cachedRulesetData);
            """ : $$"""
            const names = {{JsonSerializer.Serialize(PortableKeys)}};
            const groups = {{JsonSerializer.Serialize(PreferenceGroups)}};
            const themeNames = {{JsonSerializer.Serialize(ThemeFields)}};
            const read = async area => {
                const values = await area.get([...names,...groups]);
                const encoded = (k,v) => groups.includes(k) && typeof v==='string' && v.trimStart().startsWith('{');
                const select = obj => Object.fromEntries(names.filter(k =>
                    !encoded(k,obj[k]) && ['string','number','boolean'].includes(typeof obj[k]) && JSON.stringify(obj[k]).length <= 256)
                    .map(k => [k,obj[k]]));
                function collect(source, depth, parent) {
                    const result = select(source);
                    if (parent==='theme' || parent==='Theme') {
                        for (const key of themeNames) {
                            const value=source[key];
                            if (typeof value==='boolean' || typeof value==='number' || (typeof value==='string' && value.length<=32))
                                result[key]=value;
                        }
                    }
                    if (depth < {{PreferenceDepth}}) for (const group of groups) {
                        let obj = source[group];
                        const serialized = encoded(group,obj);
                        if (serialized) {
                            if (obj.length>65536) continue;
                            try { obj = JSON.parse(obj); } catch { continue; }
                        }
                        if (!obj || typeof obj !== 'object' || Array.isArray(obj)) continue;
                        const selected = collect(obj,depth+1,group);
                        if (Object.keys(selected).length) result[group] = serialized ? JSON.stringify(selected) : selected;
                    }
                    return result;
                }
                return collect(values,0);
            };
            const result = {extensionId:chrome.runtime.id,preferences:await read(chrome.storage.local)};
            if (chrome.storage.sync) {
                try {
                    const sync = await read(chrome.storage.sync);
                    if (Object.keys(sync).length) result.sync = sync;
                } catch { result.syncUnavailable = true; }
            }
            return result;
            """;
        var json = await ExtensionValue(core,id,code);
        if (id!=LiteId) json = Normalize(id,json,false,out _);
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
            """ : $$"""
            const groups = new Set({{JsonSerializer.Serialize(PreferenceGroups)}});
            const encoded = (key,v) => groups.has(key) && typeof v==='string' && v.trimStart().startsWith('{');
            function merge(current, incoming, name) {
                const serialized = encoded(name,incoming);
                const stored = encoded(name,current);
                if (serialized) incoming = JSON.parse(incoming);
                if (stored) current = JSON.parse(current);
                if (current !== undefined && (typeof current !== typeof incoming || current === null || Array.isArray(current)))
                    throw Error('Incompatible setting');
                if (typeof incoming !== 'object') return incoming;
                const result = {...current};
                for (const [key,value] of Object.entries(incoming)) result[key] = merge(current?.[key],value,key);
                return stored || (current===undefined && serialized) ? JSON.stringify(result) : result;
            }
            function matches(actual, expected, name) {
                if (encoded(name,actual)) actual = JSON.parse(actual);
                if (encoded(name,expected)) expected = JSON.parse(expected);
                return typeof expected === 'object'
                    ? Object.entries(expected).every(([key,value])=>matches(actual?.[key],value,key))
                    : actual === expected;
            }
            const changes = [];
            for (const [area,values] of [[chrome.storage.local,data.preferences],[chrome.storage.sync,data.sync]]) {
                if (!values || !Object.keys(values).length) continue;
                if (!area) return false;
                const keys = Object.keys(values);
                const before = await area.get(keys);
                const update = merge(before, values);
                changes.push({area,keys,values,before,update});
            }
            const applied = [];
            try {
                for (const step of changes) {
                    const {area,keys,values,update} = step;
                    await area.set(update);
                    applied.push(step);
                    const actual = await area.get(keys);
                    if (!matches(actual,values)) throw Error('Verification failed');
                }
                return true;
            } catch {
                for (const {area,keys,before} of applied.reverse()) {
                    await area.set(before);
                    await area.remove(keys.filter(key=>!(key in before)));
                }
                return false;
            }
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
                if (id == LiteId && !json.TryGetProperty("filteringModes",out _))
                    throw new InvalidDataException("For JSON without an extension ID, open Extensions → the matching extension → Import preferences.");
                if (id == LiteId) ValidatePreferences(id,json);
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
        bool individual = incoming.ValueKind == JsonValueKind.Undefined;
        if (restore && individual)
        {
            using var file = new OpenFileDialog { Filter = "Extension preferences|*.json" };
            if (file.ShowDialog(this) != DialogResult.OK) return;
            incoming = ReadBackup(file.FileName);
        }
        if (restore && id == LiteId)
        {
            ValidatePreferences(id,incoming);
            if (!Confirm($"Replace the uBlock Origin Lite configuration in {name}?")) return;
        }
        else if (restore)
        {
            bool anonymous = incoming.ValueKind == JsonValueKind.Object && !incoming.TryGetProperty("extensionId",out _);
            incoming = Normalize(id,incoming,individual,out int skipped);
            ValidatePreferences(id,incoming);
            using var f = Card("Restore preferences",540,412);
            var caption = new Label { Text = extension.Name+" · "+name, UseMnemonic=false, AutoEllipsis=true };
            caption.SetBounds(Px(20),Px(16),Px(496),Px(24));
            var info = new Label { Text = (anonymous ? "No ID in this file. Verify the target above. " : "") +
                $"Only checked settings will change. Skipped fields or groups: {skipped}." };
            info.SetBounds(Px(20),Px(44),Px(498),Px(42));
            var list = new CheckedListBox { BackColor=paper, ForeColor=ink, BorderStyle=BorderStyle.None,
                CheckOnClick=true, HorizontalScrollbar=true, AccessibleName="Preferences to restore" };
            list.SetBounds(Px(20),Px(90),Px(500),Px(250));
            foreach (var key in BackupKeys(incoming).Order()) list.Items.Add(key,!anonymous);
            var all = Btn("Toggle all",()=> {
                bool check = list.CheckedItems.Count != list.Items.Count;
                for(int i=0;i<list.Items.Count;i++) list.SetItemChecked(i,check);
            });
            var cancel = Btn("Cancel",()=>f.DialogResult=DialogResult.Cancel);
            var apply = Btn("Restore",()=>{ if (list.CheckedItems.Count>0) f.DialogResult=DialogResult.OK; });
            apply.Enabled=list.CheckedItems.Count>0;
            list.ItemCheck+=(_,e)=>apply.Enabled=e.NewValue==CheckState.Checked || list.CheckedItems.Count>1;
            all.SetBounds(Px(20),Px(360),Px(116),Px(32));
            cancel.SetBounds(Px(298),Px(360),Px(104),Px(32));
            apply.SetBounds(Px(410),Px(360),Px(110),Px(32));
            Pill(all); Pill(cancel); Pill(apply,true);
            f.Controls.AddRange([caption,info,list,all,cancel,apply]); f.CancelButton=cancel;
            f.ActiveControl=list;
            if (f.ShowDialog(this)!=DialogResult.OK) return;
            incoming = PortableSettings.Select(incoming,list.CheckedItems.Cast<string>().ToHashSet());
            ValidatePreferences(id,incoming);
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
            MessageBox.Show(this,"Settings restored. If the old values are still visible, choose Restart extension in the extension menu.",extension.Name);
        }
        else
        {
            var json = await ReadPreferences(core,id);
            host.Close();
            if (!SameProfile(name)) return;
            if (id != LiteId && json.TryGetProperty("syncUnavailable",out _) &&
                !Confirm("The extension’s sync area could not be read. Save local preferences only?")) return;
            using var file = new SaveFileDialog { Filter = "Extension preferences|*.json",
                FileName = id == LiteId ? "my-ubol-settings.json" : id+"-preferences.json" };
            if (file.ShowDialog(this) == DialogResult.OK)
                File.WriteAllText(file.FileName,JsonSerializer.Serialize(json,new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
