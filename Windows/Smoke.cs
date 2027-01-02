#if SMOKE
namespace Search;

partial class Browser
{
    // Isolated build for the Windows runner. No real user profile or external site.
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr WindowFromPoint(Point point);
    [System.Runtime.InteropServices.DllImport("user32.dll",ExactSpelling=true)]
    static extern IntPtr SendMessageW(IntPtr handle,uint message,IntPtr w,IntPtr l);
    bool testOutsideClick;
    bool? selectionMenuAllowsUrl;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool IsChild(IntPtr parent,IntPtr child);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr handle,uint message,IntPtr w,IntPtr l);
    static void CheckTypography()
    {
        foreach (int dpi in new[] { 96, 120, 144, 192 })
        {
            int U(int n) => (int)Math.Round(n * dpi / 96d);
            using var bitmap = new Bitmap(U(230), U(116));
            bitmap.SetResolution(dpi,dpi);
            using var g = Graphics.FromImage(bitmap);
            g.Clear(Color.White);
            using var text = Typography.Medium(9.75f);
            using var title = Typography.Heading(12.75f);
            using var tab = Typography.Medium(13f*dpi/96f,GraphicsUnit.Pixel);
            if(!text.Name.StartsWith("Inter"))throw new Exception("Missing Inter Medium");
            var labels = new[] { "Geral", "Privacidade e segurança", "Configurações", "Histórico de uma página com um título muito longo" };
            for(int i=0;i<labels.Length;i++)
            {
                var box = new Rectangle(U(32),U(i*29),U(187),U(28));
                Symbols.Draw(g, Symbols.Sections[i],new Rectangle(U(8),box.Top+U(6),U(16),U(16)),Color.Black);
                int coverage=0;
                for(int y=box.Top;y<box.Bottom;y++)
                for(int x=0;x<box.Left;x++){
                    if(bitmap.GetPixel(x,y).R==255)continue;
                    if(x<U(8)||x>=U(8)+U(16)||y<box.Top+U(6)||y>=box.Top+U(6)+U(16))
                        throw new Exception("Icon outside bounds at "+dpi);
                    coverage++;
                }
                if(coverage<U(10))throw new Exception("Missing icon at "+dpi);
                InterfaceText.Draw(g,labels[i],i==0?title:i==2?tab:text,box,Color.Black,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
                int soft=0,solid=0;
                for(int y=box.Top;y<box.Bottom;y++)
                for(int x=box.Left;x<bitmap.Width;x++)
                {
                    Color c=bitmap.GetPixel(x,y);
                    if(x>=box.Right && c.R<255)throw new Exception("Overflow at "+dpi);
                    if(!SystemInformation.HighContrast && (c.R!=c.G||c.G!=c.B))throw new Exception("Colored fringe at "+dpi);
                    if(c.R<100)solid++;
                    if(c.R>25 && c.R<230)soft++;
                }
                if(soft<10||solid<10)throw new Exception("Missing text coverage at "+dpi+" "+labels[i]);
            }
            bitmap.Save("panel-dpi-"+dpi+".png",System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    public async Task Smoke()
    {
        async Task WaitFor(Func<bool> ready,[System.Runtime.CompilerServices.CallerLineNumber] int line=0)
        {
            File.AppendAllText("trace.log","Wait at line "+line+"\n");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(35));
            while (!ready()) {
                if(timeout.IsCancellationRequested)throw new TimeoutException($"Line {line}: {web?.DocumentTitle}, loading={active?.Loading}");
                await Task.Delay(50);
            }
        }
        using(var iconSample=new Bitmap(32,32))
        {
            using(var brush=Graphics.FromImage(iconSample))brush.Clear(Color.Blue);
            var iconTab=new Page{Url="https://example.org/"};
            var hidden=new Page{Private=true,Url=iconTab.Url};
            SaveIcon(iconTab,iconSample); SaveIcon(hidden,iconSample);
            if(hidden.IconPixels!=null || TabImage(iconTab) is not Bitmap restored || restored.GetPixel(5,5).B!=255)
                throw new Exception("Restored icon");
            DropIcon(iconTab);
        }
        if (live.Count != 0) throw new Exception("Blank tab created a renderer");
        void CaptureFrame(string name){
            using var bitmap=new Bitmap(ClientSize.Width,ClientSize.Height);
            using (var surface=Graphics.FromImage(bitmap))surface.Clear(BackColor);
            DrawToBitmap(bitmap,ClientRectangle);
            if(own!=null)own.DrawToBitmap(bitmap,stage.Bounds);
            // WM_PRINT paints child controls back-to-front differently from the desktop.
            if(address.Visible)address.DrawToBitmap(bitmap,address.Bounds);
            bitmap.Save(name+".png",System.Drawing.Imaging.ImageFormat.Png);
        }
        // The hosted test desktop can be 1024 wide. Request the reference bounds
        // without an interactive sizing pass limiting the window to the work area.
        if(!SetWindowPos(Handle,IntPtr.Zero,0,0,Px(1180),Px(780),0x414))throw new Exception("Window placement");
        RoundWindow();
        if(corners.Any(c=>!c.Visible))throw new Exception("Missing corner layer");
        foreach(int radius in new[]{10,12,15,20}){
            var alpha=Enumerable.Range(0,radius).Select(x=>PageCorner.Coverage(radius,x,0)).ToArray();
            if(alpha[0]!=255||alpha[^1]>=10||!alpha.Any(a=>a>10&&a<245)||!alpha.SequenceEqual(alpha.OrderDescending()))throw new Exception("Corner coverage "+radius);
        }
        if(!Font.Name.StartsWith("Inter") || !input.Font.Name.StartsWith("Inter"))throw new Exception("Bundled Inter not active: "+Font.Name);
        CheckTypography();
        foreach(bool update in new[]{false,true})
        foreach(bool dark in new[]{false,true})
        {
            bool systemDark = update ? !dark : dark;
            string preference = systemDark ? "Claro" : "Escuro";
            if (DropWindow.UseDark(true,"Sistema",systemDark)!=systemDark) throw new Exception("System update theme");
            using var prompt=new DropWindow(Updates.Current,update,true,true,true,preference);
            prompt.Show(this);
            prompt.TestDrop((update?"update":"install")+(dark?"-dark":"-light"),systemDark);
            prompt.Close();
        }
        var originalTheme=data.Theme;
        data.Theme="Claro";Theme();LayoutFrame();
        var empty=current;
        CaptureFrame("blank");
        if(extensionController!=null)throw new Exception("Eager extension controller");
        var emptyProfile=await ExtensionProfile(session.Profile);
        if(!SameProfile(emptyProfile.ProfileName)||emptyProfile.IsInPrivateModeEnabled)throw new Exception("Incorrect extension profile");
        var initialIds=(await emptyProfile.GetBrowserExtensionsAsync()).Select(x=>x.Id).ToHashSet();
        if(address.Top!=Px(335))throw new Exception("Address height "+address.Top);
        using(var homeImage=new Bitmap("blank.png")){
            var left=homeImage.GetPixel(address.Left-1,address.Top);
            var right=homeImage.GetPixel(address.Left,address.Top);
            if(Math.Abs(left.R-right.R)>2)throw new Exception("Discontinuous address shadow");
        }
        var homeExamples=new[]{"Design","News","Reading","Travel"}.Select(name=>new Link(name,"https://"+name.ToLowerInvariant()+".example/","Home")).ToArray();
        library.Bookmarks.AddRange(homeExamples);HomeLayout();
        if(!tiles.Visible||tiles.Controls.Count!=4)throw new Exception("Home bookmarks");
        CaptureFrame("sidebar-home");
        library.Bookmarks.RemoveAll(l=>homeExamples.Contains(l));HomeLayout();
        if(stage.Left!=Px(232)||stage.Top!=Px(8)||tabs.Top!=Px(52))throw new Exception("Card layout");
        foreach(bool dark in new[]{false,true})
        {
            data.Theme=dark?"Escuro":"Claro";Theme();
            void Single(string name, Action? show=null)
            {
                session.Tabs.Clear();empty=new Page();session.Tabs.Add(empty);SelectPage(empty);
                show?.Invoke();
                CaptureFrame(dark?"panel-"+name.ToLowerInvariant()+"-dark":name=="settings"?name:"panel-"+name);
            }
            if(dark)Single("blank");
            Single("settings",Settings);
            if(dark){
                var options=own!.Controls.OfType<BufferedPanel>().SelectMany(c=>c.Controls.OfType<SettingButton>()).ToList();
                ImportBrowser();
                if(!File.Exists("panel-import.png"))throw new Exception("Import preview missing");
                options.First(b=>b.AccessibleName=="Appearance").PerformClick();
                var originalBounds=Bounds;
                var layout=(session.Side,data.Toolbar,data.WindowButtonsRight);
                session.Side=false;data.Toolbar=true;data.WindowButtonsRight=true;LayoutFrame();
                for(int cycle=0;cycle<2;cycle++){
                    FullScreen();
                    await Task.Delay(100);
                    FullScreen();
                    await Task.Delay(100);
                    if(own.Bounds!=stage.ClientRectangle || own.HorizontalScroll.Visible || own.VerticalScroll.Visible ||
                        own.Controls.OfType<BufferedPanel>().Any(panel=>panel.HorizontalScroll.Visible || panel.VerticalScroll.Visible))
                        throw new Exception("Unexpected scrollbars after full screen "+own.Bounds+" "+stage.ClientRectangle);
                }
                CaptureFrame("panel-fullscreen-return");
                // Reproduce the native restore rectangle being overwritten by a
                // monitor refit, even on the single-display hosted runner.
                var work = Screen.FromControl(this).WorkingArea;
                Bounds = new Rectangle(work.Left+34,work.Top+38,Math.Min(848,work.Width-80),Math.Min(596,work.Height-80));
                var normalFrame = Bounds;
                void DoubleClickCaption(Control bar, Point point)
                {
                    int pos = (point.Y << 16) | point.X;
                    SendMessage(bar.Handle, 0x201, 1, pos);
                    SendMessage(bar.Handle, 0x202, 0, pos);
                    SendMessage(bar.Handle, 0x203, 1, pos);
                    SendMessage(bar.Handle, 0x202, 0, pos);
                }
                foreach (bool right in new[] { false, true })
                {
                    data.WindowButtonsRight = right;
                    LayoutFrame();
                    var spot = new Point(tabs.Width - Px(12), tabs.Height / 2);
                    if (!tabs.IsEmptyAt(spot)) throw new Exception("No empty tab strip space for caption test");
                    DoubleClickCaption(tabs, spot);
                    await Task.Delay(100);
                    if (full || WindowState != FormWindowState.Maximized) throw new Exception("Caption did not maximize");
                    DoubleClickCaption(tabs, new Point(tabs.Width - Px(12), tabs.Height / 2));
                    await Task.Delay(100);
                    if (full || WindowState != FormWindowState.Normal || Bounds != normalFrame)
                        throw new Exception("Caption did not restore bounds");
                }
                File.AppendAllText("compatibility.log","Caption double click restored normal bounds with left and right buttons OK"+Environment.NewLine);
                foreach (bool maximized in new[]{false,true})
                {
                    if (maximized) WindowState=FormWindowState.Maximized;
                    FullScreen();
                    await Task.Delay(120);
                    if (WindowState!=FormWindowState.Maximized || stage.Bounds!=ClientRectangle)
                        throw new Exception("Fullscreen content did not cover the client");
                    WindowState=FormWindowState.Normal;
                    Bounds=Screen.FromControl(this).Bounds;
                    WindowState=FormWindowState.Maximized;
                    await Task.Delay(100);
                    FullScreen();
                    await Task.Delay(100);
                    if (maximized && WindowState!=FormWindowState.Maximized)
                        throw new Exception("Lost maximized state on fullscreen exit");
                    WindowState=FormWindowState.Normal;
                    await Task.Delay(100);
                    if (Bounds!=normalFrame || own.Bounds!=stage.ClientRectangle ||
                        own.HorizontalScroll.Visible || own.VerticalScroll.Visible)
                        throw new Exception($"Fullscreen restore expected {normalFrame}, got {Bounds}, maximized={maximized}");
                }
                File.AppendAllText("compatibility.log","Fullscreen refit restored normal and maximized window geometry OK"+Environment.NewLine);
                (session.Side,data.Toolbar,data.WindowButtonsRight)=layout;
                Bounds=originalBounds;LayoutFrame();
                var search=ownSearch!;
                search.Text="toolbar";
                var clear=search.Parent!.Controls.OfType<SettingButton>().Single();
                if(!clear.Visible)throw new Exception("Missing clear button");
                CaptureFrame("panel-filter");
                clear.PerformClick();
                if(search.TextLength!=0 || clear.Visible)throw new Exception("Clear search");
                var passwords=options.First(b=>b.AccessibleName=="Passwords");
                passwords.Hot=true;
                CaptureFrame("panel-appearance-hover");passwords.Hot=false;
                using var appearance = new Bitmap("panel-appearance-hover.png");
                var flat = appearance.GetPixel(stage.Right-Px(50),stage.Bottom-Px(55));
                if(flat.ToArgb()!=paper.ToArgb())throw new Exception("Unexpected settings background "+flat);
                options.First(b=>b.AccessibleName=="Passwords").PerformClick();
                CaptureFrame("panel-passwords");
                options.First(b=>b.AccessibleName=="Privacy").PerformClick();
                CaptureFrame("panel-privacy");
                options.First(b=>b.AccessibleName=="General").PerformClick();
            }
            Single("History",History);
            Single("Bookmarks",Bookmarks);
            if(!dark){
                library.BookmarkFolders.Add("Example");
                History();Bookmarks();
                var folders=own!.Controls.OfType<AddressSurface>().SelectMany(c=>c.Controls.OfType<ListBox>()).Single();
                if(folders.Items.Count!=1 || folders.Items[0] is not Link{Group:"Example",Url:""} || library.Bookmarks.Count!=0)throw new Exception("Empty folder after reopen");
                CaptureFrame("panel-folder");
                library.BookmarkFolders.Clear();
            }
            Single("Downloads",Downloads);
            Settings();History();Bookmarks();Downloads();
            if(live.Count!=0 || session.Tabs.Count!=4 || own==null)throw new Exception("Internal tabs");
        }
        data.Theme="Claro";data.Cards=false;
        session.Tabs.Clear();empty=new Page();session.Tabs.Add(empty);SelectPage(empty);Theme();LayoutFrame();
        session.Tabs.Clear();
        foreach(string letter in new[]{"X","N","F","S"})session.Tabs.Add(new Page{Title=letter,Pinned=true});
        foreach(string title in new[]{"Office Commun","Mac Studio — Apple","driceroland · GitHub","Are.na"})session.Tabs.Add(new Page{Title=title});
        current=session.Tabs[4];
        current.Url="https://office.example/";
        editing=false;
        address.Hide();
        RefreshTabs();
        void CheckToggle(){
            var button=compactButton;
            var center=button.PointToScreen(new Point(button.Width/2,button.Height/2));
            if(!button.Visible || button.Parent!.GetChildAtPoint(button.Parent.PointToClient(center))!=button ||
                chrome.GetChildAtPoint(chrome.PointToClient(center))!=button.Parent)
                throw new Exception("Sidebar toggle obscured");
        }
        CheckToggle();
        async Task CheckDrag(string fileName){
            var before=session.Tabs[4];
            tabs.TestDrag(4,6,false);
            await Task.Delay(135);
            CaptureFrame(fileName);
            tabs.TestDrag(4,6,true);
            if(session.Tabs[6]!=before)throw new Exception("Drop order "+fileName);
            tabs.TestDrag(6,4,false);tabs.TestDrag(6,4,true);
            if(session.Tabs[4]!=before)throw new Exception("Reverse order "+fileName);
            tabs.TestDrag(4,5,false);
            tabs.TestDrag(4,6,true,6);
            if(SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast && !tabs.IsLanding)
                throw new Exception("Missing landing "+fileName);
            await Task.Delay(240);
            if(tabs.IsLanding)throw new Exception("Landing did not finish "+fileName);
            if(session.Tabs[6]!=before)throw new Exception("Release coordinate "+fileName);
            tabs.TestDrag(6,4,false);
            tabs.TestDrag(6,4,true);
        }
        data.ReduceAnimations = true;
        tabs.TestDrag(4,5,false);
        tabs.TestDrag(4,6,true,6);
        if(tabs.IsLanding)throw new Exception("Reduced motion drag");
        tabs.TestDrag(6,4,false); tabs.TestDrag(6,4,true);
        data.ReduceAnimations = false;
        var previousLayout=(session.Side,session.SideIcons,data.BookmarksBar,data.BookmarksInIcons,data.HorizontalPinFolders);
        session.Side=session.SideIcons=data.BookmarksBar=true;
        data.BookmarksInIcons=false; LayoutFrame();
        if(favorites.Visible)throw new Exception("Compact bookmarks visible");
        data.BookmarksInIcons=true; LayoutFrame();
        if(!favorites.Visible)throw new Exception("Compact bookmarks hidden");
        session.Side=false;data.HorizontalPinFolders=true;
        var testPins=new List<Page>{new(){Pinned=true,PinRow=true,Group="Test"},new(){Pinned=true,PinRow=true,Group="Test"}};
        ToggleGroup(testPins[0]);
        if(DisplayGroups(testPins).Count!=1)throw new Exception("Horizontal folder");
        ToggleGroup(testPins[0]);
        testPins[0].Title="Design System"; testPins[1].Title="Typography";
        foreach (var pin in testPins) pin.Group="Design";
        session.Tabs.AddRange(testPins);
        session.SideIcons=false;
        LayoutFrame(); RefreshTabs();
        var rows42=DisplayGroups(session.Visible);
        if (rows42[4] is not PinHeader {Members.Count:2} || rows42[5]!=testPins[0]) throw new Exception("Folder order");
        CaptureFrame("panel-folders-horizontal");
        session.Side=true; LayoutFrame(); RefreshTabs();
        CaptureFrame("panel-folders-sidebar");
        data.SpaceNameAboveTabs=data.CollapseSpacePins=true;
        LayoutFrame();
        if (!spaceHeader.Visible || !favorites.Visible) throw new Exception("Missing space header");
        CaptureFrame("panel-space-open");
        spaceHeader.PerformClick();
        if (!PinsCollapsed || favorites.Visible || !session.Visible.Contains(testPins[0])) throw new Exception("Fold space");
        CaptureFrame("panel-space-folded");
        spaceHeader.PerformClick();
        if (PinsCollapsed || !favorites.Visible) throw new Exception("Expand space");
        data.SpaceNameAboveTabs=data.CollapseSpacePins=false;
        LayoutFrame();
        ToggleGroup(testPins[0]);
        if(DisplayGroups(session.Visible).Contains(testPins[1])) throw new Exception("Sidebar folder collapse");
        var draggedPin=session.Tabs[4];
        tabs.TestDrag(5,4,false); tabs.TestDrag(5,4,true);
        if (!draggedPin.Pinned || draggedPin.Group!="Design" || DisplayGroups(session.Visible).Contains(draggedPin))
            throw new Exception("Drop into closed folder");
        await Task.Delay(270);
        CaptureFrame("panel-folders-closed");
        UndoGroup();
        if (session.Tabs[4]!=draggedPin || draggedPin.Pinned || draggedPin.Group!="") throw new Exception("Folder undo");
        ToggleGroup(testPins[0]);
        var work44=new Page{Pinned=true,PinRow=true,Group="Work",Title="Notes"};
        var loose44=new Page{Pinned=true,PinRow=true,Title="Calendar"};
        session.Tabs.AddRange([work44,loose44]);
        ToggleGroup(work44);
        tabs.TestDrag(8,4,false,-10);
        tabs.TestDrag(8,4,true,-10);
        if (loose44.Group!="" || session.Tabs.IndexOf(loose44)+1!=session.Tabs.IndexOf(testPins[0])) throw new Exception("Row before folder");
        UndoGroup();
        var before44=session.Tabs.ToArray();
        var selected44=current;
        tabs.TestDrag(4,7,false);
        await Task.Delay(130);
        CaptureFrame("panel-folder-moving");
        tabs.TestDrag(4,7,true);
        await Task.Delay(270);
        if (!session.Tabs.TakeLast(4).SequenceEqual(new[]{work44,testPins[0],testPins[1],loose44}) ||
            current!=selected44 || !FoldedGroup(work44)) throw new Exception("Move open folder past closed folder");
        CaptureFrame("panel-folder-moved");
        UndoGroup();
        if(!session.Tabs.SequenceEqual(before44)) throw new Exception("Undo folder reorder");
        session.Side=false; LayoutFrame(); RefreshTabs();
        tabs.TestDrag(7,5,false); tabs.TestDrag(7,5,true);
        await Task.Delay(260);
        if (DisplayGroups(session.Visible)[4] is not PinHeader {Group:"Work"} ||
            !FoldedGroup(work44)) throw new Exception("Move closed folder over child");
        CaptureFrame("panel-folder-row");
        UndoGroup();
        ToggleGroup(work44);
        session.Tabs.Remove(work44);session.Tabs.Remove(loose44);
        session.Side=true;
        session.SideIcons=true;
        if (DisplayGroups(session.Visible).Any(p=>p is PinHeader)) throw new Exception("Compact folder");
        foreach(var pin in testPins) session.Tabs.Remove(pin);
        (session.Side,session.SideIcons,data.BookmarksBar,data.BookmarksInIcons,data.HorizontalPinFolders)=previousLayout;
        LayoutFrame();
        var beforeCancel=session.Tabs.ToArray();
        tabs.TestCancelClose(4);
        if(!session.Tabs.SequenceEqual(beforeCancel)) throw new Exception("Cancelled close changed tabs");
        CaptureFrame("sidebar");
        var otherSpace=new Page{Space="Reading"};
        session.Tabs.Add(otherSpace);
        library.Routes["office.example"]=session.Space;
        var former=session.Space;
        EditSpace();
        if(session.Space!="Studio" || current.Space!="Studio" || library.Routes["office.example"]!="Studio" ||
            foot.Look?.Symbol!="paintbrush" || !SpaceNames().SequenceEqual(new[]{"Reading","Studio"}))
            throw new Exception("Space editor did not update profile");
        if(tabs.BackColor.B<=tabs.BackColor.R || stage.BackColor!=paper)throw new Exception("Space tint escaped frame");
        if(foot.Look?.Gradient is not {Middle:not null,Angle:180,Grain:true,Strength:2} || wash==null || !tabs.GradientBackground)throw new Exception("Gradient editor failed");
        CaptureFrame("sidebar-space");
        data.Theme="Escuro";Theme();LayoutFrame();
        if(tabs.BackColor.B<=tabs.BackColor.R || stage.BackColor!=paper)throw new Exception("Dark space tint");
        CaptureFrame("sidebar-space-dark");
        data.Theme="Claro";Theme();LayoutFrame();
        var spaceMenu=Popup();PopulateSpaces(spaceMenu);CaptureMenu(spaceMenu,"spaces","Edit Space…");
        if(!Command(Keys.Alt|Keys.D1,out var firstSpace))throw new Exception("Missing space shortcut");
        firstSpace();
        if(current!=otherSpace || foot.Look!=null || wash!=null || tabs.GradientBackground)throw new Exception("Space shortcut ordering");
        if(tabs.BackColor.ToArgb()!=paper.ToArgb())throw new Exception("Tint remained after switching to default");
        current=session.Tabs[4];panes.Clear();panes.Add(current);DismissAddress();session.Tabs.Remove(otherSpace);
        foreach(var t in session.Tabs)t.Space=former;
        session.Space=former;library.Routes.Remove("office.example");
        library.SpaceLooks.Clear();library.SpaceOrder.Clear();RefreshTabs();
        void CheckRightLights(string shot){
            data.WindowButtonsRight=true; LayoutFrame();
            var bar=rightLights;
            if(!bar.Visible || !head.HideLights || bar.Right!=ClientSize.Width ||
                bar.At(bar.Width-Px(67),Px(16))!=1 || bar.At(bar.Width-Px(44),Px(16))!=2 ||
                bar.At(bar.Width-Px(21),Px(16))!=0 || bar.At(0,Px(16))!=-1 ||
                (session.Side ? stage.Top<bar.Bottom || chrome.Top<bar.Bottom : foot.Right>bar.Left || tabs.Right>foot.Left))
                throw new Exception("Window controls overlap "+shot);
            CaptureFrame("sidebar-buttons-"+shot);
            data.WindowButtonsRight=false; LayoutFrame();
            if(bar.Visible||head.HideLights)throw new Exception("Window control reset");
        }
        CheckRightLights("side");
        void CheckTabStatus(string file){
            var before=current;
            var play=tabs.IsPlaying;var busy=tabs.IsLoading;
            var target=session.Tabs[5];
            var original=target.Title;
            target.Title="Mac Studio — Apple • Technical specifications and features";
            tabs.IsPlaying=p=>p==target || p==session.Tabs[0];
            tabs.IsLoading=p=>p==session.Tabs[6];
            tabs.TestSpeaker(5);
            if(!target.Muted||before!=current)throw new Exception("Background audio action selected tab");
            tabs.TestSpeaker(0);
            if(!session.Tabs[0].Muted||before!=current)throw new Exception("Pinned audio target");
            tabs.TestSpeaker(0);
            if(!Compact)tabs.TestCloseHover(5);
            CaptureFrame(file);
            tabs.TestSpeaker(5);
            if(target.Muted||before!=current)throw new Exception("Unmute changed selection");
            tabs.TestCloseHover(-1);
            target.Title=original;tabs.IsPlaying=play;tabs.IsLoading=busy;
            tabs.Invalidate();
        }
        CheckTabStatus("sidebar-status");
        tabs.TestCloseHover(5);CaptureFrame("sidebar-hover");tabs.TestCloseHover(-1);
        await CheckDrag("sidebar-drag");
        compactButton.PerformClick();
        if(!Compact || chrome.Width!=Px(52) || stage.Left!=Px(52) || !Snapshot().SideIcons)throw new Exception("Compact sidebar");
        CheckToggle();
        EndMorph();CaptureFrame("sidebar-icons");await CheckDrag("sidebar-drag-icons");
        CheckTabStatus("sidebar-status-icons");
        CheckRightLights("compact");
        data.Theme="Escuro";Theme();CaptureFrame("sidebar-icons-dark");
        data.Theme="Claro";Theme();
        compactButton.PerformClick();
        if(Compact || chrome.Width!=Px(232))throw new Exception("Expanded sidebar");
        void CaptureMenu(ContextMenuStrip popup,string name,string select){
            popup.Show(this,new Point(60,55));
            var item=popup.Items.OfType<ToolStripMenuItem>().Single(i=>i.Text==select);
            item.Select();popup.Update();
            using var image=new Bitmap(popup.Width,popup.Height);
            popup.DrawToBitmap(image,popup.ClientRectangle);
            image.Save("menu-"+name+".png",System.Drawing.Imaging.ImageFormat.Png);
            if (item.HasDropDownItems && !SystemInformation.HighContrast)
            {
                item.ShowDropDown();
                var child = item.DropDown;
                child.Update();
                if (child.Region == null || child.Region.IsVisible(0,0) || child.DropShadowEnabled)
                    throw new Exception("Unclipped submenu "+name);
                using var nested = new Bitmap(child.Width, child.Height);
                child.DrawToBitmap(nested,child.ClientRectangle);
                nested.Save("menu-child-"+name+".png",System.Drawing.Imaging.ImageFormat.Png);
                item.HideDropDown();
            }
            popup.Close();
        }
        data.Toolbar=true;LayoutFrame();
        if(!toolbar.Visible || toolbar.Bottom>stage.Top || keysBar[3].Width<Px(60))throw new Exception("Toolbar layout");
        var groupA=new Page{Title="One",Group="Work"};
        var groupB=new Page{Title="Two",Group="Work"};
        session.Tabs.AddRange([groupA,groupB]);ToggleGroup(groupA);
        if(DisplayGroups(session.Visible).Contains(groupB))throw new Exception("Fold group");
        ToggleGroup(groupA);session.Tabs.Remove(groupA);session.Tabs.Remove(groupB);
        var listedPin=new Page{Title="Design",PinLetter="D",Pinned=true,PinRow=true,Group="Work"};
        session.Tabs.Add(listedPin);RefreshTabs();
        CaptureFrame("sidebar-toolbar");
        session.Tabs.Remove(listedPin);RefreshTabs();
        data.Toolbar=false;LayoutFrame();
        CaptureMenu(AppMenu(),"app","View");
        CaptureMenu(ColumnMenu(),"column","New Tab");
        var tabMenu=Popup();PopulateTabMenu(tabMenu,current);
        CaptureMenu(tabMenu,"tab","Duplicate");
        var oldLook=data.Theme;
        data.Theme="Escuro";Theme();
        CaptureFrame("sidebar-dark"); CaptureMenu(AppMenu(),"dark","Tabs");
        CaptureMenu(AppMenu(),"settings","Settings…");
        CheckTabStatus("sidebar-status-dark");
        data.Theme=oldLook;Theme();
        if(stage.Left!=Px(232) || address.Visible || tabs.Top!=Px(42))throw new Exception($"Sidebar metrics {stage.Left}, {address.Visible}, {tabs.Top}");
        session.Side=false;LayoutFrame();
        CaptureFrame("horizontal");tabs.TestCloseHover(5);CaptureFrame("sidebar-hover-top");tabs.TestCloseHover(-1);await CheckDrag("sidebar-drag-top");
        CheckTabStatus("sidebar-status-top");
        CheckRightLights("top");
        session.Folded=true;LayoutFrame();
        if(stage.Bounds!=ClientRectangle || chrome.Visible)throw new Exception("Folded strip");
        session.Side=true;LayoutFrame();
        if(stage.Bounds!=ClientRectangle || chrome.Visible)throw new Exception("Folded column");
        shownFraction=1;PositionFold();
        if(!chrome.Visible || chrome.Left!=0 || stage.Left!=0)throw new Exception("Floating column");
        session.Folded=false;LayoutFrame();
        session.RightSide=true;session.SideWidth=288;LayoutFrame();
        if(stage.Left!=0 || stage.Right!=chrome.Left || chrome.Width!=Px(288))throw new Exception("Right column layout");
        CaptureFrame("sidebar-right");
        CheckRightLights("right");
        compactButton.PerformClick();
        if(stage.Right!=chrome.Left || chrome.Width!=Px(52))throw new Exception("Compact right");
        CheckToggle();
        CaptureFrame("sidebar-icons-right");
        compactButton.PerformClick();
        if(chrome.Width!=Px(288) || !session.RightSide)throw new Exception("Restore custom width");
        session.RightSide=false;session.SideWidth=232;LayoutFrame();
        data.Theme="Claro";data.Cards=true;Theme();LayoutFrame();CheckToggle();
        CaptureFrame("sidebar-expanded");
        if(!Command(Keys.Control|Keys.Alt|Keys.S,out var toggle))throw new Exception("Missing icon shortcut");
        toggle();CheckToggle();EndMorph();CaptureFrame("sidebar-compact");
        compactButton.PerformClick();CheckToggle();
        data.Theme=originalTheme;Theme();
        session.Tabs.Clear();session.Tabs.Add(empty);
        SelectPage(empty);LayoutFrame();
        if(!address.Visible || address.Width!=Px(560))throw new Exception("Address metrics");
        string file = Path.Combine(Program.Root,"article.html");
        File.WriteAllText(file,"<title>Search test</title><article>"+string.Concat(Enumerable.Repeat("<p>"+new string('a',400)+"</p>",5))+"</article>");
        var url = new Uri(file).AbsoluteUri;
        Navigate(url);
        await WaitFor(()=>web?.DocumentTitle=="Search test" && !active!.Loading);
        var previousListingUrl=current.Url;
        current.Url="https://chromewebstore.google.com/detail/test/"+new string('a',32); Arrange();
        if(!storeButton.Visible || active!.View.Top!=Px(38))throw new Exception("Missing store action");
        current.Url=previousListingUrl; Arrange();
        if(storeButton.Visible || active!.View.Top!=0)throw new Exception("Store action remained visible");
        if (await web!.ExecuteScriptAsync(Resource("reader.js"))!="\"read\"") throw new Exception("Reader");
        string site=Directory.CreateDirectory(Path.Combine(Program.Root,"fixture")).FullName;
        File.WriteAllText(Path.Combine(site,"index.html"),"<title>Local test</title><style>body{background:linear-gradient(155deg,#3858d8,#ff8652 16%,#c2ecff 26%,white)}</style><p class='ad-slot'>ad</p><p id='banner'>banner</p><main style='height:5000px'>article</main>");
        web.SetVirtualHostNameToFolderMapping("fixture.test",site,Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.DenyCors);
        library.For("fixture.test").Hidden.Add("#banner");
        await InstallStyles(current,web);
        ResourcesPanel();
        await CleanProfile();
        data.CpuRate = 2;
        data.NetworkKbps = 5000;
        if (!await ApplyLimits(active!)) throw new Exception("Failed to apply page limits");
        data.CpuRate = 1;
        data.NetworkKbps = 0;
        if (!await ApplyLimits(active!)) throw new Exception("Failed to reset page limits");
        await web.Profile.ClearBrowsingDataAsync(Microsoft.Web.WebView2.Core.CoreWebView2BrowsingDataKinds.DiskCache);
        var fixture=CrxFixture.Make();
        var package=StorePackage.Prepare(fixture.Bytes,fixture.Id,Path.Combine(Program.Root,"Extensions",web.Profile.ProfileName));
        var extension=await web.Profile.AddBrowserExtensionAsync(package.DirectoryPath);
        if(initialIds.Contains(fixture.Id)||extension.Id!=fixture.Id || !extension.IsEnabled || !(await emptyProfile.GetBrowserExtensionsAsync()).Any(x=>x.Id==fixture.Id))throw new Exception("Store extension identity");
        var pages=PagesFor(web.Profile,extension.Id);
        if(pages.Popup==null||pages.Options==null)throw new Exception("Missing manifest pages");
        library.ExtensionPins[extension.Id]=extension.Name;
        data.Toolbar=true;LayoutFrame();
        if(pinKeys.Count!=1 || pinKeys[0].Left<keysBar[3].Right)throw new Exception("Extension pin overlap");
        CaptureFrame("sidebar-extension");
        StartExtensionWalk();
        await WaitFor(()=>walkMenu!=null);
        if(!walkTargets.Any(t=>t.Id==extension.Id))throw new Exception("Extension shortcut list");
        walkMenu!.Close();
        if(walkSteps!=0)throw new Exception("Extension shortcut reset");
        // Two synthetic panels and a disabled extension share an isolated WebView profile.
        async Task<Microsoft.Web.WebView2.Core.CoreWebView2BrowserExtension> AddFixture(string name)
        {
            var item=CrxFixture.Make(manifest:$$"""
                {"name":"{{name}}","version":"1.0","manifest_version":3,"action":{"default_popup":"panel.html"},"permissions":["storage"]}
                """);
            var dir=StorePackage.Prepare(item.Bytes,item.Id,Path.Combine(Program.Root,"Extensions",web.Profile.ProfileName));
            return await web.Profile.AddBrowserExtensionAsync(dir.DirectoryPath);
        }
        var alphaPanel=await AddFixture("Alpha panel");
        var offPanel=await AddFixture("Beta disabled");
        await offPanel.EnableAsync(false);
        const Keys chord=Keys.Control|Keys.Shift|Keys.E;
        void NextPanel(bool repeat=false)=>WalkKey(Keys.E,Keys.Control|Keys.Shift,true,repeat);
        void ReleaseControl()=>WalkKey(Keys.ControlKey,Keys.None,false,false);
        BeginWalk(chord);
        NextPanel(true);
        ReleaseControl();
        await WaitFor(()=>walkMenu!=null);
        if(walkSteps!=0 || !walkTargets.Select(t=>t.Id).SequenceEqual(new[]{alphaPanel.Id,extension.Id}))
            throw new Exception("Single press, disabled row or order");
        NextPanel();
        if(walkMenu!=null)throw new Exception("Shortcut did not toggle closed");
        BeginWalk(chord);
        await WaitFor(()=>walkMenu!=null);
        NextPanel();
        NextPanel(true);
        if(!walkTargets[0].Row.Selected || walkSteps!=1)throw new Exception("Held key skipped first panel");
        NextPanel();
        if(!walkTargets[1].Row.Selected)throw new Exception("Did not skip disabled row");
        NextPanel();
        if(!walkTargets[0].Row.Selected)throw new Exception("Did not wrap");
        WalkKey(Keys.ShiftKey,Keys.Control,false,false);
        if(walkMenu==null || extensionPopup!=null)throw new Exception("Shift activated panel");
        walkMenu.Update();
        using(var capture=new Bitmap(walkMenu.Width,walkMenu.Height))
        {
            walkMenu.DrawToBitmap(capture,walkMenu.ClientRectangle);
            capture.Save("menu-extension-walk.png",System.Drawing.Imaging.ImageFormat.Png);
        }
        WalkKey(Keys.Escape,Keys.Control,true,false);
        ReleaseControl();
        if(walkMenu!=null || extensionPopup!=null)throw new Exception("Escape failed");
        BeginWalk(chord);
        NextPanel();
        WalkKey(Keys.Menu,Keys.Control|Keys.Shift|Keys.Alt,true,false);
        ReleaseControl();
        if(walkTab!=null)throw new Exception("Modifier did not cancel");
        BeginWalk(chord);
        NextPanel();
        NextPanel();
        ReleaseControl();
        await WaitFor(()=>extensionPopup?.Controls.OfType<Microsoft.Web.WebView2.WinForms.WebView2>()
            .Any(v=>v.CoreWebView2?.DocumentTitle=="Panel")==true);
        if(!extensionWindows.Keys.Any(k=>k.Item2==extension.Id) || extensionWindows.Count!=1)
            throw new Exception("Release opened wrong panel");
        await Task.Delay(250);
        extensionPopup!.Close();
        await offPanel.RemoveAsync();
        await alphaPanel.RemoveAsync();
        File.AppendAllText("compatibility.log","Extension walk: single, repeat, order, disabled, wrap, Shift, Escape, modifier, fast release and panel verified"+Environment.NewLine);
        var actions=await OpenExtensions(pinKeys[0],extension.Id,true)??throw new Exception("No extension menu");
        if(!actions.Items.OfType<ToolStripMenuItem>().Any(i=>i.Text=="Options…" && i.Enabled))throw new Exception("No options command");
        actions.Update();
        using(var capture=new Bitmap(actions.Width,actions.Height)){
            actions.DrawToBitmap(capture,actions.ClientRectangle);
            capture.Save("menu-extension.png",System.Drawing.Imaging.ImageFormat.Png);
        }
        var shortcuts = actions.Items.OfType<ToolStripMenuItem>().Single(i=>i.Text=="Keyboard shortcut");
        shortcuts.DropDownItems.OfType<ToolStripMenuItem>().Single(i=>i.Text=="Ctrl+Shift+7").PerformClick();
        actions.Close();
        if (!Command(ExtensionChord(7),out var launch)) throw new Exception("Extension shortcut missing");
        launch();
        await WaitFor(()=>!openingShortcut && extensionPopup!=null);
        library.ExtensionShortcuts.Remove(extension.Id);
        if(Command(ExtensionChord(7),out _)) throw new Exception("Extension shortcut not removed");
        File.AppendAllText("compatibility.log","Profile shortcut opened pinned extension and cleared successfully"+Environment.NewLine);
        var panel=extensionWindows.Values.Single();
        if(panel.Controls.OfType<Microsoft.Web.WebView2.WinForms.WebView2>().Single().CoreWebView2.DocumentTitle!="Panel")throw new Exception("Pinned panel failed");
        panel.Close();
        await ShowExtension(web.Profile,extension,pages.Options,true,keysBar[6]);
        var optionsHost=extensionWindows.Values.Single();
        if(optionsHost.FormBorderStyle!=FormBorderStyle.Sizable)throw new Exception("Options not resizable");
        var optionsView = optionsHost.Controls.OfType<Microsoft.Web.WebView2.WinForms.WebView2>().Single();
        // The fixture updates its title asynchronously after reading storage.
        // Check an unsaved form field independently of that callback.
        await optionsView.CoreWebView2.ExecuteScriptAsync("""
            const draft = document.createElement('input');
            draft.id = 'draft';
            draft.value = 'Pending edits';
            document.body.append(draft);
            """);
        await OpenExtensions(pinKeys[0],extension.Id);
        var transient = extensionPopup ?? throw new Exception("Missing panel beside options");
        if (extensionWindows.Count != 2) throw new Exception("Options replaced by panel");
        var originalTab = current;
        New();
        var temporaryTab = current;
        if (!transient.IsDisposed || extensionPopup != null) throw new Exception("Panel survived tab switch");
        SelectPage(originalTab);
        ClosePage(temporaryTab,false);
        await ShowExtension(web!.Profile,extension,pages.Options,true,keysBar[6]);
        if (extensionWindows.Values.Single() != optionsHost) throw new Exception("Options window replaced");
        if (await optionsView.CoreWebView2.ExecuteScriptAsync("document.querySelector('#draft')?.value === 'Pending edits'") != "true")
            throw new Exception("Options form state lost");
        if (pages.Side == null || !pages.Storage) throw new Exception("Extension capabilities missing");
        await ShowExtension(web.Profile,extension,pages.Side,true,keysBar[6],true);
        if (extensionWindows.Count != 2) throw new Exception("Side panel replaced options");
        var storage = optionsView.CoreWebView2;
        await CheckExtensionFrame(storage,extension.Id);
        var caps45=await storage.ExecuteScriptAsync("({tts:typeof chrome.tts?.speak==='function',webAuthn:typeof PublicKeyCredential==='function',secure:isSecureContext})");
        File.AppendAllText("compatibility.log","Extension APIs "+caps45+Environment.NewLine);
        await ExtensionValue(storage,extension.Id,"await chrome.storage.local.set({theme:'dark',dark_mode:true,'show-badge':false,other:'keep',settings:{fontSize:14,ignored:'skip',appearance:{line_height:1.5,privateField:'omit',UI:{Editor:{ShowMinimap:true,privateField:'omit',display:{theme:'omit'}}}}}}); if(chrome.storage.sync) await chrome.storage.sync.set({ui:{density:'compact',ignored:'skip'}}); return true;");
        var actionBadge = await ExtensionValue(storage,extension.Id,"if(!chrome.action?.setBadgeText || !chrome.action?.getBadgeText) return false; await chrome.action.setBadgeText({text:'42'}); if(chrome.action.setBadgeBackgroundColor) await chrome.action.setBadgeBackgroundColor({color:'#ffcc00'}); return await chrome.action.getBadgeText({})==='42';");
        if (actionBadge.GetBoolean())
        {
            await OpenExtensions(pinKeys[0],extension.Id);
            if(pinBadges.GetValueOrDefault(pinKeys[0])!="42") throw new Exception("Extension badge missing");
            var badgeColor = await ExtensionValue(storage,extension.Id,"return chrome.action.getBadgeBackgroundColor ? await chrome.action.getBadgeBackgroundColor({}) : null;");
            if(badgeColor.ValueKind==System.Text.Json.JsonValueKind.Array && badgeColor[0].GetInt32()==255 &&
                badgeColors.GetValueOrDefault(pinKeys[0]).ToArgb()!=Color.FromArgb(255,204,0).ToArgb()) throw new Exception("Badge color");
            File.AppendAllText("compatibility.log","Badge RGBA "+badgeColor.GetRawText()+Environment.NewLine);
            CaptureFrame("sidebar-badge");
            var customColors = await ExtensionValue(storage,extension.Id,"""
                if (chrome.action.setTitle) await chrome.action.setTitle({title:'Live title'});
                let custom=false;
                if (chrome.action.setBadgeTextColor && chrome.action.getBadgeTextColor) {
                    try { await chrome.action.setBadgeTextColor({color:'#112233'}); custom=true; } catch {}
                }
                await chrome.action.setBadgeText({text:'17'});
                return custom;
                """);
            await WaitFor(()=>pinBadges.GetValueOrDefault(pinKeys[0])=="17");
            if (customColors.GetBoolean() && badgeTextColors.GetValueOrDefault(pinKeys[0]).ToArgb()!=Color.FromArgb(17,34,51).ToArgb())
                throw new Exception("Live badge text color mismatch");
            File.AppendAllText("compatibility.log","Custom badge foreground supported: "+customColors.GetBoolean()+Environment.NewLine);
            await ExtensionValue(storage,extension.Id,"await chrome.action.setBadgeText({text:''}); return true;");
            await WaitFor(()=>!pinBadges.ContainsKey(pinKeys[0]));
            File.AppendAllText("compatibility.log","Live extension badge updated and cleared"+Environment.NewLine);
            extensionPopup?.Close();
        }
        File.AppendAllText("compatibility.log","Action badge: "+actionBadge+Environment.NewLine);
        // Measure the runtime's global action API separately from the host's
        // popup lifecycle. These calls modify only the disposable fixture.
        var actionState = await ExtensionValue(storage,extension.Id,"""
            const a=chrome.action;
            const report={popup:false,disabled:false,enabled:false};
            if (a?.setPopup && a?.getPopup) {
                try {
                    await a.setPopup({popup:'side.html'});
                    report.popup=(await a.getPopup({}))===chrome.runtime.getURL('side.html');
                } finally { await a.setPopup({popup:'panel.html'}); }
            }
            if (a?.isEnabled && a?.disable && a?.enable) {
                try {
                    await a.disable();
                    report.disabled=(await a.isEnabled())===false;
                } finally { await a.enable(); }
                report.enabled=(await a.isEnabled())===true;
            }
            return report;
            """);
        File.AppendAllText("compatibility.log","Dynamic action APIs "+actionState.GetRawText()+Environment.NewLine);
        if (ActionTarget(extension.Id,"https://example.org/panel.html")!=null ||
            ActionTarget(extension.Id,"chrome-extension://"+new string('a',32)+"/panel.html")!=null ||
            ActionTarget(extension.Id,"")!=null || ActionTarget(extension.Id,"side.html")!=pages.Side)
            throw new Exception("Dynamic panel ownership");
        if (actionState.GetProperty("popup").GetBoolean() && actionState.GetProperty("disabled").GetBoolean() &&
            actionState.GetProperty("enabled").GetBoolean())
        {
            await OpenExtensions(pinKeys[0],extension.Id);
            var liveHost = extensionPopup ?? throw new Exception("Missing action host");
            if (library.PopupSizes.GetValueOrDefault(extension.Id) is not { Manual:false })
                throw new Exception("Missing initial size");
            var liveCore = liveHost.Controls.OfType<Microsoft.Web.WebView2.WinForms.WebView2>().Single().CoreWebView2;
            var initialHeight = liveHost.ClientSize.Height;
            var listScroll = await liveCore.ExecuteScriptAsync("""
                (() => {
                    const list = document.createElement('div');
                    list.id='long-list';
                    list.style.cssText='height:64px;overflow:auto';
                    list.innerHTML='<div style="height:24px">Item</div>'.repeat(500);
                    document.body.append(list);
                    list.scrollTop=800;
                    return list.scrollTop===800 && list.scrollHeight>=12000 && window.scrollY===0;
                })()
                """);
            await Task.Delay(1400);
            if (listScroll!="true" || liveHost.ClientSize.Height!=initialHeight)
                throw new Exception("Nested list resized its popup");
            File.AppendAllText("compatibility.log","500 rows scrolled inside stable popup OK"+Environment.NewLine);
            await liveCore.ExecuteScriptAsync("document.body.style.minHeight='425px'");
            await WaitFor(()=>liveHost.ClientSize.Height >= Px(425));
            if (initialHeight >= liveHost.ClientSize.Height) throw new Exception("No late growth");
            File.AppendAllText("compatibility.log","Late popup content growth OK"+Environment.NewLine);
            SendMessage(liveHost.Handle,0x231,0,0); // WM_ENTERSIZEMOVE
            var chosen = new Size(Px(384),Px(278));
            liveHost.ClientSize = chosen;
            SendMessage(liveHost.Handle,0x232,0,0); // WM_EXITSIZEMOVE
            if (library.PopupSizes[extension.Id] is not { Manual:true, Width:384, Height:278 })
                throw new Exception("Missing manual size");
            await ExtensionValue(storage,extension.Id,"await chrome.action.setPopup({popup:'side.html'});return true;");
            await WaitFor(()=>liveCore.DocumentTitle=="Side panel");
            if (liveHost.ClientSize!=chosen) throw new Exception("Navigation lost panel size");
            if (extensionPopup!=liveHost || liveHost.Opacity!=1) throw new Exception("Action host replaced");
            await ExtensionValue(storage,extension.Id,"await chrome.action.setPopup({popup:'panel.html'});return true;");
            await WaitFor(()=>liveCore.DocumentTitle=="Panel");
            await ExtensionValue(storage,extension.Id,"await chrome.action.disable();return true;");
            await WaitFor(()=>extensionPopup==null);
            if (!inactiveActions.Contains(pinKeys[0])) throw new Exception("Missing inactive action indicator");
            await OpenExtensions(pinKeys[0],extension.Id);
            if (extensionPopup!=null) throw new Exception("Disabled action reopened");
            await ExtensionValue(storage,extension.Id,"await chrome.action.enable();return true;");
            await OpenExtensions(pinKeys[0],extension.Id);
            if (extensionPopup==null || inactiveActions.Contains(pinKeys[0])) throw new Exception("Action did not recover");
            if (extensionPopup.ClientSize!=chosen) throw new Exception("Panel size changed on reopen");
            File.AppendAllText("compatibility.log","Manual panel size preserved across navigation and reopen OK"+Environment.NewLine);
            await ExtensionValue(storage,extension.Id,"await chrome.action.setPopup({popup:''});return true;");
            await WaitFor(()=>extensionPopup==null);
            await ExtensionValue(storage,extension.Id,"await chrome.action.setPopup({popup:'panel.html'});return true;");
            await OpenExtensions(pinKeys[0],extension.Id);
            if (extensionPopup==null || inactiveActions.Contains(pinKeys[0])) throw new Exception("Panel did not recover");
            extensionPopup.Close();
            if (await storage.ExecuteScriptAsync("document.querySelector('#draft')?.value")!="\"Pending edits\"")
                throw new Exception("Action switch lost options edits");
            File.AppendAllText("compatibility.log","Live panel changes, disable, enable, removal, recovery and options state OK"+Environment.NewLine);
        }
        var backup = await ReadPreferences(storage,extension.Id);
        if (!PortableSettings.BackupKeys(backup).Contains("settings.appearance.UI.Editor.ShowMinimap") || backup.GetRawText().Contains("omit") || backup.GetRawText().Contains("privateField") || !PortableSettings.BackupKeys(backup).Contains("settings.appearance.line_height")) throw new Exception("Nested preference selection");
        if (backup.GetProperty("preferences").TryGetProperty("other",out _)) throw new Exception("Unexpected backup key");
        await ExtensionValue(storage,extension.Id,"await chrome.storage.local.set({theme:'light',dark_mode:false,'show-badge':true,settings:{fontSize:10,ignored:'keep',appearance:{line_height:1,privateField:'keep',UI:{Editor:{ShowMinimap:false,privateField:'keep'}}}}}); if(chrome.storage.sync) await chrome.storage.sync.set({ui:{density:'normal',ignored:'keep'}}); return true;");
        await WritePreferences(storage,extension.Id,backup);
        if (!(await ExtensionValue(storage,extension.Id,"const v=await chrome.storage.local.get(['theme','other','settings','dark_mode','show-badge']); return v.theme==='dark' && v.dark_mode===true && v['show-badge']===false && v.other==='keep' && v.settings.appearance.line_height===1.5 && v.settings.appearance.privateField==='keep' && v.settings.appearance.UI.Editor.ShowMinimap===true && v.settings.appearance.UI.Editor.privateField==='keep' && v.settings.fontSize===14 && v.settings.ignored==='keep';")).GetBoolean())
            throw new Exception("Extension preferences not merged");
        var native = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(
            """{"local":{"theme":"light","popup":{"showFavicon":true,"other":"ignored"},"settings":{"fontSize":20}}}""");
        var imported = PortableSettings.Normalize(extension.Id,native,true,out int rejected);
        await WritePreferences(storage,extension.Id,PortableSettings.Select(imported,["settings.fontSize","popup.showFavicon"]));
        if(rejected!=1 || !(await ExtensionValue(storage,extension.Id,"const v=await chrome.storage.local.get(['theme','popup','settings']); return v.theme==='dark' && v.popup.showFavicon && !v.popup.other && v.settings.fontSize===20 && v.settings.ignored==='keep';")).GetBoolean())
            throw new Exception("Selective restore changed unrelated values");
        File.AppendAllText("compatibility.log","Selective native preferences restored with sibling values preserved"+Environment.NewLine);
        await ExtensionValue(storage,extension.Id,"await chrome.storage.local.set({general:JSON.stringify({fontSize:16,other:'sensitive'})});return true;");
        var encoded = await ReadPreferences(storage,extension.Id);
        if(encoded.GetRawText().Contains("sensitive")) throw new Exception("Encoded field leaked");
        await ExtensionValue(storage,extension.Id,"await chrome.storage.local.set({general:JSON.stringify({fontSize:11,other:'keep'})});return true;");
        await WritePreferences(storage,extension.Id,PortableSettings.Select(encoded,["general.fontSize"]));
        if(!(await ExtensionValue(storage,extension.Id,"const v=JSON.parse((await chrome.storage.local.get('general')).general); return v.fontSize===16 && v.other==='keep';")).GetBoolean())
            throw new Exception("Encoded group not merged");
        File.AppendAllText("compatibility.log","Encoded JSON group roundtrip verified"+Environment.NewLine);
        await ExtensionValue(storage,extension.Id,"""
            await chrome.storage.local.set({theme:{mode:1,engine:'dynamicTheme',darkSchemeBackgroundColor:'#252525',
                lightSchemeTextColor:'invalid',stylesheet:'private',styleSystemControls:false,selectionColor:'auto',scrollbarColor:'#00AA88'},siteList:['private']}); return true;
            """);
        var themeBackup = await ReadPreferences(storage,extension.Id);
        if(themeBackup.GetRawText().Contains("private") || themeBackup.GetRawText().Contains("invalid"))
            throw new Exception("Theme backup included unsupported data");
        await ExtensionValue(storage,extension.Id,"await chrome.storage.local.set({theme:{mode:0,stylesheet:'keep',styleSystemControls:true,scrollbarColor:'#111111'}});return true;");
        await WritePreferences(storage,extension.Id,PortableSettings.Select(themeBackup,["theme.mode","theme.darkSchemeBackgroundColor","theme.selectionColor","theme.styleSystemControls"]));
        if (!(await ExtensionValue(storage,extension.Id,"""
            const {theme}=await chrome.storage.local.get("theme");
            return theme.mode===1 && theme.darkSchemeBackgroundColor==='#252525' && theme.stylesheet==='keep' && !theme.engine
                && theme.selectionColor==='auto' && theme.styleSystemControls===false && theme.scrollbarColor==='#111111';
            """)).GetBoolean()) throw new Exception("Theme selection failed");
        File.AppendAllText("compatibility.log","Selective theme fields restored without CSS or site list OK"+Environment.NewLine);
        var syncResult = await ExtensionValue(storage,extension.Id,"if(!chrome.storage.sync) return 'unavailable'; const {ui}=await chrome.storage.sync.get('ui'); return ui.density==='compact' && ui.ignored==='keep'?'verified':'failed';");
        if (syncResult.GetString()=="failed") throw new Exception("Sync merge failed");
        File.AppendAllText("compatibility.log","Storage sync: "+syncResult.GetString()+Environment.NewLine);
        ClosePanels(web.Profile.ProfileName,extension.Id);
        if (extensionWindows.Count != 0) throw new Exception("Extension windows left open");
        library.ExtensionPins.Clear();data.Toolbar=false;LayoutFrame();
        using(var window=new Form()){
            window.Show(this);
            var popup=await LoadExtensionPage(window,web.Profile.ProfileName,extension.Id,pages.Popup!);
            var core=popup.CoreWebView2;
            File.AppendAllText("trace.log","Panel "+core.Source+" "+core.DocumentTitle+" "+await core.ExecuteScriptAsync("typeof chrome.storage")+"\n");
            await core.ExecuteScriptAsync("document.querySelector('button').click()");
            await WaitFor(()=>core.DocumentTitle=="Saved");
            core.Navigate(pages.Options!.AbsoluteUri);
            await WaitFor(()=>core.DocumentTitle=="Verified");
            window.Close();
        }
        library.Replacements["omw"]="On my way!";
        await InstallReplacements(current,active!);
        if (active!.ReplacementScript==null) throw new Exception("Missing isolated text script");
        Navigate("https://fixture.test/index.html");
        await WaitFor(()=>web?.DocumentTitle=="Local test" && !active!.Loading);
        await Task.Delay(300);
        active.View.Focus();
        if (await web.ExecuteScriptAsync("typeof window.stopSearchReplacements")!="\"undefined\"") throw new Exception("Replacements visible to page");
        await web.ExecuteScriptAsync("var field45=document.createElement('textarea');field45.spellcheck=false;document.body.prepend(field45);field45.focus()");
        foreach(char ch in "omw ")
        {
            string key=ch.ToString();
            await web.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",System.Text.Json.JsonSerializer.Serialize(new {type="keyDown",key,text=key}));
            await web.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",System.Text.Json.JsonSerializer.Serialize(new {type="keyUp",key}));
        }
        string expanded=await web.ExecuteScriptAsync("field45.value");
        if (expanded!="\"On my way! \"") throw new Exception("Replacement failed "+expanded);
        await web.ExecuteScriptAsync("field45.remove()");
        library.Replacements.Clear();
        await InstallReplacements(current,active);
        File.AppendAllText("compatibility.log","Text expansion in isolated WebView2 world OK"+Environment.NewLine);
        await CheckWebAuthn(web);
        await CheckFormSupport(web);
        await CheckCookieFrames(web,site);
        foreach(var corner in corners){
            var cornerHit=WindowFromPoint(corner.PointToScreen(new Point(2,2)));
            if(cornerHit==corner.Handle)throw new Exception("Corner intercepted pointer");
        }
        CaptureFrame("sidebar-page");
        File.Copy(Path.Combine(AppContext.BaseDirectory,"Fonts","Inter_18pt-Regular.ttf"),Path.Combine(site,"inter.ttf"),true);
        async Task CheckReadback(bool limited)
        {
            await InstallStyles(current,web!);
            var finished=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Done(object? sender,Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)=>finished.TrySetResult(e.IsSuccess);
            web!.NavigationCompleted+=Done;
            try { web.Reload(); if(!await finished.Task.WaitAsync(TimeSpan.FromSeconds(15))) throw new Exception("Privacy reload"); }
            finally { web.NavigationCompleted-=Done; }
            var result=await web.ExecuteScriptAsync("""
                (()=>{
                    const c=document.createElement('canvas'), ctx=c.getContext('2d');
                    ctx.fillRect(0,0,4,4);
                    const denied=f=>{try{f();return false}catch(e){return e.name==='SecurityError'}};
                    const gl=document.createElement('canvas').getContext('webgl2');
                    const f=document.createElement('iframe');
                    f.sandbox='allow-same-origin';
                    document.body.append(f);
                    const frameCanvas=f.contentDocument.createElement('canvas');
                    const childDenied=denied(()=>frameCanvas.toDataURL());
                    if(gl) {
                        gl.clearColor(0,0,1,1);gl.clear(gl.COLOR_BUFFER_BIT);
                        if(gl.getError()!==gl.NO_ERROR || gl.isContextLost()) throw Error('WebGL drawing failed');
                        if(childDenied && gl.getSupportedExtensions().some(x=>x.toLowerCase()==='webgl_debug_renderer_info'))
                            throw Error('Debug renderer still listed');
                    }
                    f.remove();
                    return [denied(()=>c.toDataURL()),denied(()=>ctx.getImageData(0,0,1,1)),childDenied,
                        !!gl && !gl.getExtension('WEBGL_debug_renderer_info') &&
                        denied(()=>gl.readPixels(0,0,1,1,gl.RGBA,gl.UNSIGNED_BYTE,new Uint8Array(4)))];
                })()
                """);
            if (limited ? result!="[true,true,true,true]" : !result.StartsWith("[false,false,false,")) throw new Exception("Readback: "+result);
            await web.ExecuteScriptAsync("""
                (()=>{
                    window.fontTest='pending';
                    const sample=document.createElement('span');
                    sample.textContent='Ação 日本語';
                    document.body.append(sample);
                    const ctx=document.createElement('canvas').getContext('2d');
                    const blocked=read=>{try{read();return false}catch(e){return e.name==='NotAllowedError'}};
                    let first=-1;
                    for(let n=0;n<40;n++){
                        sample.style.fontFamily='TestFamily'+n;
                        if(blocked(()=>sample.offsetWidth)){first=n;break}
                    }
                    ctx.font='14px TestCanvas';
                    const canvas=blocked(()=>ctx.measureText('abc'));
                    const check=blocked(()=>document.fonts.check('14px TestCheck'));
                    const rect=blocked(()=>sample.getClientRects());
                    const scroll=blocked(()=>sample.scrollHeight);
                    if(rect!==check || scroll!==check)throw Error('Inconsistent DOM font guard');
                    sample.style.fontFamily='TestFamily0';
                    if(!sample.offsetWidth)throw Error('Existing measurement unavailable');
                    const face=new FontFace('WebInter','url(/inter.ttf)');
                    document.fonts.add(face);
                    face.load().then(()=>{
                        sample.style.fontFamily='WebInter';
                        ctx.font='16px WebInter';
                        const loaded=sample.getBoundingClientRect().width>0 && ctx.measureText('Search').width>0;
                        window.fontTest=[first,canvas,check,loaded].join(',');
                        sample.remove();
                    }).catch(()=>window.fontTest='font failed');
                })()
                """);
            string status="";
            for(int n=0;n<60;n++){
                status=await web.ExecuteScriptAsync("window.fontTest");
                if(status!="\"pending\"")break;
                await Task.Delay(50);
            }
            bool guard=data.LimitFontEnumeration && !library.For("fixture.test").AllowFontEnumeration;
            if(status!=(guard?"\"24,true,true,true\"":"\"-1,false,false,true\"")) throw new Exception("Font guard "+status);
            File.AppendAllText("compatibility.log","Font guard "+status+Environment.NewLine);
            File.AppendAllText("compatibility.log","Readback denied "+result+Environment.NewLine);
        }
        data.LimitFontEnumeration=data.StrictTracking=data.LimitFingerprinting=true;
        Configure(current,web);
        if (web.Profile.PreferredTrackingPreventionLevel!=Microsoft.Web.WebView2.Core.CoreWebView2TrackingPreventionLevel.Strict)
            throw new Exception("Strict tracking prevention");
        await CheckReadback(true);
        library.For("fixture.test").AllowPixelReadback=true;
        await CheckReadback(false);
        library.For("fixture.test").AllowPixelReadback=false;
        library.For("fixture.test").AllowFontEnumeration=true;
        await CheckReadback(true);
        library.For("fixture.test").AllowFontEnumeration=false;
        await CheckReadback(true);
        var parentPage=current;
        var parentCore=web;
        File.WriteAllText(Path.Combine(site,"callback.html"),"""<script>window.opener.postMessage('done','https://fixture.test');window.close()</script>""");
        library.For("fixture.test").Popups=true;
        // Cancel a pending popup before the controller exists, then close
        // another after its scripts are installed but before window handoff.
        foreach(bool closeChild in new[]{false,true})
        {
            int count=0, priorViews=live.Count;
            var priorTabs=session.Tabs.ToArray();
            Page? pending=null;
            void Interrupt(Page child)
            {
                if(live[child].Opener!=parentPage) return;
                pending=child;
                count++;
                if(closeChild) ClosePage(child,false);
                else throw new System.Runtime.InteropServices.COMException("popup cancellation",unchecked((int)0x80004004));
            }
            if(closeChild) TestAfterScripts=Interrupt;
            else TestInitialization=Interrupt;
            try
            {
                await parentCore.ExecuteScriptAsync("window.open('https://identity.test/callback.html','_blank','width=450,height=500');void 0")
                    .WaitAsync(TimeSpan.FromSeconds(10));
                await WaitFor(()=>pending!=null && !live.ContainsKey(pending) && !session.Tabs.Contains(pending));
                await Task.Delay(350);
                if(count!=1 || live.Count!=priorViews || !session.Tabs.SequenceEqual(priorTabs) ||
                    scripts.ContainsKey(pending!) || current!=parentPage || web!=parentCore ||
                    await parentCore.ExecuteScriptAsync("location.hostname")!="\"fixture.test\"")
                    throw new Exception("Popup interruption leaked or replayed the request");
                File.AppendAllText("compatibility.log",$"EDGE pending popup close={closeChild} no replay, opener intact OK"+Environment.NewLine);
            }
            finally { TestAfterScripts=null; TestInitialization=null; }
        }
        await parentCore.ExecuteScriptAsync("""
            window.addEventListener('message', e=>{
              if(e.origin==='https://identity.test' && e.source===window.signin && e.data==='done') document.title='Returned';
            });
            window.signin=window.open('https://identity.test/callback.html','login','width=500,height=600');
            """);
        await WaitFor(()=>parentCore.DocumentTitle=="Returned" && current==parentPage && live.Values.All(x=>x.Opener!=parentPage));
        await parentCore.ExecuteScriptAsync("document.title='Blank flow'; window.signin=window.open('about:blank','secondLogin');");
        await WaitFor(()=>current!=parentPage && active?.Opener==parentPage && web!=null);
        await parentCore.ExecuteScriptAsync("window.signin.location='https://identity.test/callback.html'");
        await WaitFor(()=>parentCore.DocumentTitle=="Returned" && current==parentPage && live.Values.All(x=>x.Opener!=parentPage));
        File.AppendAllText("compatibility.log","Sign-in callbacks verified: direct and about:blank"+Environment.NewLine);
        library.For("fixture.test").Popups=false;
        data.LimitFontEnumeration=data.StrictTracking=data.LimitFingerprinting=false;
        Configure(current,parentCore);
        await CheckReadback(false);
        await parentCore.ExecuteScriptAsync("document.title='Local test'");
        var loadedTab=current;
        var loadedView=web;
        var docs=new Link("Local documentation","https://docs.example/","Work");
        var news=new Link("Local news","https://news.example/");
        library.Bookmarks.Add(docs);library.History.Add(news);
        New();
        var searchTab=current;
        var beforeBar = (session.Side,data.Toolbar,data.WindowButtonsRight,data.Theme);
        session.Side=false; data.Toolbar=true; data.WindowButtonsRight=true; data.Theme="Escuro";
        Theme(); LayoutFrame();
        if (!tabPosition.Visible || tabs.Left != Px(44) || tabs.Right != foot.Left) throw new Exception("Empty header space");
        tabPosition.PerformClick();
        if (!session.Side || !tabPosition.Visible) throw new Exception("Sidebar shortcut");
        tabPosition.PerformClick();
        if (session.Side) throw new Exception("Horizontal shortcut");
        keysBar[3].PerformClick();
        await Task.Delay(100);
        if (!upper.Focused || !address.Visible || upperSurface.Bounds != keysBar[3].Bounds) throw new Exception("Toolbar focus");
        // Inject committed WM_IME_CHAR messages into the Win32 edit control.
        // This does not exercise an installed IME's candidate window.
        bool savedSuggestions=data.Suggestions;
        data.Suggestions=false;
        try
        {
            var beforeIme=current;
            var beforeUrl=current.Url;
            upper.Text="A😀B";
            upper.Select(3,0);
            foreach(char c in "日本中文한") SendMessageW(upper.Handle,0x0286,c,1);
            // DefWindowProc posts WM_CHAR after WM_IME_CHAR.
            await WaitFor(()=>upper.TextLength==9);
            if(upper.Text!="A😀日本中文한B" || upper.SelectionStart!=8 || upper.SelectionLength!=0 ||
                current!=beforeIme || current.Url!=beforeUrl)
                throw new Exception($"Committed IME input mismatch: text={upper.Text} caret={upper.SelectionStart} selection={upper.SelectionLength} sameTab={current==beforeIme} sameUrl={current.Url==beforeUrl}");
            InputKeys(upper,new KeyEventArgs(Keys.Escape));
            FocusToolbar();
            if(upper.Text!="A😀日本中文한B" || matches.Visible || current.Url!=beforeUrl)
                throw new Exception("Toolbar lost committed IME draft on Escape");
            upper.Select(3,5);
            SendMessageW(upper.Handle,0x0286,'語',1);
            await WaitFor(()=>upper.TextLength!=9);
            if(upper.Text!="A😀語B" || upper.SelectionStart!=4 || current.AddressDraft!=upper.Text)
                throw new Exception($"IME replacement mismatch: text={upper.Text} caret={upper.SelectionStart} draft={current.AddressDraft==upper.Text}");
            File.AppendAllText("compatibility.log","EDGE toolbar WM_IME_CHAR CJK commit, Escape draft and replacement beside emoji OK"+Environment.NewLine);
        }
        finally { data.Suggestions=savedSuggestions; }
        upper.Text="loacl";
        if (!matches.Visible || matches.Left != toolbar.Left+upperSurface.Left || matches.Top <= toolbar.Bottom)
            throw new Exception("Toolbar suggestions");
        InputKeys(upper,new KeyEventArgs(Keys.Escape));
        if (upperSurface.Visible || matches.Visible) throw new Exception("Toolbar escape");
        FocusToolbar();
        upper.Text="https://fixture.test/index.html";
        await Task.Delay(120);
        if (!upper.Focused || keysBar[3].Visible || !upperSurface.ContainsFocus) throw new Exception("Toolbar editor obscured");
        using (var shot = new Bitmap(Math.Min(ClientSize.Width,Screen.FromControl(this).WorkingArea.Width),Px(112)))
        {
            using var g = Graphics.FromImage(shot);
            g.CopyFromScreen(PointToScreen(Point.Empty),Point.Empty,shot.Size);
            shot.Save("panel-top-address.png",System.Drawing.Imaging.ImageFormat.Png);
        }
        central.Focus();
        if (!central.Focused || editingTop || central.Text!="https://fixture.test/index.html") throw new Exception("Central draft handoff");
        central.Text="unfinished words";
        InputKeys(central,new KeyEventArgs(Keys.Escape));
        FocusToolbar();
        if(upper.Text!="unfinished words")throw new Exception("Escape lost draft");
        SelectPage(loadedTab);
        New("",true);
        var secretDraft=current;
        if(input.TextLength!=0 || completion!=null)throw new Exception("Draft entered private tab");
        input.Text="private draft";
        SelectPage(searchTab);
        if(input.Text!="unfinished words" || matches.Visible)throw new Exception("Wrong draft on return");
        SelectPage(secretDraft);
        if(input.Text!="private draft")throw new Exception("Private draft lost");
        ClosePage(secretDraft,false);
        SelectPage(searchTab);
        input.Text="new tab"; Accept();
        if(current==searchTab || input.TextLength>0 || searchTab.AddressDraft!=null)throw new Exception("Spent command");
        ClosePage(current,false);
        SelectPage(searchTab);
        if(input.TextLength!=0)throw new Exception("Spent draft returned");
        input.Text="unfinished history";
        History();
        var historyPage=current;
        if(historyPage==searchTab)throw new Exception("History reused a tab with a draft");
        SelectPage(searchTab);
        if(input.Text!="unfinished history")throw new Exception("History shortcut consumed draft");
        Go("search://history");
        if(current!=historyPage || searchTab.AddressDraft!=null)throw new Exception("Paste and go kept draft");
        SelectPage(searchTab);
        input.Text="history"; Accept();
        if(current!=historyPage || searchTab.AddressDraft!=null)throw new Exception("History command kept draft");
        SelectPage(searchTab);
        ClosePage(historyPage,false);
        (session.Side,data.Toolbar,data.WindowButtonsRight,data.Theme)=beforeBar;
        Theme(); LayoutFrame();
        loadedTab.Group="Reading";
        FocusAddress(); input.Text="move reading";
        if(matches.Items.Count!=1 || matches.Items[0] is not ShortcutChoice)throw new Exception("Missing group suggestion");
        matches.SelectedIndex=0; Accept();
        if(searchTab.AddressDraft!=null || input.TextLength!=0)throw new Exception("Group command kept draft");
        if(searchTab.Group!="Reading")throw new Exception("Address group move");
        UndoGroup();
        if(searchTab.Group!="")throw new Exception("Undo address group move");
        loadedTab.Group="";
        var idnTab=new Page{Title="Sample storefront",Url="https://\u0430pple.test/",Profile=current.Profile,Space=current.Space};
        session.Tabs.Add(idnTab);
        FocusAddress();input.Text="sample storefront";
        if(!matches.Visible || matches.Items[0] is not AddressResult idnHit || idnHit.Tab!=idnTab ||
            idnHit.ToString()!="xn--pple-43d.test" || idnHit.Detail!="Switch to Tab")
            throw new Exception("IDN tab label hidden");
        session.Tabs.Remove(idnTab);
        File.AppendAllText("compatibility.log","EDGE IDN tab suggestion exposes ASCII host OK"+Environment.NewLine);
        FocusAddress();input.Text="loacl";
        if(!matches.Visible || matches.Items.Count<3 || matches.Items[0] is not AddressResult hit || hit.Tab!=loadedTab)
            throw new Exception("Local tab suggestions");
        InputKeys(input,new KeyEventArgs(Keys.Down));
        await Task.Delay(180);
        var suggestionArea=Rectangle.Union(address.Bounds,matches.Bounds);
        using(var preview=new Bitmap(suggestionArea.Width,suggestionArea.Height)){
            using(var g=Graphics.FromImage(preview)) g.CopyFromScreen(PointToScreen(suggestionArea.Location),Point.Empty,suggestionArea.Size);
            preview.Save("panel-address.png",System.Drawing.Imaging.ImageFormat.Png);
        }
        InputKeys(input,new KeyEventArgs(Keys.Enter));
        if(current!=loadedTab || web!=loadedView || matches.Visible)throw new Exception("Reused tab navigation");
        if(searchTab.AddressDraft!=null)throw new Exception("Tab suggestion kept draft");
        ClosePage(searchTab,false);
        library.Bookmarks.Remove(docs);library.History.Remove(news);
        ToggleTabAudio(current);
        if(!web.IsMuted || active!.Loading)throw new Exception("WebView mute or navigation state");
        ToggleTabAudio(current);
        if(web.IsMuted)throw new Exception("WebView unmute");
        await ProbeBlocker(web.Profile,site,url);
        await ProbeReader(web.Profile);
        var frequentLink = new Link("Local test","https://fixture.test/article") { Visits=5 };
        library.History.Insert(0,frequentLink);
        FocusAddress();
        void TypeAddress(char character) => SendMessage(input.Handle,0x102,character,1);
        TypeAddress('f');
        if (input.Text != "fixture.test" || input.SelectedText != "ixture.test")
            throw new Exception($"Inline address failed: {input.Text} selection {input.SelectedText}");
        await Task.Delay(100);
        using (var capture = new Bitmap(address.Width,address.Height))
        {
            using var g = Graphics.FromImage(capture);
            g.CopyFromScreen(address.PointToScreen(Point.Empty),Point.Empty,address.Size);
            capture.Save("panel-completion.png",System.Drawing.Imaging.ImageFormat.Png);
        }
        TypeAddress('i');
        if (input.SelectedText != "xture.test") throw new Exception("Completion replacement");
        TypeAddress((char)8);
        if (input.Text != "fi") throw new Exception("Backspace should dismiss the completion");
        TypeAddress(' ');
        TypeAddress('x');
        if (input.Text != "fi x") throw new Exception("Completion interrupted a search");
        input.SelectAll();
        TypeAddress('f');
        InputKeys(input,new KeyEventArgs(Keys.Enter));
        if (current.Url != "https://fixture.test/") throw new Exception("Enter should open the frequent site");
        library.History.Remove(frequentLink);
        bool hadToolbar = data.Toolbar;
        data.Toolbar=true; LayoutFrame();
        var beforeIdn=current.Url;
        try
        {
            foreach(var (host,ascii) in new[]{("\u0430pple.test","xn--pple-43d.test"),("bücher.test","xn--bcher-kva.test"),("apple.test","apple.test")})
            {
                current.Url="https://"+host+"/";
                ToolbarState();
                if(keysBar[3].Text!=ascii) throw new Exception("Unexpected toolbar IDN display "+keysBar[3].Text);
            }
            File.AppendAllText("compatibility.log","EDGE collapsed toolbar mixed-script IDN shown as punycode OK"+Environment.NewLine);
        }
        finally {current.Url=beforeIdn;ToolbarState();}
        FocusToolbar();
        if (upper.SelectedText != current.Url || address.Visible) throw new Exception("Edit full URL in toolbar");
        // The previous document can still have the same title and loading flag.
        // Only proceed after the requested toolbar navigation has committed.
        var navigationCore=web;
        ulong? toolbarNavigation=null;
        var toolbarLoaded=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void TrackStart(object? sender,Microsoft.Web.WebView2.Core.CoreWebView2NavigationStartingEventArgs args)
        {
            if (args.Uri=="https://fixture.test/index.html") toolbarNavigation=args.NavigationId;
        }
        void TrackFinish(object? sender,Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs args)
        {
            if (args.NavigationId==toolbarNavigation) toolbarLoaded.TrySetResult(args.IsSuccess);
        }
        navigationCore.NavigationStarting+=TrackStart;
        navigationCore.NavigationCompleted+=TrackFinish;
        try
        {
            upper.Text="https://fixture.test/index.html";
            InputKeys(upper,new KeyEventArgs(Keys.Enter));
            if (current.Url != "https://fixture.test/index.html" || editingTop) throw new Exception("Toolbar input handoff");
            if (!await toolbarLoaded.Task.WaitAsync(TimeSpan.FromSeconds(12))) throw new Exception("Toolbar page failed");
        }
        finally
        {
            navigationCore.NavigationStarting-=TrackStart;
            navigationCore.NavigationCompleted-=TrackFinish;
        }
        if (current.Url != "https://fixture.test/index.html" || editingTop) throw new Exception("Toolbar navigation");
        data.Toolbar=hadToolbar; LayoutFrame();
        await WaitFor(()=>web?.DocumentTitle=="Local test" && !active!.Loading);
        await VerifyVideoFullscreen();
        var oldTheme=data.Theme;
        data.Theme="Escuro"; Theme();
        var siteTab=current;
        var siteView=active!.View;
        int handoffs=0;
        void CheckHandoff(object? sender,EventArgs args){
            if(siteView.Visible)return;
            if(own is not {Visible:true} || own.Bounds!=stage.ClientRectangle || own.BackColor!=paper ||
                own.Controls.Count==0 || stage.Controls.GetChildIndex(own)!=0)
                throw new Exception("Web page hidden before the internal page was ready");
            handoffs++;
        }
        siteView.VisibleChanged+=CheckHandoff;
        Settings();
        var settingsTab=current;
        var savedTarget = data.RamMiB;
        data.RamMiB = 1;
        Sleep();
        await WaitFor(() => live[siteTab].Suspended);
        data.RamMiB = savedTarget;
        for(int pass=0;pass<5;pass++){
            SelectPage(siteTab);
            if(own!=null || !siteView.Visible || live[siteTab].Suspended)throw new Exception("Web page not restored");
            SelectPage(settingsTab);
            if(ownSearch?.Focused!=true)throw new Exception("Missing settings focus");
        }
        siteView.VisibleChanged-=CheckHandoff;
        if(handoffs!=6)throw new Exception("Missing page handoff");
        CaptureFrame("panel-settings-return");
        void CheckClip(Control popup){
            int x=popup.Width-1,y=popup.Height-1;
            if(popup.Region is not {} clip || clip.IsVisible(0,0)||clip.IsVisible(x,0)||clip.IsVisible(x,y)||
                clip.IsVisible(0,y)||!clip.IsVisible(x/2,y/2))throw new Exception("Incorrect popup corners");
        }
        using(var dialog=Card("Test",360,210)){
            dialog.Show(this);CheckClip(dialog);dialog.Width+=Px(36);CheckClip(dialog);dialog.Close();
        }
        var root=Popup();
        var sub=Branch(root,"Settings");
        Entry(sub,"Appearance");Entry(sub,"Privacy");Entry(sub,"Extensions");
        await Task.Delay(160);
        root.Show(this,new Point(Px(60),Px(55)));
        await Task.Delay(160);
        ((ToolStripMenuItem)root.Items[0]).ShowDropDown();
        sub.Items[1].Select();root.Update();sub.Update();
        await Task.Delay(420);
        CheckClip(root);CheckClip(sub);
        foreach(var drop in new ToolStripDropDown[]{root,sub}){
            if(!drop.Visible || WindowFromPoint(drop.PointToScreen(new Point(drop.Width/2,drop.Height/2)))!=drop.Handle)
                throw new Exception("Missing menu window");
            if(WindowFromPoint(drop.PointToScreen(new Point(0,0)))==drop.Handle)
                throw new Exception("Popup corner intercepted mouse");
        }
        var area=Rectangle.Inflate(Rectangle.Union(root.Bounds,sub.Bounds),Px(5),Px(5));
        using(var capture=new Bitmap(area.Width,area.Height)){
            using(var g=Graphics.FromImage(capture))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
            capture.Save("menu-nested-dark.png",System.Drawing.Imaging.ImageFormat.Png);
        }
        root.Close();
        SelectPage(siteTab);ClosePage(settingsTab,false);
        data.Theme=oldTheme;Theme();
        Activate();active!.View.Focus();
        foreach(string colour in new[]{"#e83524","#1566fa"}){
            await web.ExecuteScriptAsync("document.body.style.background='"+colour+"'");
            await Task.Delay(190);
            using var rail=new Bitmap(tabs.Width,tabs.Height);
            tabs.DrawToBitmap(rail,tabs.ClientRectangle);
            if(rail.GetPixel(2,tabs.Height-5).ToArgb()!=tabs.BackColor.ToArgb())throw new Exception("Unexpected sidebar tint");
        }
        await web.ExecuteScriptAsync("document.body.style.background=''");

        using(var png=new MemoryStream(await FullPng(web))){
            using var shot=Image.FromStream(png);
            if(shot.Height<5000)throw new Exception("Full page capture");
        }
        data.MemoryHint=true;
        if(!(await HeapSize(current)).Contains("MB"))throw new Exception("Tab memory hint");
        data.MemoryHint=false;
        data.Toolbar=true;LayoutFrame();
        var tile=new Page{Title="Reading",Pinned=true};
        session.Tabs.Add(tile);RefreshTabs();CaptureFrame("sidebar-lens");
        session.Tabs.Remove(tile);
        data.Toolbar=false;LayoutFrame();
        var panelTab=current;
        New();var panelMain=current;
        SetPanel(panelTab);
        if(panes.Count!=2 || current!=panelMain || !live[panelTab].View.Visible)throw new Exception("Website side panel");
        New();var thirdPage=current;
        if(panes.Count!=2 || !panes.Contains(panelTab))throw new Exception("Panel lost on switch");
        SetPanel(null);ClosePage(thirdPage);ClosePage(panelMain);SelectPage(panelTab);
        if(panes.Count!=1||companion!=null)throw new Exception("Panel remained open");
        await Task.Delay(720);
        if(await web.ExecuteScriptAsync("[...document.querySelectorAll('p')].every(x=>getComputedStyle(x).display==='none') && document.querySelector('main').offsetHeight>0")!="true")throw new Exception("Filter CSS");
        for(int retry=0;await web.ExecuteScriptAsync("document.documentElement.dataset.searchFixture === 'on'")!="true";retry++){
            if(retry==100)throw new Exception("Extension content script");
            await Task.Delay(50);
        }
        if (current.Url!=web.Source || active!.Failure!=null) throw new Exception($"Superseded navigation {current.Url} vs {web.Source}");
        await web.ExecuteScriptAsync("scrollTo(0,640)");
        await WaitFor(()=>Math.Abs(current.ScrollY-640)<2);
        if(Snapshot().Tabs.Single().ScrollY<638)throw new Exception("Scroll snapshot");
        await web.ExecuteScriptAsync("scrollTo(0,0)");
        await WaitFor(()=>current.ScrollY==0);
        current.ScrollY=480;
        var reloaded=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        web.NavigationCompleted+=(_,result)=>reloaded.TrySetResult(result.IsSuccess);
        web.Reload();
        if(!await reloaded.Task.WaitAsync(TimeSpan.FromSeconds(20)))throw new Exception("Reload");
        for(int retry=0;await web.ExecuteScriptAsync("Math.abs(scrollY-480)<2")!="true";retry++){
            if(retry==100)throw new Exception("Scroll restore");
            await Task.Delay(50);
        }
        if(library.History.First().Url!=current.Url)throw new Exception("History");
        async Task OpenPageMenu()
        {
            if (File.Exists("menu-page.png")) File.Delete("menu-page.png");
            Activate();active!.View.Focus();
            await Task.Delay(150);
            await web.ExecuteScriptAsync("document.addEventListener('contextmenu',()=>document.title='Context event',{once:true})");
            foreach(string kind in new[]{"rawKeyDown","keyUp"})
                await web.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",System.Text.Json.JsonSerializer.Serialize(new{type=kind,key="F10",code="F10",windowsVirtualKeyCode=121,nativeVirtualKeyCode=121,modifiers=8}));
            await Task.Delay(450);
            if(!File.Exists("menu-page.png")){
                var point=active.View.PointToScreen(new Point(45,45));
                var handle=WindowFromPoint(point);
                File.AppendAllText("trace.log",$"Right click in view {IsChild(active.View.Handle,handle)} title={web.DocumentTitle} default={web.Settings.AreDefaultContextMenusEnabled}\n");
                if(IsChild(active.View.Handle,handle)){
                    PostMessage(handle,0x204,2,(45<<16)|45);
                    PostMessage(handle,0x205,0,(45<<16)|45);
                    PostMessage(handle,0x7b,handle,(point.Y<<16)|(point.X & 65535));
                }
            }
            await Task.Delay(450);
            if(!File.Exists("menu-page.png")){
                foreach(string kind in new[]{"mouseMoved","mousePressed","mouseReleased"})
                    await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",System.Text.Json.JsonSerializer.Serialize(new{type=kind,x=24,y=26,button="right",buttons=kind=="mousePressed"?2:0,clickCount=1}));
            }
            if(!File.Exists("menu-page.png"))await Task.Delay(2000);
            if(!File.Exists("menu-page.png"))throw new Exception("Missing WebView2 popup");
            if (testOutsideClick)
            {
                var view = active!.View;
                var target = WindowFromPoint(view.PointToScreen(new Point(view.Width-30,view.Height-40)));
                if (openPopups == 0 || Control.FromHandle(target) is not PageMenuShield) throw new Exception("Missing page click target");
                PostMessage(target,0x201,1,0);
                PostMessage(target,0x202,0,0);
            }
            await WaitFor(()=>openPopups==0);
        }
        await web.ExecuteScriptAsync("""
            (()=>{
                const el=document.createElement("div");
                el.id="selection-probe";
                el.style="position:fixed;left:0;top:0;z-index:2147483647;font:24px/48px sans-serif;background:white";
                el.textContent="Search Windows órbita42";
                document.body.append(el);
                getSelection().selectAllChildren(el);
            })()
            """);
        testOutsideClick=true;
        await OpenPageMenu();
        if(selectionMenuAllowsUrl!=false) throw new Exception("Expected plain text selection menu");
        await web.ExecuteScriptAsync("(()=>{const el=document.getElementById('selection-probe');el.textContent='https://example.org/test';getSelection().selectAllChildren(el)})()");
        await OpenPageMenu();
        if(selectionMenuAllowsUrl!=true) throw new Exception("Expected URL selection menu");
        File.AppendAllText("compatibility.log","Selection menu text and URL, providers, copy, highlight, print and inspect OK"+Environment.NewLine);
        await web.ExecuteScriptAsync("getSelection().removeAllRanges();document.getElementById('selection-probe').remove()");
        testOutsideClick = true;
        await OpenPageMenu();
        testOutsideClick = false;
        File.AppendAllText("compatibility.log","Outside left click dismissed WebView2 menu"+Environment.NewLine);
        await OpenPageMenu();
        await WaitFor(()=>extensionWindows.Values.Any(w=>w.Controls.OfType<Microsoft.Web.WebView2.WinForms.WebView2>()
            .Any(v=>v.CoreWebView2?.DocumentTitle is "Missing" or "Verified" or "Options")));
        var openedOptions = extensionWindows.Values.Single();
        if (openedOptions.FormBorderStyle != FormBorderStyle.Sizable) throw new Exception("Wrong extension command");
        openedOptions.Close();
        await OpenPageMenu();
        bool scopedAvailable = false;
        using (var host = new Form())
        {
            host.Show(this);
            var check = await LoadExtensionPage(host,web.Profile.ProfileName,extension.Id,pages.Popup!);
            for (int retry=0; !(await ExtensionValue(check.CoreWebView2,extension.Id,"return (await chrome.storage.local.get('commandRan')).commandRan===true;")).GetBoolean(); retry++)
            {
                if (retry == 50) throw new Exception("contextMenus.onClicked missing");
                await Task.Delay(60);
            }
            File.AppendAllText("compatibility.log","contextMenus.onClicked verified"+Environment.NewLine);
            var tabSupport = await ExtensionValue(check.CoreWebView2,extension.Id,
                "return (await chrome.storage.local.get('tabSupport')).tabSupport;");
            File.AppendAllText("compatibility.log","Context menu tab support "+tabSupport.GetRawText()+Environment.NewLine);
            var resolved = await ActionTab(check.CoreWebView2,extension.Id,web.Source);
            File.AppendAllText("compatibility.log","Unique action tab found "+(resolved!=null)+Environment.NewLine);
            if (resolved!=null && tabSupport.TryGetProperty("changed",out var changed) && changed.GetBoolean())
            {
                var scoped = await ExtensionValue(check.CoreWebView2,extension.Id,ReadAction(resolved));
                if (scoped.GetProperty("popup").GetString()!=pages.Side!.AbsoluteUri) throw new Exception("Wrong scoped popup");
                // A second live controller in the same profile is deliberately
                // absent from session.Tabs. Exercise the runtime-side guard.
                using (var twin = new Microsoft.Web.WebView2.WinForms.WebView2())
                {
                    host.Controls.Add(twin);
                    var env = await Program.Engine.Value;
                    var opts = env.CreateCoreWebView2ControllerOptions();
                    opts.ProfileName = web.Profile.ProfileName;
                    await twin.EnsureCoreWebView2Async(env,opts);
                    var otherCore = twin.CoreWebView2;
                    otherCore.SetVirtualHostNameToFolderMapping("fixture.test",site,Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.DenyCors);
                    otherCore.Navigate(web.Source);
                    await WaitFor(()=>otherCore.DocumentTitle=="Local test" && otherCore.Source==web.Source);
                    if (await ActionTab(check.CoreWebView2,extension.Id,web.Source)!=null)
                        throw new Exception("Ambiguous live WebViews matched a single tab");
                    otherCore.Navigate("about:blank");
                    await WaitFor(()=>otherCore.Source=="about:blank");
                    if (await ActionTab(check.CoreWebView2,extension.Id,web.Source)!=resolved)
                        throw new Exception("Unique tab did not recover");
                    File.AppendAllText("compatibility.log","Two live WebViews with equal URLs rejected, unique match recovered OK"+Environment.NewLine);
                }
                library.ExtensionPins[extension.Id] = extension.Name;
                data.Toolbar = true;
                LayoutFrame();
                var pin = pinKeys.Single(button=>Equals(button.Tag,extension.Id));
                await OpenExtensions(pin,extension.Id);
                var scopedHost = extensionPopup ?? throw new Exception("Scoped action not opened");
                var panelCore = scopedHost.Controls.OfType<Microsoft.Web.WebView2.WinForms.WebView2>().Single().CoreWebView2;
                await WaitFor(()=>panelCore.DocumentTitle=="Side panel");
                simulatedReadFailures = 1;
                await ExtensionValue(check.CoreWebView2,extension.Id,$$"""
                    const tabId={{resolved.Value}};
                    await chrome.action.setTitle({tabId,title:'Scoped title'});
                    await chrome.action.setBadgeText({tabId,text:'23'});
                    await chrome.action.setPopup({tabId,popup:'panel.html'});
                    return true;
                    """);
                await WaitFor(()=>simulatedReadFailures==0 && panelCore.DocumentTitle=="Panel" &&
                    scopedHost.Text.EndsWith("Scoped title") && pinBadges.GetValueOrDefault(pin)=="23");
                if (extensionPopup!=scopedHost || tip.GetToolTip(pin)!=scopedHost.Text)
                    throw new Exception("Scoped action state lost");
                File.AppendAllText("compatibility.log","Scoped badge and title recovered after interrupted read and panel change OK"+Environment.NewLine);
                await ExtensionValue(check.CoreWebView2,extension.Id,$$"""
                    await chrome.action.disable({{resolved.Value}});
                    return true;
                    """);
                await WaitFor(()=>extensionPopup==null);
                if (!inactiveActions.Contains(pin) || pinBadges.ContainsKey(pin))
                    throw new Exception("Disabled scoped indicator");
                await ExtensionValue(check.CoreWebView2,extension.Id,$$"""
                    const tabId={{resolved.Value}};
                    await chrome.action.enable(tabId);
                    await chrome.action.setPopup({tabId,popup:'side.html'});
                    return true;
                    """);
                await OpenExtensions(pin,extension.Id);
                if (extensionPopup==null || inactiveActions.Contains(pin) || pinBadges.GetValueOrDefault(pin)!="23")
                    throw new Exception("Scoped indicator did not recover");
                var exhaustedPanel=extensionPopup;
                retryBudgetExhausted=false;
                simulatedReadFailures=5;
                await WaitFor(()=>retryBudgetExhausted);
                if (simulatedReadFailures!=1 || extensionPopup!=exhaustedPanel || pinBadges.GetValueOrDefault(pin)!="23")
                    throw new Exception("Persistent failures lost the last good state or exceeded the retry limit");
                exhaustedPanel.Close();
                simulatedReadFailures=2;
                await OpenExtensions(pin,extension.Id);
                await WaitFor(()=>simulatedReadFailures==1);
                extensionPopup!.Close();
                await Task.Delay(1100);
                if (simulatedReadFailures!=1 || extensionPopup!=null)
                    throw new Exception("Retry ran after panel close");
                simulatedReadFailures=0;
                File.AppendAllText("compatibility.log","Three retries exhausted with badge intact, pending retry cancelled on close OK"+Environment.NewLine);
                library.ExtensionPins.Remove(extension.Id);
                data.Toolbar = false;
                LayoutFrame();
                File.AppendAllText("compatibility.log","Scoped disable, clear and enable OK"+Environment.NewLine);
                scopedAvailable = true;
                File.AppendAllText("compatibility.log","Scoped panel OK"+Environment.NewLine);
            }
        }
        if (scopedAvailable)
        {
            async Task VerifyPanel(string title)
            {
                await OpenExtensions(this,extension.Id);
                var panel = extensionPopup ?? throw new Exception("Missing toolbar panel");
                var shown = panel.Controls.OfType<Microsoft.Web.WebView2.WinForms.WebView2>().Single().CoreWebView2;
                await WaitFor(()=>shown.DocumentTitle==title);
                panel.Close();
            }
            await VerifyPanel("Side panel");
            var duplicate = new Page { Url=current.Url };
            session.Tabs.Add(duplicate);
            try { await VerifyPanel("Panel"); }
            finally { session.Tabs.Remove(duplicate); }
            File.AppendAllText("compatibility.log","Toolbar scoped action and duplicate fallback OK"+Environment.NewLine);
        }
        await extension.EnableAsync(false);
        using (var disabled = Popup())
        {
            await AddPageExtensions(disabled, active.View, current, _ => { });
            if (disabled.Items.OfType<ToolStripMenuItem>().Any(i => i.Text == "Search fixture"))
                throw new Exception("Disabled extension in page menu");
        }
        await extension.RemoveAsync();
        if((await web.Profile.GetBrowserExtensionsAsync()).Any(x=>x.Id==fixture.Id))throw new Exception("Extension removal");
        if(await web.ExecuteScriptAsync("1+1")!="2")throw new Exception("Page menu deferral");
        data.BookmarksBar=true;
        library.Bookmarks.Add(new("Local",current.Url,"Folder"));
        LayoutFrame();
        if(favorites.Items.Count!=2)throw new Exception("Bookmarks");
        var originalView=web;
        compactButton.PerformClick();
        if(web!=originalView || Math.Abs(current.ScrollY-480)>2 || !favorites.Visible)throw new Exception("Compact view continuity");
        compactButton.PerformClick();
        var first=current;
        History();CaptureFrame("panel-populated");
        if(own==null || live.Count!=1)throw new Exception("History renderer");
        ClosePage(current);
        if(current!=first || own!=null)throw new Exception("Restore site after history");
        using (var local = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork,
            System.Net.Sockets.SocketType.Stream,System.Net.Sockets.ProtocolType.Tcp))
        {
            local.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback,0));
            string refused = "http://"+local.LocalEndPoint+"/retry?q=44";
            var language = System.Globalization.CultureInfo.CurrentUICulture;
            // WebView2 callbacks can execute outside the awaiting code's execution context.
            var defaultLanguage = System.Globalization.CultureInfo.DefaultThreadCurrentUICulture;
            try
            {
                System.Globalization.CultureInfo.DefaultThreadCurrentUICulture =
                    System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("pt-BR");
                New(refused);
                await WaitFor(()=>active?.Failure is { Visible:true });
            }
            finally
            {
                System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = defaultLanguage;
                System.Globalization.CultureInfo.CurrentUICulture = language;
            }
            var failureTab=current;
            var failurePanel=active!.Failure!;
            if (web!.Settings.IsBuiltInErrorPageEnabled || current.Url!=refused || library.History.Any(x=>x.Url==refused))
                throw new Exception("Network failure URL/history");
            var savedTheme=data.Theme;
            data.Theme="Escuro"; Theme();
            Activate();
            await Task.Delay(170);
            var retryPoint = failurePanel.Retry.PointToScreen(new Point(failurePanel.Retry.Width/2,failurePanel.Retry.Height/2));
            if (active.View.Visible || WindowFromPoint(retryPoint) != failurePanel.Retry.Handle)
                throw new Exception("Retry button obscured");
            CaptureFrame("panel-connection-dark");
            using (var actual=new Bitmap(520,300))
            {
                var at=failurePanel.PointToScreen(new Point((failurePanel.Width-520)/2,(failurePanel.Height-300)/2));
                using (var graphics=Graphics.FromImage(actual)) graphics.CopyFromScreen(at,Point.Empty,actual.Size);
                actual.Save("panel-connection-desktop.png",System.Drawing.Imaging.ImageFormat.Png);
            }
            SelectPage(first);
            if(failurePanel.Visible)throw new Exception("Failure leaked across tabs");
            SelectPage(failureTab);
            if (!failurePanel.Visible)throw new Exception("Failure missing after switch");
            data.Theme="Claro";Theme();
            CaptureFrame("panel-connection-light");
            data.Theme=savedTheme;Theme();
            local.Listen(4);
            var center = (failurePanel.Retry.Height/2<<16) | (failurePanel.Retry.Width/2);
            PostMessage(failurePanel.Retry.Handle,0x201,1,center);
            PostMessage(failurePanel.Retry.Handle,0x202,0,center);
            using var socket=await local.AcceptAsync().WaitAsync(TimeSpan.FromSeconds(8));
            using var stream=new System.Net.Sockets.NetworkStream(socket);
            using var reader=new StreamReader(stream);
            var line=await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));
            if (line!="GET /retry?q=44 HTTP/1.1")throw new Exception("Retry destination "+line);
            while (!string.IsNullOrEmpty(await reader.ReadLineAsync())) { }
            await stream.WriteAsync("HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nConnection: close\r\n\r\n<title>Recovered</title>"u8.ToArray());
            socket.Shutdown(System.Net.Sockets.SocketShutdown.Send);
            await WaitFor(()=>web?.DocumentTitle=="Recovered" && active is { Loading:false, Failure:null });
            if(!failurePanel.IsDisposed) throw new Exception("Failure overlay leaked");
            ClosePage(failureTab);
            File.AppendAllText("compatibility.log","Search network error, tab isolation and retry OK"+Environment.NewLine);
        }
        await CheckEdges();
        string md=Path.Combine(Program.Root,"test.md");
        File.WriteAllText(md,"# Markdown test\n\n<script>document.title='fail'</script>");
        Navigate(new Uri(md).AbsoluteUri);
        await WaitFor(()=>web?.DocumentTitle=="test.md" && !active!.Loading);
        if(await web!.ExecuteScriptAsync("document.querySelector('h1').textContent")!="\"Markdown test\"") throw new Exception("Markdown");
        Navigate(url);
        await WaitFor(()=>web?.DocumentTitle=="Search test" && !active!.Loading);
        New(url);
        await WaitFor(()=>web?.DocumentTitle=="Search test" && !active!.Loading);
        var second=current;
        var regularWatch=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<40;i++){ SelectPage(i%2==0?first:second); tabs.Update(); }
        double regularMean=regularWatch.Elapsed.TotalMilliseconds/40;
        if (live.Count!=2 || live[first].View.Visible || !live[second].View.Visible) throw new Exception("Renderer visibility");
        ClosePage(second);
        New(url,true);
        await WaitFor(()=>web?.DocumentTitle=="Search test");
        if (!web!.Profile.IsInPrivateModeEnabled || Snapshot().Tabs.Count!=1) throw new Exception("Privacy");
        var privateTab=current;
        var temporary=Rules(privateTab);
        if (temporary.DisablePiP) throw new Exception("Unexpected PiP default");
        temporary.DisablePiP=true;
        if (DocumentRules(privateTab)==DocumentRules(first) || Rules(first).DisablePiP || library.Sites.Values.Any(site=>site.DisablePiP))
            throw new Exception("Private PiP leaked");
        temporary.DisablePiP=false;
        var switchWatch=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<40;i++){ SelectPage(i%2==0?first:privateTab); tabs.Update(); }
        double switchMean=switchWatch.Elapsed.TotalMilliseconds/40;
        if(live.Count!=2 || current!=privateTab) throw new Exception("Warm tabs");
        Split(first);
        if (panes.Count!=2 || !live.Values.All(l=>l.View.Visible)) throw new Exception("Split");
        ClosePage(panes.First(p=>p.Private));
        if (current!=first || live.Count!=1) throw new Exception("Close");
        var watch=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<1000;i++)session.Tabs.Add(new Page{Title="Test "+i});
        RefreshTabs();
        tabs.Update();
        string result=$"1001 rows first paint {watch.Elapsed.TotalMilliseconds:F2} ms";
        if(live.Count!=1)throw new Exception("Lazy tabs");
        watch.Restart();
        for(int i=0;i<100;i++){ Cycle(1); tabs.Update(); }
        result+=$"; select and paint mean {watch.Elapsed.TotalMilliseconds/100:F2} ms";
        result+=$"; regular warm switch {regularMean:F2} ms; regular/private warm switch {switchMean:F2} ms";
        compactButton.PerformClick();
        watch.Restart();
        for(int i=0;i<100;i++){Cycle(-1);tabs.Update();}
        result+=$"; icons only select and paint mean {watch.Elapsed.TotalMilliseconds/100:F2} ms";
        if(current!=first || live.Count!=1)throw new Exception("Compact cycle");
        if(!Compact || !session.SideIcons)throw new Exception("Compact state lost while cycling");
        compactButton.PerformClick();
        File.WriteAllText("timings.log",result);
        session.Tabs.RemoveRange(1,1000);
        SelectPage(first);
        session.SideIcons=true;Program.Dirty=true;Program.AutoSave();
        session.SideIcons=false;
        Program.Save();
        if(State.Load(Path.Combine(Program.Root,"session.json")).Windows.Single().SideIcons)throw new Exception("Pending autosave superseded final state");
        if (State.Load(Path.Combine(Program.Root,"session.json")).Windows.Single().Tabs.Single().Url!=url)
            throw new Exception("Restore");
        HardwareTest();
        await WaitFor(()=>web?.Source.EndsWith("hardware.html")==true && active?.Loading==false);
        string report="null";
        for(int attempt=0;attempt<130;attempt++)
        {
            report=await web!.ExecuteScriptAsync("document.querySelector('button:enabled') && document.querySelectorAll('section div').length===7 ? document.querySelector('section').innerText : null");
            if(report!="null")break;
            await Task.Delay(100);
        }
        if(report=="null")throw new Exception("Hardware diagnostics");
        File.AppendAllText("compatibility.log","Hardware report "+report+Environment.NewLine);
        await Task.Delay(200);
        using var screenshot=File.Create("panel-hardware.png");
        await web!.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,screenshot);
        await CheckOpenFileDialog();
    }
}
#endif
