#if SMOKE
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace Search;
partial class Browser
{
    sealed partial class HttpCases(string root)
    {
        int validated, denied, ranged, cookie, workerVersion=1, workerReads, crossCookie;
        internal async Task<bool> Reply(Stream stream,string path,Dictionary<string,string> fields,CancellationToken token)
        {
            async Task Write(string status,string value,string extra="",int missing=0,string mime="text/plain")
            {
                var header=$"HTTP/1.1 {status}\r\nConnection: close\r\nContent-Type: {mime}\r\n"+
                    $"Content-Length: {value.Length+missing}\r\n{extra}\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(header+value),token);
            }
            const string entity="abcdefghijklmnop";
            switch(path)
            {
                case "/history-editor":
                    await Write("200 OK","""
                        <title>history-editor</title><input>
                        <script>
                        window.addEventListener('pageshow',e=>window.restored=e.persisted);
                        document.querySelector('input').onkeydown=e=>{
                            if(e.ctrlKey && e.key.toLowerCase()==='b'){
                                e.preventDefault();
                                window.boldReceived=true;
                            }
                        };
                        </script>
                        """,mime:"text/html");
                    break;
                case "/editor-host":
                    var childOrigin=root.Replace("127.0.0.1","localhost");
                    await Write("200 OK",$$"""
                        <title>editor-host</title>
                        <button id="before">Before</button>
                        <iframe src="{{childOrigin}}/editor-child"></iframe>
                        <button id="after">After</button>
                        <input id="main">
                        <script>
                        window.received=[];
                        window.addEventListener('message',e=>{
                            if(e.origin==='{{childOrigin}}' && e.source===document.querySelector('iframe').contentWindow)
                                received.push(e.data);
                        });
                        window.addEventListener('pageshow',e=>window.restored=e.persisted);
                        document.querySelector('#main').onkeydown=e=>{
                            if(e.ctrlKey && e.key.toLowerCase()==='b'){
                                e.preventDefault();
                                received.push('main-b');
                            }
                        };
                        </script>
                        """,mime:"text/html");
                    break;
                case "/editor-child":
                    await Write("200 OK",$$"""
                        <textarea></textarea>
                        <script>
                        const editor=document.querySelector('textarea');
                        editor.onfocus=()=>parent.postMessage('focus','{{root}}');
                        editor.onkeydown=e=>{
                            if(!e.ctrlKey || !['b','y','v'].includes(e.key.toLowerCase())) return;
                            e.preventDefault();
                            parent.postMessage('child-'+(e.shiftKey?'shift-':'')+e.key.toLowerCase(),'{{root}}');
                        };
                        </script>
                        """,mime:"text/html");
                    break;
                case "/worker/next":
                    workerVersion=2;
                    await Write("200 OK","ready","Cache-Control: no-store\r\n");
                    break;
                case "/worker/sw.js":
                    Interlocked.Increment(ref workerReads);
                    await Write("200 OK", "const version="+workerVersion+";"+"""
                        self.addEventListener('install',e=>e.waitUntil(self.skipWaiting()));
                        self.addEventListener('activate',e=>e.waitUntil(self.clients.claim()));
                        self.addEventListener('fetch',e=>{
                            if(new URL(e.request.url).pathname==='/worker/version')
                                e.respondWith(new Response(String(version)));
                        });
                        ""","Cache-Control: no-store\r\n",mime:"application/javascript");
                    break;
                case "/collision":
                    await Write("200 OK","new contents","Content-Disposition: attachment; filename=fixture.txt\r\n");
                    return true;
                case "/edge-transfer":
                    await Transfer(stream,fields,token);
                    return true;
                case "/etag":
                    const string policy="ETag: \"sample\"\r\nCache-Control: no-cache\r\n";
                    if(fields.GetValueOrDefault("If-None-Match")=="\"sample\"")
                    {
                        Interlocked.Increment(ref validated);
                        await Write("304 Not Modified","",policy);
                    }
                    else await Write("200 OK",entity,policy);
                    break;
                case "/partial":
                    if(fields.GetValueOrDefault("Range")=="bytes=8-")
                    {
                        Interlocked.Increment(ref ranged);
                        await Write("206 Partial Content",entity[8..],"Content-Range: bytes 8-15/16\r\n");
                    }
                    else await Write("200 OK",entity[..8],"Accept-Ranges: bytes\r\nCache-Control: no-store\r\n",8);
                    break;
                case "/allow":
                    await Write("200 OK","public","Access-Control-Allow-Origin: "+root+"\r\n");
                    break;
                case "/deny":
                    if(fields.GetValueOrDefault("Origin")==root) Interlocked.Increment(ref denied);
                    await Write("200 OK","hidden");
                    break;
                case "/third-party":
                    string cors="Access-Control-Allow-Origin: "+root+"\r\nAccess-Control-Allow-Credentials: true\r\nCache-Control: no-store\r\n";
                    string cookies=fields.GetValueOrDefault("Cookie")??"";
                    if(cookies.Contains("edgeStrict=fixture")) throw new Exception("Cross-site Strict cookie sent");
                    bool read=cookies.Contains("edgeNone=fixture");
                    int request=Interlocked.Increment(ref crossCookie);
                    string expiry=request==1?"":"; Max-Age=0";
                    await Write("200 OK",read?"present":"absent",cors+
                        $"Set-Cookie: edgeStrict=fixture; SameSite=Strict; Secure; HttpOnly; Path=/third-party{expiry}\r\n"+
                        $"Set-Cookie: edgeNone=fixture; SameSite=None; Secure; HttpOnly; Path=/third-party{expiry}\r\n");
                    break;
                case "/cookie":
                    await Write("200 OK","set","Set-Cookie: edgeHttp=marker; SameSite=Strict; HttpOnly; Path=/check-cookie\r\n");
                    break;
                case "/check-cookie":
                    if(fields.GetValueOrDefault("Cookie")?.Contains("edgeHttp=marker")==true)
                        Interlocked.Increment(ref cookie);
                    await Write("200 OK","checked","Set-Cookie: edgeHttp=; Max-Age=0; Path=/check-cookie\r\n");
                    break;
                default:return false;
            }
            return true;
        }

        internal async Task CheckWorker(CoreWebView2 core)
        {
            const string expression="""
                (async()=>{
                    const sw=navigator.serviceWorker;
                    if(!sw) return 'missing service worker';
                    const waitForVersion=async value=>{
                        for(let i=0;i<80;i++){
                            if(sw.controller && await (await fetch('/worker/version')).text()===value) return;
                            await new Promise(resolve=>setTimeout(resolve,60));
                        }
                        throw Error('controller version '+value);
                    };
                    const registration=await sw.register('/worker/sw.js',{scope:'/worker/',updateViaCache:'none'});
                    try{
                        await waitForVersion('1');
                        await fetch('/worker/next');
                        await registration.update();
                        await waitForVersion('2');
                    } finally {await registration.unregister();}
                    return (await sw.getRegistration('/worker/'))?'still registered':'ok';
                })().catch(e=>String(e))
                """;
            var raw=await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",JsonSerializer.Serialize(
                new {expression,awaitPromise=true,returnByValue=true})).WaitAsync(TimeSpan.FromSeconds(16));
            var result=JsonSerializer.Deserialize<JsonElement>(raw).GetProperty("result");
            if(!result.TryGetProperty("value",out var answer) || answer.GetString()!="ok" || workerReads<2)
                throw new Exception($"Worker update {result} script reads={workerReads}");
            File.AppendAllText("compatibility.log","EDGE service worker v1 to v2 fetch and unregister OK"+Environment.NewLine);
        }

        internal async Task Verify(CoreWebView2 core)
        {
            string expression="""
                (async()=>{
                    const other=location.origin.replace('127.0.0.1','localhost');
                    const text=async path=>(await fetch(path)).text();
                    if(await text('/etag')!=='abcdefghijklmnop' || await text('/etag')!=='abcdefghijklmnop') return 'cache';
                    let interrupted=false;
                    try { await text('/partial') } catch(e) { interrupted=e instanceof TypeError }
                    if(!interrupted) return 'truncated response';
                    const tail=await fetch('/partial',{headers:{Range:'bytes=8-'}});
                    if(tail.status!==206 || await tail.text()!=='ijklmnop') return 'range';
                    if(await text(other+'/allow')!=='public') return 'allow';
                    let denied=false;
                    try { await text(other+'/deny') } catch(e) { denied=e instanceof TypeError }
                    if(!denied) return 'cors';
                    const thirdParty=async()=>await (await fetch(other+'/third-party',{credentials:'include'})).text();
                    if(await thirdParty()!=='absent') return 'unexpected prior cookie';
                    window.cookieObservation=await thirdParty();
                    await text('/cookie');
                    history.replaceState({},'', '/check-cookie');
                    const hidden=!document.cookie.includes('edgeHttp=');
                    await text('/check-cookie');
                    history.replaceState({},'', '/start');
                    return hidden?'ok':'HttpOnly';
                })()
                """;
            var raw=await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",JsonSerializer.Serialize(
                new {expression,awaitPromise=true,returnByValue=true})).WaitAsync(TimeSpan.FromSeconds(12));
            var js=JsonSerializer.Deserialize<JsonElement>(raw).GetProperty("result");
            if(!js.TryGetProperty("value",out var answer) || answer.GetString()!="ok" ||
                crossCookie!=2 || validated!=1 || denied!=1 || ranged!=1 || cookie!=1)
                throw new Exception($"HTTP fixture {js} revalidated={validated} denied={denied} ranged={ranged} cookie={cookie}");
            string observation=await core.ExecuteScriptAsync("window.cookieObservation");
            File.AppendAllText("compatibility.log","EDGE cross-site credentialed fetch localhost Strict absent, None Secure "+observation+Environment.NewLine);
            File.AppendAllText("compatibility.log","EDGE ETag 304, interrupted body, explicit Range 206, CORS allow/deny, HttpOnly OK"+Environment.NewLine);
        }
    }
}
#endif
