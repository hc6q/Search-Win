#if SMOKE
namespace Search;
partial class Browser
{
    Action<Page>? TestInitialization;
    async Task CheckInitialization(string root)
    {
        var original=current;
        int attempts=0,abortCount=0;
        TestInitialization=p=>{
            if(!p.Url.StartsWith(root+"/init-")) return;
            if(++attempts<=abortCount)
                throw new System.Runtime.InteropServices.COMException("test cancellation",unchecked((int)0x80004004));
        };
        async Task Wait(Func<bool> condition)
        {
            using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(8));
            while(!condition()) await Task.Delay(35,limit.Token);
        }
        try
        {
            abortCount=1;
            New(root+"/init-once");
            var once=current;
            await Wait(()=>web?.DocumentTitle=="/init-once" && active is {Loading:false});
            if(attempts!=2 || once!=current || active!.Failure!=null) throw new Exception("Transient abort");
            ClosePage(once,false);

            attempts=0;abortCount=2;
            New(root+"/init-twice");
            var twice=current;
            await Wait(()=>active?.Failure?.Visible==true);
            await Task.Delay(300);
            if(attempts!=2 || web!=null || current!=twice) throw new Exception("Unbounded recovery");
            active!.Failure!.Retry.PerformClick();
            await Wait(()=>web?.DocumentTitle=="/init-twice" && active is {Loading:false});
            if(attempts!=3 || current!=twice) throw new Exception("Manual retry");
            ClosePage(twice,false);

            attempts=0;abortCount=1;
            New(root+"/init-close");
            var closing=current;
            await Wait(()=>active?.StartAborted==true);
            ClosePage(closing,false);
            await Task.Delay(300);
            if(live.ContainsKey(closing) || session.Tabs.Contains(closing) || current!=original || attempts!=1)
                throw new Exception("Closed tab revived");
            attempts=0;abortCount=1;
            New(root+"/init-switch");
            var background=current;
            await Wait(()=>active?.StartAborted==true);
            for(int i=0;i<12;i++) SelectPage(i%2==0?original:background);
            SelectPage(original);
            await Wait(()=>live.GetValueOrDefault(background)?.Core?.DocumentTitle=="/init-switch" && !live[background].Loading);
            if(current!=original || attempts!=2 || live[background].View.Visible)
                throw new Exception("Background recovery stole selection");
            SelectPage(background);
            if(web?.DocumentTitle!="/init-switch" || active!.Failure!=null) throw new Exception("Recovered tab missing");
            ClosePage(background,false);

            attempts=0;
            New(root+"/init-stale");
            await Wait(()=>active?.StartAborted==true);
            Navigate(root+"/init-replaced");
            await Wait(()=>web?.DocumentTitle=="/init-replaced" && active is {Loading:false});
            await Task.Delay(300);
            if(attempts!=2 || current.Url!=root+"/init-replaced" || web?.DocumentTitle!="/init-replaced")
                throw new Exception("Stale retry replaced the new address");
            ClosePage(current,false);
            File.AppendAllText("compatibility.log","EDGE E_ABORT rapid switches, background retry and changed destination OK"+Environment.NewLine);
            File.AppendAllText("compatibility.log","EDGE injected E_ABORT transient, bounded retry, manual recovery and close OK"+Environment.NewLine);
        }
        finally {TestInitialization=null;}
    }
}
#endif
