namespace Search;
sealed class ImportSelector : ComboBox
{
    public ImportSelector()
    {
        DropDownStyle=ComboBoxStyle.DropDownList;
        FlatStyle=FlatStyle.Flat;
        DrawMode=DrawMode.OwnerDrawFixed;
        if(!SystemInformation.HighContrast)
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer,true);
    }
    protected override void OnSelectedIndexChanged(EventArgs e){base.OnSelectedIndexChanged(e);Invalidate();}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if(e.Index<0 || e.Index>=Items.Count)return;
        e.DrawBackground();
        var box=Rectangle.Inflate(e.Bounds,-6,0);
        InterfaceText.Draw(e.Graphics,GetItemText(Items[e.Index]),Font,box,e.ForeColor,
            TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        int u(int n)=>(int)Math.Round(n*DeviceDpi/96d);
        g.Clear(Parent?.BackColor??BackColor);
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var rect=Rectangle.Inflate(ClientRectangle,-1,-1);
        Surface.Fill(g,rect,u(10),BackColor);
        if(Focused){
            using var outline=Surface.Round(rect,u(10));
            using var pen=new Pen(SystemColors.Highlight,u(1));
            g.DrawPath(pen,outline);
        }
        InterfaceText.Draw(g,GetItemText(SelectedItem),Font,new Rectangle(u(12),0,Width-u(44),Height),ForeColor,
            TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
        Symbols.Draw(g,"down",new Rectangle(Width-u(25),(Height-u(14))/2,u(14),u(14)),ForeColor);
    }
}

sealed class ImportOption : CheckBox
{
    protected override void OnPaint(PaintEventArgs e)
    {
        if(SystemInformation.HighContrast){base.OnPaint(e);return;}
        var g=e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int size=(int)Math.Round(15*DeviceDpi/96d);
        var rect=new Rectangle(2,(Height-size)/2,size,size);
        var muted=Surface.Gray(BackColor.GetBrightness()<.5?155:110);
        using var border=Surface.Round(rect,size*.27f);
        using var pen=new Pen(Focused?SystemColors.Highlight:muted,Focused?2:1);
        if(Checked){
            Surface.Fill(g,rect,size*.27f,Color.FromArgb(19,111,222));
            using var tick=new Pen(Color.White,size*.12f){StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round};
            PointF PointAt(float x,float y)=>new(rect.X+size*x,rect.Y+size*y);
            g.DrawLines(tick,new PointF[]{PointAt(.23f,.5f),PointAt(.43f,.71f),PointAt(.78f,.29f)});
        }else g.DrawPath(pen,border);
        int left=size*2;
        InterfaceText.Draw(g,Text,Font,new Rectangle(left,0,Width-left,Height),Enabled?ForeColor:muted,
            TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-1,-1),ForeColor,BackColor);
    }
}


partial class Browser
{
    void ImportFile() => Pick("Import a file", new[] { "Bookmarks from HTML", "Search settings", "Spaces" },
        x => x, x => { if (x.StartsWith("Bookmarks")) ImportLinks(); else TransferFile(x == "Spaces", false); });

    void ImportBrowser()
    {
        if(current.Private){ MessageBox.Show(this,"Open a regular tab to import data.","Search"); return; }
        using var f = Dialog("Import from another browser", 468);
        string profile = session.Profile;
        T Place<T>(T control,int x,int y,int w,int h) where T:Control
        {
            control.SetBounds(Px(x),Px(y),Px(w),Px(h));
            f.Controls.Add(control);
            return control;
        }
        Label Info(string text,int y,int height=24) => Place(new Label{Text=text,ForeColor=Surface.Gray(paper.GetBrightness()<.5 ? 184:98),
            TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,AutoEllipsis=true},22,y,556,height);
        ComboBox List(string name,int y) => Place(new ImportSelector{ItemHeight=Px(26),AccessibleName=name,DropDownStyle=ComboBoxStyle.DropDownList,
            BackColor=selected,ForeColor=ink,FlatStyle=FlatStyle.Flat,DropDownWidth=Px(540)},22,y,414,30);
        CheckBox Option(int y) => Place(new ImportOption{UseMnemonic=false,AutoEllipsis=true,FlatStyle=FlatStyle.Standard},22,y,556,29);
        Button ActionButton(string title,Action action,int x,int y,int width,bool primary=false)
        {
            var button=Place(Btn(title,action),x,y,width,32);
            Pill(button,primary);
            return button;
        }
        Info("Copy into "+profile+"   ·   The original browser stays unchanged.",47);
        var profiles=List("Source profile",75);
        var folders=List("Restore tabs from",283);
        var bookmarks=Option(117);
        var history=Option(149);
        var preferences=Option(181);
        var extensions=Option(213);
        Info("Tabs   ·   Choose a detected session, bookmarks folder or file.",251);
        var status=Info("Looking for local profiles…",324,49);
        Info("Cookies, logins and passwords stay in the original browser. Use Restore extension… for Search and uBlock Origin Lite JSON backups.",382,55);
        var import=ActionButton("Import",()=>f.DialogResult=DialogResult.OK,458,466,120,true);
        var cancel=ActionButton("Cancel",()=>f.Close(),348,466,100);
        f.CancelButton=cancel;
        Action? next=null;
        void Later(Action action){next=action;f.Close();}
        ActionButton("Other files…",()=>Later(ImportFile),22,466,122);
        ActionButton("Restore extension…",()=>Later(ImportPreferenceFiles),154,466,180);
        var snapshot=new BrowserImport();
        var groups=new List<List<Link>>();
        var sessions = new Dictionary<int, SessionImport>();
        var detected = new Dictionary<int, FileInfo>();
        string profileStatus = "";
        int selection = 0;
        bool readingSession = false;
        int generation=0;
        bool loading=true;
        void Enable() => import.Enabled=!loading && !readingSession && (bookmarks.Checked||history.Checked||preferences.Checked||extensions.Checked||folders.SelectedIndex>0);
        foreach(var box in new[]{bookmarks,history,preferences,extensions})box.CheckedChanged+=(_,_)=>Enable();
        async Task<List<SessionImport>?> ReadLayouts(string path)
        {
            int request = ++selection;
            readingSession = true;
            Enable();
            status.Text = "Reading session…";
            var target = session.Snapshot(current);
            try
            {
                var layouts = await Task.Run(() => SessionImport.Read(path, target));
                return request == selection && !f.IsDisposed ? layouts : null;
            }
            catch (Exception error)
            {
                if (request == selection && !f.IsDisposed)
                {
                    folders.SelectedIndex = 0;
                    status.Text = "Try a different session or rescan. " + error.Message;
                }
                return null;
            }
            finally
            {
                if (request == selection && !f.IsDisposed)
                {
                    readingSession = false;
                    Enable();
                }
            }
        }
        folders.SelectedIndexChanged += async (_, _) =>
        {
            selection++;
            readingSession = false;
            int index = folders.SelectedIndex;
            if (detected.TryGetValue(index, out var file) && !sessions.ContainsKey(index))
            {
                var layouts = await ReadLayouts(file.FullName);
                if (layouts == null) return;
                sessions[index] = layouts[0];
            }
            status.Text = sessions.TryGetValue(index, out var layout)
                ? $"{layout.Windows.Count} windows   ·   {layout.Count} tabs   ·   {layout.Pins} pinned. Each new window loads its selected tab. Matching windows are skipped."
                : profileStatus;
            Enable();
        };
        void AddGroup(string label,List<Link> links)
        {
            groups.Add(links);
            folders.Items.Add(label+(links.Count>0?$"   ·   {links.Count}":""));
        }
        void AddSessions(List<SessionImport> layouts)
        {
            int first = groups.Count;
            foreach (var layout in layouts)
            {
                sessions.Add(groups.Count, layout);
                AddGroup($"{layout.Name}   ·   {layout.Windows.Count} windows", []);
            }
            // Selecting a standalone session should not silently import the
            // auto-detected profile's bookmarks, history, settings or add-ons.
            foreach (var option in new[] { bookmarks, history, preferences, extensions }) option.Checked = false;
            folders.SelectedIndex = first;
        }
        var tabsFile=ActionButton("Tabs file…",async ()=>{
            using var file=new OpenFileDialog{Filter="Sessions, links or bookmarks|*.json;*.jsonlz4;*.baklz4;Session_*;*.txt;*.html;*.htm|All files|*.*"};
            if(file.ShowDialog(f)!=DialogResult.OK)return;
            try{
                if (ChromiumSession.IsSession(file.FileName) || SessionImport.Compressed(file.FileName) || Path.GetExtension(file.FileName).Equals(".json", StringComparison.OrdinalIgnoreCase))
                {
                    var layouts = await ReadLayouts(file.FileName);
                    if (layouts != null) AddSessions(layouts);
                    return;
                }
                if(new FileInfo(file.FileName).Length>16777216)throw new IOException("File exceeds 16 MB.");
                var links=Path.GetExtension(file.FileName).Equals(".txt",StringComparison.OrdinalIgnoreCase)
                    ?File.ReadLines(file.FileName).Select(s=>s.Trim()).Where(Address.Web).Select(s=>new Link("",s)).ToList()
                    :BookmarkFile.Parse(File.ReadAllText(file.FileName)).ToList();
                if(links.Count==0)throw new InvalidDataException("No web links found.");
                AddGroup(file.SafeFileName,links);
                folders.SelectedIndex=groups.Count-1;
            }catch(Exception ex){MessageBox.Show(f,ex.Message,"Tabs");}
        },436,283,142);
        void Loading()
        {
            selection++;
            readingSession = false;
            loading=true;
            import.Enabled=tabsFile.Enabled=folders.Enabled=false;
            foreach(var box in new[]{bookmarks,history,preferences,extensions})box.Enabled=false;
            status.Text="Reading profile…";
        }
        void Preview(BrowserImport result)
        {
            snapshot=result;
            void Row(CheckBox box,string name,int count){
                box.Text=name+"   ·   "+count;
                box.Checked=box.Enabled=count>0;
            }
            Row(bookmarks,"Bookmarks and folders",result.Bookmarks.Count+result.Folders.Count);
            Row(history,"History   ·   up to 5,000 addresses per profile",result.History.Count);
            Row(preferences,"Global settings   ·   search engine, bookmarks bar, download prompts",result.Preferences);
            Row(extensions,"Chrome Web Store extensions   ·   review permissions before installing",result.Extensions.Count);
            detected.Clear();sessions.Clear();groups.Clear();folders.BeginUpdate();folders.Items.Clear();
            AddGroup("Do not add tabs",[]);
            foreach (var file in result.SessionFiles)
            {
                detected.Add(groups.Count, file);
                string label = ChromiumSession.IsSession(file.Name) ? "Chromium session" : file.Name switch
                {
                    "sessionstore.jsonlz4" => "Saved session",
                    "previous.jsonlz4" => "Previous session",
                    "recovery.baklz4" => "Recovery backup",
                    _ => "Recovery session"
                };
                AddGroup($"{label}   ·   {file.LastWriteTime:g}", []);
            }
            if(result.Startup.Count>0)AddGroup("Startup pages",result.Startup);
            foreach(var g in result.Bookmarks.GroupBy(x=>x.Group))AddGroup(g.Key==""?"Unfiled bookmarks":g.Key,g.ToList());
            folders.SelectedIndex=0;folders.EndUpdate();
            profileStatus=status.Text=result.Warnings.Count>0?"Could not read "+string.Join(", ",result.Warnings)+". Close the source browser and rescan.":
                profiles.SelectedIndex<0?"No profiles found. Try a tabs file or import a bookmarks HTML file.":
                "Existing items are kept. Tabs load only when selected. Unavailable categories are grayed out.";
            if (result.SessionFiles.Count > 0)
                profileStatus = status.Text = $"{result.SessionFiles.Count} session files found. Choose one under Tabs to preview its windows. " + (result.Warnings.Count > 0 ? profileStatus : "");
            loading=false;
            folders.Enabled=tabsFile.Enabled=true;
            Enable();
        }
        profiles.SelectedIndexChanged+=async (_,_)=>{
            if(profiles.SelectedItem is not BrowserProfile source)return;
            int ticket=++generation;
            Loading();
            var result=await Task.Run(()=>BrowserImport.Read(source));
            if(f.IsDisposed||ticket!=generation)return;
            Preview(result);
#if SMOKE
            if (source.Firefox)
            {
                if (detected.Count != 1) throw new Exception("Missing automatic session detection");
                folders.SelectedIndex = 1;
                if (readingSession && import.Enabled) throw new Exception("Session preview race");
                while (readingSession) await Task.Delay(30);
                if (!import.Enabled || !status.Text.Contains("3 tabs")) throw new Exception("Firefox preview");
                f.Refresh();
                using var capture = new Bitmap(f.Width,f.Height);
                f.DrawToBitmap(capture,f.ClientRectangle);
                capture.Save("panel-firefox-import.png",System.Drawing.Imaging.ImageFormat.Png);
                f.Close();
                return;
            }
            folders.SelectedIndex = 1;
            while (readingSession) await Task.Delay(30);
            if (sessions[1].Count != 3 || sessions[1].Windows.Count != 2) throw new Exception("Chromium session preview");
            CaptureControls(f,"chromium-import");
            folders.SelectedIndex=2;
            f.Refresh();
            using var image=new Bitmap(f.Width,f.Height);
            f.DrawToBitmap(image,f.ClientRectangle);
            image.Save("panel-import.png",System.Drawing.Imaging.ImageFormat.Png);
            if(!import.Enabled || groups[2].Count!=2 || !bookmarks.Checked || !preferences.Checked || history.Checked)
                throw new Exception("Browser import preview");
            string export = Path.Combine(Program.Root,"Work.json");
            File.WriteAllText(export, """{"name":"Work","windows":[{"tabs":[{"url":"https://one.example/","pinned":true}]},{"tabs":[{"url":"https://two.example/"}]}]}""");
            AddSessions(SessionImport.Read(export, session));
            if (!import.Enabled || bookmarks.Checked || preferences.Checked || !status.Text.Contains("2 windows"))
                throw new Exception("Session import preview");
            f.Refresh();
            f.DrawToBitmap(image,f.ClientRectangle);
            image.Save("panel-session-import.png",System.Drawing.Imaging.ImageFormat.Png);
            profiles.SelectedIndex = 1;
#endif
        };
        async void Scan()
        {
            int ticket=++generation;
            Loading();
            profiles.Enabled=false;
#if SMOKE
            var mock=Directory.CreateDirectory(Path.Combine(Program.Root,"Google","Chrome","User Data","Default")).FullName;
            File.WriteAllText(Path.Combine(mock,"Bookmarks"),"""{"roots":{"bar":{"name":"My tabs","children":[{"name":"One","url":"https://one.example/"},{"name":"Two","url":"https://two.example/"}]}}}""");
            File.WriteAllText(Path.Combine(mock,"Preferences"),"""{"bookmark_bar":{"show_on_all_tabs":true}}""");
            var chromeSessions = Directory.CreateDirectory(Path.Combine(mock,"Sessions")).FullName;
            File.WriteAllBytes(Path.Combine(chromeSessions,"Session_12345"),ChromiumFixture.Build());
            var firefox = Directory.CreateDirectory(Path.Combine(Program.Root,"Mozilla","Firefox","Profiles","Example")).FullName;
            File.WriteAllBytes(Path.Combine(firefox,"places.sqlite"), []);
            File.WriteAllBytes(Path.Combine(firefox,"sessionstore.jsonlz4"), FirefoxFixture.Session());
            var result=await Task.Run(()=>BrowserProfile.Detect(Program.Root,Program.Root));
#else
            var result=await Task.Run(()=>BrowserProfile.Detect(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)));
#endif
            if(f.IsDisposed||ticket!=generation)return;
            profiles.Items.Clear();
            profiles.Items.AddRange(result.ToArray());
            profiles.Enabled=result.Count>0;
            if(result.Count>0)profiles.SelectedIndex=0;
            else Preview(new());
        }
        ActionButton("Rescan",Scan,446,75,132);
        f.Shown+=(_,_)=>Scan();
        Loading();
        if(f.ShowDialog(this)!=DialogResult.OK){next?.Invoke();return;}
        if(!SameProfile(profile)||loading||readingSession)return;
        sessions.TryGetValue(folders.SelectedIndex, out var layout);
        var windows = layout?.MissingWindows(Program.Open.Select(browser => browser.session)) ?? [];
        if (windows.Count > 10 && !Confirm($"Open {windows.Count} new windows?")) return;
        var tabsToAdd=groups[folders.SelectedIndex];
        string summary=snapshot.Merge(data,session,bookmarks.Checked,history.Checked,preferences.Checked,tabsToAdd);
        Program.Dirty=true;
        RefreshFavorites();
        foreach(var window in Program.Open.ToArray())window.LayoutFrame();
        RefreshTabs();
        if (layout != null)
        {
            int opened = 0;
            int added = 0;
            try
            {
                foreach (var window in windows)
                {
                    Program.Window(window);
                    opened++;
                    added += window.Tabs.Count;
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(this,$"{opened} windows opened. Retry to restore the remaining windows. {error.Message}","Session import");
                return;
            }
            summary += $"\n{opened} new windows   ·   {added} restored tabs   ·   {layout.Windows.Count - opened} matching windows skipped";
        }
        if(extensions.Checked)ExtensionTask(()=>MigrateAddons(snapshot,profile,summary));
        else MessageBox.Show(this,summary,"Import complete");
    }

    async Task MigrateAddons(BrowserImport snapshot,string name,string summary)
    {
        var target=await ExtensionProfile(name);
        int added=0, existing=0;
        foreach(var (id,title) in snapshot.Extensions){
            if(!SameProfile(name))return;
            if((await target.GetBrowserExtensionsAsync()).Any(x=>x.Id==id)){existing++;continue;}
            if(!SameProfile(name))return;
            await InstallFromStore(target,id);
            if(!SameProfile(name))return;
            var installed=(await target.GetBrowserExtensionsAsync()).FirstOrDefault(x=>x.Id==id);
            if(!SameProfile(name))return;
            if(installed!=null){
                added++;
                if(snapshot.Pinned.Contains(id)){
                    library.ExtensionPins[id]=installed.Name;
                    data.Toolbar=true;Program.Dirty=true;LayoutFrame();
                }
            }else if(added+existing+1<snapshot.Extensions.Count && !Confirm("Continue reviewing the remaining extensions?"))break;
        }
        if(!SameProfile(name))return;
        MessageBox.Show(this,summary+"\n"+added+" extensions added, "+existing+" already installed, "+(snapshot.Extensions.Count-added-existing)+" skipped.\nUse Restore extension… for settings backups.","Browser import");
    }
    void RestoreAddon()=>ExtensionTask(async ()=>{
        var name=session.Profile;
        var target=await ExtensionProfile(name);
        var items=(await target.GetBrowserExtensionsAsync()).Where(x=>x.IsEnabled && PagesFor(target,x.Id).Options!=null).ToList();
        if(!SameProfile(name))return;
        if(items.Count==0){MessageBox.Show(this,"Install an extension with an options page first.","Restore extension");return;}
        Pick("Choose an extension to open its restore tools",items,x=>x.Name,x=>{
            if(PagesFor(target,x.Id).Options is {} page)
                ExtensionTask(()=>ShowExtension(target,x,page,true,this));
        });
    });
}
