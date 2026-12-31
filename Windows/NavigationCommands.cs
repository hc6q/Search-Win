namespace Search;

partial class Browser
{
    sealed record ShortcutChoice(string Text,Action Run)
    {
        public override string ToString()=>Text;
    }
    Action? undoGroup;
    void MoveGroup(Page tab,string group)
    {
        if(!session.Tabs.Contains(tab) || tab.Group==group)return;
        var old=tab.Group;
        undoGroup=()=> { if(session.Tabs.Contains(tab) && tab.Group==group){tab.Group=old; Changed();} };
        tab.Group=group;
        Changed();
    }
    void UndoGroup()
    {
        var action=undoGroup;
        undoGroup=null;
        action?.Invoke();
    }

    void Feedback()
    {
        if(Ask("Feedback · OK to copy",$"Search Windows 0.1.0 Alpha {Updates.Current}\r\n\r\n",true) is string draft)
            Copy(draft);
    }

    IEnumerable<ShortcutChoice> GroupChoices(Page tab)
    {
        if(tab.Pinned)return [];
        var choices=new List<ShortcutChoice>();
        foreach(var group in session.Visible.Where(p=>!p.Pinned && p.Private==tab.Private && p.Group!="" && p.Group!=tab.Group).Select(p=>p.Group).Distinct())
            choices.Add(new("Move to Group: "+group,()=>MoveGroup(tab,group)));
        choices.Add(new("Move to New Group…",()=>{
            if(Ask("New Group")?.Trim() is {Length:>0} name)MoveGroup(tab,name);
        }));
        if(tab.Group!="")choices.Add(new("Remove from Group",()=>MoveGroup(tab,"")));
        return choices;
    }
    void SearchTabs()
    {
        var choices=new List<ShortcutChoice>();
        var seen=new HashSet<Page>{current};
        void Add(Page tab,int index)
        {
            if(!session.Tabs.Contains(tab) || tab.Private!=current.Private || !seen.Add(tab))return;
            choices.Add(new(tab.Profile+" / "+tab.Space+"    "+tab.Label+"  "+tab.Url,()=>{
                if(index>=0)visitIndex=index;
                SelectPage(tab);
            }));
        }
        for(int i=visitIndex+1;i<visitedTabs.Count;i++)Add(visitedTabs[i],i);
        int preferred=choices.Count;
        for(int i=visitIndex-1;i>=0;i--)Add(visitedTabs[i],i);
        if(preferred==choices.Count)preferred=0;
        foreach(var tab in session.Tabs)Add(tab,-1);
        choices.Add(new("Send feedback · Give feedback",Feedback));
        choices.AddRange(GroupChoices(current));
        PickAt(preferred,"Abas",choices,x=>x.Text,x=>x.Run());
    }

    void DeleteSpace(string name)
    {
        string profile=session.Profile;
        var owner=library;
        var destination=SpaceNames().FirstOrDefault(n=>n!=name);
        if(destination==null)return;
        if(!Confirm($"Delete “{name}”? Tabs and pins will move to “{destination}” in all windows of this profile."))return;
        owner.SpaceOrder.RemoveAll(s=>s==name);
        owner.FoldedSpaces.Remove(name);
        owner.SpaceLooks.Remove(name);
        foreach(var key in owner.Routes.Where(r=>r.Value==name).Select(r=>r.Key).ToArray())owner.Routes.Remove(key);
        foreach(var b in Program.Open.ToArray())
        {
            foreach(var tab in b.session.Tabs.Concat(b.closed).Where(t=>t.Profile==profile && t.Space==name))
                tab.Space=destination;
            b.session.CollapsedPins.RemoveWhere(k=>k.Profile==profile && k.Space==name);
            if(b.session.Profile!=profile)continue;
            if(b.session.Space==name)b.session.Space=destination;
            b.RefreshTabs();
        }
        Program.Dirty=true;
    }
}
