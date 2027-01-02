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
            // Control case without subframes. Distinguish a fresh load from
            // a preserved JS heap rather than assuming Back implies BFCache.
            core.Navigate(root+"/history-editor");
            await loaded("history-editor");
            await Check("typeof window.restored==='boolean'","first pageshow");
            await core.ExecuteScriptAsync("window.liveMarker=69;document.querySelector('input').focus()");
            await Routing(true,"standalone editor");
            core.Navigate(root+"/outside-editor");
            await loaded("/outside-editor");
            await Routing(false,"leave standalone editor");
            core.GoBack();
            await loaded("history-editor");
            await Check("typeof window.restored==='boolean'","standalone pageshow");
            await Check("window.restored===(window.liveMarker===69)","heap and pageshow disagree");
            var report=await core.ExecuteScriptAsync("""
                (() => {
                    const nav=performance.getEntriesByType('navigation')[0];
                    return {cached:window.restored,type:nav?.type,
                        reasons:nav?.notRestoredReasons?.reasons?.map(item=>item.reason)??null,
                        focused:document.activeElement.tagName};
                })()
                """);
            bool inField=await core.ExecuteScriptAsync("document.activeElement.tagName==='INPUT'")=="true";
            await Routing(inField,"standalone focus after Back");
            await core.ExecuteScriptAsync("document.querySelector('input').focus()");
            await Routing(true,"standalone refocus");
            Key("^b");
            await Check("window.boldReceived===true","standalone after Back");
            core.GoForward();
            await loaded("/outside-editor");
            await Routing(false,"standalone forward");
            File.AppendAllText("compatibility.log","EDGE standalone history focus, marker and keys OK "+report+Environment.NewLine);
            // A transition within one shadow tree may never reach window.
            await core.ExecuteScriptAsync("""
                (() => {
                    const host=document.createElement('section');
                    document.body.append(host);
                    const outer=host.attachShadow({mode:'open'});
                    outer.innerHTML='<input id="start"><button id="action">Next</button><article></article>';
                    const inner=outer.querySelector('article').attachShadow({mode:'open'});
                    inner.innerHTML='<textarea id="nested"></textarea><button id="done">Done</button>';
                    window.shadowFocus=()=>inner.activeElement?.id || outer.activeElement?.id;
                    window.received=[];
                    for(const root of [outer,inner]){
                        root.addEventListener('keydown',e=>{
                            const letter=e.key.toLowerCase();
                            if(!e.ctrlKey || !['b','y','v'].includes(letter)) return;
                            e.preventDefault();
                            received.push(shadowFocus()+'-'+(e.shiftKey?'shift-':'')+letter);
                        });
                    }
                    outer.querySelector('input').focus();
                })()
                """);
            async Task Shadow(string id,bool editing)
            {
                await Check($"shadowFocus()==='{id}'","DOM focus "+id);
                await Routing(editing,"shadow "+id);
            }
            await Shadow("start",true);
            Key("{TAB}");
            await Shadow("action",false);
            Key("{TAB}");
            await Shadow("nested",true);
            foreach(var (keys,result) in new[]{("^b","b"),("^y","y"),("^+v","shift-v")})
            {
                Key(keys);
                await Check($"received.at(-1)==='nested-{result}'","shadow key "+result);
            }
            Key("{TAB}");
            await Shadow("done",false);
            Key("+{TAB}");
            await Shadow("nested",true);
            Key("+{TAB}");
            await Shadow("action",false);
            Key("+{TAB}");
            await Shadow("start",true);
            Key("^b");
            await Check("received.at(-1)==='start-b'","outer key");
            File.AppendAllText("compatibility.log","EDGE open nested shadow editors, buttons, Tab and Shift+Tab, editing chords OK"+Environment.NewLine);
            // Replace the focused field without replacing the shadow host.
            await core.ExecuteScriptAsync("""
                (() => {
                    const root=document.activeElement.shadowRoot;
                    const replacement=document.createElement('textarea');
                    replacement.id='replacement';
                    root.activeElement.replaceWith(replacement);
                    replacement.focus();
                })()
                """);
            await Shadow("replacement",true);
            Key("^y");
            await Check("received.at(-1)==='replacement-y'","replacement key");
            var other=live[original];
            var otherCore=other.Core!;
            SelectPage(original);
            try
            {
                await wait(()=>other.View.ContainsFocus,"second view");
                await otherCore.ExecuteScriptAsync("""
                    (() => {
                        const box=document.createElement('input');
                        box.id='tab-editor';
                        box.onkeydown=e=>{
                            box.dataset.last=e.key+':'+e.ctrlKey;
                            if(e.ctrlKey && e.key.toLowerCase()==='b'){
                                e.preventDefault();
                                box.dataset.seen='yes';
                            }
                        };
                        document.body.append(box);
                        box.focus();
                        requestAnimationFrame(()=>box.dataset.painted='yes');
                    })()
                    """);
                await wait(()=>other.EditorFocused,"second field");
                const string ready="document.hasFocus() && !document.hidden && document.activeElement.id==='tab-editor' && document.activeElement.dataset.painted==='yes'";
                for(int n=0;n<60 && await otherCore.ExecuteScriptAsync(ready)!="true";n++) await Task.Delay(40);
                if(Form.ActiveForm!=this || !other.View.ContainsFocus || current!=original ||
                    await otherCore.ExecuteScriptAsync(ready)!="true" || Command(Keys.Control|Keys.B,out _))
                    throw new Exception("Second tab focus unavailable");
                SendKeys.SendWait("^b");
                for(int n=0;n<40;n++)
                {
                    if(await otherCore.ExecuteScriptAsync("document.activeElement.dataset.seen==='yes'")=="true") break;
                    await Task.Delay(40);
                }
                if(await otherCore.ExecuteScriptAsync("document.activeElement.dataset.seen==='yes'")!="true")
                {
                    var status=await otherCore.ExecuteScriptAsync("[document.hasFocus(),document.activeElement.id,document.getElementById('tab-editor')?.dataset.last]");
                    throw new Exception($"Second editor missed Ctrl+B {status} active={current==original} web={other.View.ContainsFocus}");
                }
                SelectPage(page);
                await Shadow("replacement",true);
                Key("^b");
                await Check("received.at(-1)==='replacement-b'","restored field");
                await core.ExecuteScriptAsync("document.activeElement.shadowRoot.activeElement.remove()");
                await Routing(false,"removed editor");
                if(!other.EditorFocused) throw new Exception("Background editor state lost");
                SelectPage(original);
                await wait(()=>other.View.ContainsFocus && other.EditorFocused,"second editor return");
                if(Command(Keys.Control|Keys.Y,out _)) throw new Exception("Second tab lost redo");
                File.AppendAllText("compatibility.log","EDGE focused shadow field replacement and removal, two editor tabs and shortcut routing OK"+Environment.NewLine);
            }
            finally
            {
                await otherCore.ExecuteScriptAsync("document.getElementById('tab-editor')?.remove()");
            }
        }
        finally
        {
            SelectPage(original);
            ClosePage(page,false);
        }
    }
}
#endif
