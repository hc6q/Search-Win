using Microsoft.Web.WebView2.Core;

namespace Search;

partial class Browser
{
    static string ProviderLabel(string engine) => Address.Host(engine) switch
    {
        "www.google.com" => "Google",
        "duckduckgo.com" => "DuckDuckGo",
        "www.bing.com" => "Bing",
        "www.ecosia.org" => "Ecosia",
        "www.startpage.com" => "Startpage",
        "kagi.com" => "Kagi",
        "search.brave.com" => "Brave Search",
        "www.qwant.com" => "Qwant",
        var host => host
    };

    // Do not keep WebView2 context objects alive beyond the menu deferral.
    void SelectionActions(ContextMenuStrip menu,CoreWebView2ContextMenuRequestedEventArgs request,
                          Page page,Action<Action> queue)
    {
        var target=request.ContextMenuTarget;
        var text=target.SelectionText??"";
        bool secret=page.Private;
        void Open(ToolStrip parent,string label,string destination,bool check=false) =>
            Entry(parent,label,()=>queue(()=>New(destination,secret)),enabled:destination.Length!=0,check:check);

        Open(menu,"Pesquisar",Address.SelectionSearch(text,data.Engine));
        var providers=Branch(menu,"Pesquisar com",text.Trim().Length is >0 and <=8192);
        foreach(var engine in Address.Engines.Prepend(data.Engine).Distinct())
        {
            var url=Address.SelectionSearch(text,engine);
            if(url.Length!=0) Open(providers,ProviderLabel(engine),url,engine==data.Engine);
        }
        Rule(menu);
        void Native(string name,string label,string shortcut,Action? fallback=null)
        {
            var command=request.MenuItems.FirstOrDefault(c=>c.Name==name);
            if(command==null)
            {
                Entry(menu,label,fallback==null?null:()=>queue(fallback),shortcut,fallback!=null);
                return;
            }
            int id=command.CommandId;
            Entry(menu,label,()=>request.SelectedCommandId=id,shortcut,command.IsEnabled);
        }
        Native("copy","Copiar","Ctrl+C",()=>Copy(text));
        Open(menu,"Ir ao endereço da web",Address.SelectedAddress(text));
        var highlight=target.IsRequestedForMainFrame ? Address.HighlightLink(target.PageUri,text) : "";
        Native("copyLinkToHighlight","Copiar link para destacar","",highlight.Length==0?null:()=>Copy(highlight));
        Native("print","Imprimir…","Ctrl+P",PrintViaWindows);
    }
}
