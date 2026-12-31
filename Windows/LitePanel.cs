using Microsoft.Web.WebView2.Core;
using System.Text.Json;

namespace Search;

partial class Browser
{
    const string LiteId = "ddkjiahejlhfcafbddmgiahcphecmpfh";

    bool pickingForLite;

    void StartPicker(bool lite)
    {
        if (web is not { } core) return;
        picking = current;
        pickingForLite = lite;
        _ = core.ExecuteScriptAsync(Resource("picker.js"));
    }

    static async Task SaveLiteFilter(CoreWebView2 core, string hostname, string selector)
    {
        var command = JsonSerializer.Serialize(new { what = "addCustomFilters", hostname, selectors = new[] { selector } });
        var saved = await ExtensionValue(core, LiteId, $$"""
            const request = {{command}};
            await chrome.runtime.sendMessage(request);
            const filters = await chrome.runtime.sendMessage({what:'getAllCustomFilters'});
            return filters.some(([host,selectors]) => host === request.hostname && selectors.includes(request.selectors[0]));
            """);
        if (saved.ValueKind != JsonValueKind.True)
            throw new IOException("uBlock Origin Lite did not confirm this filter.");
    }

    async Task BlockWithLite(Page tab, string address, string selector)
    {
        bool Valid() => current == tab && !tab.Private && tab.Url == address && web?.Source == address;
        if (!Valid() || web is not { } source) return;
        var profile = source.Profile;
        var extension = (await profile.GetBrowserExtensionsAsync()).FirstOrDefault(x => x.IsEnabled && x.Id == LiteId);
        if (!Valid() || extension == null || PagesFor(profile,LiteId).Popup is not { } popup) return;
        string hostname = new Uri(address).IdnHost;
        if (!Confirm($"Add this filter to uBlock Origin Lite?\n{hostname}##{selector}") || !Valid()) return;
        using var host = new Form { Text = extension.Name, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent,
            BackColor = paper, ClientSize = new Size(Px(290),Px(260)) };
        host.Show(this);
        var view = await LoadExtensionPage(host,profile.ProfileName,LiteId,popup);
        if (!Valid() || !extension.IsEnabled) return;
        await SaveLiteFilter(view.CoreWebView2,hostname,selector);
        if (Valid())
            await source.ExecuteScriptAsync("document.querySelector(" + JsonSerializer.Serialize(selector) + ")?.style.setProperty('display','none','important')");
    }

    // The WebView2 popup is a standalone view. Offer site modes through
    // Lite's own worker only when its normal active-tab lookup has failed.
    async Task LitePanel(CoreWebView2 panel, Uri page, CoreWebView2? source)
    {
        if (page.Host != LiteId || page.AbsolutePath != "/popup.html" ||
            source == null || source != web || !SameProfile(panel.Profile.ProfileName) ||
            !SameProfile(source.Profile.ProfileName) || source.Profile.IsInPrivateModeEnabled ||
            !Uri.TryCreate(source.Source, UriKind.Absolute, out var site) ||
            site.Scheme is not ("https" or "http") || site.HostNameType != UriHostNameType.Dns) return;
        var host = JsonSerializer.Serialize(site.IdnHost);
        await panel.ExecuteScriptAsync($$"""
            (async () => {
                if (location.href !== {{JsonSerializer.Serialize(page.AbsoluteUri)}} ||
                    chrome.runtime.id !== '{{LiteId}}' ||
                    !chrome.runtime.getManifest().permissions.includes('activeTab')) return;
                const body = document.body;
                for(let i=0; i<40 && body.classList.contains('loading'); i++)
                    await new Promise(r=>setTimeout(r,50));
                const label = document.querySelector('main #hostname');
                if (!label || !body.classList.contains('nodata')) return;
                const hostname = {{host}};
                const send = (what, level) => chrome.runtime.sendMessage({what, hostname, level});
                const data = await send('popupPanelData');
                const valid = n => Number.isInteger(n) && n >= 0 && n <= 3;
                if (!valid(data?.level) || data.disabledFeatures?.length) return;
                const box = document.createElement('section');
                box.id = 'search-site';
                box.style.cssText = 'padding:12px;display:grid;grid-template-columns:1fr 1fr;gap:6px';
                const note = document.createElement('small');
                note.style.cssText = 'grid-column:1/-1;text-align:center;min-height:2.6em;max-width:20em;line-height:1.25';
                note.setAttribute('role','status');
                const pt = chrome.i18n.getUILanguage().startsWith('pt');
                const buttons = [];
                const render = level => {
                    box.dataset.level = level;
                    buttons.forEach((b,i)=>{
                        b.setAttribute('aria-pressed', i === level);
                        b.style.background = i === level ? '#3467ce' : 'rgba(130,130,145,.16)';
                        b.style.color = i === level ? 'white' : 'inherit';
                        b.disabled = i === level;
                        b.style.setProperty('opacity','1','important');
                    });
                };
                for (let i=0;i<4;i++) {
                    const b = document.createElement('button');
                    b.textContent = chrome.i18n.getMessage('filteringMode'+i+'Name') || ['Off','Basic','Optimal','Complete'][i];
                    b.style.cssText='font:inherit;padding:8px 4px;border:0;border-radius:8px;cursor:pointer;opacity:1';
                    b.onclick = async () => {
                        buttons.forEach(el=>el.disabled=true);
                        let level = Number(box.dataset.level);
                        try {
                            if (i>1 && !(await chrome.permissions.contains({origins:['*://*.'+hostname+'/*']}))) {
                                note.textContent=pt?'Conceda acesso nas opções do uBlock.':'Allow site access in uBlock settings.';
                                return;
                            }
                            await send('setFilteringMode',i);
                            const saved=await send('getFilteringMode');
                            if(valid(saved)) level=saved;
                            if(saved!==i) throw Error();
                            note.textContent=pt?'Recarregue a aba para aplicar.':'Reload the tab to apply.';
                        } catch {
                            note.textContent=pt?'Não foi possível salvar.':'Could not save this mode.';
                        } finally { render(level); }
                    };
                    buttons.push(b);
                    box.append(b);
                }
                box.append(note);
                render(data.level);
                label.textContent=hostname;
                for (const el of document.querySelectorAll('main > .needData')) el.style.display='none';
                label.after(box);
            })().catch(()=>{})
            """);
    }
}
