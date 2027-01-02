using Microsoft.Web.WebView2.Core;
using System.Text.Json;

namespace Search;

partial class Browser
{
    static Keys ExtensionChord(int number) => Keys.Control | Keys.Shift | (Keys.D0 + number);

    void ExtensionShortcuts(ToolStrip menu, Library owner, string id, bool enabled)
    {
        var assigned = owner.ExtensionShortcuts.GetValueOrDefault(id);
        var list = Branch(menu,assigned == 0 ? "Keyboard shortcut" : $"Shortcut · Ctrl+Shift+{assigned}");
        void Assign(int number)
        {
            if (owner != library || current.Private) return;
            if (number == 0) owner.ExtensionShortcuts.Remove(id);
            else
            {
                if (commands.ContainsKey(ExtensionChord(number)) ||
                    owner.ExtensionShortcuts.Any(p => p.Key != id && p.Value == number)) return;
                owner.ExtensionShortcuts[id] = number;
            }
            Program.Dirty = true;
        }
        Entry(list,"None",()=>Assign(0),check:assigned==0);
        Rule(list);
        foreach (int number in Enumerable.Range(1,9))
        {
            bool taken = commands.ContainsKey(ExtensionChord(number)) ||
                owner.ExtensionShortcuts.Any(p=>p.Key!=id && p.Value==number);
            Entry(list,$"Ctrl+Shift+{number}",()=>Assign(number),enabled:enabled && !taken,check:number==assigned);
        }
    }

    bool openingShortcut;
    async Task OpenShortcut(Page tab, string id)
    {
        if (openingShortcut || current!=tab || tab.Private) return;
        openingShortcut=true;
        try
        {
            var name = session.Profile;
            var profile = await ExtensionProfile(name);
            var installed = await profile.GetBrowserExtensionsAsync();
            if (current!=tab || !SameProfile(name)) return;
            var ext = installed.FirstOrDefault(e=>e.Id==id && e.IsEnabled);
            if (ext==null)
            {
                library.ExtensionShortcuts.Remove(id);
                Program.Dirty=true;
                return;
            }
            var pages = PagesFor(profile,id);
            if ((pages.Popup ?? pages.Side ?? pages.Options) is not {} page) return;
            var anchor = (Control?)pinKeys.FirstOrDefault(pin=>Equals(pin.Tag,id)) ?? keysBar[6];
            await ShowExtension(profile,ext,page,pages.Popup==null,anchor.Visible ? anchor : this,
                pages.Popup==null && pages.Side!=null);
        }
        finally { openingShortcut=false; }
    }

    // Ask only for metadata already visible to this extension. Match in the
    // host so the current URL is never sent to a panel without permission.
    static async Task<int?> ActionTab(CoreWebView2 core, string id, string? url)
    {
        if (url == null || !Address.Web(url)) return null;
        var rows = await ExtensionValue(core,id,"""
            try {
                const tabs = await chrome.tabs.query({});
                return tabs.filter(t=>Number.isInteger(t.id) && t.id>=0 && !t.incognito && t.url)
                    .map(t=>[t.id,t.url]);
            } catch { return []; }
            """);
        return ActionScope.Match(url,rows);
    }

    static string ReadAction(int? tabId) => $$"""
        const scope = {{(tabId is int tab ? JsonSerializer.Serialize(new {tabId=tab}) : "{}")}};
        const action = chrome.action ?? chrome.browserAction;
        const read = async key => {
            if (scope.tabId!=null) {
                try {
                    const scoped = await action?.[key]?.(scope);
                    if (scoped!=null) return scoped;
                } catch {}
            }
            try { return (await action?.[key]?.({})) ?? null; } catch { return null; }
        };
        const [popup,title,badge,background,foreground] = await Promise.all(
            ['getPopup','getTitle','getBadgeText','getBadgeBackgroundColor','getBadgeTextColor'].map(read));
        let enabled = null;
        if (scope.tabId!=null) {
            try { enabled = await action?.isEnabled?.(scope.tabId); } catch {}
        }
        if (enabled==null) {
            enabled = null;
            try { enabled = (await action?.isEnabled?.()) ?? null; } catch {}
        }
        const doc = document.scrollingElement;
        const overflow = doc && (doc.scrollWidth > doc.clientWidth + 16 || doc.scrollHeight > doc.clientHeight + 16);
        return {popup,title,badge,background,foreground,enabled,overflow};
        """;

    readonly HashSet<SettingButton> inactiveActions = [];

    static Uri? ActionTarget(string id, string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Uri.TryCreate(new Uri($"chrome-extension://{id}/"),path,out var target))
            return null;
        return ExtensionPages.Owns(target,id) ? target : null;
    }

    bool ShowAction(Form host, string id, string name, JsonElement info)
    {
        // Missing APIs fall back to the manifest. An explicit empty popup
        // means this action no longer has a panel.
        var popup = info.GetProperty("popup").GetString();
        bool inactive = info.GetProperty("enabled").ValueKind==JsonValueKind.False ||
            (popup!=null && ActionTarget(id,popup)==null);
        var title = info.GetProperty("title").GetString()?.Trim();
        host.Text = title is { Length: >0 and <=128 } && !title.Any(char.IsControl) && title!=name
            ? name+" · "+title : name;
        if (pinKeys.FirstOrDefault(b=>Equals(b.Tag,id)) is {} pin)
        {
            if (inactive)
            {
                inactiveActions.Add(pin);
                tip.SetToolTip(pin,name+" · Panel unavailable. Click to check again.");
                SetPinBadge(pin,null,default,default);
            }
            else
            {
                inactiveActions.Remove(pin);
                tip.SetToolTip(pin,host.Text);
                SetPinBadge(pin,info.GetProperty("badge").GetString(),info.GetProperty("background"),info.GetProperty("foreground"));
            }
        }
        if (inactive) host.Close();
        return !inactive;
    }

    static async Task<bool> NavigateAction(Form host, CoreWebView2 core, Uri target)
    {
        if (core.Source==target.AbsoluteUri) return true;
        var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Loaded(object? sender,CoreWebView2NavigationCompletedEventArgs e) => ready.TrySetResult(e.IsSuccess);
        void Closed(object? sender,FormClosedEventArgs e) => ready.TrySetResult(false);
        core.NavigationCompleted+=Loaded;
        host.FormClosed+=Closed;
        try
        {
            core.Navigate(target.AbsoluteUri);
            return await ready.Task.WaitAsync(TimeSpan.FromSeconds(8)) && !host.IsDisposed;
        }
        finally
        {
            host.FormClosed-=Closed;
            if (!host.IsDisposed) core.NavigationCompleted-=Loaded;
        }
    }

#if SMOKE
    int simulatedReadFailures;
    bool retryBudgetExhausted;
#endif
    // WebView2 exposes no action-change event. Sample only while a popup is
    // open, with at most one outstanding request, and stop on navigation away.
    void WatchAction(Form host, CoreWebView2 core, string profile, string id, string name, JsonElement initial, Func<Task> fitOverflow, string readAction)
    {
        const int interval = 650;
        int failures = 0;
        var timer = new System.Windows.Forms.Timer { Interval=interval };
        var previous = initial.GetRawText();
        string? lastPopup = initial.GetProperty("popup").GetString();
        bool Active() => !host.IsDisposed && extensionPopup==host && SameProfile(profile);
        host.FormClosed += (_,_)=>timer.Dispose();
        timer.Tick += async (_,_) =>
        {
            timer.Stop();
            if (!Active()) return;
            try
            {
#if SMOKE
                if (simulatedReadFailures>0)
                {
                    simulatedReadFailures--;
                    throw new InvalidOperationException("Simulated navigation interruption");
                }
#endif
                var next = await ExtensionValue(core,id,readAction);
                if (!Active()) return;
                if (previous!=next.GetRawText())
                {
                    if (!ShowAction(host,id,name,next)) return;
                    // A title or badge update must not reset an in-panel form.
                    if (next.GetProperty("popup").GetString() is {} path && path != lastPopup &&
                        ActionTarget(id,path) is {} target)
                    {
                        if (!await NavigateAction(host,core,target))
                        {
                            if (Active()) host.Close();
                            return;
                        }
                        if (!Active()) return;
                        lastPopup=path;
                    }
                    previous=next.GetRawText();
                }
                if (next.GetProperty("overflow").ValueKind==JsonValueKind.True)
                    await fitOverflow();
                failures = 0;
                if (Active()) { timer.Interval = interval; timer.Start(); }
            }
            catch (Exception ex)
            {
                // A navigation can destroy the JS context between two reads.
                // Leave the last valid UI intact and retry only this live host.
                System.Diagnostics.Debug.WriteLine(ex.Message);
                if (!Active()) return;
                if (++failures > 3)
                {
#if SMOKE
                    retryBudgetExhausted = true;
#endif
                    return;
                }
                timer.Interval = interval << (failures - 1);
                timer.Start();
            }
        };
        timer.Start();
    }
}
