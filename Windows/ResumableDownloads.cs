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
            if(Disposing || IsDisposed || current.Url!="search://downloads" || own==null) return;
            // Rebuilding replaces the controls. Restore only the same action or
            // the same file, never move focus to a destructive fallback.
            var action=own.Controls.OfType<SettingButton>().FirstOrDefault(b=>b.Focused)?.Text;
            var list=own.Controls.Find("LibraryItems",true).OfType<ListBox>().FirstOrDefault();
            var selectedFile=list?.SelectedItem;
            bool focused=list?.Focused==true;
            RenderOwn();
            if(own==null) return;
            if(selectedFile!=null && own.Controls.Find("LibraryItems",true).FirstOrDefault() is ListBox next)
            {
                int index=next.Items.Cast<object>().ToList().FindIndex(item=>ReferenceEquals(item,selectedFile));
                if(index>=0) next.SelectedIndex=index;
                if(focused && next.CanFocus) next.Focus();
            }
            if(action!=null)
                own.Controls.OfType<SettingButton>().FirstOrDefault(b=>b.Text==action ||
                    (action is "Resume" or "Resume…" && b.Text is "Resume" or "Resume…"))?.Focus();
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
