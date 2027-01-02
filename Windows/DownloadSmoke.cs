#if SMOKE
using System.Text;
using System.Net.Sockets;
using Microsoft.Web.WebView2.Core;

namespace Search;
partial class Browser
{
    sealed partial class HttpCases
    {
        const int Total=3*1024*1024+73;
        readonly byte[] payload=new byte[Total];
        int requests;
        const int Chunk=1024*1024;
        long resumedAt=-1;
        readonly List<int> resumeOffsets=[];

        async Task Transfer(Stream stream,Dictionary<string,string> headers,CancellationToken token)
        {
            int attempt=Interlocked.Increment(ref requests);
            int offset=0;
            bool partial=headers.TryGetValue("Range",out string? range);
            if(partial)
            {
                if(!range!.StartsWith("bytes=") || !range.EndsWith('-') ||
                    !int.TryParse(range[6..^1],out offset) || offset<0 || offset>=Total)
                    throw new Exception("Unexpected Range in disposable transfer");
                Interlocked.Exchange(ref resumedAt,offset);
                resumeOffsets.Add(offset);
            }
            string status=partial?"206 Partial Content":"200 OK";
            string header=$"HTTP/1.1 {status}\r\nContent-Type: text/plain\r\nConnection: close\r\n"+
                "Content-Disposition: attachment; filename=\"edge-transfer.txt\"\r\n"+
                "ETag: \"edge-v1\"\r\nAccept-Ranges: bytes\r\n"+
                (partial?$"Content-Range: bytes {offset}-{Total-1}/{Total}\r\n":"")+
                $"Content-Length: {Total-offset}\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(header),token);
            // First truncate the response, then reset the resumed loopback
            // connection. The next Range must include the second chunk.
            await stream.WriteAsync(payload.AsMemory(offset,attempt<=2?Math.Min(Chunk,Total-offset):Total-offset),token);
            if(attempt<=2) await Task.Delay(400,token);
            if(attempt==2)
            {
                var socket=((NetworkStream)stream).Socket;
                socket.LingerState=new LingerOption(true,0);
                socket.Close();
            }
        }

        internal async Task CheckExistingDestination(Browser owner,CoreWebView2 core)
        {
            var profile=core.Profile;
            var folder=profile.DefaultDownloadFolderPath;
            var ask=owner.data.AskDownload;
            var history=owner.library.Downloads;
            var directory=Directory.CreateTempSubdirectory("SearchCollision-").FullName;
            var original=Path.Combine(directory,"fixture.txt");
            var cancelled=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var url=core.Source;
            CoreWebView2DownloadOperation? op=null;
            void Started(object? sender,CoreWebView2DownloadStartingEventArgs args)
            {
                if(args.DownloadOperation.Uri!=root+"/collision") return;
                if(owner.data.AskDownload)
                {
                    File.AppendAllText("trace.log",$"Overwrite test cancel={args.Cancel} selected={Path.GetFileName(args.ResultFilePath)} same={args.ResultFilePath==original}"+Environment.NewLine);
                    cancelled.TrySetResult(args.Cancel);
                    args.Cancel=true;
                    return;
                }
                op=args.DownloadOperation;
                args.Handled=true;
                // Never redirect a collision by hand. Verify the runtime's own
                // choice, and cancel if it strays outside the isolated directory.
                if(!string.Equals(Path.GetDirectoryName(args.ResultFilePath),directory,StringComparison.OrdinalIgnoreCase))
                    args.Cancel=true;
            }
            core.DownloadStarting+=Started;
            try
            {
                File.WriteAllText(original,"keep this file");
                profile.DefaultDownloadFolderPath=directory;
                owner.data.AskDownload=false;
                core.Navigate(root+"/collision");
                using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(12));
                while(op==null || op.State==CoreWebView2DownloadState.InProgress || owner.Downloading)
                    await Task.Delay(50,limit.Token);
                var destination=op.ResultFilePath;
                if(op.State!=CoreWebView2DownloadState.Completed || File.ReadAllText(original)!="keep this file" ||
                   string.Equals(original,destination,StringComparison.OrdinalIgnoreCase) ||
                   File.ReadAllText(destination)!="new contents" || Directory.GetFiles(directory).Length!=2 ||
                   history.Count(x=>x.Url==destination)!=1 || history.Any(x=>x.Url==original) || core.Source!=url)
                    throw new Exception($"Download collision state={op.State} result={Path.GetFileName(destination)}");
                File.AppendAllText("compatibility.log",$"EDGE existing file unchanged, distinct download={Path.GetFileName(destination)}, single entry OK"+Environment.NewLine);

                owner.data.AskDownload=true;
                var previous=history.ToArray();
                await DriveDialog(core.BrowserProcessId,()=>{
                    core.Navigate(root+"/collision");
                    return cancelled.Task;
                },original,declineOverwrite:true);
                if(!await cancelled.Task || owner.Downloading || !history.SequenceEqual(previous) ||
                   File.ReadAllText(original)!="keep this file" || File.ReadAllText(destination)!="new contents" ||
                   Directory.GetFiles(directory).Length!=2 || core.Source!=url)
                    throw new Exception("Declining overwrite changed downloads or did not cancel");
                File.AppendAllText("compatibility.log","EDGE Save As overwrite declined and picker cancelled, both files and history unchanged OK"+Environment.NewLine);
            }
            finally
            {
                core.DownloadStarting-=Started;
                owner.data.AskDownload=ask;
                profile.DefaultDownloadFolderPath=folder;
                if(op?.State==CoreWebView2DownloadState.InProgress) op.Cancel();
                history.RemoveAll(x=>Path.GetDirectoryName(x.Url)==directory);
                foreach(var file in Directory.GetFiles(directory)) File.Delete(file);
                Directory.Delete(directory);
            }
        }

        internal async Task CheckDownload(Browser owner,CoreWebView2 core)
        {
            var random=new Random(75);
            for(int i=0;i<payload.Length;i++) payload[i]=(byte)random.Next(65,91);
            string file=Path.Combine(Program.Root,"edge-transfer.txt");
            var history=owner.library.Downloads;
            if(owner.Downloading) throw new Exception("Unexpected active transfer before download test");
            var ask=owner.data.AskDownload;
            var url=core.Source;
            CoreWebView2DownloadOperation? operation=null;
            void Started(object? sender,CoreWebView2DownloadStartingEventArgs args)
            {
                if(args.DownloadOperation.Uri!=root+"/edge-transfer") return;
                args.ResultFilePath=file;
                args.Handled=true;
                operation=args.DownloadOperation;
            }
            core.DownloadStarting+=Started;
            owner.data.AskDownload=false;
            try
            {
                core.Navigate(root+"/edge-transfer");
                using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(25));
                while(operation==null) await Task.Delay(50,timeout.Token);
                bool manual=false;
                var source=owner.current;
                Page? panel=null;
                bool hadPanel=owner.session.Visible.Any(t=>t.Url=="search://downloads" && t.Private==source.Private);
                int interrupted=0;
                while(operation.State!=CoreWebView2DownloadState.Completed)
                {
                    if(operation.State==CoreWebView2DownloadState.Interrupted)
                    {
                        if(++interrupted>=30 && !manual && operation.CanResume)
                        {
                            manual=true;
                            owner.New("search://downloads",true);
                            var secret=owner.current;
                            if(!secret.Private || source.Private || owner.own==null ||
                               owner.own.Controls.OfType<SettingButton>().Any(b=>b.Text.StartsWith("Resume") || b.Text=="In progress"))
                                throw new Exception("Normal transfer control exposed in private Downloads");
                            owner.SelectPage(source);
                            owner.ClosePage(secret,false);
                            File.AppendAllText("compatibility.log","EDGE normal interrupted transfer controls absent in private Downloads OK"+Environment.NewLine);
                            owner.Downloads();
                            panel=owner.current;
                            var buttons=owner.own!.Controls.OfType<SettingButton>().ToArray();
                            var resume=buttons.SingleOrDefault(b=>b.Text=="Resume");
                            if(owner.Downloading || resume==null || !resume.Visible ||
                               buttons.Any(b=>b.Text=="In progress"))
                                throw new Exception($"Resume unavailable active={owner.Downloading} buttons={string.Join(",",buttons.Select(b=>b.Text))}");
                            resume.PerformClick();
                        }
                        if(interrupted>100) throw new Exception("Transfer did not resume "+operation.InterruptReason);
                    }
                    await Task.Delay(100,timeout.Token);
                }
                while(owner.Downloading || !File.Exists(file) || !history.Any(x=>x.Url==file))
                    await Task.Delay(50,timeout.Token);
                if(panel!=null)
                {
                    await Task.Delay(200,timeout.Token);
                    if(owner.current!=panel || owner.own!.Controls.OfType<SettingButton>().Any(b=>b.Text.StartsWith("Resume")) ||
                       owner.live[source].Resumable.Count!=0)
                        throw new Exception("Stale resume action after completion");
                    owner.SelectPage(source);
                    if(!hadPanel) owner.ClosePage(panel,false);
                    File.AppendAllText("compatibility.log","EDGE Search Downloads Resume button without active transfers, cleared on completion OK"+Environment.NewLine);
                }
                if(requests<3 || !resumeOffsets.SequenceEqual(new[]{Chunk,2*Chunk}))
                    throw new Exception($"Unexpected resume offsets {string.Join(",",resumeOffsets)} over {requests} requests");
                if(!File.ReadAllBytes(file).SequenceEqual(payload) ||
                    history.Count(x=>x.Url==file)!=1 || core.Source!=url || owner.active?.Failure!=null)
                    throw new Exception("Transfer content, history or source mismatch");
                File.AppendAllText("compatibility.log",$"EDGE download bytes={Total} requests={requests} rangeOffsets={string.Join(",",resumeOffsets)} manualResume={manual} exact bytes and single entry OK"+Environment.NewLine);
            }
            catch(OperationCanceledException)
            {
                throw new TimeoutException($"Transfer requests={requests}, offset={resumedAt}, state={operation?.State}, reason={operation?.InterruptReason}, bytes={operation?.BytesReceived}, file={File.Exists(file)}, busy={owner.Downloading}, history={history.Count}, matched={history.Count(x=>x.Url==file)}");
            }
            finally
            {
                core.DownloadStarting-=Started;
                owner.data.AskDownload=ask;
                if(operation?.State==CoreWebView2DownloadState.InProgress) operation.Cancel();
                history.RemoveAll(x=>x.Url==file);
                File.Delete(file);
            }
        }
    }
}
#endif
