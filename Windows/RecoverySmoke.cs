#if SMOKE
namespace Search;

partial class Browser
{
    internal async Task RecoverySmoke(string phase)
    {
        static async Task WaitForWindows()
        {
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(4));
            while(Program.Open.Any(window=>window.current==null)) await Task.Delay(30,timeout.Token);
        }
        await WaitForWindows();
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
