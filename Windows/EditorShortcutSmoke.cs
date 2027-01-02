#if SMOKE
using Microsoft.Web.WebView2.Core;

namespace Search;
partial class Browser
{
    async Task CheckPrivateFormatting(CoreWebView2 core,Func<Func<bool>,string,Task> wait)
    {
        var source=current;
        var tab=active!;
        if(!source.Private) throw new Exception("Expected private editor");
        Activate();
        tab.View.Focus();
        await core.ExecuteScriptAsync("""
            (() => {
                const editor=document.createElement('div');
                editor.id='private-format';
                editor.contentEditable='true';
                editor.textContent='Search';
                document.body.append(editor);
                editor.focus();
                getSelection().selectAllChildren(editor);
            })()
            """);
        try
        {
            await wait(()=>Form.ActiveForm==this && tab.View.ContainsFocus && tab.EditorFocused,"private editor focus");
            // No key handlers or scripted formatting. Check WebView2's actual HTML edits.
            foreach(var (key,bold) in new[]{("^b",true),("^z",false),("^y",true)})
            {
                if(Form.ActiveForm!=this || !tab.View.ContainsFocus) throw new Exception("Private focus lost");
                SendKeys.SendWait(key);
                string value="";
                for(int i=0;i<30;i++)
                {
                    await Task.Delay(40);
                    if(current!=source) throw new Exception("Shortcut switched tabs "+key);
                    value=await core.ExecuteScriptAsync("""
                        (() => {
                            const editor=document.getElementById('private-format');
                            if(document.activeElement!==editor || editor.textContent!=='Search') return null;
                            const text=document.createTreeWalker(editor,NodeFilter.SHOW_TEXT).nextNode();
                            return Number(getComputedStyle(text.parentElement).fontWeight)>=600;
                        })()
                        """);
                    if(value==(bold?"true":"false")) break;
                }
                if(value!=(bold?"true":"false")) throw new Exception($"Formatting {key} got {value}");
            }
            File.AppendAllText("compatibility.log","EDGE private editor real bold, undo and redo, unchanged text and tab OK"+Environment.NewLine);
        }
        finally { await core.ExecuteScriptAsync("document.getElementById('private-format')?.remove()"); }
    }

    async Task CheckEditorShortcuts(CoreWebView2 core,Func<Func<bool>,string,Task> wait)
    {
        var source=current;
        var tab=active!;
        var url=core.Source;
        var count=session.Tabs.Count;
        Activate();
        tab.View.Focus();
        await wait(()=>Form.ActiveForm==this && tab.View.ContainsFocus,"web focus");
        await core.ExecuteScriptAsync("""
            (() => {
                const box=document.createElement('section');
                box.id='shortcut-test';
                box.innerHTML='<input><textarea></textarea><div contenteditable="true"></div><button>Done</button>';
                box.addEventListener('keydown', e=>{
                    const letter=e.key.toUpperCase();
                    if(e.ctrlKey && ['B','Y','V'].includes(letter)){
                        e.preventDefault();
                        box.dataset.last='Key'+letter+(e.shiftKey?'Shift':'');
                    }
                });
                document.body.append(box);
            })()
            """);
        try
        {
            for(int i=0;i<3;i++)
            {
                await core.ExecuteScriptAsync($"document.getElementById('shortcut-test').children[{i}].focus()");
                await wait(()=>tab.EditorFocused,"editor "+i);
                var ready=$"document.hasFocus() && document.activeElement===document.getElementById('shortcut-test').children[{i}]";
                for(int n=0;n<40 && await core.ExecuteScriptAsync(ready)!="true";n++) await Task.Delay(50);
                if(await core.ExecuteScriptAsync(ready)!="true") throw new Exception("DOM editor not focused "+i);
                foreach(var (keys,code) in new[]{("^b","KeyB"),("^y","KeyY"),("^+v","KeyVShift")})
                {
                    await core.ExecuteScriptAsync("document.getElementById('shortcut-test').dataset.last=''");
                    if(!tab.View.ContainsFocus || Form.ActiveForm!=this) throw new Exception("Editor focus lost");
                    SendKeys.SendWait(keys);
                    for(int n=0;n<20 && current==source;n++)
                    {
                        await Task.Delay(30);
                        if(await core.ExecuteScriptAsync("!!document.getElementById('shortcut-test')?.dataset.last")=="true") break;
                    }
                    var value=await core.ExecuteScriptAsync("document.getElementById('shortcut-test').dataset.last");
                    if(value!=$"\"{code}\"" || current!=source || session.Tabs.Count!=count || core.Source!=url)
                        throw new Exception($"Editor {i} expected {code}, received {value} sameTab={current==source} editing={tab.EditorFocused} webFocus={tab.View.ContainsFocus}");
                }
            }
            SendKeys.SendWait("^l");
            await wait(()=>input.Focused,"Ctrl+L");
            if(Command(Keys.Control|Keys.B,out _) || Command(Keys.Control|Keys.Y,out _) ||
               Command(Keys.Control|Keys.Shift|Keys.V,out _)) throw new Exception("Address field intercepted");
            File.AppendAllText("compatibility.log","EDGE address field defers editing keys OK"+Environment.NewLine);
            InputKeys(input,new KeyEventArgs(Keys.Escape));
            tab.View.Focus();
            await core.ExecuteScriptAsync("document.querySelector('#shortcut-test button').focus()");
            await wait(()=>!tab.EditorFocused && tab.View.ContainsFocus,"editor blur");
            if(!Command(Keys.Control|Keys.B,out _) || !Command(Keys.Control|Keys.Y,out _) ||
               !Command(Keys.Control|Keys.Shift|Keys.V,out _)) throw new Exception("Browser shortcuts not restored");
            File.AppendAllText("compatibility.log","EDGE input textarea contenteditable Ctrl+B Ctrl+Y Ctrl+Shift+V, Ctrl+L and blur routing OK"+Environment.NewLine);
        }
        finally { await core.ExecuteScriptAsync("document.getElementById('shortcut-test')?.remove()"); }
    }
}
#endif
