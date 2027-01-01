using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Search;

partial class Browser
{
    static bool InitializationAborted(Exception error) =>
        error is OperationCanceledException || error.HResult==unchecked((int)0x80004004);

    bool RetryInitialization(Page page)
    {
        if (!live.TryGetValue(page,out var failed) || !failed.StartAborted) return false;
        live.Remove(page);
        failed.Failure?.Dispose();
        failed.View.Dispose();
        if (!IsDisposed && !Disposing && session.Tabs.Contains(page) && page.Url!="" && Address.Internal(page.Url)==null)
            _ = ShowPage(page);
        return true;
    }

    async Task RecoverInitialization(Page page,Live interrupted,bool retry)
    {
        // Keep the tab in the layout, but never reuse a partially configured
        // controller (its settings and document scripts may be incomplete).
        var view=new WebView2 { DefaultBackgroundColor=paper, AllowExternalDrop=false };
        var replacement=live[page]=new Live{View=view,StartAborted=true};
        scripts.Remove(page);
        interrupted.Failure?.Dispose();
        interrupted.Favicon?.Dispose();
        interrupted.View.Dispose();
        stage.Controls.Add(view);
        Arrange();
        if(retry)
        {
            await Task.Delay(180);
            if(IsDisposed || Disposing || view.IsDisposed || live.GetValueOrDefault(page)!=replacement) return;
            live.Remove(page);
            view.Dispose();
            if(session.Tabs.Contains(page) && page.Url!="" && Address.Internal(page.Url)==null)
                await ShowPage(page,canRetry:false);
            return;
        }
        var panel=new ConnectionPage(page.Url,CoreWebView2WebErrorStatus.OperationCanceled,
            ()=> { if(live.GetValueOrDefault(page)==replacement) RetryInitialization(page); })
            {Bounds=view.Bounds,BackColor=paper,ForeColor=ink,Visible=false};
        replacement.Failure=panel;
        stage.Controls.Add(panel);
        Arrange();
    }
}
