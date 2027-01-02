#if SMOKE
using Microsoft.Web.WebView2.Core;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Text.Json;
namespace Search;

partial class Browser
{
    delegate bool VisitWindow(IntPtr window, IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumWindows(VisitWindow callback,IntPtr state);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out uint process);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr handle,StringBuilder name,int length);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")]
    static extern IntPtr SetDialogText(IntPtr handle,uint message,IntPtr w,string text,uint flags,uint timeout,out IntPtr result);

    // Only target a newly opened common dialog in the isolated WebView2
    // browser or the test host. Never submit a print job.
    static HashSet<IntPtr> TestDialogs(uint browser)
    {
        var windows=new HashSet<IntPtr>();
        EnumWindows((handle,_)=>{
            GetWindowThreadProcessId(handle,out uint pid);
            if ((pid==browser || pid==Environment.ProcessId) && IsWindowVisible(handle))
            {
                var name=new StringBuilder(64);
                GetClassName(handle,name,name.Capacity);
                if (name.ToString()=="#32770") windows.Add(handle);
            }
            return true;
        },IntPtr.Zero);
        return windows;
    }

    static async Task DriveDialog(uint browser,Func<Task> show,string? file=null,bool declineOverwrite=false)
    {
        var before=TestDialogs(browser);
        var driver=Task.Run(async ()=>{
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
            IntPtr target=IntPtr.Zero;
            string stage="picker";
            try
            {
                while (true)
                {
                    await Task.Delay(150,timeout.Token);
                    var available=TestDialogs(browser);
                    available.ExceptWith(before);
                    if (available.Count!=1) continue;
                    target=available.Single();
                    if (file==null) { PostMessage(target,0x10,0,0); break; }
                    if(!declineOverwrite)
                    {
                        var field=GetDlgItem(target,1148);
                        var ok=GetDlgItem(target,1);
                        if (field==IntPtr.Zero || ok==IntPtr.Zero) continue;
                        var edit=GetDlgItem(field,1001);
                        if (SetDialogText(edit!=IntPtr.Zero?edit:field,0x0c,0,file,2,1500,out var accepted)==0 || accepted==0)
                            throw new IOException("Could not populate file name");
                        PostMessage(ok,0xf5,0,0);
                        break;
                    }
                    // WinForms SaveFileDialog uses IFileDialog. Its filename
                    // edit is nested under the shell's DirectUI container.
                    var picker=AutomationElement.FromHandle(target);
                    var controls=picker.FindAll(TreeScope.Descendants,new OrCondition(
                        new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),
                        new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button)))
                        .Cast<AutomationElement>().Where(c=>c.Current.IsEnabled && !c.Current.IsOffscreen).ToArray();
                    stage="picker controls "+string.Join(",",controls.Select(c=>c.Current.Name));
                    var name=controls.FirstOrDefault(c=>c.Current.ControlType==ControlType.Edit &&
                        (c.Current.AutomationId=="1001" || c.Current.Name.StartsWith("File name")));
                    var save=controls.FirstOrDefault(c=>c.Current.ControlType==ControlType.Button &&
                        c.Current.Name.Replace("&","")=="Save");
                    if(name==null || save==null || !name.TryGetCurrentPattern(ValuePattern.Pattern,out var value)) continue;
                    // Select the existing shell item so IFileDialog updates
                    // its own selection as well as the visible edit text.
                    var entries=picker.FindAll(TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem))
                        .Cast<AutomationElement>().ToArray();
                    var filename=Path.GetFileName(file);
                    var stem=Path.GetFileNameWithoutExtension(file);
                    var existing=entries.FirstOrDefault(e=>e.Current.Name==filename || e.Current.Name==stem);
                    stage="existing item count "+entries.Length;
                    if(existing==null || !existing.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var select)) continue;
                    ((SelectionItemPattern)select).Select();
                    await Task.Delay(300,timeout.Token);
                    var selected=((ValuePattern)value).Current.Value;
                    if(selected!=filename && selected!=stem) throw new IOException("Unexpected Save As selection "+selected);
                    PostMessage(target,0x0111,1,save.Current.NativeWindowHandle);
                    stage="waiting for confirmation";
                    // Wait for a new confirmation and select IDNO only.
                    while(true)
                    {
                        await Task.Delay(100,timeout.Token);
                        var confirmations=TestDialogs(browser);
                        confirmations.ExceptWith(before);
                        if(confirmations.Count==0) { stage="picker hidden"; continue; }
                        confirmations.Remove(target);
                        if(confirmations.Count>1) continue;
                        // A shell confirmation may be a child of the picker.
                        var confirm=confirmations.SingleOrDefault();
                        var dialog=confirm==0 ? picker : AutomationElement.FromHandle(confirm);
                        var buttons=dialog.FindAll(TreeScope.Descendants,
                            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button))
                            .Cast<AutomationElement>().ToArray();
                        stage="confirmation buttons "+string.Join(",",buttons.Select(b=>b.Current.Name));
                        if(!buttons.Any(b=>b.Current.Name.Replace("&","")=="Yes")) continue;
                        var no=buttons.FirstOrDefault(b=>b.Current.Name.Replace("&","")=="No" && b.Current.IsEnabled);
                        if(no==null || !no.TryGetCurrentPattern(InvokePattern.Pattern,out var invoke)) continue;
                        ((InvokePattern)invoke).Invoke();
                        stage="dismiss confirmation";
                        while(confirm!=0 ? TestDialogs(browser).Contains(confirm) : !save.Current.IsEnabled) await Task.Delay(100,timeout.Token);
                        while(!TestDialogs(browser).Contains(target)) await Task.Delay(100,timeout.Token);
                        stage="cancel picker";
                        PostMessage(target,0x10,0,0);
                        break;
                    }
                    break;
                }
                while (TestDialogs(browser).Contains(target)) await Task.Delay(100,timeout.Token);
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException($"Native dialog timeout at {stage}, found={target!=0}, selecting={file!=null}");
            }
            finally
            {
                if (target!=0 && TestDialogs(browser).Contains(target)) PostMessage(target,0x10,0,0);
            }
        });
        var showing=show();
        await driver.WaitAsync(TimeSpan.FromSeconds(14));
        await showing.WaitAsync(TimeSpan.FromSeconds(4));
    }

    async Task CheckNativeDialogs(CoreWebView2 core,string path)
    {
        var original=core.Source;
        const string field="document.querySelector('#dynamic-form input[type=file]')";
        Task Pick()=>core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",JsonSerializer.Serialize(new {
            expression=field+".click()",userGesture=true
        }));
        await DriveDialog(core.BrowserProcessId,Pick);
        if (await core.ExecuteScriptAsync(field+".files.length")!="0") throw new Exception("Cancelled picker changed input");
        await DriveDialog(core.BrowserProcessId,Pick,path);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (await core.ExecuteScriptAsync(field+".files[0]?.name")!=JsonSerializer.Serialize(Path.GetFileName(path)))
            await Task.Delay(80,timeout.Token);
        if (await core.ExecuteScriptAsync(field+".files[0].size")!=new FileInfo(path).Length.ToString())
            throw new Exception("Wrong native file size");
        File.AppendAllText("compatibility.log","Native HTML file picker cancel and selection OK"+Environment.NewLine);
        // HTML accept is a hint. Exercise an explicit filename through the
        // native dialog, without sending the file to any server.
        var outside=Path.Combine(Program.Root,"outside-filter.csv");
        File.WriteAllText(outside,"id,value");
        try
        {
            await core.ExecuteScriptAsync(field+".value='';window.filterEvents=[];"+
                "for(const type of ['change','cancel']) "+field+".addEventListener(type,window.trackFilter??=(e=>window.filterEvents.push(e.type)))");
            await DriveDialog(core.BrowserProcessId,Pick,outside);
            using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while(await core.ExecuteScriptAsync("window.filterEvents.length")=="0")
                await Task.Delay(80,limit.Token);
            var result=await core.ExecuteScriptAsync($$"""
                (()=>{
                    const input={{field}};
                    if(input.accept!=='.txt'||window.filterEvents.length!==1) return 'unexpected';
                    if(window.filterEvents[0]==='cancel' && input.files.length===0 && !input.value) return 'cancelled';
                    if(window.filterEvents[0]==='change' && input.files.length===1 &&
                       input.files[0].name==='outside-filter.csv' && input.files[0].size===8 &&
                       ['outside-filter.csv','C:\\fakepath\\outside-filter.csv'].includes(input.value)) return 'selected';
                    return 'unexpected';
                })()
                """);
            if(result is not ("\"selected\"" or "\"cancelled\"")) throw new Exception("Unexpected file outside accept filter");
            File.AppendAllText("compatibility.log","EDGE native accept=.txt explicit .csv result="+result+" OK"+Environment.NewLine);
        }
        finally
        {
            await core.ExecuteScriptAsync("for(const type of ['change','cancel']) "+field+".removeEventListener(type,window.trackFilter);"+
                field+".value='';delete window.filterEvents;delete window.trackFilter");
            File.Delete(outside);
        }
        await core.ExecuteScriptAsync(field+".value=''");
        var extra=Path.Combine(Program.Root,"segundo anexo.txt");
        File.WriteAllText(extra,"Second fixture");
        try
        {
            await core.ExecuteScriptAsync(field+".multiple=true");
            await DriveDialog(core.BrowserProcessId,Pick,$"\"{path}\" \"{extra}\"");
            using var multiTimeout=new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (await core.ExecuteScriptAsync(field+".files.length")!="2")
                await Task.Delay(80,multiTimeout.Token);
            async Task CheckFiles()
            {
                var json=await core.ExecuteScriptAsync("Array.from("+field+".files, f => f.name + ':' + f.size)");
                var actual=JsonSerializer.Deserialize<string[]>(json)!;
                var expected=new[]{path,extra}.Select(f=>Path.GetFileName(f)+":"+new FileInfo(f).Length);
                if (!actual.Order().SequenceEqual(expected.Order())) throw new Exception("Multiple file selection changed");
            }
            await CheckFiles();
            await core.ExecuteScriptAsync(field+".addEventListener('cancel',()=>window.pickerCancelled=true,{once:true})");
            await DriveDialog(core.BrowserProcessId,Pick);
            using var cancelTimeout=new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (await core.ExecuteScriptAsync("window.pickerCancelled")!="true")
                await Task.Delay(80,cancelTimeout.Token);
            await CheckFiles();
            File.AppendAllText("compatibility.log","Native multiple file selection preserved on cancel OK"+Environment.NewLine);
        }
        finally
        {
            await core.ExecuteScriptAsync(field+".value='';"+field+".multiple=false;delete window.pickerCancelled");
            File.Delete(extra);
        }
        var large=Path.Combine(Program.Root,"large-sample.txt");
        const long bytes=256L*1024*1024+17;
        try
        {
            using(var sample=File.Create(large)) sample.SetLength(bytes);
            await DriveDialog(core.BrowserProcessId,Pick,large);
            using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(8));
            while(await core.ExecuteScriptAsync(field+".files[0]?.size")!=bytes.ToString())
                await Task.Delay(80,limit.Token);
            await core.ExecuteScriptAsync(field+".files[0].slice(-17).arrayBuffer().then(b=>window.edgeTail=b.byteLength)");
            while(await core.ExecuteScriptAsync("window.edgeTail")!="17") await Task.Delay(80,limit.Token);
            File.AppendAllText("compatibility.log","EDGE native file 256 MiB + 17 bytes and tail read OK"+Environment.NewLine);
        }
        finally
        {
            await core.ExecuteScriptAsync(field+".value='';delete window.edgeTail");
            File.Delete(large);
        }
        await DriveDialog(core.BrowserProcessId,()=>{PrintViaWindows();return Task.CompletedTask;});
        if (core.Source!=original || core!=web) throw new Exception("Print cancellation changed the tab");
        File.AppendAllText("compatibility.log","Windows print dialog opened and cancelled OK"+Environment.NewLine);
    }
}
#endif
