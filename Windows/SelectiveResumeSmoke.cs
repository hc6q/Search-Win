#if SMOKE
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Web.WebView2.Core;

namespace Search;
partial class Browser
{
    ContextMenuStrip? resumeMenu;

    async Task CheckSelectiveResume(CoreWebView2 core)
    {
        var source=current;
        if(!source.Private) throw new Exception("Expected a private source");
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token=limit.Token;
        var folder=Directory.CreateTempSubdirectory("SearchResume-");
        var paths=new[]{"first.txt","second.txt"}.Select(n=>Path.Combine(folder.FullName,n)).ToArray();
        var urls=paths.Select(p=>$"http://{listener.LocalEndpoint}/{Path.GetFileName(p)}").ToArray();
        var transfers=new CoreWebView2DownloadOperation?[2];
        var gates=paths.Select(_=>new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
        var history=library.Downloads.ToArray();
        var ask=data.AskDownload;
        var other="test-"+Guid.NewGuid().ToString("N");
        Page? panel=null;
        async Task Until(Func<bool> ready,string label)
        {
            try { while(!ready()) await Task.Delay(50,token); }
            catch(OperationCanceledException) { throw new TimeoutException("Selective resume: "+label); }
        }
        async Task Send(int i)
        {
            using var client=await listener.AcceptTcpClientAsync(token);
            using var stream=client.GetStream();
            using var reader=new StreamReader(stream,Encoding.ASCII);
            var name=Path.GetFileName(paths[i]);
            if(await reader.ReadLineAsync(token)!=$"GET /{name} HTTP/1.1") throw new IOException("Unexpected GET");
            while(await reader.ReadLineAsync(token) is {Length:>0}) {}
            var header="HTTP/1.1 200 OK\r\nConnection: close\r\nCache-Control: no-store\r\n"+
                $"Content-Disposition: attachment; filename={name}\r\nContent-Type: text/plain\r\nContent-Length: 65536\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(header),token);
            var block=Enumerable.Repeat((byte)('A'+i),32768).ToArray();
            await stream.WriteAsync(block,token);
            await gates[i].Task.WaitAsync(token);
            await stream.WriteAsync(block,token);
        }
        void Started(object? sender,CoreWebView2DownloadStartingEventArgs args)
        {
            int i=Array.IndexOf(urls,args.DownloadOperation.Uri);
            if(i<0) return;
            args.ResultFilePath=paths[i];
            args.Handled=true;
            transfers[i]=args.DownloadOperation;
        }
        IEnumerable<SettingButton> ControlsForDownloads()=>own!.Controls.OfType<SettingButton>();
        void CheckHidden(string profile,bool secret)
        {
            var probe=new Page { Url="search://downloads", Profile=profile, Space=source.Space, Private=secret };
            session.Tabs.Add(probe);
            try
            {
                SelectPage(probe);
                if(current!=probe || ControlsForDownloads().Any(b=>b.Text.StartsWith("Resume") || b.Text=="In progress"))
                    throw new Exception("Private download controls crossed a boundary");
            }
            finally { SelectPage(source); ClosePage(probe,false); }
        }
        var sends=new List<Task>();
        data.Profiles.Add(other,new());
        core.DownloadStarting+=Started;
        data.AskDownload=false;
        try
        {
            for(int i=0;i<2;i++)
            {
                sends.Add(Send(i));
                core.Navigate(urls[i]);
                await Until(()=>transfers[i]?.BytesReceived>0,"start "+i);
                transfers[i]!.Pause();
                await Until(()=>live[source].Resumable.Count==i+1 && !Downloading,"pause "+i);
            }
            CheckHidden(source.Profile,false);
            CheckHidden(other,true);
            var first=transfers[0]!;
            long pausedAt=first.BytesReceived;
            bool leftPause=false;
            void ObserveFirst(object? sender,object args)
            {
                if(first.State!=CoreWebView2DownloadState.Interrupted) leftPause=true;
            }
            first.StateChanged+=ObserveFirst;
            New("search://downloads",true);
            panel=current;
            Activate();
            var resume=ControlsForDownloads().Single(b=>b.Text=="Resume…");
            VerifyDownloadButton(resume,"Resume…");
            if(!resume.Focus() || Form.ActiveForm!=this) throw new Exception("Resume picker focus unavailable");
            SendKeys.SendWait("{ENTER}");
            if(resumeMenu is not {Visible:true} cancelled) throw new Exception("Enter did not open Resume menu");
            SendKeys.SendWait("{ESC}");
            if(cancelled.Visible || !resume.Focused || live[source].Resumable.Count!=2 || Downloading)
                throw new Exception("Escape lost focus or resumed a download");
            await CheckFocusedDownloadButton("Resume…");
            SendKeys.SendWait(" ");
            var menu=resumeMenu ?? throw new Exception("No resume menu");
            if(menu.Items.Count!=2 || !menu.Visible || menu==cancelled) throw new Exception("Missing choices");
            var choice=menu.Items.OfType<ToolStripMenuItem>().Single(item=>item.Text=="second.txt");
            if(choice.AccessibilityObject.Name!="second.txt" || choice.AccessibilityObject.Role!=AccessibleRole.MenuItem)
                throw new Exception("Missing accessible filename");
            for(int step=0;step<2 && !choice.Selected;step++) SendKeys.SendWait("{DOWN}");
            if(!choice.Selected) throw new Exception("Arrow key did not select second.txt");
            SendKeys.SendWait("{ENTER}");
            if(menu.Visible) throw new Exception("Selection left Resume menu open");
            await Until(()=>transfers[1]!.State==CoreWebView2DownloadState.InProgress,"resume second");
            gates[1].SetResult();
            await sends[1];
            await Until(()=>!Downloading && File.Exists(paths[1]) && ControlsForDownloads().Any(b=>b.Text=="Resume"),"second finish");
            first.StateChanged-=ObserveFirst;
            // WebView2 can reserve the final path before completion.
            // Check the operation itself, including transitions during the other download.
            if(leftPause || first.State!=CoreWebView2DownloadState.Interrupted || !first.CanResume ||
               first.BytesReceived!=pausedAt || live[source].Resumable.Count!=1 ||
               live[source].Resumable.Single().Uri!=urls[0] || live[source].Resumable.Single().ResultFilePath!=paths[0])
                throw new Exception($"Unselected download state={first.State} changed={leftPause} canResume={first.CanResume} bytes={pausedAt}/{first.BytesReceived} paused={live[source].Resumable.Count}");
            var single=ControlsForDownloads().Single(b=>b.Text=="Resume");
            VerifyDownloadButton(single,"Resume first.txt");
            if(!single.Focused || Form.ActiveForm!=this) throw new Exception("Single resume focus unavailable");
            await CheckFocusedDownloadButton("Resume first.txt");
            SendKeys.SendWait("{ENTER}");
            File.AppendAllText("compatibility.log","EDGE Resume keyboard Enter Escape Space Down Enter, filename accessibility and single resume OK"+Environment.NewLine);
            await Until(()=>transfers[0]!.State==CoreWebView2DownloadState.InProgress,"resume first");
            gates[0].SetResult();
            await sends[0];
            await Until(()=>!Downloading && File.Exists(paths[0]) && !ControlsForDownloads().Any(b=>b.Text.StartsWith("Resume") || b.Text=="In progress"),"first finish");
            for(int i=0;i<2;i++)
                if(!File.ReadAllBytes(paths[i]).SequenceEqual(Enumerable.Repeat((byte)('A'+i),65536)))
                    throw new Exception("Incorrect resumed content");
            if(!history.SequenceEqual(library.Downloads)) throw new Exception("Private history changed");
            File.AppendAllText("compatibility.log","EDGE private Resume menu second then first, both 65536 bytes exact, normal and other profile controls hidden, history unchanged OK"+Environment.NewLine);
        }
        finally
        {
            resumeMenu?.Close();
            resumeMenu=null;
            core.DownloadStarting-=Started;
            data.AskDownload=ask;
            foreach(var op in transfers)
                if(op!=null && op.State!=CoreWebView2DownloadState.Completed) op.Cancel();
            limit.Cancel();
            try { await Task.WhenAll(sends); } catch(OperationCanceledException) {}
            SelectPage(source);
            if(panel!=null) ClosePage(panel,false);
            data.Profiles.Remove(other);
            folder.Delete(true);
        }
    }
}
#endif
