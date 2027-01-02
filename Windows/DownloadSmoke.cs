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
                int interrupted=0;
                while(operation.State!=CoreWebView2DownloadState.Completed)
                {
                    if(operation.State==CoreWebView2DownloadState.Interrupted)
                    {
                        if(++interrupted>=30 && !manual && operation.CanResume)
                        {
                            manual=true;
                            operation.Resume();
                        }
                        if(interrupted>100) throw new Exception("Transfer did not resume "+operation.InterruptReason);
                    }
                    await Task.Delay(100,timeout.Token);
                }
                while(owner.Downloading || !File.Exists(file) || !history.Any(x=>x.Url==file))
                    await Task.Delay(50,timeout.Token);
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
