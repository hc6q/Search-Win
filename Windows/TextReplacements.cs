using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace Search;

partial class Browser
{
    void TextReplacements()
    {
        string profile=session.Profile;
        var phrases=library.Replacements;
        void Apply()
        {
            Program.Dirty=true;
            foreach (var window in Program.Open.ToArray())
                foreach(var (page,tab) in window.live.ToArray())
                    if(!page.Private && page.Profile==profile && tab.Core!=null)
                        _=window.InstallReplacements(page,tab);
        }
        void Edit(string? existing)
        {
            string? key=existing ?? Ask("Shortcut · one word, up to 40 characters");
            if(key==null)return;
            if(key.Length is 0 or >40 || key.Any(char.IsWhiteSpace))
            { MessageBox.Show(this,"Use one word of up to 40 characters.","Search");return; }
            string? phrase=Ask("Replace “"+key+"” · avoid sensitive information",phrases.GetValueOrDefault(key,""),true);
            if(string.IsNullOrWhiteSpace(phrase) || key==phrase)return;
            if(phrase.Length>2048) { MessageBox.Show(this,"Use up to 2048 characters.","Search");return; }
            phrases[key]=phrase;
            Apply();
        }
        Pick("Text replacements · "+profile,phrases.Keys.Order().ToList(),key=>key+"   →   "+phrases[key],
            key=>Edit(key),key=>{phrases.Remove(key);Apply();},("Add…",()=>Edit(null)));
    }

    async Task InstallReplacements(Page page,Live tab)
    {
        if(page.Private || data.Profiles[page.Profile].Replacements.Count==0 && tab.ReplacementScript==null)return;
        await tab.ScriptLock.WaitAsync();
        try
        {
            if (tab.Core is not {} core) return;
            if (tab.ReplacementScript==null)
                await core.CallDevToolsProtocolMethodAsync("Page.enable","{}");
            var entries=data.Profiles[page.Profile].Replacements.Select(p=>new[]{p.Key,p.Value}).ToArray();
            var request=JsonSerializer.Serialize(new {
                source=Resource("replacements.js")+"("+JsonSerializer.Serialize(entries)+");",
                worldName="SearchTextReplacements",runImmediately=true
            });
            using var result=JsonDocument.Parse(await core.CallDevToolsProtocolMethodAsync("Page.addScriptToEvaluateOnNewDocument",request));
            if(tab.Core!=core)return;
            var previous=tab.ReplacementScript;
            tab.ReplacementScript=result.RootElement.GetProperty("identifier").GetString();
            if(previous!=null)
                await core.CallDevToolsProtocolMethodAsync("Page.removeScriptToEvaluateOnNewDocument",JsonSerializer.Serialize(new{identifier=previous}));
        }
        catch(Exception e) when(e is System.Runtime.InteropServices.COMException or InvalidOperationException or ArgumentException)
        {
            System.Diagnostics.Debug.WriteLine(e.Message);
        }
        finally { tab.ScriptLock.Release(); }
    }
}
