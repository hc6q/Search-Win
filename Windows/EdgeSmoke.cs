#if SMOKE
using System.Net;
using System.Net.Sockets;
using System.Text;
using Kind=Microsoft.Web.WebView2.Core.CoreWebView2PermissionKind;
using Decision=Microsoft.Web.WebView2.Core.CoreWebView2PermissionState;

namespace Search;
partial class Browser
{
    void DriveFindDialog(string term,bool cancel)
    {
        bool clicked=false;
        using var driver=new System.Windows.Forms.Timer{Interval=80};
        driver.Tick+=(_,_)=>{
            var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>
                f.Modal && f.Owner==this && f.Text.StartsWith("Buscar na página",StringComparison.Ordinal));
            if(dialog==null) return;
            driver.Stop();
            if(dialog.ActiveControl is not TextBox field ||
               (cancel?dialog.CancelButton:dialog.AcceptButton) is not {} button)
            {
                dialog.Close();
                return;
            }
            field.Text=term;
            clicked=true;
            button.PerformClick();
        };
        driver.Start();
        var message=Message.Create(Handle,0x100,(IntPtr)Keys.F,IntPtr.Zero);
        if(!ProcessCmdKey(ref message,Keys.Control|Keys.F) || !clicked)
            throw new Exception("Ctrl+F dialog did not focus the query or expose its buttons");
    }

    // Local HTTP only. No real credentials, devices or external services.
    async Task CheckEdges()
    {
        using var server=new TcpListener(IPAddress.Loopback,0);
        server.Start();
        string root="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port;
        using var stop=new CancellationTokenSource();
        var http=new HttpCases(root);
        string otherOrigin=root.Replace("127.0.0.1","localhost");
        int foreignRequests=0;
        int preserved=0;
        int posted=0, getAfterPost=0;
        int loops=0, emptyRequests=0, reloads=0;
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
                    var headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                    while(await reader.ReadLineAsync(read.Token) is {Length:>0} field)
                    {
                        int colon=field.IndexOf(':');
                        if(colon>0) headers[field[..colon]]=field[(colon+1)..].Trim();
                    }
                    string bodyText="";
                    if(int.TryParse(headers.GetValueOrDefault("Content-Length"),out int length) && length is >0 and <1024)
                    {
                        var chars=new char[length];
                        int count=await reader.ReadBlockAsync(chars,read.Token);
                        bodyText=new string(chars,0,count);
                    }
                    string path=line.Split(' ')[1];
                    if(path is "/307" or "/308" or "/preserved")
                    {
                        if(!line.StartsWith("POST ") || bodyText!="q=redirect") throw new Exception("Redirect changed form method or body");
                        Interlocked.Increment(ref preserved);
                    }
                    if(path.StartsWith("/foreign/",StringComparison.Ordinal))
                    {
                        bool get=path=="/foreign/303";
                        if(headers.GetValueOrDefault("Host")!=new Uri(otherOrigin).Authority ||
                            headers.GetValueOrDefault("Cookie")?.Contains("sourceMarker=")==true ||
                            !line.StartsWith(get?"GET ":"POST ") || bodyText!=(get?"":"q=cross"))
                            throw new Exception("Cross-origin redirect method, cookie or body");
                        Interlocked.Increment(ref foreignRequests);
                    }
                    if(path=="/posted")
                    {
                        if(line.StartsWith("POST ") && bodyText=="q=example") Interlocked.Increment(ref posted);
                        else if(line.StartsWith("GET ")) Interlocked.Increment(ref getAfterPost);
                        else throw new Exception("Unexpected local form method or body");
                    }
                    if(await http.Reply(stream,path,headers,stop.Token)) continue;
                    string status=path switch {
                        "/cross303"=>"303 See Other\r\nLocation: "+otherOrigin+"/foreign/303",
                        "/cross307"=>"307 Temporary Redirect\r\nLocation: "+otherOrigin+"/foreign/307",
                        "/cross308"=>"308 Permanent Redirect\r\nLocation: "+otherOrigin+"/foreign/308",
                        "/307"=>"307 Temporary Redirect\r\nLocation: /preserved",
                        "/308"=>"308 Permanent Redirect\r\nLocation: /preserved",
                        "/redirect"=>"302 Found\r\nLocation: /final",
                        "/js"=>"302 Found\r\nLocation: javascript:void(0)",
                        "/data"=>"302 Found\r\nLocation: data:text/plain,blocked",
                        "/loop"=>"302 Found\r\nLocation: /loop",
                        "/empty"=>"204 No Content",
                        "/missing"=>"404 Not Found",
                        _=>"200 OK"
                    };
                    if(path=="/again") Interlocked.Increment(ref reloads);
                    if(path=="/empty") Interlocked.Increment(ref emptyRequests);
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
            await CheckInitialization(root);
            New(root+"/start");
            await Loaded("/start");
            var page=current;
            var core=web!;
            await AssertJs("window.inlineRan===true","script control");
            await CheckEditorShortcuts(core,Wait);
            await CheckFrameShortcuts(root,Loaded,Wait);
            await http.Verify(core);
            await http.CheckDownload(this,core);
            New(root+"/start");
            await Loaded("/start");
            await CheckHttpsCookieHeaders(web!);
            ClosePage(current,false);
            SelectPage(page);
            await CheckConcurrentDownloads(core);
            await http.CheckExistingDestination(this,core);
            await core.ExecuteScriptAsync("""
                const fixture=document.createElement("div");
                fixture.id="find-fixture";
                fixture.textContent="órbita42 中 órbita42";
                document.body.append(fixture);
                """);
            var find=core.Find;
            try
            {
                DriveFindDialog("órbita42",true);
                await Task.Delay(250);
                if(find.MatchCount>0 || current!=page || web!=core) throw new Exception("Cancelled find changed page");
                DriveFindDialog("  órbita42  ",false);
                await Wait(()=>find.MatchCount==2 && find.ActiveMatchIndex>0,"find two matches");
                int first=find.ActiveMatchIndex;
                commands[Keys.F3].action();
                await Wait(()=>find.ActiveMatchIndex>0 && find.ActiveMatchIndex!=first,"F3 next");
                commands[Keys.F3].action();
                await Wait(()=>find.ActiveMatchIndex==first,"F3 wrap");
                DriveFindDialog("missing-órbita42",false);
                await Wait(()=>find.MatchCount==0 && find.ActiveMatchIndex<=0,"no matches");
                Report($"Ctrl+F cancel, Unicode and trim, F3 next and wrap, absent term count={find.MatchCount} index={find.ActiveMatchIndex} OK");
            }
            finally
            {
                find.Stop();
                await core.ExecuteScriptAsync("document.getElementById('find-fixture')?.remove()");
            }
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
            // Exercise the renderer's composition pipeline in a disposable input.
            // The Windows candidate picker and the native address bar are separate.
            active!.View.Focus();
            await core.ExecuteScriptAsync("""
                (()=>{
                    const el=document.createElement('input');
                    el.id='ime-probe';
                    el.events=[];
                    for(const name of ['compositionstart','compositionupdate','compositionend'])
                        el.addEventListener(name,e=>el.events.push(e.type));
                    document.body.append(el);
                    el.focus();
                })()
                """);
            try
            {
                foreach(var (draft,commit) in new[]{("にほん","日本"),("zhong","中"),("하","한")})
                {
                    await core.ExecuteScriptAsync("""
                        (()=>{
                            const el=document.getElementById('ime-probe');
                            el.events=[]; el.value='A😀B'; el.setSelectionRange(3,3);
                        })()
                        """);
                    await core.CallDevToolsProtocolMethodAsync("Input.imeSetComposition",
                        System.Text.Json.JsonSerializer.Serialize(new{text=draft,selectionStart=draft.Length,selectionEnd=draft.Length}));
                    await AssertJs($$"""
                        (()=>{
                            const el=document.getElementById('ime-probe');
                            return el.value==='A😀{{draft}}B' && el.events[0]==='compositionstart' &&
                                el.events.includes('compositionupdate') && !el.events.includes('compositionend');
                        })()
                        ""","IME draft "+draft);
                    // An empty composition cancels the draft. Confirm both the
                    // caret and text survive before starting another composition.
                    await core.CallDevToolsProtocolMethodAsync("Input.imeSetComposition",
                        """{"text":"","selectionStart":0,"selectionEnd":0}""");
                    await AssertJs("""
                        (()=>{
                            const el=document.getElementById('ime-probe');
                            return el.value==='A😀B' && el.selectionStart===3 && el.selectionEnd===3 &&
                                el.events.at(-1)==='compositionend' && el.events.filter(e=>e==='compositionend').length===1;
                        })()
                        ""","IME cancel and restore caret "+draft);
                    await core.ExecuteScriptAsync("document.getElementById('ime-probe').events=[]");
                    await core.CallDevToolsProtocolMethodAsync("Input.imeSetComposition",
                        System.Text.Json.JsonSerializer.Serialize(new{text=draft,selectionStart=draft.Length,selectionEnd=draft.Length}));
                    await core.CallDevToolsProtocolMethodAsync("Input.insertText",
                        System.Text.Json.JsonSerializer.Serialize(new{text=commit}));
                    await AssertJs($$"""
                        (()=>{
                            const el=document.getElementById('ime-probe');
                            return el.value==='A😀{{commit}}B' && el.events.at(-1)==='compositionend' &&
                                el.events.filter(e=>e==='compositionend').length===1;
                        })()
                        ""","IME commit "+commit);
                }
            }
            finally { await core.ExecuteScriptAsync("document.getElementById('ime-probe')?.remove()"); }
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
            await AssertJs("""
                (()=>{
                    const decoder=new TextDecoder();
                    const bad=decoder.decode(new Uint8Array([0xc3,0x28]))==='\uFFFD(';
                    const bom=decoder.decode(new Uint8Array([0xef,0xbb,0xbf,0x41]))==='A';
                    const num=new Intl.NumberFormat('pt-BR').format(1234.5)==='1.234,5';
                    const date=new Date('2026-01-01T02:00:00Z');
                    const local=new Intl.DateTimeFormat('en-US',{timeZone:'America/Sao_Paulo',year:'numeric'}).format(date);
                    return bad && bom && num && local==='2025';
                })()
                ""","UTF8 malformed BOM Intl pt-BR Sao Paulo");
            await AssertJs("""
                (()=>{
                    const text='אב😀漢'.repeat(20000);
                    const input=document.createElement('textarea');input.dir='auto';input.value=text+'\r\nnext';
                    document.body.append(input);
                    const result=getComputedStyle(input).direction==='rtl' && input.value===text+'\nnext';
                    input.remove();return result;
                })()
                ""","long Unicode auto direction multiline");
            await AssertJs("""
                (()=>{
                    const box=document.createElement('div');
                    box.innerHTML='<a href="#target">Skip</a><main tabindex="-1" id="target">content</main>';
                    document.body.append(box);box.lastChild.focus();
                    const ok=document.activeElement===box.lastChild;
                    box.remove();
                    return ok && typeof matchMedia('(prefers-reduced-motion: reduce)').matches==='boolean';
                })()
                ""","programmatic focus and reduced motion query");
            await core.ExecuteScriptAsync("""
                (()=>{
                    window.edgeStatus={};
                    const img=new Image();img.onerror=()=>edgeStatus.broken=true;img.src='/missing';
                    const frame=document.createElement('iframe');frame.sandbox='';
                    frame.onload=()=>edgeStatus.sandbox=frame.contentDocument===null;
                    frame.srcdoc='<p>isolated</p>';document.body.append(frame);
                    const anim=frame.animate([{opacity:0},{opacity:1}],{duration:80});
                    anim.finished.then(()=>edgeStatus.animation=true);
                })()
                """);
            for(int i=0;i<50;i++){
                if(await core.ExecuteScriptAsync("Object.keys(edgeStatus).length===3")=="true")break;
                await Task.Delay(80);
            }
            await AssertJs("edgeStatus.animation && edgeStatus.broken && edgeStatus.sandbox","animation broken image sandbox origin");
            await AssertJs("""
                (()=>{
                    const canvas=document.createElement('canvas');canvas.width=16;canvas.height=16;
                    const ctx=canvas.getContext('2d');ctx.fillRect(0,0,16,16);
                    return ctx.isPointInPath(new Path2D('M0 0 L10 0 L10 10 Z'),5,2);
                })()
                ""","canvas 2d path");
            const string origin="https://permissions.test";
            foreach(var kind in new[]{Kind.Camera,Kind.Microphone,Kind.Geolocation,Kind.Notifications,Kind.ClipboardRead})
            {
                try
                {
                    foreach(var state in new[]{Decision.Deny,Decision.Allow,Decision.Default})
                    {
                        await core.Profile.SetPermissionStateAsync(kind,origin,state);
                        var saved=await core.Profile.GetNonDefaultPermissionSettingsAsync();
                        var actual=saved.SingleOrDefault(x=>x.PermissionKind==kind && x.PermissionOrigin.TrimEnd('/')==origin);
                        if ((actual?.PermissionState??Decision.Default)!=state) throw new Exception("Permission "+kind+" "+state);
                    }
                }
                finally { await core.Profile.SetPermissionStateAsync(kind,origin,Decision.Default); }
                Report("profile deny allow revoke "+kind+" OK");
            }
            int baseline=live.Count;
            var lazy=Enumerable.Range(0,500).Select(i=>new Page{Url=root+"/lazy/"+i,Profile=page.Profile,Space=page.Space}).ToArray();
            try
            {
                for(int i=0;i<lazy.Length;i++)
                {
                    session.Tabs.Add(lazy[i]);
                    if(i is 49 or 99 or 499)
                    {
                        LayoutFrame();tabs.Refresh();
                        if(!session.Visible.Contains(lazy[i]) || live.Count!=baseline)throw new Exception("Lazy tabs");
                        Report("lazy tabs "+(i+1)+" live="+live.Count);
                    }
                }
            }
            finally {session.Tabs.RemoveAll(lazy.ToHashSet().Contains);LayoutFrame();}
            var view=active!.View;
            double initial=view.ZoomFactor;
            foreach(double zoom in new[]{.25,2,5}) {
                Zoom(zoom-view.ZoomFactor);
                await Wait(()=>Math.Abs(view.ZoomFactor-zoom)<.01 && Math.Abs(current.Zoom-zoom)<.01,"zoom model "+zoom);
            }
            commands[Keys.Control | Keys.D0].action();
            await Wait(()=>view.ZoomFactor==1 && current.Zoom==1,"reset zoom");
            commands[Keys.Control | Keys.Oemplus].action();
            await Wait(()=>Math.Abs(current.Zoom-1.1)<.01 && Math.Abs(view.ZoomFactor-1.1)<.01,"zoom in");
            commands[Keys.Control | Keys.OemMinus].action();
            await Wait(()=>Math.Abs(current.Zoom-1)<.01 && Math.Abs(view.ZoomFactor-1)<.01,"zoom out");
            if(Math.Abs(initial-view.ZoomFactor)>.01) Zoom(initial-view.ZoomFactor);
            await Wait(()=>Math.Abs(current.Zoom-initial)<.01,"restore original zoom");
            Report("WebView zoom 25 200 500 and Ctrl+0 command synced with tab OK");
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
            await CheckPrivateFormatting(web!,Wait);
            await CheckSelectiveResume(web!);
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
            { if(Volatile.Read(ref emptyRequests)==1) empty.TrySetResult(e.HttpStatusCode); }
            core.NavigationCompleted+=Completed;
            try {
                core.Navigate(root+"/empty");
                int status=await empty.Task.WaitAsync(TimeSpan.FromSeconds(6));
                if(core.Source!=root+"/final#three" || active is not {Loading:false,Failure:null}) throw new Exception("204 replaced document");
                Report("204 completion status="+status);
                Report("204 source preserved="+(core.Source==root+"/final#three")+" overlay="+(active?.Failure!=null));
            } finally {core.NavigationCompleted-=Completed;}
            Navigate(root+"/missing"); await Loaded("/missing");
            Navigate(root+"/slow"); await Loaded("/slow");
            Navigate(root+"/locked"); await Loaded("/locked");
            await AssertJs("window.inlineRan===undefined","404 350ms CSP inline blocked");
            await core.ExecuteScriptAsync("document.querySelector('input').value='example';document.forms[0].submit()");
            await Loaded("post");
            if(posted!=1 || !Command(Keys.Control|Keys.R,out var reload)) throw new Exception("Initial POST or reload shortcut");
            foreach(bool approve in new[]{false,true})
            {
                using var timer=new System.Windows.Forms.Timer{Interval=100};
                bool clicked=false;
                timer.Tick+=(_,_)=>{
                    var dialog=OwnedForms.FirstOrDefault(f=>f.Visible && f.Modal &&
                        f.Controls.OfType<Label>().Any(label=>label.Text.Contains("Resubmit the form") || label.Text.Contains("Reenviar o formulário")));
                    if(dialog==null) return;
                    var button=dialog.Controls.OfType<Button>().Single(b=>b.Text==(approve?"Continue":"Cancel"));
                    timer.Stop();
                    clicked=true;
                    button.PerformClick();
                };
                timer.Start();
                reload();
                await Wait(()=>clicked && active is {Loading:false},"POST confirmation");
                if(posted!=(approve?2:1) || getAfterPost!=0 || core.DocumentTitle!="post" || active?.Failure!=null)
                    throw new Exception("POST refresh decision "+approve+" sent "+posted);
                Report($"Ctrl+R after form: approve={approve} POST={posted}, GET={getAfterPost}");
            }
            core.GoBack(); await Loaded("/locked");
            Report("POST back form restored="+await core.ExecuteScriptAsync("document.querySelector('input').value==='example'"));
            core.GoForward();
            await Wait(()=>active is { Loading:false } && (page.Url==root+"/posted" || active?.Failure!=null),"forward to POST");
            Report($"forward POST requests={posted} GET={getAfterPost} title={core.DocumentTitle} panel={active?.Failure!=null}");
            if(posted!=2 || getAfterPost!=0 || core.DocumentTitle!="post" || active?.Failure!=null)
                throw new Exception($"History POST count={posted} GET={getAfterPost} title={core.DocumentTitle} panel={active?.Failure!=null}");
            Navigate(root+"/after-form"); await Loaded("/after-form");
            core.GoBack(); await Loaded("post");
            if(posted!=2 || getAfterPost!=0) throw new Exception("Back repeated form");
            Report("back to POST without network resubmission OK");
            core.GoBack();await Loaded("/locked");
            foreach(int status in new[]{307,308})
            {
                await core.ExecuteScriptAsync($"document.querySelector('input').value='redirect';document.forms[0].action='/{status}';document.forms[0].submit()");
                await Loaded("post");
                if(preserved!=(status==307?2:4) || core.Source!=root+"/preserved") throw new Exception("POST redirect "+status);
                Report($"POST {status} preserved method and body OK");
                core.GoBack();await Loaded("/locked");
            }
            await AssertJs("document.cookie='sourceMarker=local; Path=/; SameSite=Lax';document.cookie.includes('sourceMarker=local')","source host cookie control");
            foreach(int status in new[]{303,307,308})
            {
                int previous=foreignRequests;
                await core.ExecuteScriptAsync($"document.querySelector('input').value='cross';document.forms[0].action='/cross{status}';document.forms[0].submit()");
                await Loaded(status==303?"/foreign/303":"post");
                if(foreignRequests!=previous+1 || core.Source!=otherOrigin+"/foreign/"+status)
                    throw new Exception("Unexpected cross-origin destination "+status);
                Report($"cross-origin {status} {(status==303?"GET":"POST")} without source cookie OK");
                core.GoBack();await Loaded("/locked");
            }
            await core.ExecuteScriptAsync("document.cookie='sourceMarker=; Path=/; Max-Age=0'");
            Navigate(root+"/loop");
            await Wait(()=>loops>=2 && active is { Loading:false,Failure:not null },"redirect loop");
            Report("redirect loop stopped requests="+loops);
            Navigate(root+"/again");await Loaded("/again");
            ClosePage(page);
            if(current!=original || !Command(Keys.Control|Keys.Shift|Keys.T,out var reopen)) throw new Exception("Close active tab");
            reopen();await Loaded("/again");
            Report("close active reopen OK");
            // Only the disposable SMOKE renderer, never a user browser process.
            var isolated=web!;
            var exited=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Failed(object? sender,Microsoft.Web.WebView2.Core.CoreWebView2ProcessFailedEventArgs args)
            {
                if(args.ProcessFailedKind==Microsoft.Web.WebView2.Core.CoreWebView2ProcessFailedKind.RenderProcessExited)
                    exited.TrySetResult(true);
            }
            isolated.ProcessFailed+=Failed;
            try
            {
                int previous=Volatile.Read(ref reloads);
                var crash=isolated.CallDevToolsProtocolMethodAsync("Page.crash","{}");
                await exited.Task.WaitAsync(TimeSpan.FromSeconds(8));
                await Wait(()=>Volatile.Read(ref reloads)>previous,"automatic reload");
                await Loaded("/again");
                await AssertJs("window.inlineRan===true","renderer restarted and document responsive");
                if(crash.IsFaulted) _=crash.Exception;
            }
            finally {isolated.ProcessFailed-=Failed;}
            await isolated.CallDevToolsProtocolMethodAsync("Network.enable","{}");
            async Task Offline(bool offline)
            {
                await isolated.CallDevToolsProtocolMethodAsync("Network.emulateNetworkConditions",
                    System.Text.Json.JsonSerializer.Serialize(new{offline,latency=0,downloadThroughput=-1,uploadThroughput=-1}));
            }
            try
            {
                await Offline(true);
                Navigate(root+"/offline");
                await Wait(()=>active is { Loading:false,Failure:not null },"offline");
            }
            finally {await Offline(false);}
            Navigate(root+"/online");
            await Loaded("/online");
            Report("offline error and online recovery OK");
            foreach(var path in new[]{"/js","/data"})
            {
                var stopped=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                ulong? navigation=null;
                void Start(object? sender,Microsoft.Web.WebView2.Core.CoreWebView2NavigationStartingEventArgs args)
                {
                    if(args.Uri==root+path) navigation=args.NavigationId;
                }
                void Done(object? sender,Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs args)
                {
                    if(navigation==args.NavigationId) stopped.TrySetResult(!args.IsSuccess);
                }
                isolated.NavigationStarting+=Start;
                isolated.NavigationCompleted+=Done;
                try
                {
                    Navigate(root+path);
                    if(!await stopped.Task.WaitAsync(TimeSpan.FromSeconds(8)) ||
                        !isolated.Source.StartsWith(root+"/",StringComparison.Ordinal) ||
                        !current.Url.StartsWith(root+"/",StringComparison.Ordinal))
                        throw new Exception("Unexpected redirect "+path);
                    Report("blocked redirect "+path+" panel="+(active?.Failure!=null));
                }
                finally
                {
                    isolated.NavigationStarting-=Start;
                    isolated.NavigationCompleted-=Done;
                }
                Navigate(root+path+"-return");await Loaded(path+"-return");
            }
            // A burst may be rate-limited by the engine. Record the accepted
            // tail and check address agreement before a separate paced run.
            await isolated.ExecuteScriptAsync("for(let i=0;i<250;i++)history.pushState({i},'','#burst'+i)");
            string tail=await isolated.ExecuteScriptAsync("history.state.i");
            if(!int.TryParse(tail,out int index) || index<0 || index>249) throw new Exception("History burst state");
            await Wait(()=>current.Url==root+"/data-return#burst"+index,"history burst address");
            Report("250 pushState burst last index="+index);
            Navigate(root+"/online");await Loaded("/online");
            for(int batch=0;batch<2;batch++)
            {
                await Task.Delay(10500);
                int first=batch*125;
                await isolated.ExecuteScriptAsync($"for(let i={first};i<{first+125};i++)history.pushState({{i}},'','#item'+i)");
                await Wait(()=>current.Url==root+"/online#item"+(first+124),"history batch");
            }
            await AssertJs("location.hash==='#item249' && history.state.i===249","250 paced history pushes");
            await Wait(()=>current.Url==root+"/online#item249","long history address");
            isolated.GoBack();
            await Wait(()=>current.Url==root+"/online#item248","long history back");
            isolated.GoForward();
            await Wait(()=>current.Url==root+"/online#item249","long history forward");
            Report("long history tail back and forward OK");
            Navigate(root+"/worker/page");
            await Loaded("/worker/page");
            await http.CheckWorker(isolated);
            await CheckLocalTls();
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
