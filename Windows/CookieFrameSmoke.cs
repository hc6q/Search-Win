#if SMOKE
using Microsoft.Web.WebView2.Core;
namespace Search;

partial class Browser
{
    static async Task CheckCookieFrames(CoreWebView2 core,string site)
    {
        const string top="https://fixture.test";
        const string other="cookie-frame.test";
        const string path="/cookie-frame.html";
        if(new Uri(core.Source).GetLeftPart(UriPartial.Authority)!=top)
            throw new Exception("Expected disposable cookie test origin");
        var manager=core.CookieManager;
        var seeded=new List<CoreWebView2Cookie>();
        var file=Path.Combine(site,path[1..]);
        File.WriteAllText(file,"""
            <!doctype html><script>
            const names=new Set(document.cookie.split('; ').map(pair=>pair.split('=')[0]));
            const flags=['Strict','Lax','None','Hidden'].map(k=>Number(names.has('frameProbe'+k))).join('');
            parent.postMessage({secure:isSecureContext,flags},'https://fixture.test');
            </script>
            """);
        core.SetVirtualHostNameToFolderMapping(other,site,CoreWebView2HostResourceAccessKind.DenyCors);
        try
        {
            foreach(var host in new[]{"fixture.test",other})
            {
                foreach(var kind in new[]{"Strict","Lax","None","Hidden"})
                {
                    var cookie=manager.CreateCookie("frameProbe"+kind,"fixture",host,path);
                    cookie.IsSecure=true;
                    cookie.IsHttpOnly=kind=="Hidden";
                    cookie.SameSite=kind=="Hidden"?CoreWebView2CookieSameSiteKind.None:
                        Enum.Parse<CoreWebView2CookieSameSiteKind>(kind);
                    manager.AddOrUpdateCookie(cookie);
                    seeded.Add(cookie);
                }
                var url="https://"+host+path;
                var stored=await manager.GetCookiesAsync(url);
                if(stored.Count(c=>c.Name.StartsWith("frameProbe",StringComparison.Ordinal))!=4)
                    throw new Exception("Cookie frame setup failed");
                await core.ExecuteScriptAsync($$"""
                    (()=>{
                        const f=document.createElement('iframe');
                        f.id='cookie-probe';
                        window.cookieProbe=null;
                        window.receiveProbe=e=>{
                            if(e.origin!=='https://{{host}}'||e.source!==f.contentWindow)return;
                            window.cookieProbe=e.data.secure?e.data.flags:'insecure';
                        };
                        addEventListener('message',window.receiveProbe);
                        f.src='{{url}}';
                        document.body.appendChild(f);
                    })()
                    """);
                try
                {
                    string flags="null";
                    for(int i=0;i<80 && flags=="null";i++)
                    {
                        await Task.Delay(50);
                        flags=await core.ExecuteScriptAsync("window.cookieProbe");
                    }
                    bool thirdParty=host==other;
                    File.AppendAllText("compatibility.log",$"EDGE HTTPS virtual frame thirdParty={thirdParty} Strict/Lax/None/HttpOnly={flags}"+Environment.NewLine);
                    // Blocking all third-party cookies is also a valid profile policy.
                    if(thirdParty ? flags is not ("\"0010\"" or "\"0000\"") : flags!="\"1110\"")
                        throw new Exception($"Cookie visibility mismatch thirdParty={thirdParty} flags={flags}");
                }
                finally
                {
                    await core.ExecuteScriptAsync("""
                        removeEventListener('message',window.receiveProbe);
                        document.getElementById('cookie-probe')?.remove();
                        delete window.receiveProbe;delete window.cookieProbe;
                        """);
                }
            }
        }
        finally
        {
            foreach(var c in seeded) manager.DeleteCookie(c);
            core.ClearVirtualHostNameToFolderMapping(other);
            File.Delete(file);
        }
    }
}
#endif
