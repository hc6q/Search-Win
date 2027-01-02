using Microsoft.Web.WebView2.Core;

namespace Search;

partial class Browser
{
    bool downloadRefreshPending;
    bool SameDownloads(Page page) => current!=null && page.Profile==current.Profile && page.Private==current.Private;

    void RefreshDownloads(Page source)
    {
        if(downloadRefreshPending || IsDisposed || Disposing || !IsHandleCreated ||
           !SameDownloads(source) || current.Url!="search://downloads") return;
        downloadRefreshPending=true;
        BeginInvoke(new Action(()=>
        {
            downloadRefreshPending=false;
            if(!Disposing && !IsDisposed && current.Url=="search://downloads") RenderOwn();
        }));
    }

    void AddResumeControl(Func<string,Action,SettingButton> add)
    {
        var paused=live.Where(pair=>SameDownloads(pair.Key))
            .SelectMany(pair=>pair.Value.Resumable.Select(op=>(page:pair.Key,op)))
            .ToArray();
        if(paused.Length==0) return;

        void Resume(Page page,CoreWebView2DownloadOperation op)
        {
            if(!SameDownloads(page) || !live.TryGetValue(page,out var tab) ||
               tab.View.IsDisposed || !tab.Resumable.Contains(op)) return;
            try
            {
                if(op.State==CoreWebView2DownloadState.Interrupted && op.CanResume)
                {
                    op.Resume();
                    return;
                }
                tab.Resumable.Remove(op);
                RefreshDownloads(page);
            }
            catch(Exception ex) when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
            {
                MessageBox.Show(this,"Could not resume this download. Check your connection and try again.","Downloads");
            }
        }

        if(paused.Length==1)
        {
            var (page,op)=paused[0];
            var name=Path.GetFileName(op.ResultFilePath);
            var button=add("Resume",()=>Resume(page,op));
            button.AccessibleName="Resume "+name;
            var tip=new ToolTip();
            tip.SetToolTip(button,name);
            button.Disposed+=(_,_)=>tip.Dispose();
            return;
        }
        SettingButton? picker=null;
        picker=add("Resume…",()=>
        {
            if(picker==null || picker.IsDisposed) return;
            var menu=Popup();
            foreach(var (page,op) in paused)
                if(live.TryGetValue(page,out var tab) && tab.Resumable.Contains(op))
                    Entry(menu,Path.GetFileName(op.ResultFilePath),()=>Resume(page,op));
            if(menu.Items.Count==0) menu.Dispose();
            else menu.Show(picker,new Point(0,picker.Height));
#if SMOKE
            if(menu.Visible) resumeMenu=menu;
#endif
        });
    }
}
