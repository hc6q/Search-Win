#if SMOKE
namespace Search;

partial class Browser
{
    internal void RecoverySmoke(string phase)
    {
        var path=Path.Combine(Program.Root,"session.json");
        const string original="https://example.test/committed";
        const string updated="https://example.test/new";
        if(phase is "first" or "replace")
        {
            if(session.Tabs.Count!=1 || current.Url!="" || File.Exists(path))
                throw new Exception("Recovery fixture requires an empty profile");
            var pin=new Page{Url=original,Pinned=true,Profile=current.Profile,Space=current.Space};
            session.Tabs.Insert(0,pin);
            session.Tabs.Add(new Page{Url="https://example.test/private-marker",Private=true});
            session.Tabs.Add(new Page{Url="https://example.test/draft-marker",Draft=true});
            if(phase=="replace" && !Program.Save()) throw new Exception("Initial save failed");
            pin.Url=updated;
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
        if(phase is not ("check-first" or "check-replace") ||
            session.Tabs.Count!=2 || session.Tabs[0].Url!=expected || !session.Tabs[0].Pinned ||
            current!=session.Tabs[1] || current.Url!="")
            throw new Exception("Incorrect window state after restart "+phase);
        if(!Program.Save() || File.Exists(path+".tmp") || State.Load(path).Windows.Single().Selected!=1)
            throw new Exception("Recovery did not commit cleanly");
        File.WriteAllText(Path.Combine(Program.Root,"verified"),phase);
        Close();
    }
}
#endif
