namespace Search;

partial class Browser
{
    // An open list may outlive its shortcut. Only a second, distinct press
    // starts selecting extensions. Shift is part of the shortcut, not the hold.
    ContextMenuStrip? walkMenu;
    readonly List<(ToolStripItem Row,string Id)> walkTargets=[];
    Keys walkKey;
    Page? walkTab;
    int walkGeneration,walkSteps;
    bool walkReleased;

    void StopWalk()
    {
        walkGeneration++;
        walkTab=null;
        walkSteps=0;
        walkKey=Keys.None;
        walkReleased=false;
        walkTargets.Clear();
        var menu=walkMenu;
        walkMenu=null;
        menu?.Close();
    }

    void StartExtensionWalk() => BeginWalk(Keys.None);

    void BeginWalk(Keys shortcut)
    {
        if(walkTab!=null){StopWalk();return;}
        if(current.Private){Extensions();return;}
        walkTab=current;
        walkKey=shortcut;
        walkReleased=(shortcut & (Keys.Control|Keys.Alt))==0;
        var generation=++walkGeneration;
        ExtensionTask(async ()=>{
            try
            {
                var menu=await OpenExtensions(keysBar[6].Visible ? keysBar[6] : this,walk:generation);
                if(generation!=walkGeneration || menu==null || !menu.Visible)return;
                walkMenu=menu;
                menu.Closed+=(_,_)=>{
                    if(walkMenu!=menu)return;
                    walkMenu=null;
                    StopWalk();
                };
                SelectWalk();
                if(walkReleased)FinishWalk();
            }
            finally {if(generation==walkGeneration && walkMenu==null)StopWalk();}
        });
    }

    void SelectWalk()
    {
        if(walkMenu==null || walkSteps==0 || walkTargets.Count==0)return;
        var row=walkTargets[(walkSteps-1)%walkTargets.Count].Row;
        row.Select();
    }

    void FinishWalk()
    {
        walkReleased=true;
        if(walkMenu==null || walkSteps==0 || walkTargets.Count==0)return;
        var id=walkTargets[(walkSteps-1)%walkTargets.Count].Id;
        var tab=walkTab;
        StopWalk();
        int generation=walkGeneration;
        BeginInvoke(()=>{
            if(generation==walkGeneration && current==tab && !current.Private && !IsDisposed)
                ExtensionTask(()=>OpenExtensions(keysBar[6].Visible ? keysBar[6] : this,id));
        });
    }

    bool WalkMessage(Message m)
    {
        if(m.Msg is not (0x100 or 0x101 or 0x104 or 0x105))return false;
        return WalkKey((Keys)(int)m.WParam,ModifierKeys,m.Msg is 0x100 or 0x104,
            (m.LParam.ToInt64() & (1L<<30))!=0);
    }

    bool WalkKey(Keys code,Keys modifiers,bool down,bool repeat)
    {
        var chord=code|modifiers;
        if(walkTab==null)
        {
            if(!down || !commands.TryGetValue(chord,out var command) || command.name!="Extensions" ||
                !ContainsFocus || ActiveForm!=this || openPopups!=0)return false;
            if(!repeat)BeginWalk(chord);
            return true;
        }
        if(current!=walkTab || current.Private){StopWalk();return false;}
        if(walkReleased)
        {
            if(down && commands.TryGetValue(chord,out var command) && command.name=="Extensions")
            {
                if(!repeat)StopWalk();
                return true;
            }
            if(down && code==Keys.Escape){StopWalk();return true;}
            return false;
        }
        var held=walkKey & (Keys.Control|Keys.Alt);
        if(!down)
        {
            if((modifiers & held)!=held) FinishWalk();
            return false;
        }
        if(code==Keys.ShiftKey && walkKey.HasFlag(Keys.Shift))return false;
        if(code==(walkKey & Keys.KeyCode) && (modifiers & held)==held && (modifiers & ~walkKey)==0)
        {
            if(!repeat){walkSteps++;SelectWalk();}
            return true;
        }
        StopWalk();
        return code==Keys.Escape;
    }
}
