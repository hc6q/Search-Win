using System.Text.Json;
namespace Search;

partial class Browser
{
    async Task<string> HeapSize(Page page)
    {
        if (!data.MemoryHint || page.Private) return "";
        if (!live.TryGetValue(page, out var view)) return "Not loaded";
        if (view.Suspended) return "Sleeping";
        if (view.Core is not { } core || view.Loading) return "";
        try
        {
            using var json = JsonDocument.Parse(await core.CallDevToolsProtocolMethodAsync("Runtime.getHeapUsage", "{}"));
            return "JavaScript heap · " + (json.RootElement.GetProperty("usedSize").GetDouble() / 1048576).ToString("0.0") + " MB";
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or System.Runtime.InteropServices.COMException or JsonException or KeyNotFoundException) { return ""; }
    }

    async void Media(string command)
    {
        if (web is not { } core) return;
        string js = """
            (async (mode,smooth)=>{
              const all=[...document.querySelectorAll('video,audio')];
              const player=all.find(v=>!v.paused&&!v.ended)||all[0];
              if(!player)return false;
              if(mode==='toggle'){
                if(player.paused)await player.play();else player.pause();
              }else if(mode==='mute')player.muted=!player.muted;
              else if(mode==='back'||mode==='forward')player.currentTime=Math.max(0,player.currentTime+(mode==='back'?-10:10));
              else {
                const target=Number(mode), start=player.playbackRate;
                const key=Symbol.for("Search.rateFrame");
                cancelAnimationFrame(player[key]);
                if(!smooth || player.paused || document.hidden) player.playbackRate=target;
                else {
                  const began=performance.now();
                  let last=start;
                  function step(now) {
                    if(player.playbackRate!==last || !player.isConnected)return;
                    const t=Math.max(0,Math.min(1,(now-began)/140));
                    player.playbackRate=t===1?target:start+(target-start)*t*t*(3-2*t);
                    last=player.playbackRate;
                    if(t<1)player[key]=requestAnimationFrame(step);
                    else delete player[key];
                  }
                  player[key]=requestAnimationFrame(step);
                }
              }
              return true;
            })
            """;
        try
        {
            var result = await core.ExecuteScriptAsync(js + "(" + JsonSerializer.Serialize(command) + "," + JsonSerializer.Serialize(data.SmoothSpeed) + ")");
            if (result != "true") System.Media.SystemSounds.Beep.Play();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException) { }
    }
    void PictureOption(ToolStrip menu)
    {
        var page=current;
        var rules=Rules(page);
        Entry(menu,page.Private ? "Disable Picture in Picture Here · This Private Tab" : "Disable Picture in Picture on This Site",
            () => {
                if (current!=page || web==null || Rules(page)!=rules) return;
                rules.DisablePiP=!rules.DisablePiP;
                RefreshVideoRules(page);
            },check:rules.DisablePiP);
    }
    void RefreshVideoRules(Page? page=null)
    {
        if (page?.Private!=true) Program.Dirty=true;
        foreach(var b in Program.Open.ToArray())
            foreach(var (tab,liveTab) in b.live.ToArray())
            {
                if(page!=null && page!=tab && (page.Private || tab.Private || page.Profile!=tab.Profile)) continue;
                if(liveTab.Core is not {} core) continue;
                _=b.InstallStyles(tab,core);
                if(Address.Web(tab.Url))
                    _=core.ExecuteScriptAsync(Resource("video.js")+"("+JsonSerializer.Serialize((tab.Private?liveTab.Temporary:data.Profiles[tab.Profile]).Sites.GetValueOrDefault(tab.Host)?.DisablePiP==true)+","+JsonSerializer.Serialize(data.FloatOnScroll)+");");
            }
    }
    void MediaMenu(ToolStrip parent)
    {
        var media = Branch(parent, "Media", web != null);
        Entry(media, "Play or Pause", () => Media("toggle"));
        Entry(media, "Mute or Unmute", () => Media("mute"));
        Entry(media, "Back 10 Seconds", () => Media("back"));
        Entry(media, "Forward 10 Seconds", () => Media("forward"));
        var speed = Branch(media, "Playback Speed");
        foreach (string rate in new[] { "0.5", "0.75", "1", "1.25", "1.5", "1.75", "2" }) Entry(speed, rate + "×", () => Media(rate));
        CommandItem(media, "Picture in Picture", "Vídeo flutuante", web != null && !Rules(current).DisablePiP);
        if (web!=null && current.Host!="") PictureOption(media);
    }
}

partial class TabStrip
{
    public Func<Page, Task<string>>? Details;
    int hintVersion;
    async void Hint(Page page, string title, int version)
    {
        await Task.Delay(360);
        if (IsDisposed || version != hintVersion || hover != page || Details == null) return;
        var extra = await Details(page);
        if (!IsDisposed && version == hintVersion && hover == page && extra != "") tooltip.SetToolTip(this, title + "\n" + extra);
    }
}
