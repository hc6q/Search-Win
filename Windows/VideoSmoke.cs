#if SMOKE
using System.Text.Json;
namespace Search;

partial class Browser
{
    // Drive the DOM fullscreen event path with locally generated, silent video.
    async Task VerifyVideoFullscreen()
    {
        var core=web!;
        var view=active!.View;
        var original=(Bounds,WindowState,view.Bounds);
        async Task Evaluate(string expression)
        {
            string raw=await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",
                JsonSerializer.Serialize(new {expression,userGesture=true,awaitPromise=true,returnByValue=true}))
                .WaitAsync(TimeSpan.FromSeconds(8));
            using var doc=JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("exceptionDetails",out var error))
                throw new Exception("Fullscreen video script failed "+error.GetRawText());
        }
        await Evaluate("""
            (async()=>{
                const canvas=document.createElement('canvas');
                const context=canvas.getContext('2d');
                const v=document.createElement('video');
                v.id='local-video';
                v.muted=true;
                document.body.append(v);
                v.srcObject=canvas.captureStream(10);
                context.fillStyle='#326ebf';
                context.fillRect(0,0,canvas.width,canvas.height);
                await v.play();
            })()
            """);
        for (int i=0;i<2;i++)
        {
            await Evaluate("document.getElementById('local-video').requestFullscreen()");
            await Task.Delay(200);
            if (!core.ContainsFullScreenElement || !full || WindowState!=FormWindowState.Maximized)
                throw new Exception("Video did not enter fullscreen");
            await Evaluate("document.exitFullscreen()");
            await Task.Delay(200);
            if (core.ContainsFullScreenElement || full || original!=(Bounds,WindowState,view.Bounds) || !view.Visible)
                throw new Exception($"Video exit changed geometry {original} to {(Bounds,WindowState,view.Bounds)}");
        }
        await Evaluate("""
            (()=>{const v=document.getElementById('local-video');
            v.srcObject.getTracks().forEach(t=>t.stop());v.remove()})()
            """);
        File.AppendAllText("compatibility.log",$"Video fullscreen DOM entry and exit twice restored window and view OK, screens={Screen.AllScreens.Length}, dpi={DeviceDpi}"+Environment.NewLine);
    }
}
#endif
