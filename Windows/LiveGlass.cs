using Microsoft.Web.WebView2.Core;
using System.Text.Json;
namespace Search;

partial class Browser
{
    // Chromium emits a small image when the compositor presents a new frame.
    // Backpressure is intentional: at most one image is decoded at a time.
    readonly System.Windows.Forms.Timer glassClock = new() { Interval = 250 };
    CoreWebView2DevToolsProtocolEventReceiver? frames;
    Live? streaming;
    long generation, lastFrameAt;
    readonly SemaphoreSlim decodeSlot = new(1, 1);
    int appliedFrames;
    bool switching;
    void InstallLiveGlass()
    {
        glassClock.Tick += (_, _) => SyncStream();
        Shown += (_, _) => { glassClock.Start(); SyncStream(); };
        Activated += (_, _) => SyncStream();
        Deactivate += (_, _) => SyncStream();
        FormClosed += (_, _) => { glassClock.Dispose(); DetachStream(); };
    }
    bool Eligible(Live l) => !IsDisposed && !Disposing && Visible && !full && WindowState != FormWindowState.Minimized &&
        (ActiveForm == this || ContainsFocus) && Frost && current != null && !current.Private && !current.Draft && active == l &&
        l.View.Visible && !l.Loading && !l.Suspended && Address.Web(current.Url) &&
        l.Core is { } core && Address.Web(core.Source) && (chrome.Visible || toolbar.Visible || address.Visible);
    void DetachStream()
    {
        generation++;
        if (frames != null) frames.DevToolsProtocolEventReceived -= GlassFrame;
        frames = null; streaming = null;
    }
    async void SyncStream()
    {
        if (switching || IsDisposed || Disposing || current == null) return;
        var target = active is { } candidate && Eligible(candidate) ? candidate : null;
        if (streaming == target)
        {
            if (target != null && frames == null && Environment.TickCount64 - lastFrameAt > 1200)
            {
                lastFrameAt = Environment.TickCount64;
                SampleGlass(target, true);
            }
            return;
        }
        switching = true;
        try
        {
            var old = streaming?.Core;
            DetachStream();
            if (old != null) await old.CallDevToolsProtocolMethodAsync("Page.stopScreencast", "{}");
            if (target == null || !Eligible(target) || target.Core is not { } core) return;
            streaming = target; lastFrameAt = 0;
            frames = core.GetDevToolsProtocolEventReceiver("Page.screencastFrame");
            frames.DevToolsProtocolEventReceived += GlassFrame;
            await core.CallDevToolsProtocolMethodAsync("Page.startScreencast", """{"format":"jpeg","quality":72,"maxWidth":144,"maxHeight":108,"everyNthFrame":1}""");
        }
        catch (Exception ex) when (StreamUnavailable(ex))
        {
            // If the runtime lacks compositor events, keep the periodic preview.
            if (streaming != null && frames != null) { frames.DevToolsProtocolEventReceived -= GlassFrame; frames = null; }
        }
        finally { switching = false; }
    }
    static bool StreamUnavailable(Exception ex) => ex is InvalidOperationException or NotSupportedException or ArgumentException or System.Runtime.InteropServices.COMException or JsonException or FormatException or KeyNotFoundException;
    async void GlassFrame(object? sender, CoreWebView2DevToolsProtocolEventReceivedEventArgs e)
    {
        var l = streaming;
        if (l?.Core is not { } core || !ReferenceEquals(frames, sender)) return;
        long token = generation;
        int nav = l.Navigation; int? ack = null;
        try
        {
            using var message = JsonDocument.Parse(e.ParameterObjectAsJson);
            ack = message.RootElement.GetProperty("sessionId").GetInt32();
            if (Eligible(l))
            {
                lastFrameAt = Environment.TickCount64;
                byte[] jpeg = message.RootElement.GetProperty("data").GetBytesFromBase64();
                await decodeSlot.WaitAsync();
                try
                {
                    if (token == generation && l.Navigation == nav && Eligible(l))
                    {
                        var next = await Task.Run(() => Glass.Reduce(jpeg));
                        if (token == generation && l.Navigation == nav && Eligible(l)) { appliedFrames++; ApplyPalette(l, next); }
                    }
                }
                finally { decodeSlot.Release(); }
            }
        }
        catch (Exception ex) when (StreamUnavailable(ex)) { }
        finally
        {
            if (ack.HasValue) await Acknowledge();
        }
        async Task Acknowledge()
        {
            try
            {
                await Task.Delay(100);
                if (token == generation && l.Core == core)
                    await core.CallDevToolsProtocolMethodAsync("Page.screencastFrameAck", JsonSerializer.Serialize(new { sessionId = ack }));
            }
            catch (Exception ex) when (StreamUnavailable(ex)) { }
        }
    }
    void ApplyPalette(Live l, Color[] next)
    {
        l.LastSample = Environment.TickCount64;
        if (l.Palette is { } prev)
        {
            int change = 0;
            for (int i = 0; i < next.Length; i++)
            {
                var a = prev[i]; var b = next[i];
                change += Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
                if (change > next.Length * 3) break;
            }
            if (change <= next.Length * 3) return;
        }
        l.Palette = next;
        UpdateGlass();
    }
}
