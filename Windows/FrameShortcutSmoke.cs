#if SMOKE
namespace Search;
partial class Browser
{
    async Task CheckFrameShortcuts(string root,Func<string,Task> loaded,Func<Func<bool>,string,Task> wait)
    {
        var original=current;
        New(root+"/editor-host");
        var page=current;
        try
        {
            await loaded("editor-host");
            var core=web!;
            var tab=active!;
            var count=session.Tabs.Count;
            void Key(string keys)
            {
                if(Form.ActiveForm!=this || current!=page || !tab.View.ContainsFocus)
                    throw new Exception("Missing frame test focus "+keys);
                SendKeys.SendWait(keys);
            }
            async Task Check(string condition,string label)
            {
                for(int i=0;i<60;i++)
                {
                    if(current!=page || session.Tabs.Count!=count || web!=core)
                        throw new Exception("Unexpected tab change "+label);
                    if(await core.ExecuteScriptAsync(condition)=="true") return;
                    await Task.Delay(40);
                }
                var status=await core.ExecuteScriptAsync("[document.activeElement.tagName,document.activeElement.id,window.received]");
                throw new Exception($"Frame shortcut {label} editing={tab.EditorFocused} status={status}");
            }
            async Task Routing(bool editing,string label)
            {
                await wait(()=>tab.EditorFocused==editing && tab.View.ContainsFocus,label);
                foreach(var chord in new[]{Keys.Control|Keys.B,Keys.Control|Keys.Y,Keys.Control|Keys.Shift|Keys.V})
                    if(Command(chord,out _)==editing) throw new Exception($"Wrong command routing {chord} {label}");
            }
            async Task EnterFrame()
            {
                Activate();
                tab.View.Focus();
                await core.ExecuteScriptAsync("window.received=[];document.querySelector('#before').focus()");
                await Routing(false,"before frame");
                await Check("document.querySelector('iframe').contentDocument===null","origin separation");
                Key("{TAB}");
                await Check("document.activeElement.tagName==='IFRAME' && received.includes('focus')","enter frame");
                await Routing(true,"frame editor");
            }
            await EnterFrame();
            foreach(var (keys,result) in new[]{("^b","child-b"),("^y","child-y"),("^+v","child-shift-v")})
            {
                Key(keys);
                await Check($"received.at(-1)==='{result}'",result);
            }
            Key("{TAB}");
            await Check("document.activeElement.id==='after'","leave frame");
            await Routing(false,"after frame");
            Key("{TAB}");
            await Check("document.activeElement.id==='main'","main editor");
            await Routing(true,"main editor");
            Key("^b");
            await Check("received.at(-1)==='main-b'","main key");
            File.AppendAllText("compatibility.log","EDGE cross-origin iframe Tab, Ctrl+B Ctrl+Y Ctrl+Shift+V, button and parent editor OK"+Environment.NewLine);

            await EnterFrame();
            core.Navigate(root+"/outside-editor");
            await loaded("/outside-editor");
            await Routing(false,"new document");
            core.GoBack();
            await loaded("editor-host");
            await Check("typeof window.restored==='boolean'","pageshow");
            var cached=await core.ExecuteScriptAsync("window.restored");
            await EnterFrame();
            Key("^y");
            await Check("received.at(-1)==='child-y'","after back");
            core.GoForward();
            await loaded("/outside-editor");
            await Routing(false,"forward");
            File.AppendAllText("compatibility.log",$"EDGE iframe shortcuts after back and forward, pageshow.persisted={cached} OK"+Environment.NewLine);
        }
        finally
        {
            SelectPage(original);
            ClosePage(page,false);
        }
    }
}
#endif
