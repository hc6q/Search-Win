#if SMOKE
using Microsoft.Web.WebView2.Core;
namespace Search;

partial class Browser
{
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
