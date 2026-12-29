#if SMOKE
using Microsoft.Web.WebView2.Core;
namespace Search;

partial class Browser
{
    // Opt-in compatibility check. Runs only in the disposable smoke profile.
    async Task ProbeBlocker(CoreWebView2Profile profile)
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
                using var host=new Form{ClientSize=page==pages.Popup?new Size(440,540):new Size(880,600)};
                host.Show(this);
                var view=await LoadExtensionPage(host,profile.ProfileName,id,page);
                await LitePanel(view.CoreWebView2,page,web);
                await Task.Delay(2200);
                var c=view.CoreWebView2;
                Report(page.AbsolutePath+" title="+c.DocumentTitle+" site="+await c.ExecuteScriptAsync("document.querySelector('#hostname')?.textContent || ''"));
                using var file=File.Create(page==pages.Popup?"panel-ubol.png":"panel-ubol-options.png");
                await c.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
                if(page==pages.Popup){
                    const string read="document.getElementById('search-site')?.dataset.level";
                    var original=await c.ExecuteScriptAsync(read);
                    Report("Initial "+original+" layout "+await c.ExecuteScriptAsync("[document.body.className,document.querySelector('main')?.outerHTML.slice(0,250)]"));
                    if(original is "\"0\"" or "\"1\"" or "\"2\"" or "\"3\""){
                        var target=original=="\"0\"" ? 1 : 0;
                        await c.ExecuteScriptAsync($"document.querySelectorAll('#search-site button')[{target}].click()");
                        await Task.Delay(1200);
                        Report("Changed "+await c.ExecuteScriptAsync(read));
                        c.Reload();
                        await Task.Delay(1200);
                        await LitePanel(c,page,web);
                        await Task.Delay(1000);
                        Report("Reopened "+await c.ExecuteScriptAsync(read));
                    }
                }
                host.Close();
            }
        }catch(Exception e){Report(e.GetType().Name+" "+e.Message);}
        finally{if(installed!=null)await installed.RemoveAsync();}
    }
}
#endif
