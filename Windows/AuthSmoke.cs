#if SMOKE
using Microsoft.Web.WebView2.Core;
using System.Text.Json;

namespace Search;

partial class Browser
{
    // Disposable test context only. Never touch a physical authenticator.
    static async Task CheckWebAuthn(CoreWebView2 core)
    {
        if (new Uri(core.Source).GetLeftPart(UriPartial.Authority)!="https://fixture.test")
            throw new Exception("Expected isolated HTTPS fixture");
        File.AppendAllText("compatibility.log","Windows platform authenticator available: "+
            (PlatformAuthenticator()?.ToString() ?? "unknown")+Environment.NewLine);
        async Task<JsonElement> Call(string method, object args)
        {
            var raw = await core.CallDevToolsProtocolMethodAsync(method,JsonSerializer.Serialize(args)).WaitAsync(TimeSpan.FromSeconds(12));
            return JsonSerializer.Deserialize<JsonElement>(raw);
        }
        await Call("WebAuthn.enable",new { });
        try
        {
            foreach (var transport in new[]{"internal","usb"})
            {
                var device = await Call("WebAuthn.addVirtualAuthenticator",new {
                    options=new { protocol="ctap2", transport, hasResidentKey=true,
                        hasUserVerification=true, isUserVerified=true, automaticPresenceSimulation=true }
                });
                var authenticatorId=device.GetProperty("authenticatorId").GetString();
                try
                {
                    var result=await Call("Runtime.evaluate",new { awaitPromise=true, returnByValue=true,
                        userGesture=true, expression=$$"""
                        (async()=>{
                            if (location.origin!=='https://fixture.test' || !isSecureContext) return 'origin';
                            const bytes=()=>crypto.getRandomValues(new Uint8Array(32));
                            const attachment='{{(transport=="usb" ? "cross-platform" : "platform")}}';
                            try {
                                const credential=await navigator.credentials.create({publicKey:{
                                    rp:{id:'fixture.test',name:'Search test'},challenge:bytes(),
                                    user:{id:bytes(),name:'test',displayName:'Test'},
                                    pubKeyCredParams:[{type:'public-key',alg:-7}],timeout:6000,
                                    authenticatorSelection:{authenticatorAttachment:attachment,
                                        userVerification:'required',residentKey:'required'}
                                } });
                                const assertion=await navigator.credentials.get({publicKey:{
                                    rpId:'fixture.test',challenge:bytes(),userVerification:'required',
                                    allowCredentials:[{id:credential.rawId,type:'public-key'}],timeout:6000
                                } });
                                return assertion.id===credential.id && assertion.response.signature.byteLength>0 ? 'ok' : 'mismatch';
                            } catch(error) {return error.name;}
                        })()
                        """ });
                    var status=result.GetProperty("result").GetProperty("value").GetString();
                    if (status!="ok") throw new Exception("Virtual WebAuthn "+transport+" failed: "+status);
                    File.AppendAllText("compatibility.log","WebAuthn virtual "+transport+" registration and assertion OK"+Environment.NewLine);
                }
                finally { await Call("WebAuthn.removeVirtualAuthenticator",new {authenticatorId}); }
            }
        }
        finally { await Call("WebAuthn.disable",new { }); }
    }

    static async Task CheckExtensionFrame(CoreWebView2 core,string id)
    {
        var result=await ExtensionValue(core,id,"""
            const frame=document.createElement('iframe');
            frame.srcdoc='<input id="child">';
            const loaded=new Promise(resolve=>frame.onload=resolve);
            document.body.appendChild(frame);
            await loaded;
            const input=frame.contentDocument.getElementById('child');
            input.focus();
            const focused=document.activeElement===frame && frame.contentDocument.activeElement===input;
            frame.remove();
            document.getElementById('draft').focus();
            const hello=await PublicKeyCredential.isUserVerifyingPlatformAuthenticatorAvailable();
            const voices=await new Promise(resolve=>{
                const limit=setTimeout(()=>resolve(-1),2500);
                chrome.tts.getVoices(list=>{clearTimeout(limit);resolve(chrome.runtime.lastError ? -1 : list.length);});
            });
            const speech=voices<=0 ? 'no voices' : await new Promise(resolve=>{
                const limit=setTimeout(()=>{resolve('timeout');chrome.tts.stop();},3500);
                const finish=status=>{clearTimeout(limit);resolve(status);};
                chrome.tts.speak('Search',{onEvent:event=>{
                    if (['end','error','interrupted','cancelled'].includes(event.type)) finish(event.type);
                }},()=>{if(chrome.runtime.lastError) finish('unavailable');});
            });
            return {focused,hello,voices,speech};
            """);
        if (!result.GetProperty("focused").GetBoolean()) throw new Exception("Extension iframe focus failed");
        File.AppendAllText("compatibility.log","Extension capabilities "+result.GetRawText()+Environment.NewLine);
    }
}
#endif
