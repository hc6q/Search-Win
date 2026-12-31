namespace Search;

partial class Browser
{
    ContextMenuStrip? walkMenu;
    Keys walkKey;
    int walkSteps,walkGeneration;
    readonly Dictionary<ToolStripItem,string> walkTargets=[];
    void StopWalk()
    {
        walkGeneration++;
        walkSteps=0;
        walkKey=Keys.None;
        walkMenu=null;
        walkTargets.Clear();
    }
    void StartExtensionWalk()
    {
        if(walkSteps>0)return;
        var key=commands.FirstOrDefault(p=>p.Value.name=="Extensions").Key;
        walkKey=key;
        walkSteps=1;
        int generation=++walkGeneration;
        ExtensionTask(async ()=>{
            try
            {
                var menu=await OpenExtensions(keysBar[6].Visible ? keysBar[6] : this);
                if(generation!=walkGeneration || menu==null || !menu.Visible)return;
                walkMenu=menu;
                menu.Closed+=(_,_)=>{if(walkMenu==menu)StopWalk();};
                foreach(ToolStripItem item in menu.Items)
                    if(item.AccessibleDescription is string id && StorePackage.ParseId(id)==id)walkTargets[item]=id;
                SelectWalk();
            }
            finally {if(generation==walkGeneration && walkMenu==null)StopWalk();}
        });
    }
    ToolStripItem? SelectWalk()
    {
        if(walkTargets.Count==0)return null;
        var row=walkTargets.Keys.ElementAt((walkSteps-1)%walkTargets.Count);
        row.Select();
        return row;
    }
    bool WalkMessage(Message m)
    {
        if(walkSteps==0 || m.Msg is not (0x100 or 0x101 or 0x104 or 0x105))return false;
        var code=(Keys)(int)m.WParam;
        if(m.Msg is 0x100 or 0x104)
        {
            if((ModifierKeys|code)!=walkKey){StopWalk();return false;}
            if((m.LParam.ToInt64() & (1L<<30))==0){walkSteps++;SelectWalk();}
            return true;
        }
        if(code==(walkKey & Keys.KeyCode) && (walkKey & Keys.Modifiers)!=0)return false;
        if(walkSteps>1 && walkMenu!=null && SelectWalk() is {} item)
        {
            var id=walkTargets[item];
            var tab=current;
            walkMenu.Close();
            BeginInvoke(()=>{if(current==tab)ExtensionTask(()=>OpenExtensions(keysBar[6].Visible ? keysBar[6] : this,id));});
        }
        StopWalk();
        return false;
    }
}
