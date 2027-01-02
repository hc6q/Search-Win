#if LAB
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
namespace Search;
partial class Browser
{
    public async Task Lab(string suite)
    {
        WindowState = FormWindowState.Maximized;
        void Log(string msg) => File.AppendAllText("metrics.txt",msg+"\n");
        async Task<string> JS(string exp) => JsonSerializer.Deserialize<string>(await web!.ExecuteScriptAsync("(()=>{try{return String("+exp+")}catch{return ''}})()").WaitAsync(TimeSpan.FromSeconds(12))) ?? "";
        async Task<bool> Visit(string url)
        {
            Go(url);
            for(int i=0;i<200 && web==null;i++) await Task.Delay(100);
            if (web==null) return false;
            await Task.Delay(900);
            for(int i=0;i<120 && (active!.Loading || web.Source=="about:blank");i++) await Task.Delay(200);
            return await JS("location.protocol.startsWith('http') && document.readyState!=='loading'")=="true";
        }
        async Task Probe(string label,string url,string exp,int delay=2200)
        {
            try
            {
                if(!await Visit(url)){ Log(label+" unavailable");return; }
                await Task.Delay(delay);
                var value=await JS(exp); Log(label+" "+value.Replace("\n"," ").Replace("\r"," ")[..Math.Min(170,value.Length)]);
            }
            catch(Exception ex){Log(label+" "+ex.GetType().Name);}
        }
        try
        {
            Log("WebView2 "+(await Program.Engine.Value).BrowserVersionString+" CPU threads "+Environment.ProcessorCount);
            if (suite=="streams")
            {
                var blank=Path.Combine(Program.Root,"start.html");
                File.WriteAllText(blank,"<title>Start</title>");
                New(new Uri(blank).AbsoluteUri);
                for(int i=0;i<200 && (web==null || active!.Loading || web.DocumentTitle!="Start");i++) await Task.Delay(100);
                web!.SetVirtualHostNameToFolderMapping("streams.test",Path.GetFullPath("Windows/tests/streams"),CoreWebView2HostResourceAccessKind.DenyCors);
                bool passed=true;
                foreach(var format in new[]{"dash","hls"})
                {
                    if (!await Visit("https://streams.test/index.html?"+format)) throw new Exception("Missing media fixture");
                    await Task.Delay(7000);
                    var report=await JS("""
                        JSON.stringify({time:video.currentTime,frames:video.getVideoPlaybackQuality().totalVideoFrames,
                            width:video.videoWidth,ended:video.ended,error:video.error?.code})
                        """);
                    Log(format+" "+report);
                    passed &= await JS("video.currentTime>4 && video.videoWidth===160 && video.getVideoPlaybackQuality().totalVideoFrames>30 && !video.error")=="true";
                }
                if(!passed)throw new Exception("Media playback incomplete");
                return;
            }
            if (suite=="endurance")
            {
                var start=System.Diagnostics.Stopwatch.StartNew();
                data.SleepMinutes=2;
                var pages = new List<Page>();
                foreach (string url in new[]{"https://example.org/","https://developer.mozilla.org/en-US/","https://en.wikipedia.org/wiki/Web_browser"})
                {
                    New();
                    if(!await Visit(url)) throw new Exception("Site failed "+url);
                    pages.Add(current);
                    Log("Loaded "+new Uri(web!.Source).Host);
                }
                Program.Window();
                var second=Program.Open.Last();
                var local=Path.Combine(Program.Root,"playback.html");
                File.WriteAllText(local,"""
                    <video muted autoplay></video><script>
                    const c=document.createElement('canvas'), ctx=c.getContext('2d');
                    const video=document.querySelector('video');
                    video.srcObject=c.captureStream(8);
                    setInterval(()=>{ctx.fillStyle=Date.now()%1000<500?'blue':'red';ctx.fillRect(0,0,300,150)},125);
                    </script>
                    """);
                second.New(new Uri(local).AbsoluteUri);
                await Task.Delay(5000);
                double previous=0;
                for(int sample=1;sample<=24;sample++)
                {
                    await Task.Delay(TimeSpan.FromMinutes(5));
                    var playback=JsonSerializer.Deserialize<double>(await second.web!.ExecuteScriptAsync("document.querySelector('video').currentTime"));
                    int sleeping=pages.Count(p=>live[p].Suspended);
                    Log($"Sample {sample} elapsed {start.Elapsed.TotalMinutes:F1} min memory {MemoryMiB()} MiB sleeping {sleeping} media {playback:F1} s");
                    if(playback<=previous || Program.Open.Count!=2 || sleeping!=2) throw new Exception("Session interrupted");
                    previous=playback;
                    SelectPage(pages[sample%3]);
                    if(await JS("document.readyState")!="complete") throw new Exception("Resume failed");
                }
                Log("Endurance OK");
                return;
            }
            if (suite=="session")
            {
                sleep.Stop();
                Log("Input languages "+string.Join(",",InputLanguage.InstalledInputLanguages
                    .Cast<InputLanguage>().Select(lang=>lang.Culture.Name)));
                var engine=await Program.Engine.Value;
                Dictionary<(int,DateTime),TimeSpan> CpuSnapshot()
                {
                    var times=new Dictionary<(int,DateTime),TimeSpan>();
                    foreach(var id in engine.GetProcessInfos().Select(p=>p.ProcessId).Append(Environment.ProcessId).Distinct())
                    {
                        try
                        {
                            using var process=System.Diagnostics.Process.GetProcessById(id);
                            times[(id,process.StartTime)]=process.TotalProcessorTime;
                        }
                        catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
                        { Log("Unavailable process "+e.GetType().Name); }
                    }
                    return times;
                }
                async Task Measure(int pass,string phase)
                {
                    var start=CpuSnapshot();
                    var elapsed=System.Diagnostics.Stopwatch.StartNew();
                    await Task.Delay(30000);
                    var end=CpuSnapshot();
                    elapsed.Stop();
                    var stable=start.Keys.Intersect(end.Keys).ToArray();
                    if(!stable.Any(k=>k.Item1==Environment.ProcessId) || stable.Length<2)
                        throw new Exception("Insufficient CPU samples");
                    var cpu=stable.Sum(k=>(end[k]-start[k]).TotalSeconds);
                    var percent=100*cpu/elapsed.Elapsed.TotalSeconds/Environment.ProcessorCount;
                    Log($"Round {pass} {phase} MiB {MemoryMiB()} CPU {percent:F3}% CPU-seconds {cpu:F3} wall {elapsed.Elapsed.TotalSeconds:F2} matched {stable.Length}/{start.Count}/{end.Count}");
                }
                var tabs = new List<Page>();
                var file = Path.Combine(Program.Root, "session.html");
                File.WriteAllText(file, "<input id='draft'><script>window.buf=new Uint8Array(16*1024*1024).fill(7);window.ticks=0;setInterval(()=>{buf[1]=++ticks},200)</script>");
                for (int i=0; i<10; i++)
                {
                    New(new Uri(file).AbsoluteUri+"?tab="+i);
                    tabs.Add(current);
                    for (int j=0;j<200 && (web==null || await JS("!!document.querySelector('#draft')")!="true");j++) await Task.Delay(50);
                    if (await JS($"document.querySelector('#draft').value='draft{i}'")!=$"draft{i}") throw new Exception("fixture");
                }
                await Task.Delay(2000);
                data.SleepMinutes=0;
                data.RamMiB=1000;
                int checks=0;
                await SleepEligible(()=>++checks==1 ? 1100 : 900);
                if (checks!=2 || !live[tabs[0]].Suspended || live.Values.Count(l=>l.Suspended)!=1) throw new Exception("pressure order");
                Log("Pressure stopped after oldest tab");
                SelectPage(tabs[0]);
                SelectPage(tabs[^1]);
                data.RamMiB=1;
                for (int pass=1;pass<=3;pass++)
                {
                    await Task.Delay(5000);
                    await Measure(pass,"awake");
                    await SleepEligible(MemoryMiB);
                    if (live.Values.Count(l=>l.Suspended)!=9 || active!.Suspended) throw new Exception("sleep");
                    var ticks=await JS("ticks");
                    await Measure(pass,"sleeping");
                    if(int.Parse(await JS("ticks"))<=int.Parse(ticks) || live.Values.Count(l=>l.Suspended)!=9)
                        throw new Exception("Foreground timer or suspension interrupted");
                    var clock=System.Diagnostics.Stopwatch.StartNew();
                    for (int i=0;i<tabs.Count;i++)
                    {
                        SelectPage(tabs[i]);
                        if (active!.Suspended || await JS("document.querySelector('#draft').value+':'+buf[0]")!=$"draft{i}:7")
                            throw new Exception("lost draft");
                    }
                    Log($"Round {pass} 10 drafts verified in {clock.ElapsedMilliseconds} ms");
                }
                // Keep the original drafts open while renderer processes come and go.
                var animation=Path.Combine(Program.Root,"active.html");
                File.WriteAllText(animation,"""
                    <canvas width="640" height="360"></canvas><script>
                    const ctx=document.querySelector('canvas').getContext('2d');
                    window.framesDrawn=0;
                    function paint() {
                        ctx.clearRect(0,0,640,360);
                        for(let i=0;i<120;i++) {
                            ctx.fillStyle='hsl('+((i+framesDrawn)%360)+' 65% 50%)';
                            ctx.fillRect((i*19+framesDrawn)%640,(i*37)%360,18,18);
                        }
                        framesDrawn++;
                        requestAnimationFrame(paint);
                    }
                    paint();
                    </script>
                    """);
                data.RamMiB=0;
                var previousCpu=CpuSnapshot();
                var activity=System.Diagnostics.Stopwatch.StartNew();
                double seconds=0;
                int appeared=0,disappeared=0,peak=0;
                void SampleActivity()
                {
                    var sample=CpuSnapshot();
                    if(!sample.Keys.Any(k=>k.Item1==Environment.ProcessId) || sample.Count<2)
                        throw new Exception("Missing active processes");
                    foreach(var pair in sample)
                        if(previousCpu.TryGetValue(pair.Key,out var baseline))
                            seconds+=(pair.Value-baseline).TotalSeconds;
                        else appeared++;
                    disappeared+=previousCpu.Keys.Except(sample.Keys).Count();
                    previousCpu=sample;
                    peak=Math.Max(peak,sample.Count);
                }
                for(int cycle=1;cycle<=6;cycle++)
                {
                    New(new Uri(animation).AbsoluteUri+"?cycle="+cycle);
                    var temp=current;
                    for(int j=0;j<100 && (web==null || await JS("window.framesDrawn>0")!="true");j++)
                        await Task.Delay(100);
                    if(web==null || !int.TryParse(await JS("window.framesDrawn"),out int before))
                        throw new Exception("Animation unavailable");
                    SampleActivity();
                    for(int step=0;step<15;step++)
                    {
                        await Task.Delay(2000);
                        SampleActivity();
                    }
                    int drawn=int.Parse(await JS("window.framesDrawn"))-before;
                    if(drawn<=0 || current!=temp) throw new Exception("Animation stalled");
                    long loaded=MemoryMiB();
                    ClosePage(temp,false);
                    SelectPage(tabs[cycle%tabs.Count]);
                    await Task.Delay(1000);
                    SampleActivity();
                    Log($"Active cycle {cycle} frames {drawn} loaded MiB {loaded} after close MiB {MemoryMiB()} CPU-seconds cumulative {seconds:F3} appeared {appeared} disappeared {disappeared}");
                }
                activity.Stop();
                for(int i=0;i<tabs.Count;i++)
                {
                    SelectPage(tabs[i]);
                    if(await JS("document.querySelector('#draft').value+':'+buf[0]")!=$"draft{i}:7")
                        throw new Exception("Lost draft after tab churn");
                }
                Log($"Active total wall {activity.Elapsed.TotalSeconds:F2} CPU {100*seconds/activity.Elapsed.TotalSeconds/Environment.ProcessorCount:F3}% peak processes {peak} 10 drafts OK");
                Log("Session OK");
                return;
            }
            if (suite=="privacy")
            {
                foreach (bool enabled in new[]{false,true})
                {
                    data.LimitFontEnumeration=data.LimitFingerprinting=data.StrictTracking=enabled;
                    if (web!=null) { Configure(current,web); await InstallStyles(current,web); }
                    Log("Protection "+enabled);
                    foreach (string page in new[]{"canvas","webgl","fonts"})
                        await Probe("BrowserLeaks/"+page,"https://browserleaks.com/"+page,"""
                            (()=>{
                                const has=id=>/[0-9a-f]{16}/i.test(document.getElementById(id)?.textContent||'');
                                const c=document.createElement('canvas');
                                const gl=document.createElement('canvas').getContext('webgl2');
                                let read=false;
                                try { read=c.toDataURL().length>0; } catch {}
                                return JSON.stringify({site:document.title.includes('BrowserLeaks'),canvas:has('canvas-hash'),
                                    gl:has('gl-report-hash'),image:has('gl-image-hash'),font:has('fonts-metrics-hash'),glyph:has('fonts-glyphs-hash'),read,debug:!!gl?.getExtension('WEBGL_debug_renderer_info')});
                            })()
                            """,5500);
                    Log("Level "+web?.Profile.PreferredTrackingPreventionLevel);
                    await JS("""
                        (()=>{
                            const c=document.createElement('canvas'),ctx=c.getContext('2d');
                            const v=document.createElement('video');
                            document.body.append(v);
                            v.muted=true;
                            v.srcObject=c.captureStream(24);
                            let frames=0;
                            const tick=setInterval(()=>{
                                ctx.fillStyle=frames%2?'blue':'black';
                                ctx.fillRect(0,0,c.width,c.height);
                                if(++frames>70)clearInterval(tick);
                            },45);
                            v.play().catch(()=>{});
                            window.labVideo=v;
                            return true;
                        })()
                        """);
                    await Task.Delay(2500);
                    Log("MediaStream advanced "+await JS("window.labVideo?.currentTime>0.2 && window.labVideo?.readyState>=2"));
                }
                return;
            }
            if(suite=="media")
            {
                foreach (var format in new[]{"dash","hls"})
                {
                    if(!await Visit("https://bitmovin.com/demos/stream-test/")){Log(format+" unavailable");continue;}
                    await Task.Delay(5000);
                    Log(format+" "+await JS($$"""
                        (()=>{
                          const opt=document.querySelector('input[name="stream-format"][value="{{format}}"]');
                          if(!opt) return 'format missing';
                          opt.click();
                          const input=document.querySelector('#manifest-input');
                          if(typeof source==='object' && source.{{format}}) input.value=source.{{format}};
                          const btn=document.querySelector('#manifest-load');
                          btn.scrollIntoView({block:'center'});
                          btn.click();
                          return JSON.stringify({player:typeof window.player,load:typeof window.player?.load,
                              sdk:typeof window.bitmovin,format:input.value.endsWith('{{(format=="dash"?".mpd":".m3u8")}}')});
                        })()
                        """));
                    for(int i=0;i<4;i++){
                        await Task.Delay(5000);
                        Log(format+" "+await JS("""
                            (()=>{
                              const v=document.querySelector('#player video');
                              if(v && v.paused){v.muted=true;v.play().catch(()=>{});}
                              return JSON.stringify({video:!!v,advanced:v?.currentTime>1,ready:v?.readyState,error:v?.error?.code,
                                  source:!!document.querySelector('#player source'),playerErrors:document.querySelectorAll('[class*=ui-error]').length});
                            })()
                            """));
                    }
                }
                return;
            }
            if(suite!="checks")
            {
                var (path,button,result) = suite switch {
                    "jet"=>("JetStream2.2","#status a","#result-summary.done .score"),
                    "motion"=>("MotionMark1.3.1","#start-button","#results .score"),
                    _=>("Speedometer3.1",".start-tests-button","#result-number")};
                if(!await Visit("https://browserbench.org/"+path+"/")){Log("unavailable");return;}
                FullScreen();
                await Task.Delay(2200);
                Log(path+" "+await JS("innerWidth+'x'+innerHeight+' '+document.visibilityState"));
                // MotionMark samples 300 frames while the button is disabled.
                string ready = $"!!document.querySelector('{button}:not(:disabled)')";
                for(int i=0;i<120 && await JS(ready)!="true";i++) await Task.Delay(500);
                if(await JS(ready)!="true"){ Log("start unavailable"); return; }
                Log("start "+await JS($"(document.querySelector('{button}').click(),true)"));
                for(int i=0;i<200;i++){
                    await Task.Delay(3000);
                    var score=await JS($"document.querySelector('{result}')?.textContent.trim() || ''");
                    if(score.Any(char.IsDigit)){
                        Log("score "+string.Concat(score.Where(ch=>char.IsDigit(ch)||".±%, @".Contains(ch)).Take(48)));
                        Log("valid "+await JS("document.querySelector('#summary')?.classList.contains('valid') ?? true"));
                        return;
                    }
                }
                Log("timeout");
                return;
            }
            await Probe("hardware","https://onlinehardwaretester.com/browser-tester/","""JSON.stringify({gpu:!!navigator.gpu,gl2:!!document.createElement('canvas').getContext('webgl2'),usb:!!navigator.usb,codecs:!!window.VideoDecoder,wasm:!!window.WebAssembly})""");
            await JS("""(window.labGPU='pending',navigator.gpu?.requestAdapter().then(a=>window.labGPU=!!a).catch(()=>window.labGPU=false),true)""");
            await Task.Delay(2000);
            Log("WebGPU adapter "+await JS("window.labGPU"));
            await Probe("GPU adapter","https://onlinehardwaretester.com/gpu-tester/","typeof navigator.gpu");
            await JS("(window.labGPU='pending',navigator.gpu?.requestAdapter().then(a=>window.labGPU=!!a).catch(()=>window.labGPU=false),true)");
            await Task.Delay(5000);
            Log("WebGPU request "+await JS("window.labGPU"));
            await Probe("HTML5","https://html5test.co/","document.querySelector('#score').innerText.match(/[0-9]+/g)?.join('/')",6000);
            await Probe("Acid3","http://acid3.acidtests.org/","document.body.innerText.match(/[0-9]+\\s*\\/\\s*100/g)?.join(' ')",8000);
            if(web!.Source.Contains("acidtests.org/")){
                Log("Acid score "+await JS("document.getElementById('score').textContent.match(/^[0-9]+$/)?.[0]")+" failed "+await JS("window.log?.match(/Test [0-9]+ failed/g)?.join(',')"));
                using var shot=File.Create("acid.png");
                await web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,shot);
            }
            foreach(var path in new[]{"dom/nodes/Node-cloneNode.html","dom/nodes/Node-contains.html","url/url-constructor.any.html","html/webappapis/atob/base64.any.html"})
                await Probe(path,"https://wpt.live/"+path,"""JSON.stringify({pass:document.querySelectorAll('#results > tbody > tr.overall-pass').length,fail:document.querySelectorAll('#results > tbody > tr.overall-fail').length,total:document.querySelectorAll('#results > tbody > tr').length})""",3200);
            foreach(var host in new[]{"badssl.com","expired.badssl.com","wrong.host.badssl.com","self-signed.badssl.com","untrusted-root.badssl.com"}){
                var done=new TaskCompletionSource<string>();
                void End(object? s,CoreWebView2NavigationCompletedEventArgs e)=>done.TrySetResult(e.IsSuccess?"loaded":e.WebErrorStatus.ToString());
                web!.NavigationCompleted+=End;
                try{Go("https://"+host+"/"); Log(host+" "+await done.Task.WaitAsync(TimeSpan.FromSeconds(18)));}
                catch{Log(host+" timeout");}finally{web.NavigationCompleted-=End;}
            }
            await Probe("Basemark","https://web.basemark.com/","document.title.includes('GPUScore Web 4.0')?'GPUScore 4 redirect':'check version'");
            await Probe("Bitmovin","https://bitmovin.com/demos/drm","""JSON.stringify({MSE:!!window.MediaSource,EME:!!navigator.requestMediaKeySystemAccess,H264:MediaSource.isTypeSupported('video/mp4; codecs="avc1.42E01E"'),nativeHLS:!!document.createElement('video').canPlayType('application/vnd.apple.mpegurl')})""");
            await JS("""(window.labKeys={},['com.widevine.alpha','com.microsoft.playready'].forEach(k=>navigator.requestMediaKeySystemAccess(k,[{initDataTypes:['cenc'],videoCapabilities:[{contentType:'video/mp4; codecs="avc1.42E01E"'}]}]).then(()=>labKeys[k]=true,()=>labKeys[k]=false)),true)""");
            await Task.Delay(6000);
            Log("DRM "+await JS("JSON.stringify(window.labKeys)"));
            await JS("(document.querySelector('video').muted=true,document.querySelector('video').play().catch(()=>{}),true)");
            await Task.Delay(8000);
            Log("DRM demo "+await JS("JSON.stringify({ready:document.querySelector('video')?.readyState,advanced:document.querySelector('video')?.currentTime>1})"));
            if (await Visit("https://bitmovin.com/demos/stream-test/"))
            {
                await Task.Delay(3000);
                foreach(var format in new[]{"dash","hls"})
                {
                    await JS($$"""
                        (window.labPlay='pending',player.mute(),player.load({ "{{format}}":source.{{format}}}).then(()=>player.play()).then(()=>window.labPlay='started').catch(()=>window.labPlay='failed'),true)
                        """);
                    await Task.Delay(12500);
                    Log(format+" "+await JS("JSON.stringify({state:window.labPlay,ready:document.querySelector('video')?.readyState,advanced:document.querySelector('video')?.currentTime>1})"));
                }
            }
            foreach (var path in new[]{"webrtc","canvas","fonts","webgl","ip"})
                await Probe("BrowserLeaks/"+path,"https://browserleaks.com/"+path,"""
                (()=>{
                    const read = id=>document.getElementById(id)?.textContent.trim()||'';
                    const hash = id=>/[0-9a-f]{16}/i.test(read(id));
                    const ip = id=>/\d+\.\d+\.\d+\.\d+/.test(read(id));
                    return JSON.stringify({
                       '/webrtc':{localV4:ip('rtc-local'),publicV4:ip('rtc-public'),leak:read('rtc-leak').match(/no leak|leak detected|no leak detected/i)?.[0]},
                       '/ip':{address:ip('client-ipv4'),headers:!!read('headers')},
                       '/canvas':{hash:hash('canvas-hash')},
                       '/fonts':{metrics:hash('fonts-metrics-hash'),glyphs:hash('fonts-glyphs-hash')},
                       '/webgl':{hash:hash('gl-report-hash'),renderer:!!read('UNMASKED_RENDERER_WEBGL'),software:/SwiftShader|WARP|Basic Render/i.test(read('UNMASKED_RENDERER_WEBGL'))}
                    }[location.pathname])
                })()
                """,7000);
            if(await Visit("https://coveryourtracks.eff.org/")){
                await JS("(document.querySelector('#kcarterlink').click(),true)");
                await Task.Delay(42000);
                Log("EFF "+await JS("""JSON.stringify({result:/your results|our tests indicate|within our dataset/i.test(document.body.innerText),unique:/your browser fingerprint appears to be unique|has a unique fingerprint/i.test(document.body.innerText),protection:document.body.innerText.match(/(strong|partial|some|little|no) protection/i)?.[0]})"""));
            }else Log("EFF unavailable");
        }
        catch(Exception e){Log(e.GetType().Name); if(suite is "session" or "endurance" or "streams"){Log(e.Message);Environment.Exit(1);}}
    }
}
#endif
