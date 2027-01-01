#if SMOKE
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace Search;
partial class Browser
{
    sealed class HttpCases(string root)
    {
        int validated, denied, ranged, cookie;
        internal async Task<bool> Reply(Stream stream,string path,Dictionary<string,string> fields,CancellationToken token)
        {
            async Task Write(string status,string value,string extra="",int missing=0)
            {
                var header=$"HTTP/1.1 {status}\r\nConnection: close\r\nContent-Type: text/plain\r\n"+
                    $"Content-Length: {value.Length+missing}\r\n{extra}\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(header+value),token);
            }
            const string entity="abcdefghijklmnop";
            switch(path)
            {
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
                validated!=1 || denied!=1 || ranged!=1 || cookie!=1)
                throw new Exception($"HTTP fixture {js} revalidated={validated} denied={denied} ranged={ranged} cookie={cookie}");
            File.AppendAllText("compatibility.log","EDGE ETag 304, interrupted body, explicit Range 206, CORS allow/deny, HttpOnly OK"+Environment.NewLine);
        }
    }
}
#endif
