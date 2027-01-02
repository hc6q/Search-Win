#if SMOKE
namespace Search;

partial class Browser
{
    readonly int[] paneAttempts=new int[3];
    readonly List<Live> abortedPanes=[];

    void ArmUpgradeTest()
    {
        if(session.Tabs.Count!=4) throw new Exception("Expected four upgraded tabs");
        void Abort(Page page)
        {
            abortedPanes.Add(live[page]);
            throw new System.Runtime.InteropServices.COMException("test cancellation",unchecked((int)0x80004004));
        }
        TestInitialization=page=>{
            int index=session.Tabs.IndexOf(page);
            if(index is <0 or >=3) throw new Exception("Unexpected background activation");
            if(++paneAttempts[index]==1 && index==0) Abort(page);
        };
        TestAfterScripts=page=>{
            if(page==session.Tabs[1] && paneAttempts[1]==1) Abort(page);
        };
    }

    async Task VerifyUpgradeTest()
    {
        using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var pages=session.Tabs.Take(3).ToArray();
        for(int i=0;i<3;i++)
        {
            while(live.GetValueOrDefault(pages[i]) is not {Loading:false, Failure:null, Core: {} core}
                  || core.DocumentTitle!="retry-"+i)
                await Task.Delay(50,limit.Token);
        }
        if(!paneAttempts.SequenceEqual(new[]{2,2,1}) || abortedPanes.Count!=2 ||
           abortedPanes.Any(l=>!l.View.IsDisposed) || live.Count!=3 ||
           !panes.SequenceEqual(pages) || current!=pages[1] || !pages[0].Pinned ||
           !live[pages[2]].Core!.IsMuted || pages.Any(p=>!live[p].View.Visible) ||
           cuts.Count!=2 || Math.Abs(cuts[0]-.3)>.001 || Math.Abs(cuts[1]-.7)>.001 ||
           session.Tabs[3].Title!="Background" || !Program.Save())
            throw new Exception("Upgraded pane recovery mismatch: "+string.Join(",",paneAttempts));
        File.WriteAllText(Path.Combine(Program.Root,"verified"),"upgrade");
        Close();
    }

    internal async Task RecoverySmoke(string phase)
    {
        static async Task WaitForWindows()
        {
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(4));
            while(Program.Open.Any(window=>window.current==null)) await Task.Delay(30,timeout.Token);
        }
        await WaitForWindows();
        if(phase=="upgrade") { await VerifyUpgradeTest(); return; }
        var path=Path.Combine(Program.Root,"session.json");
        const string original="https://example.test/committed";
        const string updated="https://example.test/new";
        const string other="https://example.test/second";
        if(phase is "first" or "replace")
        {
            if(session.Tabs.Count!=1 || current.Url!="" || File.Exists(path))
                throw new Exception("Recovery fixture requires an empty profile");
            var pin=new Page{Url=original,Zoom=1.75,Pinned=true,Profile=current.Profile,Space=current.Space};
            session.Tabs.Insert(0,pin);
            session.Tabs.Add(new Page{Url="https://example.test/private-marker",Private=true});
            session.Tabs.Add(new Page{Url="https://example.test/draft-marker",Draft=true});
            if(phase=="replace")
            {
                Program.Window(new Session{Tabs=[new Page(),new Page{Url=other},new Page{Private=true,Url="https://example.test/private-marker"}]});
                await WaitForWindows();
        if(phase=="upgrade") { await VerifyUpgradeTest(); return; }
                if(!Program.Save()) throw new Exception("Initial save failed");
            }
            pin.Url=updated;
            pin.Zoom=2.25;
            State.AfterStage=()=>{
                File.WriteAllText(Path.Combine(Program.Root,"checkpoint"),phase);
                System.Diagnostics.Process.GetCurrentProcess().Kill();
                Thread.Sleep(Timeout.Infinite);
            };
            Program.Dirty=true;
            Program.AutoSave();
            return;
        }
        var expected=phase=="check-first"?updated:original;
        var windows=Program.Open;
        var primary=windows.Single(w=>w.session.Tabs[0].Pinned);
        if(phase is not ("check-first" or "check-replace") ||
            primary.session.Tabs.Count!=2 || primary.session.Tabs[0].Url!=expected ||
            primary.session.Tabs[0].Zoom!=(phase=="check-first"?2.25:1.75) || primary.current.Zoom!=1 ||
            primary.current!=primary.session.Tabs[1] || primary.current.Url!="")
            throw new Exception("Incorrect window state after restart "+phase);
        if(phase=="check-replace")
        {
            var second=windows.Single(w=>w!=primary);
            if(second.current!=second.session.Tabs[0] || second.session.Tabs.Count!=2 || second.session.Tabs[1].Url!=other)
                throw new Exception($"Secondary window count={second.session.Tabs.Count}, selected={second.session.Tabs.IndexOf(second.current)}, private={second.session.Tabs.Count(t=>t.Private)}");
        }
        if(!Program.Save() || File.Exists(path+".tmp") ||
            !State.Load(path).Windows.Select(w=>w.Selected).Order().SequenceEqual(phase=="check-first"?new[]{1}:new[]{0,1}))
            throw new Exception("Recovery did not commit cleanly");
        File.WriteAllText(Path.Combine(Program.Root,"verified"),phase);
        foreach(var window in windows.ToArray()) window.Close();
    }
}
#endif
