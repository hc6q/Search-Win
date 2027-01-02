#if SMOKE
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Web.WebView2.Core;

namespace Search;
partial class Browser
{
    async Task CheckConcurrentDownloads(CoreWebView2 core)
    {
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var token=limit.Token;
        var url=$"http://{listener.LocalEndpoint}/same.txt";
        var paths=new[]{0,1}.Select(i=>Path.Combine(Program.Root,$"concurrent-{i}.txt")).ToArray();
        var history=library.Downloads;
        var operations=new List<CoreWebView2DownloadOperation>();
        var ask=data.AskDownload;
        var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // Hold the first response open until the second file is on disk.
        async Task Send(int index)
        {
            using var client=await listener.AcceptTcpClientAsync(token);
            using var stream=client.GetStream();
            using var reader=new StreamReader(stream,Encoding.ASCII);
            if(await reader.ReadLineAsync(token) is not "GET /same.txt HTTP/1.1")
                throw new Exception("Unexpected concurrent request");
            while(await reader.ReadLineAsync(token) is {Length:>0}) {}
            var headers="HTTP/1.1 200 OK\r\nConnection: close\r\nCache-Control: no-store\r\n"+
                "Content-Disposition: attachment; filename=same.txt\r\nContent-Type: text/plain\r\nContent-Length: 65536\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(headers),token);
            var block=Enumerable.Repeat((byte)('A'+index),32768).ToArray();
            await stream.WriteAsync(block,token);
            if(index==0) await release.Task.WaitAsync(token);
            await stream.WriteAsync(block,token);
        }
        void Started(object? sender,CoreWebView2DownloadStartingEventArgs args)
        {
            if(args.DownloadOperation.Uri!=url) return;
            if(operations.Count>=2) { args.Cancel=true; return; }
            args.ResultFilePath=paths[operations.Count];
            args.Handled=false;
            operations.Add(args.DownloadOperation);
        }
        int Entries(int i)=>history.Count(x=>x.Url==paths[i]);
        data.AskDownload=false;
        core.DownloadStarting+=Started;
        var first=Send(0);
        try
        {
            core.Navigate(url);
            while(operations.Count==0 && !first.IsCompleted) await Task.Delay(50,token);
            if(first.IsCompleted) { await first; throw new Exception("First response ended too soon"); }
            core.Navigate(url);
            await Send(1);
            while(Entries(1)==0) await Task.Delay(50,token);
            if(!Downloading || active?.Downloads!=1 || Entries(0)!=0 ||
                operations[0].State!=CoreWebView2DownloadState.InProgress)
                throw new Exception("Completion lost an unrelated transfer");
            var source=current;
            bool hadDownloads=session.Visible.Any(p=>p.Url=="search://downloads" && p.Private==source.Private);
            if(core.IsDefaultDownloadDialogOpen) core.CloseDefaultDownloadDialog();
            Downloads();
            var panel=current;
            own!.Controls.OfType<SettingButton>().Single(b=>b.Text=="In progress").PerformClick();
            if(current!=source || web!=core) throw new Exception("Download panel selected another tab");
            while(!core.IsDefaultDownloadDialogOpen) await Task.Delay(50,token);
            try
            {
                await Task.Delay(500,token);
                File.AppendAllText("trace.log",$"Download open after focus transition={core.IsDefaultDownloadDialogOpen} foreground={Form.ActiveForm==this}\n");
                if(!core.IsDefaultDownloadDialogOpen)
                {
                    Activate();
                    active!.View.Focus();
                    await Task.Delay(200,token);
                    core.OpenDefaultDownloadDialog();
                    await Task.Delay(650,token);
                }
                using(var shot=new Bitmap(Width,Height))
                {
                    using(var g=Graphics.FromImage(shot)) g.CopyFromScreen(Location,Point.Empty,Size);
                    shot.Save("panel-download-buttons.png",System.Drawing.Imaging.ImageFormat.Png);
                }
                var transfer=operations[0];
                await InvokeTransferButton(core.BrowserProcessId,"Pause",token);
                while(transfer.State!=CoreWebView2DownloadState.Interrupted || !transfer.CanResume || Downloading)
                    await Task.Delay(50,token);
                if(Entries(0)!=0) throw new Exception("Paused download entered history");
                await InvokeTransferButton(core.BrowserProcessId,"Resume",token);
                while(transfer.State!=CoreWebView2DownloadState.InProgress || !Downloading)
                    await Task.Delay(50,token);
            }
            finally
            {
                core.CloseDefaultDownloadDialog();
                if(!hadDownloads && panel!=source) ClosePage(panel,false);
            }
            File.AppendAllText("compatibility.log","EDGE In progress opened source dialog, native pause and resume OK"+Environment.NewLine);
            release.SetResult();
            await first;
            while(Downloading || Entries(0)==0) await Task.Delay(50,token);
            for(int i=0;i<2;i++)
                if(Entries(i)!=1 || !File.ReadAllBytes(paths[i]).SequenceEqual(Enumerable.Repeat((byte)('A'+i),65536)))
                    throw new Exception("Concurrent download history or content mismatch");
            File.AppendAllText("compatibility.log","EDGE concurrent same URL, second finished first, active then idle, two exact files OK"+Environment.NewLine);
        }
        finally
        {
            core.DownloadStarting-=Started;
            data.AskDownload=ask;
            limit.Cancel();
            foreach(var op in operations)
                if(op.State==CoreWebView2DownloadState.InProgress) op.Cancel();
            history.RemoveAll(x=>paths.Contains(x.Url));
            foreach(var path in paths) File.Delete(path);
        }
    }
}
#endif
