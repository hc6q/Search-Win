#if SMOKE
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Web.WebView2.Core;

namespace Search;
partial class Browser
{
    Func<Task>? beforeDownloadOpen;

    static void VerifyDownloadButton(SettingButton button,string name)
    {
        var accessible=button.AccessibilityObject;
        if(!button.Visible || !button.Enabled || !button.TabStop ||
           accessible.Role!=AccessibleRole.PushButton || accessible.Name!=name)
            throw new Exception($"Download control expected {name}, received {accessible.Role} {accessible.Name}");
    }

    void VerifySystemLibraryColors()
    {
        // Exercise the high-contrast branch with the runner's system colors.
        // Do not change Windows settings or the user's theme.
        var previous=ownSearch;
        try
        {
            foreach(var title in new[]{"Bookmarks","History","Downloads"})
            {
                using var host=new BufferedPanel { Dock=DockStyle.Fill };
                stage.Controls.Add(host);
                host.BringToFront();
                LibraryPage(host,title,true);
                var list=(ListBox)host.Controls.Find("LibraryItems",true).Single();
                if(list.BackColor!=SystemColors.Window || list.ForeColor!=SystemColors.WindowText ||
                   host.BackColor!=SystemColors.Window || host.ForeColor!=SystemColors.WindowText ||
                   host.Controls.OfType<SettingButton>().Any(b=>b.BackColor!=SystemColors.Window || b.ForeColor!=SystemColors.WindowText))
                    throw new Exception("Incorrect system palette for "+title);
                if(title!="Downloads")
                {
                    if(ownSearch==null || ownSearch.BackColor!=SystemColors.Window ||
                       ownSearch.ForeColor!=SystemColors.WindowText || string.IsNullOrEmpty(ownSearch.AccessibilityObject.Name))
                        throw new Exception("Missing accessible search for "+title);
                    continue;
                }
                list.SelectedIndex=0;
                host.Refresh();
                var row=list.GetItemRectangle(0);
                using var image=new Bitmap(row.Width,row.Height);
                using(var g=Graphics.FromImage(image))
                    g.CopyFromScreen(list.PointToScreen(row.Location),Point.Empty,row.Size);
                int background=0,letters=0;
                for(int y=4;y<row.Height-4;y++)
                    for(int x=12;x<row.Width-12;x++)
                    {
                        var pixel=image.GetPixel(x,y).ToArgb();
                        if(pixel==SystemColors.Highlight.ToArgb()) background++;
                        if(pixel==SystemColors.HighlightText.ToArgb()) letters++;
                    }
                if(background<row.Width*row.Height/3 || letters<5)
                    throw new Exception($"Selected row pixels background={background} text={letters}");
                File.AppendAllText("compatibility.log",$"EDGE system palette three libraries, search names, selected row background={background} text={letters} OK"+Environment.NewLine);
            }
        }
        finally { ownSearch=previous; }
    }

    void VerifyLibraryContrast()
    {
        static double Luminance(Color c)
        {
            static double Linear(double channel) => channel<=0.04045 ? channel/12.92 : Math.Pow((channel+0.055)/1.055,2.4);
            return .2126*Linear(c.R/255d)+.7152*Linear(c.G/255d)+.0722*Linear(c.B/255d);
        }
        var original=data.Theme;
        try
        {
            foreach(string theme in new[]{"Claro","Escuro"})
            {
                data.Theme=theme;
                Theme();
                var label=own!.Controls.OfType<InterfaceLabel>().Single(l=>l.Visible && l.AutoEllipsis);
                var foreground=Luminance(label.ForeColor);
                foreach(var bg in new[]{paper,selected})
                {
                    var background=Luminance(bg);
                    var ratio=(Math.Max(foreground,background)+.05)/(Math.Min(foreground,background)+.05);
                    if(ratio<4.5) throw new Exception("Insufficient secondary contrast "+ratio);
                    File.AppendAllText("compatibility.log",$"EDGE Library {theme} background {bg.R} contrast {ratio:F2} OK"+Environment.NewLine);
                }
            }
        }
        finally { data.Theme=original; Theme(); }
    }

    async Task CheckConcurrentDownloads(CoreWebView2 core)
    {
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var token=limit.Token;
        var url=$"http://{listener.LocalEndpoint}/same.txt";
        var paths=new[]{0,1}.Select(i=>Path.Combine(Program.Root,$"concurrent-{i}.txt")).ToArray();
        var history=library.Downloads;
        var operations=new List<CoreWebView2DownloadOperation>();
        var ask=data.AskDownload;
        var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // Hold the first response open until the second file is on disk.
        async Task Send(int index)
        {
            using var client=await listener.AcceptTcpClientAsync(token);
            using var stream=client.GetStream();
            using var reader=new StreamReader(stream,Encoding.ASCII);
            if(await reader.ReadLineAsync(token) is not "GET /same.txt HTTP/1.1")
                throw new Exception("Unexpected concurrent request");
            while(await reader.ReadLineAsync(token) is {Length:>0}) {}
            var headers="HTTP/1.1 200 OK\r\nConnection: close\r\nCache-Control: no-store\r\n"+
                "Content-Disposition: attachment; filename=same.txt\r\nContent-Type: text/plain\r\nContent-Length: 65536\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(headers),token);
            var block=Enumerable.Repeat((byte)('A'+index),32768).ToArray();
            await stream.WriteAsync(block,token);
            if(index==0) await release.Task.WaitAsync(token);
            await stream.WriteAsync(block,token);
        }
        void Started(object? sender,CoreWebView2DownloadStartingEventArgs args)
        {
            if(args.DownloadOperation.Uri!=url) return;
            if(operations.Count>=2) { args.Cancel=true; return; }
            args.ResultFilePath=paths[operations.Count];
            args.Handled=false;
            operations.Add(args.DownloadOperation);
        }
        int Entries(int i)=>history.Count(x=>x.Url==paths[i]);
        data.AskDownload=false;
        core.DownloadStarting+=Started;
        var first=Send(0);
        try
        {
            core.Navigate(url);
            while(operations.Count==0 && !first.IsCompleted) await Task.Delay(50,token);
            if(first.IsCompleted) { await first; throw new Exception("First response ended too soon"); }
            core.Navigate(url);
            await Send(1);
            while(Entries(1)==0) await Task.Delay(50,token);
            if(!Downloading || active?.Downloads!=1 || Entries(0)!=0 ||
                operations[0].State!=CoreWebView2DownloadState.InProgress)
                throw new Exception("Completion lost an unrelated transfer");
            var source=current;
            bool hadDownloads=session.Visible.Any(p=>p.Url=="search://downloads" && p.Private==source.Private);
            if(core.IsDefaultDownloadDialogOpen) core.CloseDefaultDownloadDialog();
            Downloads();
            var panel=current;
            VerifyLibraryContrast();
            VerifySystemLibraryColors();
            var items=(ListBox)own!.Controls.Find("LibraryItems",true).Single();
            items.SelectedIndex=0;
            var file=items.SelectedItem;
            Activate();
            if(!items.Focus()) throw new Exception("Cannot focus Downloads list");
            RefreshDownloads(source);
            while(!items.IsDisposed) await Task.Delay(25,token);
            var replaced=(ListBox)own!.Controls.Find("LibraryItems",true).Single();
            if(!replaced.Focused || !ReferenceEquals(file,replaced.SelectedItem))
                throw new Exception("Refresh lost selected download or keyboard focus");
            File.AppendAllText("compatibility.log","EDGE Downloads list focus and selected item retained OK"+Environment.NewLine);
            void RequestPanel()
            {
                own!.Controls.OfType<SettingButton>().Single(b=>b.Text=="In progress").PerformClick();
                if(current!=source || web!=core) throw new Exception("Download panel selected another tab");
            }
            int opens=0;
            void Observe(object? sender,object args)
            {
                if(core.IsDefaultDownloadDialogOpen) opens++;
            }
            core.IsDefaultDownloadDialogOpenChanged+=Observe;
            try
            {
                RequestPanel();
                SelectPage(panel);
                await Task.Delay(500,token);
                if(current!=panel || opens!=0 || core.IsDefaultDownloadDialogOpen || !Downloading)
                    throw new Exception("Stale download request survived tab switch");
                File.AppendAllText("compatibility.log","EDGE switching away cancelled pending downloads panel OK"+Environment.NewLine);
            }
            finally { core.IsDefaultDownloadDialogOpenChanged-=Observe; }
            Activate();
            var clear=own!.Controls.OfType<SettingButton>().Single(b=>b.Text=="Clear list");
            var progress=own.Controls.OfType<SettingButton>().Single(b=>b.Text=="In progress");
            VerifyDownloadButton(clear,"Clear list");
            VerifyDownloadButton(progress,"In progress");
            if(!clear.Focus() || Form.ActiveForm!=this) throw new Exception("Downloads focus unavailable");
            SendKeys.SendWait("{TAB}");
            if(!progress.Focused) throw new Exception("Tab skipped In progress");
            await CheckFocusedDownloadButton("In progress");
            SendKeys.SendWait("+{TAB}");
            if(!clear.Focused) throw new Exception("Shift+Tab skipped Clear list");
            await CheckFocusedDownloadButton("Clear list");
            SendKeys.SendWait("{TAB}");
            if(!progress.Focused) throw new Exception("Lost download button focus");
            SendKeys.SendWait("{ENTER}");
            if(current!=source || web!=core) throw new Exception("Keyboard selected wrong source");
            File.AppendAllText("compatibility.log","EDGE Downloads accessible button roles and names, Tab Shift+Tab Enter to source OK"+Environment.NewLine);
            while(!core.IsDefaultDownloadDialogOpen) await Task.Delay(50,token);
            try
            {
                await Task.Delay(500,token);
                if(!core.IsDefaultDownloadDialogOpen) throw new Exception("Download panel dismissed during tab activation");
                var view=active!.View;
                Cursor.Position=view.PointToScreen(new Point(view.Width-Px(90),Px(145)));
                await Task.Delay(300,token);
                using(var shot=new Bitmap(Width,Height))
                {
                    using(var g=Graphics.FromImage(shot)) g.CopyFromScreen(Location,Point.Empty,Size);
                    shot.Save("panel-download-buttons.png",System.Drawing.Imaging.ImageFormat.Png);
                }
                var transfer=operations[0];
                await InvokeTransferButton(core.BrowserProcessId,"Pause",token);
                while(transfer.State!=CoreWebView2DownloadState.Interrupted || !transfer.CanResume || Downloading)
                    await Task.Delay(50,token);
                if(Entries(0)!=0) throw new Exception("Paused download entered history");
                await InvokeTransferButton(core.BrowserProcessId,"Resume",token);
                while(transfer.State!=CoreWebView2DownloadState.InProgress || !Downloading)
                    await Task.Delay(50,token);
            }
            finally
            {
                core.CloseDefaultDownloadDialog();
            }
            File.AppendAllText("compatibility.log","EDGE In progress opened source dialog, native pause and resume OK"+Environment.NewLine);
            while(core.IsDefaultDownloadDialogOpen) await Task.Delay(30,token);
            // Hold the delayed callback until the real transfer finishes, even
            // on a slow runner. The production eligibility checks still run.
            var pending=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var completed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            beforeDownloadOpen=()=>{
                pending.TrySetResult();
                return completed.Task;
            };
            core.IsDefaultDownloadDialogOpenChanged+=Observe;
            try
            {
                Downloads();
                RequestPanel();
                await pending.Task.WaitAsync(token);
                release.SetResult();
                await first;
                while(Downloading || Entries(0)==0) await Task.Delay(50,token);
                if(active?.View.ContainsFocus!=true) throw new Exception("Missing focus at completion");
                completed.SetResult();
                await Task.Delay(400,token);
                if(current!=source || opens!=0 || core.IsDefaultDownloadDialogOpen)
                    throw new Exception("Download panel opened after final completion");
                File.AppendAllText("compatibility.log","EDGE completed transfer cancelled pending downloads panel OK"+Environment.NewLine);
            }
            finally
            {
                beforeDownloadOpen=null;
                completed.TrySetResult();
                core.IsDefaultDownloadDialogOpenChanged-=Observe;
                if(!hadDownloads && panel!=source) ClosePage(panel,false);
            }
            for(int i=0;i<2;i++)
                if(Entries(i)!=1 || !File.ReadAllBytes(paths[i]).SequenceEqual(Enumerable.Repeat((byte)('A'+i),65536)))
                    throw new Exception("Concurrent download history or content mismatch");
            File.AppendAllText("compatibility.log","EDGE concurrent same URL, second finished first, active then idle, two exact files OK"+Environment.NewLine);
        }
        finally
        {
            core.DownloadStarting-=Started;
            data.AskDownload=ask;
            limit.Cancel();
            foreach(var op in operations)
                if(op.State==CoreWebView2DownloadState.InProgress) op.Cancel();
            history.RemoveAll(x=>paths.Contains(x.Url));
            foreach(var path in paths) File.Delete(path);
        }
    }
}
#endif
