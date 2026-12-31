using System.Diagnostics;
using System.Net.Http;

namespace Search;

static class Updates
{
    public static readonly int Current = typeof(Program).Assembly.GetName().Version!.Revision;
    static readonly HttpClient http=new() { Timeout=TimeSpan.FromMinutes(10), MaxResponseContentBufferSize=4*1024*1024 };
    static readonly System.Windows.Forms.Timer timer=new(){ Interval=30000 };
    static CancellationTokenSource? running;
    static (ReleaseFeed Release,string Path)? ready;
    static NotifyIcon? notice;
    static FileStream? locked;
    static string Folder => Path.Combine(Program.Root,"Updates");
    public static bool Restarting => locked!=null;
    public static string Label => ready!=null ? "Restart to update" : running!=null ? "Checking for updates…" : "Check for updates";
    public static void Start()
    {
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SearchWin/0.1");
        timer.Tick+=(_,_)=>{
            timer.Interval=6*60*60*1000;
            if(Program.Data.AutoUpdates) Check(false);
        };
        timer.Start();
    }
    static void CleanCache(string? keep)
    {
        try
        {
            if(Directory.Exists(Folder))
                foreach(var file in Directory.EnumerateFiles(Folder))
                    if(file!=keep && System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(file),@"^[a-f0-9]{64}\.exe(\.partial)?$"))
                        File.Delete(file);
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException) { }
    }
    public static void Toggle()
    {
        Program.Data.AutoUpdates=!Program.Data.AutoUpdates;
        Program.Dirty=true;
        if(Program.Data.AutoUpdates) Check(false);
        else { running?.Cancel(); ready=null; notice?.Dispose(); notice=null; }
    }
    static FileStream Open(string path) => new(path,FileMode.Open,FileAccess.Read,FileShare.Read,81920,true);
    static async Task<string> Download(ReleaseFeed release,CancellationToken token)
    {
        Directory.CreateDirectory(Folder);
        string path=Path.Combine(Folder,release.Hash+".exe");
        if(File.Exists(path))
        {
            try { using var existing=Open(path); await release.Verify(existing,token); return path; }
            catch(InvalidDataException) { File.Delete(path); }
        }
        string temp=path+".partial";
        try
        {
            using var response=await http.GetAsync(release.Url,HttpCompletionOption.ResponseHeadersRead,token);
            response.EnsureSuccessStatusCode();
            using var source=await response.Content.ReadAsStreamAsync(token);
            using(var output=new FileStream(temp,FileMode.Create,FileAccess.ReadWrite,FileShare.None,81920,true))
            {
                byte[] buffer=new byte[81920];
                int count;
                while((count=await source.ReadAsync(buffer,token))>0)
                {
                    if(output.Position+count>release.Size) throw new InvalidDataException("Oversized installer.");
                    await output.WriteAsync(buffer.AsMemory(0,count),token);
                }
                await release.Verify(output,token);
            }
            File.Move(temp,path);
            return path;
        }
        finally { File.Delete(temp); }
    }

    static void Notify()
    {
        notice?.Dispose();
        notice=new NotifyIcon { Icon=SystemIcons.Information, Visible=true, Text="Search · Restart to update" };
        notice.BalloonTipClicked+=(_,_)=>Check(true);
        notice.Click+=(_,_)=>Check(true);
        notice.ShowBalloonTip(8000,"Search",$"Alpha {ready!.Value.Release.Alpha} is ready. Click to review and restart.",ToolTipIcon.Info);
    }
    public static async void Check(bool manual=true)
    {
        if(running!=null || Restarting)
        {
            if(manual) MessageBox.Show("An update check is already running.","Search");
            return;
        }
        using var operation=new CancellationTokenSource(TimeSpan.FromMinutes(10));
        running=operation;
        var token=operation.Token;
        try
        {
            var json=await http.GetStringAsync("https://api.github.com/repos/hc6q/Search-Win/releases?per_page=30",token);
            var release=ReleaseFeed.Latest(json,Current);
            if(release==null)
            {
                CleanCache(null);
                ready=null; notice?.Dispose(); notice=null;
                if(manual) MessageBox.Show($"Search Alpha {Current} is up to date.","Search");
                return;
            }
            if(ready?.Release!=release)
            {
                var path=await Download(release,token);
                token.ThrowIfCancellationRequested();
                CleanCache(path);
                ready=(release,path);
                if(!manual) Notify();
            }
            if(!manual || ready is not { } update || Program.Open.Count==0) return;
            var restart=new TaskDialogButton("Restart to update");
            bool installed=File.Exists(Path.Combine(AppContext.BaseDirectory,"unins000.exe"));
            var dialog=new TaskDialogPage {
                Caption="Search", Heading=$"Alpha {update.Release.Alpha} is ready",
                Text=(installed?"":"This will install Search for your Windows account. Your ZIP folder will stay unchanged.\n\n")+
                    "Regular tabs will reopen. Save any unfinished work. Private tabs will close. The installer is verified against GitHub’s SHA-256 digest and is not digitally signed.",
                Buttons={restart,TaskDialogButton.Cancel}, DefaultButton=TaskDialogButton.Cancel
            };
            if(TaskDialog.ShowDialog(Program.Open[0],dialog)!=restart) return;
            var file=Open(update.Path);
            try
            {
                await update.Release.Verify(file,token);
                token.ThrowIfCancellationRequested();
                if(Program.Open.Count==0 || Program.Open.Any(b=>b.Downloading))
                {
                    MessageBox.Show("Finish active downloads before restarting.","Search");
                    return;
                }
                if(!Program.Save())return;
                locked=file;
                Application.Exit();
            }
            finally { if(locked==null)file.Dispose(); }
        }
        catch(OperationCanceledException) when(!manual) {}
        catch(Exception ex)
        {
            if(manual){ ready=null; MessageBox.Show(ex.Message,"Search · Update failed"); }
        }
        finally { running=null; }
    }
    public static void Finish()
    {
        timer.Stop();
        notice?.Dispose();
        running?.Cancel();
        if(locked==null)return;
        using(locked)
        {
            try
            {
                Process.Start(new ProcessStartInfo(locked.Name,"/SILENT /NORESTART /SP- /SEARCHUPDATE=1")
                    {UseShellExecute=false,WorkingDirectory=Folder});
            }
            catch(Exception ex){MessageBox.Show(ex.Message,"Search · Could not launch installer");}
        }
    }
}
