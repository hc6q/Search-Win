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
            File.AppendAllText("compatibility.log","EDGE injected E_ABORT transient, bounded retry, manual recovery and close OK"+Environment.NewLine);
        }
        finally {TestInitialization=null;}
    }
}
#endif
