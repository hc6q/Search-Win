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

    const string ReadAction = """
        const action = chrome.action ?? chrome.browserAction;
        const read = async key => {
            try { return (await action?.[key]?.({})) || ''; } catch { return ''; }
        };
        const [popup,title,badge,background,foreground] = await Promise.all(
            ['getPopup','getTitle','getBadgeText','getBadgeBackgroundColor','getBadgeTextColor'].map(read));
        return {popup,title,badge,background,foreground};
        """;

    void ShowAction(Form host, string id, string name, JsonElement info)
    {
        var title = info.GetProperty("title").GetString()?.Trim();
        host.Text = title is { Length: >0 and <=128 } && !title.Any(char.IsControl) && title!=name
            ? name+" · "+title : name;
        if (pinKeys.FirstOrDefault(b=>Equals(b.Tag,id)) is {} pin)
        {
            tip.SetToolTip(pin,host.Text);
            SetPinBadge(pin,info.GetProperty("badge").GetString(),info.GetProperty("background"),info.GetProperty("foreground"));
        }
    }

    // WebView2 exposes no action-change event. Sample only while a popup is
    // open, with at most one outstanding request, and stop on navigation away.
    void WatchAction(Form host, CoreWebView2 core, string profile, string id, string name, JsonElement initial)
    {
        var timer = new System.Windows.Forms.Timer { Interval=650 };
        var previous = initial.GetRawText();
        bool Active() => !host.IsDisposed && extensionPopup==host && SameProfile(profile);
        host.FormClosed += (_,_)=>timer.Dispose();
        timer.Tick += async (_,_) =>
        {
            timer.Stop();
            if (!Active()) return;
            try
            {
                var next = await ExtensionValue(core,id,ReadAction);
                if (!Active()) return;
                if (previous!=next.GetRawText())
                {
                    ShowAction(host,id,name,next);
                    previous=next.GetRawText();
                }
                timer.Start();
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
        };
        timer.Start();
    }
}
