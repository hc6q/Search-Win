#if SMOKE
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Search;
partial class Browser
{
    // Local HTTP only. No real credentials, devices or external services.
    async Task CheckEdges()
    {
        using var server=new TcpListener(IPAddress.Loopback,0);
        server.Start();
        string root="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port;
        using var stop=new CancellationTokenSource();
        int loops=0;
        async Task Serve()
        {
            while(!stop.IsCancellationRequested)
            {
                using var socket=await server.AcceptTcpClientAsync(stop.Token);
                using var stream=socket.GetStream();
                using var reader=new StreamReader(stream);
                try
                {
                    using var read=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                    read.CancelAfter(1200);
                    var line=await reader.ReadLineAsync(read.Token);
                    if (line==null) continue;
                    while(!string.IsNullOrEmpty(await reader.ReadLineAsync(read.Token))) {}
                    string path=line.Split(' ')[1];
                    string status=path switch {
                        "/redirect"=>"302 Found\r\nLocation: /final",
                        "/loop"=>"302 Found\r\nLocation: /loop",
                        "/empty"=>"204 No Content",
                        "/missing"=>"404 Not Found",
                        _=>"200 OK"
                    };
                    if(path=="/loop") Interlocked.Increment(ref loops);
                    if(path=="/slow") await Task.Delay(350,stop.Token);
                    string body=path=="/empty"?"":$"<title>{(line.StartsWith("POST ")? "post":path)}</title>"+
                        "<form method=post action='/posted'><input required name=q><button>OK</button></form>"+
                        "<script>window.inlineRan=true</script>";
                    var bytes=Encoding.UTF8.GetBytes(body);
                    var header=$"HTTP/1.1 {status}\r\nContent-Length: {bytes.Length}\r\nContent-Type: text/html; charset=utf-8\r\nConnection: close\r\n"+
                        (path=="/locked"?"Content-Security-Policy: script-src 'none'\r\n":"")+"\r\n";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(header).Concat(bytes).ToArray(),stop.Token);
                }
                catch(IOException) {}
                catch(OperationCanceledException) when(!stop.IsCancellationRequested) {}
            }
        }
        var serving=Serve();
        static void Report(string label)=>File.AppendAllText("compatibility.log","EDGE "+label+Environment.NewLine);
        async Task Wait(Func<bool> predicate,string label)
        {
            for(int i=0;i<160;i++) { if(predicate())return; await Task.Delay(50); }
            throw new Exception("Edge timeout "+label+" "+web?.DocumentTitle+" "+active?.Failure?.GetType().Name);
        }
        Task Loaded(string title)=>Wait(()=>web?.DocumentTitle==title && active is { Loading:false, Failure:null },title);
        async Task AssertJs(string code,string label)
        {
            if(await web!.ExecuteScriptAsync(code)!="true") throw new Exception("Edge "+label);
            Report(label+" OK");
        }
        var original=current;
        try
        {
            New(root+"/start");
            await Loaded("/start");
            var page=current;
            var core=web!;
            await AssertJs("window.inlineRan===true","script control");
            await AssertJs("""
                (()=>{
                    const input=document.querySelector('input');
                    if(input.checkValidity()) return false;
                    input.value='日本語 中文 한국어 😀 مرحبا שלום';
                    input.readOnly=true;
                    const ok=!input.willValidate && new FormData(input.form).get('q')===input.value;
                    input.disabled=true;
                    const result=ok && !new FormData(input.form).has('q');
                    input.disabled=false;input.readOnly=false;return result;
                })()
                ""","required readonly disabled CJK RTL emoji");
            await AssertJs("""
                (()=>{
                    const container=document.createElement('div');container.dir='rtl';
                    container.style='font-family:MissingFontExample,sans-serif';
                    container.innerHTML='<div style="height:24px">日本語 😀</div>'.repeat(12000);
                    document.body.append(container);
                    const ok=container.childElementCount===12000 && container.offsetHeight>=288000 &&
                        getComputedStyle(container).direction==='rtl';
                    container.remove();return ok;
                })()
                ""","12000 nodes RTL fallback long layout");
            var view=active!.View;
            double initial=view.ZoomFactor;
            foreach(double zoom in new[]{.25,2,5}) {
                view.ZoomFactor=zoom;
                if(Math.Abs(view.ZoomFactor-zoom)>.01) throw new Exception("Zoom "+zoom);
            }
            view.ZoomFactor=initial;
            Report("WebView zoom 25 200 500 OK");
            await AssertJs("""
                (()=>{
                    const key='edge-quota';let exceeded=false;
                    try {const block='x'.repeat(1024*1024);for(let i=0;i<16;i++)localStorage.setItem(key+i,block)}
                    catch(e){exceeded=e.name==='QuotaExceededError'}
                    finally {for(let i=0;i<16;i++)localStorage.removeItem(key+i)}
                    localStorage.setItem(key,'ok');const ok=localStorage.getItem(key)==='ok';localStorage.removeItem(key);
                    return exceeded && ok;
                })()
                ""","quota and recovery");
            await core.ExecuteScriptAsync("document.cookie='edge57=regular; SameSite=Lax';localStorage.setItem('edge57','regular')");
            await AssertJs("document.cookie.includes('edge57=regular') && localStorage.edge57==='regular'","storage control");
            New(root+"/private",true);
            await Loaded("/private");
            await AssertJs("!document.cookie.includes('edge57=') && !localStorage.edge57","private isolation");
            ClosePage(current);
            SelectPage(page);
            await core.ExecuteScriptAsync("document.cookie='edge57=; Max-Age=0';localStorage.removeItem('edge57')");
            Navigate(root+"/redirect");
            await Loaded("/final");
            core.GoBack(); await Loaded("/start");
            core.GoForward(); await Loaded("/final");
            Report("302 back forward OK");
            await core.ExecuteScriptAsync("history.pushState({},'', '#one');history.replaceState({},'', '#two');location.hash='three'");
            await Wait(()=>page.Url==root+"/final#three","hash");
            await core.ExecuteScriptAsync("history.back()");
            await Wait(()=>page.Url==root+"/final#two","history back");
            await core.ExecuteScriptAsync("history.forward()");
            await Wait(()=>page.Url==root+"/final#three","history forward");
            Report("pushState replaceState hash back forward OK");
            var empty=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Completed(object? sender,Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
            { if(e.HttpStatusCode==204) empty.TrySetResult(204); }
            core.NavigationCompleted+=Completed;
            try {
                core.Navigate(root+"/empty");
                await empty.Task.WaitAsync(TimeSpan.FromSeconds(6));
                Report("204 source preserved="+(core.Source==root+"/final#three")+" overlay="+(active?.Failure!=null));
            } finally {core.NavigationCompleted-=Completed;}
            Navigate(root+"/missing"); await Loaded("/missing");
            Navigate(root+"/slow"); await Loaded("/slow");
            Navigate(root+"/locked"); await Loaded("/locked");
            await AssertJs("window.inlineRan===undefined","404 350ms CSP inline blocked");
            await core.ExecuteScriptAsync("document.querySelector('input').value='example';document.forms[0].submit()");
            await Loaded("post");
            core.GoBack(); await Loaded("/locked");
            Report("POST back form restored="+await core.ExecuteScriptAsync("document.querySelector('input').value==='example'"));
            Navigate(root+"/loop");
            await Wait(()=>loops>=2 && active is { Loading:false,Failure:not null },"redirect loop");
            Report("redirect loop stopped requests="+loops);
            Navigate(root+"/again");await Loaded("/again");
            ClosePage(page);
            if(current!=original || !Command(Keys.Control|Keys.Shift|Keys.T,out var reopen)) throw new Exception("Close active tab");
            reopen();await Loaded("/again");
            Report("close active reopen OK");
            ClosePage(current,false);
        }
        finally
        {
            stop.Cancel();
            try {await serving;} catch(OperationCanceledException){}
            SelectPage(original);
        }
    }
}
#endif
