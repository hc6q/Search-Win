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
        async Task WaitVideo(Func<bool> ready)
        {
            using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (!ready()) await Task.Delay(40,limit.Token);
        }
        async Task EnterVideo()
        {
            await Evaluate("document.getElementById('local-video').requestFullscreen()");
            await WaitVideo(()=>full && fullscreenDocument==core && core.ContainsFullScreenElement);
        }
        void EscapeVideo()
        {
            if (!Command(Keys.Escape,out var escape)) throw new Exception("Esc not handled in fullscreen video");
            escape();
        }
        await EnterVideo();
        EscapeVideo();
        await WaitVideo(()=>!full && !core.ContainsFullScreenElement && original==(Bounds,WindowState,view.Bounds));
        if (Command(Keys.Escape,out _)) throw new Exception("Esc captured outside video");
        FullScreen();
        await EnterVideo();
        EscapeVideo();
        await WaitVideo(()=>!core.ContainsFullScreenElement);
        if (!full || fullscreenDocument!=null) throw new Exception("Esc cancelled browser F11");
        FullScreen();
        await WaitVideo(()=>original==(Bounds,WindowState,view.Bounds));
        // Exercise Windows keyboard routing with the player focused, without
        // calling the command handler or dispatching a synthetic DOM event.
        async Task SendEscape()
        {
            Activate();
            view.Focus();
            await WaitVideo(()=>Form.ActiveForm==this && view.ContainsFocus);
            SendKeys.SendWait("{ESC}");
            await WaitVideo(()=>!core.ContainsFullScreenElement && fullscreenDocument==null);
        }
        await EnterVideo();
        await SendEscape();
        await WaitVideo(()=>!full && original==(Bounds,WindowState,view.Bounds));
        FullScreen();
        await EnterVideo();
        await SendEscape();
        if (!full) throw new Exception("Keyboard Esc cancelled browser F11");
        FullScreen();
        await WaitVideo(()=>original==(Bounds,WindowState,view.Bounds));
        File.AppendAllText("compatibility.log","Windows keyboard Esc exited focused player and preserved nested F11 OK"+Environment.NewLine);
        var videoTab=current;
        await EnterVideo();
        Settings();
        var settings=current;
        await WaitVideo(()=>!full && !core.ContainsFullScreenElement);
        if (settings==videoTab || own==null) throw new Exception("Failed to switch from video to settings");
        ClosePage(settings,false);
        SelectPage(videoTab);
        await WaitVideo(()=>view.Visible && original==(Bounds,WindowState,view.Bounds));
        if (full || core.ContainsFullScreenElement || web!=core) throw new Exception("Fullscreen leaked on return");
        File.AppendAllText("compatibility.log","Video Esc command, nested F11 and tab switch restored bounds OK"+Environment.NewLine);
        await Evaluate("""
            (()=>{const v=document.getElementById('local-video');
            v.srcObject.getTracks().forEach(t=>t.stop());v.remove()})()
            """);
        File.AppendAllText("compatibility.log",$"Video fullscreen DOM entry and exit twice restored window and view OK, screens={Screen.AllScreens.Length}, dpi={DeviceDpi}"+Environment.NewLine);
    }
}
#endif
