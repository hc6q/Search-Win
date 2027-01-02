#if SMOKE
using Microsoft.Web.WebView2.Core;
namespace Search;

partial class Browser
{
    // Only in the disposable profile. Ask the extension itself to save two
    // themes, then restore just brightness using the production backup path.
    async Task ProbeReader(CoreWebView2Profile profile)
    {
        if (Environment.GetEnvironmentVariable("SEARCH_TEST_READER")!="true") return;
        const string id="eimadpbcbfnmbkopoojfekhnkhdbieeh";
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var package=await StorePackage.Fetch(id,Path.Combine(Program.Root,"Extensions",profile.ProfileName),timeout.Token);
        var original=current;
        var before=session.Tabs.ToHashSet();
        var installed=await profile.AddBrowserExtensionAsync(package.DirectoryPath);
        try
        {
            if (installed.Id!=id || !installed.IsEnabled) throw new InvalidDataException("Unexpected reader identity");
            var pages=PagesFor(profile,id);
            var page=pages.Options ?? pages.Popup ?? throw new InvalidDataException("Missing reader UI");
            using var host=new Form();
            host.Show(this);
            var view=await LoadExtensionPage(host,profile.ProfileName,id,page);
            var core=view.CoreWebView2;
            await Task.Delay(1500);
            async Task<string> SetTheme(int brightness,int contrast)
            {
                var result=await ExtensionValue(core,id,$$"""
                    chrome.runtime.sendMessage({type:'ui-bg-set-theme',data:{brightness:{{brightness}},contrast:{{contrast}} } });
                    for(let i=0;i<40;i++) {
                        await new Promise(resolve=>setTimeout(resolve,150));
                        for (const name of ['local','sync']) {
                            const area=chrome.storage[name];
                            if (!area) continue;
                            const theme=(await area.get('theme')).theme;
                            if (theme?.brightness==={{brightness}} && theme.contrast==={{contrast}}) return name;
                        }
                    }
                    return null;
                    """);
                return result.GetString() ?? throw new IOException("Reader did not save the test theme");
            }
            var area=await SetTheme(90,110);
            var backup=await ReadPreferences(core,id);
            string key=(area=="sync"?"sync.":"")+"theme.brightness";
            if (!PortableSettings.BackupKeys(backup).Contains(key)) throw new IOException("Reader brightness missing");
            if (await SetTheme(105,115)!=area) throw new IOException("Reader storage area changed");
            await WritePreferences(core,id,PortableSettings.Select(backup,[key]));
            var after=await ReadPreferences(core,id);
            var theme=after.GetProperty(area=="sync"?"sync":"preferences").GetProperty("theme");
            if (theme.GetProperty("brightness").GetInt32()!=90 || theme.GetProperty("contrast").GetInt32()!=115)
                throw new IOException("Reader selective restore mismatch");
            host.Close();
            await RestartExtension(profile,installed);
            installed=(await profile.GetBrowserExtensionsAsync()).Single(e=>e.Id==id && e.IsEnabled);
            using var reopened=new Form { ClientSize=new Size(430,590) };
            reopened.Show(this);
            var popup=await LoadExtensionPage(reopened,profile.ProfileName,id,pages.Popup!);
            var fresh=popup.CoreWebView2;
            var persisted=await ReadPreferences(fresh,id);
            var saved=persisted.GetProperty(area=="sync"?"sync":"preferences").GetProperty("theme");
            if (saved.GetProperty("brightness").GetInt32()!=90 || saved.GetProperty("contrast").GetInt32()!=115)
                throw new IOException("Reader settings changed after restart");
            var controls=await ExtensionValue(fresh,id,"""
                for(let i=0;i<50;i++) {
                    const values=Array.from(document.querySelectorAll('.filter-settings .updown__value-text,.slider__value'),
                        e=>e.textContent.trim()).slice(0,8);
                    if (values.length>=2) return values;
                    await new Promise(resolve=>setTimeout(resolve,100));
                }
                return [];
                """);
            var labels=controls.EnumerateArray().Select(v=>v.GetString()).ToArray();
            if (labels.Length<2 || !((labels[0]=="-10" && labels[1]=="+15") || (labels[0]=="90%" && labels[1]=="115%")))
                throw new IOException("Unexpected Dark Reader controls: "+controls.GetRawText());
            File.AppendAllText("compatibility.log",$"Dark Reader {package.Version} restarted, storage and controls verified {controls.GetRawText()}"+Environment.NewLine);
            File.AppendAllText("compatibility.log",$"Dark Reader {package.Version} {area} brightness restored and contrast retained OK"+Environment.NewLine);
        }
        finally
        {
            await installed.RemoveAsync();
            // The first-run help page can become current during installation.
            // Restore the isolated test controller used by later URL checks.
            if (session.Tabs.Contains(original)) SelectPage(original);
            foreach (var opened in session.Tabs.Where(tab=>!before.Contains(tab)).ToArray())
                ClosePage(opened,false);
        }
    }

    // Opt-in compatibility check. Runs only in the disposable smoke profile.
    async Task ProbeBlocker(CoreWebView2Profile profile, string site, string localUrl)
    {
        if(Environment.GetEnvironmentVariable("SEARCH_TEST_UBOL")!="true")return;
        const string id="ddkjiahejlhfcafbddmgiahcphecmpfh";
        void Report(string line)=>File.AppendAllText("compatibility.log",line+Environment.NewLine);
        CoreWebView2BrowserExtension? installed=null;
        try{
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(25));
            var package=await StorePackage.Fetch(id,Path.Combine(Program.Root,"Extensions",profile.ProfileName),timeout.Token);
            Report("Signed package "+package.Version);
            installed=await profile.AddBrowserExtensionAsync(package.DirectoryPath);
            if(installed.Id!=id||!installed.IsEnabled)throw new InvalidDataException("Unexpected extension identity");
            var pages=PagesFor(profile,id);
            foreach(var page in new[]{pages.Popup!,pages.Options!}){
                await ShowExtension(profile,installed,page,page==pages.Options,this);
                using var host=extensionWindows.Values.Single();
                var view=host.Controls.OfType<Microsoft.Web.WebView2.WinForms.WebView2>().Single();
                await Task.Delay(2200);
                var c=view.CoreWebView2;
                Report(page.AbsolutePath+" title="+c.DocumentTitle+" site="+await c.ExecuteScriptAsync("document.querySelector('#hostname')?.textContent || ''"));
                using var file=File.Create(page==pages.Popup?"panel-ubol.png":"panel-ubol-options.png");
                await c.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
                if(page==pages.Popup){
                    await SaveLiteFilter(c,"fixture.test","#search-test-ad");
                    Report("Custom element filter confirmed");
                    const string read="document.getElementById('search-site')?.dataset.level";
                    var original=await c.ExecuteScriptAsync(read);
                    Report("Initial "+original+" size "+host.ClientSize);
                    if(await c.ExecuteScriptAsync("document.querySelector('#hostname').textContent")!="\"fixture.test\"")
                        throw new Exception("Missing active site");
                    foreach(var target in new[]{0,1}){
                        await c.ExecuteScriptAsync($"document.querySelectorAll('#search-site button')[{target}].click()");
                        await Task.Delay(1200);
                        Report("Changed "+await c.ExecuteScriptAsync(read));
                        c.Reload();
                        await Task.Delay(1200);
                        await LitePanel(c,page,web);
                        await Task.Delay(1000);
                        var reopened=await c.ExecuteScriptAsync(read);
                        Report("Reopened "+reopened);
                        if(reopened!=$"\"{target}\"")throw new Exception("Site mode did not persist");
                    }
                }
                if (page == pages.Options)
                {
                    var backup = await ReadPreferences(c,id);
                    await WritePreferences(c,id,backup);
                    Report("uBlock Origin Lite native backup restored");
                }
                host.Close();
            }
            var first = current;
            New(localUrl);
            var second = current;
            async Task WaitForDocument(string title)
            {
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                while (web?.DocumentTitle != title || active!.Loading) await Task.Delay(60, limit.Token);
            }
            await WaitForDocument("Search test");
            web!.SetVirtualHostNameToFolderMapping("another.test",site,CoreWebView2HostResourceAccessKind.DenyCors);
            Navigate("https://another.test/index.html");
            await WaitForDocument("Local test");
            foreach (var tab in new[] { second, first })
            {
                SelectPage(tab);
                await ShowExtension(profile,installed,pages.Popup!,false,this);
                var popup = extensionPopup ?? throw new Exception("Missing site popup");
                var core = popup.Controls.OfType<Microsoft.Web.WebView2.WinForms.WebView2>().Single().CoreWebView2;
                var expected = tab == first ? "fixture.test" : "another.test";
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(6));
                while (await core.ExecuteScriptAsync("document.querySelector('#hostname')?.textContent") != System.Text.Json.JsonSerializer.Serialize(expected))
                    await Task.Delay(80,limit.Token);
                Report("Reopened on "+expected);
                if (tab == first) popup.Close();
            }
            ClosePage(second,false);
        }catch(Exception e){Report(e.GetType().Name+" "+e.Message);throw;}
        finally{if(installed!=null)await installed.RemoveAsync();}
    }
}
#endif
