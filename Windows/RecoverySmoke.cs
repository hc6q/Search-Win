#if SMOKE
namespace Search;

partial class Browser
{
    readonly int[] paneAttempts=new int[3];
    readonly List<Live> abortedPanes=[];

    void ArmUpgradeTest(bool manual)
    {
        if(session.Tabs.Count!=4) throw new Exception("Expected four upgraded tabs");
        void Abort(Page page)
        {
            abortedPanes.Add(live[page]);
            throw new System.Runtime.InteropServices.COMException("test cancellation",unchecked((int)0x80004004));
        }
        var originalPanes=session.Tabs.Take(3).ToArray();
        TestInitialization=page=>{
            int index=Array.IndexOf(originalPanes,page);
            if(index is <0 or >=3) throw new Exception("Unexpected background activation");
            paneAttempts[index]++;
            if(!manual && paneAttempts[index]==1 && index==0) Abort(page);
        };
        TestAfterScripts=page=>{
            if(page==originalPanes[1] && paneAttempts[1]<=(manual?2:1)) Abort(page);
        };
    }

    async Task VerifyUpgradeTest(string phase)
    {
        using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var pages=session.Tabs.Take(3).ToArray();
        bool manual=phase!="upgrade";
        var neighbors=new[]{pages[0],pages[2]};
        if(manual)
        {
            while(live.GetValueOrDefault(pages[1])?.Failure?.Visible!=true ||
                  neighbors.Any(p=>live.GetValueOrDefault(p)?.Core?.DocumentTitle!="retry-"+Array.IndexOf(pages,p)))
                await Task.Delay(50,limit.Token);
            var failure=live[pages[1]].Failure!;
            foreach(var p in neighbors)
                await live[p].Core!.ExecuteScriptAsync("window.paneCounter=41");
            await Task.Delay(400,limit.Token);
            if(paneAttempts[1]!=2 || !failure.Visible || current!=pages[1])
                throw new Exception("Persistent cancellation did not wait for retry");
            if(phase=="upgrade-close")
            {
                var failedView=live[pages[1]].View;
                commands[Keys.Control|Keys.W].action();
                await Task.Delay(400,limit.Token);
                var left=live[pages[0]].View;
                var right=live[pages[2]].View;
                if(!failure.IsDisposed || !failedView.IsDisposed || session.Tabs.Contains(pages[1]) ||
                   live.Count!=2 || !paneAttempts.SequenceEqual(new[]{1,2,1}) ||
                   !panes.SequenceEqual(neighbors) || current!=pages[0] || !left.ContainsFocus ||
                   !left.Visible || !right.Visible || dividers.Count!=1 || cuts.Count!=1 ||
                   Math.Abs(cuts[0]-.5)>.001 || left.Left!=0 || left.Right!=stage.Width/2 ||
                   left.Right!=dividers[0].Left || right.Left!=dividers[0].Right || right.Right!=stage.Width)
                    throw new Exception($"Failed pane close: focus={left.ContainsFocus} panes={panes.Count} left={left.Bounds} right={right.Bounds} stage={stage.Width}");
                foreach(var p in neighbors)
                    if(await live[p].Core!.ExecuteScriptAsync("++window.paneCounter")!="42")
                        throw new Exception("Neighbor document replaced on close");
                if(!Program.Save()) throw new Exception("Failed to save reduced split");
                var saved=State.Load(Path.Combine(Program.Root,"session.json")).Windows.Single();
                if(saved.Selected!=0 || !saved.SplitTabs.SequenceEqual(new[]{0,1}) ||
                   !saved.Dividers.SequenceEqual(new[]{.5}) || saved.Tabs.Count!=3 ||
                   saved.Tabs[2].Title!="Background" || !saved.Tabs[0].Pinned || !saved.Tabs[1].Muted)
                    throw new Exception("Reduced layout did not persist");
                // Reopening appends the tab, so count attempts by page identity.
                commands[Keys.Control|Keys.Shift|Keys.T].action();
                while(active is not {Loading:false,Failure:null,Core:{} restored} ||
                      restored.DocumentTitle!="retry-1")
                    await Task.Delay(50,limit.Token);
                if(current!=pages[1] || session.Tabs.Count!=4 || closed.Contains(current) ||
                   !paneAttempts.SequenceEqual(new[]{1,3,1}) || live.Count!=3 ||
                   live[pages[0]].View!=left || live[pages[2]].View!=right ||
                   !live[pages[2]].Core!.IsMuted || !pages[0].Pinned)
                    throw new Exception("Unexpected state after reopening failed tab");
                foreach(var p in neighbors)
                    if(await live[p].Core!.ExecuteScriptAsync("++window.paneCounter")!="43")
                        throw new Exception("Reopen replaced a neighboring document");
                if(!Program.Save()) throw new Exception("Reopened session save failed");
                var reopened=State.Load(Path.Combine(Program.Root,"session.json")).Windows.Single();
                if(reopened.Tabs.Count!=4 || reopened.Tabs[reopened.Selected].Url!=pages[1].Url ||
                   reopened.Tabs.Count(t=>t.Url==pages[1].Url)!=1)
                    throw new Exception("Reopened tab missing or duplicated in session");
                File.WriteAllText(Path.Combine(Program.Root,"verified"),phase);
                Close();
                return;
            }
            failure.Retry.PerformClick();
        }
        for(int i=0;i<3;i++)
        {
            while(live.GetValueOrDefault(pages[i]) is not {Loading:false, Failure:null, Core: {} core}
                  || core.DocumentTitle!="retry-"+i)
                await Task.Delay(50,limit.Token);
        }
        if(manual)
            foreach(var p in neighbors)
                if(await live[p].Core!.ExecuteScriptAsync("++window.paneCounter")!="42")
                    throw new Exception("Neighbor document replaced on manual retry");
        if(!paneAttempts.SequenceEqual(manual?new[]{1,3,1}:new[]{2,2,1}) || abortedPanes.Count!=2 ||
           abortedPanes.Any(l=>!l.View.IsDisposed) || live.Count!=3 ||
           !panes.SequenceEqual(pages) || current!=pages[1] || !pages[0].Pinned ||
           !live[pages[2]].Core!.IsMuted || pages.Any(p=>!live[p].View.Visible) ||
           cuts.Count!=2 || Math.Abs(cuts[0]-.3)>.001 || Math.Abs(cuts[1]-.7)>.001 ||
           session.Tabs[3].Title!="Background" || !Program.Save())
            throw new Exception("Upgraded pane recovery mismatch: "+string.Join(",",paneAttempts));
        File.WriteAllText(Path.Combine(Program.Root,"verified"),phase);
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
        if(phase is "upgrade" or "upgrade-manual" or "upgrade-close") { await VerifyUpgradeTest(phase); return; }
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
