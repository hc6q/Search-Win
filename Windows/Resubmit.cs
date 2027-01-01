using Microsoft.Web.WebView2.Core;

namespace Search;

partial class Browser
{
    // Decide at request time: the same URL can serve GET and POST documents.
    // No form values are read or retained by Search.
    void GuardResubmission(Page page, Live tab, CoreWebView2 core, CoreWebView2Environment env)
    {
        ulong? reload=null;
        string destination="";
        core.NavigationStarting+=(_,args)=>{
            reload=!args.IsRedirected && args.NavigationKind==CoreWebView2NavigationKind.Reload
                ? args.NavigationId : null;
            destination=reload.HasValue ? args.Uri.Split('#',2)[0] : "";
        };
        core.NavigationCompleted+=(_,args)=>{ if(reload==args.NavigationId) reload=null; };
        core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.Document,
            CoreWebView2WebResourceRequestSourceKinds.Document);
        core.WebResourceRequested+=(_,args)=>{
            if(reload is not ulong id || args.ResourceContext!=CoreWebView2WebResourceContext.Document ||
                args.Request.Uri.Split('#',2)[0]!=destination) return;
            reload=null;
            if(args.Request.Method!="POST") return;

            // Leave the WebView2 callback before opening a modal dialog.
            var deferral=args.GetDeferral();
            BeginInvoke(() => {
                using(deferral)
                {
                    if(tab.Core!=core) return;
                    bool stillCurrent()=>current==page && tab.Navigation==id && tab.Core==core;
                    bool pt=System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="pt";
                    bool allow=stillCurrent() && Confirm(pt
                        ? "Reenviar o formulário? Recarregar pode repetir uma compra ou outra ação."
                        : "Resubmit the form? Reloading may repeat a purchase or another action.");
                    if(tab.Core==core && (!allow || !stillCurrent()))
                        args.Response=env.CreateWebResourceResponse(null,204,"No Content","Cache-Control: no-store");
                }
            });
        };
    }
}
