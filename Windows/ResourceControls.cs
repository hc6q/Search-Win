using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.Text.Json;
using Kinds = Microsoft.Web.WebView2.Core.CoreWebView2BrowsingDataKinds;

namespace Search;

partial class Browser
{
    static long MemoryMiB()
    {
        using var self = Process.GetCurrentProcess();
        long bytes = self.WorkingSet64;
        if (Program.Engine.IsValueCreated && Program.Engine.Value.IsCompletedSuccessfully)
        {
            try
            {
                foreach (var entry in Program.Engine.Value.Result.GetProcessInfos())
                {
                    try
                    {
                        using var process = Process.GetProcessById(entry.ProcessId);
                        bytes += process.WorkingSet64;
                    }
                    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException) { }
        }
        return bytes / (1024 * 1024);
    }

    // WebView2 exposes these limits per page target. Serialize changes on each
    // view so a slow previous request cannot overwrite a newer selection.
    async Task<bool> ApplyLimits(Live view)
    {
        await view.LimitLock.WaitAsync();
        try
        {
            if (view.Core is not { } core || view.Suspended) return true;
            int rate = Math.Clamp(data.CpuRate, 1, 20);
            int speed = Math.Clamp(data.NetworkKbps, 0, 1000000);
            if (rate != view.CpuRate)
            {
                await core.CallDevToolsProtocolMethodAsync("Emulation.setCPUThrottlingRate", JsonSerializer.Serialize(new { rate }));
                view.CpuRate = rate;
            }
            if (speed != view.NetworkKbps)
            {
                int bytes = speed == 0 ? -1 : speed * 125;
                await core.CallDevToolsProtocolMethodAsync("Network.emulateNetworkConditions",
                    JsonSerializer.Serialize(new { offline = false, latency = 0, downloadThroughput = bytes, uploadThroughput = bytes }));
                view.NetworkKbps = speed;
            }
            return true;
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
            return view.View.IsDisposed;
        }
        finally { view.LimitLock.Release(); }
    }

    async void ResourcesPanel()
    {
        using var f = Dialog("Resource controls", 445);
        void LabelAt(string text, int y, int width = 555)
        {
            var label = new Label { Text = text, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
            label.SetBounds(Px(22), Px(y), Px(width), Px(26));
            f.Controls.Add(label);
        }
        ComboBox Limit(string name, string detail, int y, int[] values, int current, Func<int,string> display)
        {
            LabelAt(name, y, 295);
            LabelAt(detail, y + 32);
            var box = new ImportSelector { AccessibleName = name, ItemHeight = Px(26), BackColor = selected, ForeColor = ink };
            box.SetBounds(Px(330),Px(y),Px(248),Px(30));
            foreach (int value in values) box.Items.Add(new LimitChoice(value, display(value)));
            box.SelectedIndex = Math.Max(0, Array.IndexOf(values, current));
            f.Controls.Add(box);
            return box;
        }
        LabelAt($"Search + WebView2   ·   about {MemoryMiB():N0} MiB in use across all windows", 46);
        var ram = Limit("RAM target", "Above this target, eligible background tabs sleep sooner.", 89,
            [0,512,768,1024,1536,2048,3072,4096,6144,8192], data.RamMiB, n => n == 0 ? "Off" : $"{n:N0} MiB");
        var cap = Limit("CPU cap", "Search and child processes. Restart after first enabling the cap.", 166,
            [0,10,15,20,25,30,40,50,60,70,80,90], data.CpuPercent, n => n == 0 ? "Off" : $"{n}%");
        var cpu = Limit("Page CPU slowdown", "Slows page scripts and rendering. Applies to each web tab.", 243,
            [1,2,4,6,8,12], data.CpuRate, n => n == 1 ? "Off" : $"{n}× slower");
        var network = Limit("Bandwidth per tab", "Upload and download each use this limit. Applies to web pages.", 320,
            [0,256,512,1000,2000,5000,10000,20000,50000,100000], data.NetworkKbps,
            n => n == 0 ? "Off" : n < 1000 ? $"{n} Kbps" : $"{n/1000} Mbps");
        var reset = Btn("Reset limits", () => ram.SelectedIndex = cap.SelectedIndex = cpu.SelectedIndex = network.SelectedIndex = 0);
        var cancel = Btn("Cancel", f.Close);
        var apply = Btn("Apply", () => f.DialogResult = DialogResult.OK);
        reset.SetBounds(Px(22),Px(443),Px(130),Px(32));
        cancel.SetBounds(Px(360),Px(443),Px(100),Px(32));
        apply.SetBounds(Px(474),Px(443),Px(104),Px(32));
        Pill(reset); Pill(cancel); Pill(apply,true);
        f.Controls.AddRange([reset,cancel,apply]);
        f.CancelButton = cancel;
        f.AcceptButton = apply;
#if SMOKE
        f.Shown += (_,_) => {
            ram.SelectedIndex = 3;
            cap.SelectedIndex = 7;
            cpu.SelectedIndex = 1;
            network.SelectedIndex = 4;
            CaptureControls(f,"resources");
            cancel.PerformClick();
        };
#endif
        if (f.ShowDialog(this) != DialogResult.OK) return;
        int percent = ((LimitChoice)cap.SelectedItem!).Value;
        if (percent != data.CpuPercent)
        {
            bool restart = percent > 0 && !CpuBudget.Attached && Program.Engine.IsValueCreated;
            if (restart) MessageBox.Show(this,"Restart Search to activate the CPU cap.","Resource controls");
            else
            {
                try { CpuBudget.Apply(percent); }
                catch (Exception error) { MessageBox.Show(this,error.Message,"CPU cap"); return; }
            }
            data.CpuPercent = percent;
        }
        data.RamMiB = ((LimitChoice)ram.SelectedItem!).Value;
        data.CpuRate = ((LimitChoice)cpu.SelectedItem!).Value;
        data.NetworkKbps = ((LimitChoice)network.SelectedItem!).Value;
        Program.Dirty = true;
        var windows = Program.Open.ToArray();
        var results = await Task.WhenAll(windows.SelectMany(b => b.live.Values.ToArray().Select(b.ApplyLimits)));
        if (data.RamMiB > 0)
            foreach (var window in windows) if (!window.IsDisposed) window.Sleep();
        if (results.Contains(false) && !IsDisposed)
            MessageBox.Show(this,"WebView2 could not apply every limit. Check for WebView2 updates and restart Search.","Resource controls");
    }

    sealed record LimitChoice(int Value, string Label)
    {
        public override string ToString() => Label;
    }

    async Task CleanProfile()
    {
        if (current.Private) { MessageBox.Show(this,"Open a regular tab to manage profile data."); return; }
        string profile = session.Profile;
        var owner = library;
        using var f = Dialog("Clear browsing data", 360);
        var caption = new Label { Text = "Profile   ·   " + profile, AutoEllipsis = true, UseMnemonic = false };
        caption.SetBounds(Px(23),Px(53),Px(554),Px(26));
        f.Controls.Add(caption);
        var choices = new List<(CheckBox box, Kinds kind)>();
        var clear = Btn("Clear selected", () => f.DialogResult = DialogResult.OK);
        void Add(string name, Kinds kind)
        {
            var box = new ImportOption { Text = name, Checked = choices.Count == 0, UseMnemonic = false };
            box.SetBounds(Px(22),Px(84+choices.Count*36),Px(556),Px(30));
            box.CheckedChanged += (_,_) => clear.Enabled = choices.Any(x => x.box.Checked);
            choices.Add((box,kind));
            f.Controls.Add(box);
        }
        Add("Cached images and files", Kinds.DiskCache);
        Add("Browsing history and closed tab archive", Kinds.BrowsingHistory);
        Add("Download history (keeps downloaded files)", Kinds.DownloadHistory);
        Add("Cookies (may sign you out)", Kinds.Cookies);
        Add("Site storage and offline data", Kinds.AllDomStorage | Kinds.ServiceWorkers);
        Add("Autofill data", Kinds.GeneralAutofill);
        Add("Saved passwords", Kinds.PasswordAutosave);
        var cancel = Btn("Cancel",f.Close);
        cancel.SetBounds(Px(320),Px(359),Px(100),Px(32));
        clear.SetBounds(Px(430),Px(359),Px(148),Px(32));
        Pill(cancel); Pill(clear,true);
        f.Controls.AddRange([cancel,clear]);
        f.CancelButton = cancel;
#if SMOKE
        f.Shown += (_,_) => { CaptureControls(f,"cleanup"); cancel.PerformClick(); };
#endif
        if (f.ShowDialog(this) != DialogResult.OK || !SameProfile(profile)) return;
        Kinds kinds = 0;
        foreach (var choice in choices) if (choice.box.Checked) kinds |= choice.kind;
        if (kinds == 0 || (kinds != Kinds.DiskCache && !Confirm("Permanently clear the selected data in " + profile + "?"))) return;
        var target = await ExtensionProfile(profile);
        if (!SameProfile(profile)) return;
        await target.ClearBrowsingDataAsync(kinds);
        if (kinds.HasFlag(Kinds.BrowsingHistory)) { owner.History.Clear(); owner.Archive.Clear(); }
        if (kinds.HasFlag(Kinds.DownloadHistory)) owner.Downloads.Clear();
        Program.Dirty = true;
        foreach (var window in Program.Open.ToArray())
            if (window.SameProfile(profile) && window.own != null) window.RenderOwn();
        if (!IsDisposed) MessageBox.Show(this,"Selected data cleared.","Search");
    }

#if SMOKE
    static void CaptureControls(Form form, string name)
    {
        using var image = new Bitmap(form.Width,form.Height);
        form.DrawToBitmap(image,form.ClientRectangle);
        image.Save("panel-"+name+".png",System.Drawing.Imaging.ImageFormat.Png);
    }
#endif
}
