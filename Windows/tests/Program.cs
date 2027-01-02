using System.Drawing;
using Search;
using System.Diagnostics;

int count = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    count++;
}
{
    Check(Address.SelectedAddress(" example.org/x ")=="https://example.org/x","selected bare URL");
    Check(Address.SelectedAddress("http://[::1]:8080/a")=="http://[::1]:8080/a","selected IPv6");
    foreach(var unsafeText in new[]{"javascript:alert(1)","file:///C:/Windows","data:text/plain,abc","regular text","https://a:b@example.org","//example.org","https://example.org/a b","https://example.org/\nb"})
        Check(Address.SelectedAddress(unsafeText)=="","invalid selection URL "+unsafeText);
    Check(Address.Engines.All(e=>Address.SelectionSearch(" ç & # ",e)==e.Replace("%s","%C3%A7%20%26%20%23")),"selection search providers");
    Check(Address.SelectionSearch("x","javascript:%s")=="" && Address.SelectionSearch("  ",Address.Engines[0])=="","invalid selection query");
    Check(Address.HighlightLink("https://example.org/?x=1#section:~:text=old","São-Paulo, A&B")=="https://example.org/?x=1#section:~:text=S%C3%A3o%2DPaulo%2C%20A%26B","highlight fragment");
    Check(Address.HighlightLink("file:///C:/x","abc")=="" && Address.HighlightLink("https://example.org","a\nb")=="","unsupported highlight");
}
{
    int? MatchActionTab(string json, string url="https://fixture.test/") =>
        ActionScope.Match(url,System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(json));
    Check(MatchActionTab("""[[8,"https://other.test/"],[42,"https://fixture.test/"]]""")==42,"exact tab");
    Check(MatchActionTab("""[[8,"https://fixture.test/"],[42,"https://fixture.test/"]]""")==null,"duplicate addresses");
    Check(MatchActionTab("""[[8,"https://fixture.test/#other"]]""")==null,"different fragment");
    Check(MatchActionTab("""[[8,"https://fixture.test/?q=2"]]""")==null,"different query");
    Check(MatchActionTab("""[[-1,"https://fixture.test/"]]""")==null,"invalid tab id");
    Check(MatchActionTab("""[[8,"file:///local"]]""","file:///local")==null,"no local files");
    Check(MatchActionTab("""[[8,null]]""")==null && MatchActionTab("[]")==null,"hidden tabs");
}
{
    var profile = System.Text.Json.JsonSerializer.Deserialize<Library>("{}")!;
    Check(profile.PopupSizes.Count == 0, "legacy profile has no sizes");
    profile.PopupSizes["a"] = new PopupSize(384,278,true);
    profile.PopupSizes["b"] = new PopupSize(360,240,false);
    var copy = System.Text.Json.JsonSerializer.Deserialize<Library>(System.Text.Json.JsonSerializer.Serialize(profile))!;
    Check(copy.PopupSizes["a"] == new PopupSize(384,278,true) && !copy.PopupSizes["b"].Manual, "extension sizes round trip");
    Check(!new Library().PopupSizes.ContainsKey("a"), "profile isolation");
}
{
    var display = new Rectangle(-2560,-200,2560,1400);
    foreach (int dpi in new[]{96,120,144,168,192})
    {
        var client = PopupGeometry.Fit(360,240,display,dpi);
        Check(client == new Size(360*dpi/96,240*dpi/96), $"popup at {dpi} dpi");
        var largest = PopupGeometry.Fit(int.MaxValue,int.MaxValue,display,dpi);
        Check(largest == new Size(800*dpi/96,600*dpi/96), $"popup cap at {dpi} dpi");
        var outer = largest + new Size(16,44);
        foreach (var edge in new[]{new Point(-3000,-500), new Point(300,1600)})
            Check(display.Contains(new Rectangle(PopupGeometry.Anchor(display,outer,edge.X,edge.Y),outer)), $"outer popup {edge} dpi {dpi}");
    }
    Check(PopupGeometry.Fit(800,600,new Rectangle(0,0,1024,768),192)==new Size(952,600),"popup on compact high DPI screen");
}
{
    var work = new Rectangle(0,0,1920,1040);
    var min = new Size(660,420);
    var centered = new WindowPlacement(new Rectangle(460,220,1000,600),work,96);
    Check(centered.Restore(work,96,min)==centered.Normal,"unchanged monitor geometry");
    var left = new Rectangle(-2560,-300,2560,1440);
    Check(centered.Restore(left,144,min)==new Rectangle(-2030,-30,1500,900),"negative display 150%");
    var edge = new WindowPlacement(new Rectangle(920,440,1000,600),work,96);
    Check(edge.Restore(new Rectangle(1920,48,1920,1032),120,min)==new Rectangle(2590,330,1250,750),"125% taskbar and bottom right");
    var small = new Rectangle(0,40,800,560);
    Check(centered.Restore(small,144,min)==small,"clamp oversized restore");
    var spanning = new WindowPlacement(new Rectangle(-360,-50,800,500),work,192);
    Check(spanning.Restore(work,192,min)==spanning.Normal,"preserve intentional spanning");
    Check(spanning.Restore(small,96,min)==new Rectangle(0,40,660,420),"detached monitor minimum");
    foreach (var dpi in new[]{96,120,144,168,192})
    foreach (var display in new[]{work,left,small,new Rectangle(300,-1200,1600,1160)})
        Check(display.Contains(edge.Restore(display,dpi,min)),"restored frame within work area");
}
{
    const string id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    System.Text.Json.JsonElement Parse(string text) => System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(text);
    var raw=Parse("""{"theme":{"brightness":90,"contrast":110,"token":"secret"},"layout":"wide","profile":{"email":"secret"},"popup":{"show_favicon":false},"history":["secret"]}""");
    var normalized=PortableSettings.Normalize(id,raw,true,out int skipped);
    Check(skipped==3 && !normalized.GetRawText().Contains("secret"),"skip unknown groups and values");
    Check(PortableSettings.BackupKeys(normalized).SequenceEqual(["theme.brightness","theme.contrast","layout","popup.show_favicon"]),"native settings");
    var wrapped=PortableSettings.Normalize(id,Parse("""{"local":{"settings":{"editor":{"highlight-current-line":true}}},"sync":{"theme":"dark","showBadge":false}}"""),true,out _);
    var chosen=PortableSettings.Select(wrapped,["sync.showBadge","settings.editor.highlight-current-line"]);
    Check(PortableSettings.BackupKeys(chosen).SequenceEqual(["settings.editor.highlight-current-line","sync.showBadge"]),"select across areas");
    Check(!PortableSettings.Select(wrapped,["settings.editor.highlight-current-line"]).TryGetProperty("sync",out _),"exclude sync");
    Check(PortableSettings.Normalize(id,chosen,false,out _).GetRawText()==chosen.GetRawText(),"legacy Search format");
    Check(PortableSettings.BackupKeys(PortableSettings.Normalize(id,Parse("""{"sync":{"theme":"auto"}}"""),true,out _)).Single()=="sync.theme","sync only");
    void Reject(string text,bool allow=true)
    {
        try { PortableSettings.Normalize(id,Parse(text),allow,out _); }
        catch(InvalidDataException){Check(true,text);return;}
        throw new Exception("Unexpected import: "+text);
    }
    var theme = PortableSettings.Normalize(id,Parse("""{"theme":{"mode":1,"engine":"dynamicTheme","lightSchemeTextColor":"#ABC123","darkSchemeTextColor":"url(bad)","stylesheet":"private"},"mode":1,"siteList":["private"]}"""),true,out int omissions);
    Check(omissions==4 && !theme.GetRawText().Contains("private"),"exclude CSS, site list and unrelated mode");
    Check(PortableSettings.BackupKeys(theme).SequenceEqual(["theme.mode","theme.engine","theme.lightSchemeTextColor"]),"theme-specific names");
    Reject("""{"theme":{"engine":"unrecognized","mode":2,"darkSchemeBackgroundColor":"#zzzzzz"}}""");
    var controls = PortableSettings.Normalize(id,Parse("""{"settings":{"Theme":{"styleSystemControls":false,"selectionColor":"auto","scrollbarColor":"#Ab1384"}}}"""),true,out _);
    Check(PortableSettings.BackupKeys(controls).SequenceEqual(["settings.Theme.styleSystemControls","settings.Theme.selectionColor","settings.Theme.scrollbarColor"]),"nested control colors");
    Reject("""{"selectionColor":"auto","styleSystemControls":true,"scrollbarColor":"#000000"}""");
    Reject("""{"theme":{"styleSystemControls":"true","scrollbarColor":"url(bad)","selectionColor":"#xyzxyz"}}""");
    Reject("""{"theme":{"lightSchemeTextColor":"auto","darkSchemeTextColor":""}}""");
    var unavailable = PortableSettings.Normalize(id,Parse("""{"extensionId":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","preferences":{"theme":"light"},"syncUnavailable":true}"""),false,out _);
    Check(unavailable.GetProperty("syncUnavailable").GetBoolean(),"retain unavailable sync warning");
    Reject(raw.GetRawText(),false);
    Reject("""{"extensionId":"other","preferences":{"theme":"dark"}}""");
    Reject("""{"local":{"theme":true,"theme":false}}""");
    Reject("""{"local":{"theme":"light"},"local":{"theme":"dark"}}""");
    Reject("""{"theme":[1,2],"__proto__":{"theme":true}}""");
    Reject("""{"sync":[],"local":{"enabled":false}}""");
    Reject("""{"theme":1e999}""");
    Reject("""{"layout":{"theme":{"ui":{"options":{"settings":{"theme":"dark"}}}}}}""");
    var encoded = PortableSettings.Normalize(id,Parse("""{"settings":"{\"theme\":\"dark\",\"private\":\"secret\",\"fontSize\":12}"}"""),true,out _);
    var filtered = PortableSettings.Select(encoded,["settings.theme"]);
    Check(!encoded.GetRawText().Contains("secret") && PortableSettings.BackupKeys(filtered).Single()=="settings.theme","encoded group filtered");
    Check(Parse(filtered.GetProperty("preferences").GetProperty("settings").GetString()!).GetProperty("theme").GetString()=="dark","encoded roundtrip");
    var lib = new Library();
    lib.ExtensionShortcuts[id]=4;
    var copy=System.Text.Json.JsonSerializer.Deserialize<Library>(System.Text.Json.JsonSerializer.Serialize(lib))!;
    Check(copy.ExtensionShortcuts[id]==4 && new Library().ExtensionShortcuts.Count==0,"shortcut profile isolation");
}
{
    string Entry(int v,bool draft=false) => System.Text.Json.JsonSerializer.Serialize(new {
        tag_name="windows-v0.1.0-alpha."+v, draft, assets=new[]{new {
            name=ReleaseFeed.Installer,state="uploaded",size=3,digest="sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            browser_download_url="https://example.org/ignored"
        }}
    });
    var feed="["+string.Join(",",Entry(40,true),Entry(39),Entry(37),Entry(38))+"]";
    Check(ReleaseFeed.Latest(feed,39)==null,"No downgrade or draft");
    var release=ReleaseFeed.Latest(feed,37)!;
    Check(release.Alpha==39 && release.Url=="https://github.com/hc6q/Search-Win/releases/download/windows-v0.1.0-alpha.39/Search-Setup-x64.exe","Highest public Windows update and fixed host");
    release.Verify(new MemoryStream("abc"u8.ToArray()),default).GetAwaiter().GetResult();
    foreach(var bytes in new[]{"ab","xyz","abcd"})
    {
        try { release.Verify(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(bytes)),default).GetAwaiter().GetResult(); throw new Exception("Accepted corrupt installer"); }
        catch(InvalidDataException){ Check(true,"Installer rejection"); }
    }
    try { ReleaseFeed.Latest(feed.Replace("sha256:","other:"),37); throw new Exception("Accepted wrong digest"); }
    catch(InvalidDataException){ Check(true,"Unsupported digest"); }
}
var draftPage=new Page{AddressDraft="unsent draft"};
Check(!System.Text.Json.JsonSerializer.Serialize(draftPage).Contains("unsent draft"),"Unsubmitted words stay in memory");
Check(draftPage.Copy().AddressDraft==null,"No draft copied between windows");
draftPage.Url="https://example.com/";
Check(draftPage.AddressDraft==null,"Navigation clears draft");
string draftInput="mailto:a+b@example.org?subject=Caf%C3%A9%0D%0ALink&subject=discard&body=x%26y&other=test";
Check(Webmail.Compose(draftInput,"Gmail")=="https://mail.google.com/mail/?view=cm&fs=1&to=a%2Bb%40example.org&su=Caf%C3%A9%20Link&body=x%26y","Gmail draft");
Check(Webmail.Compose(draftInput,"Fastmail")!.Contains("subject=Caf%C3%A9%20Link"),"Fastmail draft");
Check(Webmail.Compose(draftInput,"Outlook.com")!.StartsWith("https://outlook.live.com/"),"Outlook draft");
Check(Webmail.Compose(draftInput,"Proton Mail")!.StartsWith("https://mail.proton.me/inbox#mailto="),"Proton draft");
Check(Webmail.Compose("mailto:a@b?cc=x@y%0d%0abcc:me@here","Your mail app")=="mailto:a@b","Mail header rejection");
Check(Webmail.Compose("https://site.invalid","Gmail")==null && Webmail.Compose("mailto:"+new string('a',8000),"Gmail")==null,"Mail scheme and bounds");
Check(new Session{Tabs=[new Page{Draft=true}]}.Snapshot(null).Tabs.Count==0,"Draft excluded from restore");
Check(!Transfer.Spaces([new Page{Draft=true,Url="https://example.org/compose?body=Confidential"}]).Contains("Confidential"),"Draft excluded from export");
string Resolve(string s) => Address.Resolve(s, Address.Engines[0]);
AddressEdges.Run(Check);
foreach(var routePath in new[]{"settings/privacy","bookmarks","history","downloads"}) Check(Address.Internal("search://"+routePath)!=null,"Internal page "+routePath);
foreach(var routePath in new[]{"https://history","search://external","search://other@settings","search://settings:80/"}) Check(Address.Internal(routePath)==null,"Unrecognized page "+routePath);
Check(Resolve("example.org") == "https://example.org/", "domain");
Check(Resolve("localhost:4321/a") == "http://localhost:4321/a", "localhost");
Check(Resolve("127.0.0.1:8000") == "http://127.0.0.1:8000/", "loopback");
Check(Resolve("a b&ç").EndsWith("a%20b%26%C3%A7"), "query");
foreach (var template in Address.Engines) Check(Address.Web(Address.Resolve("query", template)), "engine " + template);
foreach (var s in new[] { "data:text/html,hi", "javascript:alert(1)", "file:///c:/tmp", "https://user@example.org", "ftp://host" }) Check(Resolve(s) == "", "scheme " + s);
Check(!Address.Suggestible("foo@example.org") && !Address.Suggestible("123456") && !Address.Suggestible("host.test") && Address.Suggestible("café verde"), "suggestion filters");
Check(Address.Clean("https://example.org/?utm_source=b&x=a&fbclid=abc#t") == "https://example.org/?x=a#t", "link cleaning");
Check(Address.Matches("a.ads.example", "ads.example") && !Address.Matches("badads.example", "ads.example"), "domain boundary");
Link[] links = [new("A & B", "https://example.org/?a=1&b=2", "Folder"), new("C", "https://test.example/")];
Check(BookmarkFile.Parse(BookmarkFile.Render(links)).SequenceEqual(links), "bookmarks roundtrip");
Check(!BookmarkFile.Parse("<a href='javascript:alert(1)'>hi</a>").Any(), "unsafe import");
Check(links[0].Matches("folder") && links[0].Matches("EXAMPLE.org") && links[0].Matches("a & b") && !links[0].Matches("other"),"Search link fields");
var routes = new Dictionary<string, string> { { "example.org", "One" }, { "docs.example.org", "Two" } };
Check(Address.Route("docs.example.org", routes, ["One", "Two"]) == "Two", "route specificity");
Check(Address.Route("docs.example.org", routes, ["One"]) == "One", "removed destination");
Check(Address.Route("badexample.org", routes, ["One"]) == null, "route boundary");
var state = new State();
var s1 = new Session();
var secret = new Page { Private = true, Url = "https://private.example", Title = "private title" };
var p1 = new Page { Url = "https://example.org" };
var p2 = new Page { Pinned = true, Url = "https://work.example" };
s1.Tabs.AddRange([p1, secret, p2, new Page { Space = "Two" }, new Page { Profile = "Other" }]);
Check(s1.Visible.SequenceEqual([p2, p1, secret]), "visible tab ordering");
p2.ScrollY=810;
state.Windows.Add(s1.Snapshot(p2,[p1,p2],[.61]));
Check(s1.Snapshot(secret,[p2,secret],[.5]).Selected==1,"restore nonprivate pane");
Check(s1.Snapshot(secret,[p2,secret],[.5]).Dividers.Count==0,"omit private layout");
Check(!Session.ValidDividers([.4,.41],3) && !Session.ValidDividers([double.NaN],2),"divider limits");
Check(state.Windows[0].Selected == 1 && s1.Snapshot(secret).Selected == 0, "private selection");
state.Profiles["Default"].For("example.org").Hidden.Add("#banner");
state.Profiles["Other"] = new();
{
    Dictionary<string,string> routes45=new() { ["example.org"]="Office",["docs.example.org"]="Reading" };
    string? Resolve45(string url) => Address.RouteLink(url,routes45,["Office","Reading"]);
    const string wrapper="https://nam01.safelinks.protection.outlook.com/?url=";
    const string inside="https%3A%2F%2Fdocs.example.org%2Fnotes";
    Check(Resolve45(wrapper+inside)=="Reading","Outlook Safe Links nested route");
    Check(Resolve45("https://statics.teams.cdn.office.net/path/atp-safelinks.html?url="+inside)=="Reading","Teams wrapper");
    Check(Resolve45("https://safelinks.protection.outlook.com.fake/?url="+inside)==null,"Reject fake wrapper");
    foreach(string test in new[]{inside+"&URL="+inside,inside+"&%75rl=", "https://a@example.org", "https://example.org%5C@other.test", "http://%40example.org", "javascript:alert(1)"})
        Check(Resolve45(wrapper+test)==null,"Unclear destination ignored "+test);
    var opts=new State{SpaceNameAboveTabs=true,CollapseSpacePins=true,SmoothSpeed=true,FloatOnScroll=true};
    var loaded45=new State();
    Transfer.Apply(Transfer.Settings(opts,new Session()),loaded45,new Session());
    Check(loaded45.SpaceNameAboveTabs && loaded45.CollapseSpacePins && loaded45.SmoothSpeed && loaded45.FloatOnScroll,"Portable video and space settings");
}
var path = Path.GetTempFileName();
try
{
    {
        var a=new Page{Title="a",Pinned=true,PinRow=true,Group="Work"};
        var b=new Page{Title="b",Pinned=true,PinRow=true,Group="Work"};
        var c=new Page{Title="c",Pinned=true,PinRow=true,Group="Read"};
        var other=new Page{Pinned=true,PinRow=true,Group="Work",Space="Other"};
        var prof=new Page{Pinned=true,PinRow=true,Group="Work",Profile="Other"};
        var loose=new Page{Pinned=true,PinRow=true};
        var hidden=new Page{Pinned=true,PinRow=true,Group="secret44",Private=true};
        var win=new Session{Tabs=[a,other,c,p1,prof,b,loose,hidden]};
        var original=win.Tabs.ToArray();
        win.CollapsedPins.UnionWith([FolderKey.Of(a),FolderKey.Of(hidden),new("Default","Principal","Gone")]);
        var undo=win.MovePinFolder(FolderKey.Of(a),c);
        Check(undo!=null && win.Tabs.SequenceEqual(new[]{c,other,a,p1,prof,b,loose,hidden}),"Move interleaved pins across folder");
        var snapshot=win.Snapshot(b);
        win.CollapsedPins.Clear();
        new State{Windows=[snapshot]}.Save(path);
        var reloaded=State.Load(path).Windows.Single();
        Check(reloaded.CollapsedPins.SetEquals([FolderKey.Of(a)]) && !File.ReadAllText(path).Contains("secret44"),"Persist existing nonprivate folded pins only");
        Check(reloaded.Tabs[reloaded.Selected].Title=="b" && reloaded.Tabs[0].Title=="c","Preserve active pin and order on restart");
        Check(!reloaded.CollapsedPins.Contains(FolderKey.Of(other)) && !reloaded.CollapsedPins.Contains(FolderKey.Of(prof)),"Independent folder namespaces");
        undo!();
        Check(win.Tabs.SequenceEqual(original),"Undo restores interleaving");
        Check(win.MovePinFolder(FolderKey.Of(a),b)==null && win.MovePinFolder(FolderKey.Of(a),other)==null &&
            win.MovePinFolder(FolderKey.Of(a),hidden)==null && win.MovePinFolder(FolderKey.Of(a),p1)==null,"Reject invalid folder targets");
        win.MovePinFolder(FolderKey.Of(a),loose);
        Check(win.Tabs[5]==a && win.Tabs[6]==b && loose.Group=="","Move past loose listed pin");
    }
    {
        var temp=path+".tmp";
        state.Profiles["Default"].FoldedSpaces.Add("Work");
        state.Save(temp);
        File.WriteAllText(path,"{}");
        Check(State.Load(path).Profiles["Default"].FoldedSpaces.Contains("Work"),"Recover incomplete session");
        File.WriteAllText(path,"""{"SessionFormat":2,"Windows":[],"Profiles":{}}""");
        try { State.Load(path); throw new Exception("Read unsupported session"); } catch(NotSupportedException) { Check(true,"Reject newer session"); }
        File.Delete(temp);
    }
    state.Windows[0].SideIcons=true;
    var writing=state.SaveAsync(path);
    state.Windows[0].SideIcons=false;
    writing.GetAwaiter().GetResult();
    Check(State.Load(path).Windows[0].SideIcons && !File.Exists(path+".tmp"), "Background save snapshot isolation");
    state.Save(path);
    Check(!State.Load(path).Windows[0].SideIcons,"Final save replaces autosave");
    Check(!File.ReadAllText(path).Contains("private"), "private serialization");
    File.Copy(path,path+".tmp");
    File.WriteAllText(path,"{");
    Check(State.Load(path).Windows.Single().Tabs.Count==4,"Restore complete pending session");
    File.Move(path+".tmp",path,true);
    var restored = State.Load(path);
    Check(restored.Windows[0].Tabs[1].ScrollY==810 && restored.Windows[0].Dividers.SequenceEqual([.61]),"scroll and divider restore");
    Check(restored.Windows[0].Tabs.Count == 4 && restored.Windows[0].Tabs[1].Pinned, "restore");
    Check(restored.Profiles["Other"].Sites.Count == 0 && restored.Profiles["Default"].Sites["example.org"].Hidden.Single() == "#banner", "site rules");
    for (int i = 0; i < 1000; i++) s1.Tabs.Add(new() { Url = "https://example.org/" + i });
    state.Windows[0] = s1.Snapshot(p1);
    state.Save(path);
    var watch = Stopwatch.StartNew();
    for (int i = 0; i < 50; i++) Check(State.Load(path).Windows[0].Tabs.Count == 1004, "bulk restore");
    Console.WriteLine($"1004 tabs · mean model load {watch.Elapsed.TotalMilliseconds / 50:F2} ms");
    foreach(int n in new[]{50,100,500})
    {
        var window = new Session();
        for(int j=0;j<n;j++) window.Tabs.Add(new Page{Url=$"https://example.test/{j}",Pinned=j<2});
        window.Tabs.Add(new Page{Url="https://private.test/",Private=true});
        state.Windows=[window.Snapshot(window.Tabs[n-1])];
        state.Save(path);
        File.Move(path,path+".tmp");
        try
        {
            var recovered=State.Load(path).Windows.Single().Tabs;
            Check(recovered.Count==n && recovered[0].Pinned && recovered[1].Pinned,"temporary recovery count");
            Check(recovered.Select(t=>t.Url).SequenceEqual(window.Tabs.Take(n).Select(t=>t.Url)),"private exclusion and order");
            File.WriteAllText(path,"{\"Windows\":[");
            Check(State.Load(path).Windows.Single().Tabs.Count==n,"truncated session fallback");
        }
        finally { File.Delete(path+".tmp"); }
    }
}
finally { File.Delete(path); }
var json = Transfer.Spaces([p1, p2, secret]);
Check(!json.Contains("private") && Transfer.ReadSpaces(json).Count == 2, "portable spaces");
Check(Transfer.ReadSpaces(json).First().Pinned, "pin transfer");
var rowPin = new Page{Pinned=true,PinRow=true,Group="Folder",Url="https://row.example"};
var ordered=new Session{Tabs=[rowPin,p1,p2]};
Check(ordered.Visible[0]==p2 && ordered.Visible[1]==rowPin,"square pins before row pins");
var rowRestored=Transfer.ReadSpaces(Transfer.Spaces([rowPin])).Single();
Check(rowRestored.PinRow && rowRestored.Group=="Folder","listed pin folder transfer");
var siteIcon=new Page{Title="Fallback",Url="https://www.example.org"};
Check(siteIcon.Initial=="E","Site icon uses host");
siteIcon.Url="https://another.example";Check(siteIcon.Initial=="A","Invalidate icon on navigation");
siteIcon.Url="";Check(siteIcon.Initial=="F","Fallback to title");
siteIcon.Alias="🌍 test";Check(siteIcon.Initial=="🌍","Unicode alias icon");
var compactSource=new Session{SideIcons=true,SideWidth=296,RightSide=true};
var compactCopy=compactSource.Snapshot(null);
Check(compactCopy.SideIcons && compactCopy.SideWidth==296 && compactCopy.RightSide,"Compact window preferences");
var compactImport=new Session();
Transfer.Apply(Transfer.Settings(new State(),compactSource),new State(),compactImport);
Check(compactImport.SideIcons && compactImport.SideWidth==296,"Compact settings roundtrip");
Transfer.Apply("""{"format":"search-settings","version":1,"sideWidth":52}""",new State(),compactImport);
Check(compactImport.SideIcons && compactImport.SideWidth==296,"Invalid width keeps expanded setting");
var settings = Transfer.Settings(new State { Theme = "Escuro", Shield = false, StrictTracking=true, LimitFingerprinting=true, LimitFontEnumeration=true }, new Session { Side = false });
Transfer.Apply(settings, state, s1);
Check(state.StrictTracking && state.LimitFingerprinting && state.LimitFontEnumeration,"privacy settings");
Check(!s1.Side && !state.Shield && state.Theme == "Escuro", "settings");
Check(s1.Snapshot(p2, [p1, secret, p2]).SplitTabs.SequenceEqual([0, 1]), "split privacy");
var fixtureRoot = Directory.CreateTempSubdirectory("SearchCrx");
try
{
    const string sample = "abcdefghijklmnopabcdefghijklmnop";
    Check(StorePackage.Letters(Convert.FromHexString("0123456789ABCDEF0123456789ABCDEF")) == sample, "id encoding");
    foreach (string input in new[] { sample, "https://chromewebstore.google.com/detail/test/" + sample + "?hl=en", "https://chrome.google.com/webstore/detail/" + sample })
        Check(StorePackage.ParseId(input) == sample, "store URL");
    foreach (string input in new[] { "https://example.org/detail/" + sample, "https://chromewebstore.google.com/?id=" + sample, "http://chromewebstore.google.com/detail/" + sample, "https://name@chromewebstore.google.com/detail/" + sample })
        Check(StorePackage.ParseId(input) == null, "invalid listing");
    void Refuse(string id, byte[] bytes, string test)
    {
        bool rejected = false;
        try { StorePackage.Prepare(bytes, id, fixtureRoot.FullName); }
        catch (InvalidDataException) { rejected = true; }
        Check(rejected, test);
    }
    foreach (bool ec in new[] { false, true })
    {
        var (id, bytes) = CrxFixture.Make(ec);
        var package = StorePackage.Prepare(bytes, id, fixtureRoot.FullName);
        Check(package.Name == "Search fixture" && package.Version == "1.0", "verified metadata");
        Check(package.Permissions.Length == 5 && package.Permissions.Contains("tts") && package.Permissions.Contains("contextMenus") && package.Permissions.Contains("sidePanel") && package.Permissions.Contains("storage"), "permissions");
        Check(File.Exists(Path.Combine(package.DirectoryPath, "content.js")) && !Directory.Exists(Path.Combine(package.DirectoryPath, "_metadata")), "file layout");
        Refuse(sample, bytes, "wrong id");
        Refuse(id, bytes[..15], "truncated header");
        bytes[^1] ^= 1;
        Refuse(id, bytes, "modified payload");
    }
    foreach (string entryPath in new[] { "../escape.js", "/root.js", "aux.txt", "drive:file", "sub\\bad.js" })
    {
        var bad = CrxFixture.Make(true, entryPath);
        Refuse(bad.Id, bad.Bytes, "invalid archive name");
    }
    var theme = CrxFixture.Make(true, manifest: "{\"theme\":{}}");
    Refuse(theme.Id, theme.Bytes, "Chrome theme");
}
finally { fixtureRoot.Delete(true); }
List<Link> ReadFeed(string xml)=>Feed.Parse(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml)),new Uri("https://blog.example/feed"));
var atom=ReadFeed("<feed xmlns='http://www.w3.org/2005/Atom'><entry><title>News</title><link rel='self' href='self'/><link href='/post'/></entry></feed>");
Check(atom.Single().Url=="https://blog.example/post","Atom alternate link");
var rss=ReadFeed("<rss><channel><item><link>javascript:bad()</link></item>"+string.Concat(Enumerable.Range(0,15).Select(i=>$"<item><title>Item {i}</title><link>https://news.example/{i}</link></item>"))+"</channel></rss>");
Check(rss.Count==12 && rss[0].Title=="Item 0" && rss.Last().Url.EndsWith("/11"),"RSS limits");
try{ReadFeed("<!DOCTYPE feed><feed/>");Check(false,"DTD rejected");}catch(System.Xml.XmlException){Check(true,"DTD rejected");}
var yesterday=DateTime.UtcNow.AddDays(-2);
var oldTab=new Page{Url="https://example.org",Touched=yesterday};
Check(oldTab.CanArchive(DateTime.UtcNow,24)&&!oldTab.CanArchive(DateTime.UtcNow,0),"Archive opt in");
oldTab.Pinned=true;
Check(!oldTab.CanArchive(DateTime.UtcNow,12),"Keep pins");
oldTab.Pinned=false;oldTab.Private=true;
Check(!oldTab.CanArchive(DateTime.UtcNow,12),"Keep private tabs out of archive");
var archiveLibrary=new Library();
for(int i=0;i<520;i++)archiveLibrary.Archive.Add(new("Item","https://example.org",yesterday));
archiveLibrary.Archive.Insert(0,new("Expired","https://example.org",yesterday.AddDays(-31)));
archiveLibrary.TrimArchive(DateTime.UtcNow);
Check(archiveLibrary.Archive.Count==500&&archiveLibrary.Archive[0].Title=="Item","Archive retention");
var shortcuts=new Library();
shortcuts.SearchKeys["wiki"]="https://example.org/search?q=%s";
Check(shortcuts.SearchSite("Wiki cats & dogs")=="https://example.org/search?q=cats%20%26%20dogs","Encoded site shortcut");
Check(shortcuts.SearchSite("wiki")==null&&shortcuts.SearchSite("other term")==null,"No shortcut match");
ImportTests.Run(Check);
{
    var ranking = new FrequentSites();
    var visits = new Library { History = [
        new("Recent","https://yesterday.example/"){Visits=2},
        new("Clip","https://www.youtube.com/watch?v=example"){Visits=3},
        new("Home","https://www.youtube.com/"),
        new("Other","https://yellow.example/"){Visits=4},
        new("Single","https://once.example/")] };
    Check(ranking.Match("Y",visits,false) is {Display:"youtube.com",Destination:"https://www.youtube.com/",Visits:4},"Frequency across paths and recent tie");
    Check(ranking.Match("ye",visits,false)?.Display=="yellow.example","Narrow prefix");
    Check(ranking.Match("y",visits,true)==null,"Private address input");
    Check(ranking.Match("o",visits,false)==null,"Single visit is not frequent");
    Check(ranking.Match("y music",visits,false)==null,"Keep search phrases");
    Check(ranking.Match("y",new Library(),false)==null,"Separate profile");
    visits.History.Clear();
    Check(ranking.Match("y",visits,false)==null,"Forget cleared history");
}
{
    var source24=new State();
    foreach(var preset in SpaceGradient.Presets)
        for(int strength=0;strength<4;strength++){
            var style=preset.Gradient with {Strength=strength,Grain=true,Angle=271.5};
            source24.Profiles["Default"].SpaceLooks["Studio"]=new SpaceLook("globe",0x3384ee,style);
            var restored24=Transfer.ReadBundle(Transfer.Spaces([new Page{Space="Studio"}],source24)).Single();
            Check(restored24.Look?.Gradient==style,"Gradient roundtrip "+preset.Name);
            Check(style.Valid && style.Stops(false).Length==24 && style.Stops(true).Length==24,"Gradient stops "+preset.Name);
        }
    using var bad24=System.Text.Json.JsonDocument.Parse("""{"gradient":{"colours":["#123456","oops"]}}""");
    Check(SpaceGradient.Read(bad24.RootElement)==null,"Malformed gradient ignored");
    using var mac24=System.Text.Json.JsonDocument.Parse("""{"gradient":{"colours":["#123456","#ABCDEF"],"grain":true}}""");
    Check(SpaceGradient.Read(mac24.RootElement)==new SpaceGradient("#123456","#ABCDEF",Grain:true),"Mac defaults");
}
{
    var source23=new State();
    var library23=source23.Profiles["Default"];
    library23.SpaceOrder=["Empty","Studio","Hidden"];
    library23.SpaceLooks["Studio"]=new("paintbrush",0x7267e8);
    library23.SpaceLooks["Empty"]=new("lock",0xe24783);
    library23.SpaceLooks["Hidden"]=new("mail",0x249c60);
    var doc23=Transfer.Spaces([
        new Page{Space="Studio",Url="https://example.org",Pinned=true,PinLetter="S"},
        new Page{Space="Hidden",Private=true,Url="https://secret.example"},
        new Page{Space="Empty"},
        new Page{Space="Draft",Draft=true,Url="https://draft.example"}],source23);
    Check(!doc23.Contains("Hidden") && !doc23.Contains("Draft") && !doc23.Contains("secret.example"),"Private space metadata excluded");
    var bundle=Transfer.ReadBundle(doc23);
    Check(bundle.Count==2 && bundle[0].Name=="Empty" && bundle[1].Name=="Studio","Custom export order");
    Check(bundle[1].Pages.Single().PinLetter=="S","Preserve pin letter");
    Check(bundle[0].Look==library23.SpaceLooks["Empty"] && bundle[1].Look==library23.SpaceLooks["Studio"],"Exact Windows styles");
    var dest=new State();
    var owner23=dest.Profiles["Default"];
    owner23.SpaceLooks["Studio"]=new("globe",0x3384ee);
    var added=Transfer.AddSpaces(dest,[new Page{Space="Local"},new Page{Space="Studio"}],bundle);
    Check(added.Count==2 && added[0].Url=="" && added[1].Space=="Studio (2)","Blank space and conflict suffix");
    Check(owner23.SpaceLooks["Studio"].Symbol=="globe" && owner23.SpaceLooks["Studio (2)"].Symbol=="paintbrush","Existing style not overwritten");
    Check(owner23.SpaceOrder.SequenceEqual(["Local","Studio","Empty","Studio (2)"]),"Existing shortcut positions");
    var mac=Transfer.ReadBundle("""{"format":"search-spaces","version":1,"profiles":[{"name":"Mac","spaces":[{"name":"Study","colour":1,"icon":"book"},{"name":"Unknown","colour":99,"icon":"invalid"},{"name":"Old"}]}]}""");
    Check(mac[0].Look==new SpaceLook("reader",0x3384ee) && mac[1].Look==null && mac[2].Look==null,"Mac palette and legacy fallback");
    var settings23=new State();
    Transfer.Apply(Transfer.Settings(new State{WindowButtonsRight=true,Toolbar=true,ReduceAnimations=true,HorizontalPinFolders=true,BookmarksInIcons=false},new Session()),settings23,new Session());
    Check(settings23.HorizontalPinFolders && !settings23.BookmarksInIcons,"Transfer compact bookmarks and pin folders");
    Check(settings23.ReduceAnimations,"Transfer reduced motion");
    Check(settings23.WindowButtonsRight && settings23.Toolbar,"Transfer window buttons and toolbar");
    foreach(var (symbol,_) in SpacePalette.SpaceIcons)
        foreach(var (_,rgb) in SpacePalette.SpaceColors){
            library23.SpaceLooks["Studio"]=new(symbol,rgb);
            var sample=Transfer.ReadBundle(Transfer.Spaces([new Page{Space="Studio"}],source23)).Single();
            Check(sample.Look==library23.SpaceLooks["Studio"],"Palette roundtrip "+symbol+" "+rgb);
        }
}
{
    var spaces=new Session{Tabs=[new Page{Space="Personal"},new Page{Space="Work"},new Page{Space="Work"},new Page{Space="Elsewhere",Profile="Other"}]};
    var source=new State();var profile=source.Profiles["Default"];
    profile.SpaceOrder.AddRange(["Work","Missing","Work"]);
    profile.SpaceLooks["Personal"]=new("globe",0x3384ee);
    source.Profiles["Other"]=new();
    var copy=System.Text.Json.JsonSerializer.Deserialize<State>(System.Text.Json.JsonSerializer.Serialize(source))!;
    Check(copy.Profiles["Default"].OrderedSpaces(spaces).SequenceEqual(["Work","Personal"]),"Space order excludes missing names and duplicates");
    Check(copy.Profiles["Default"].SpaceLooks["Personal"]==new SpaceLook("globe",0x3384ee),"Space style saved");
    Check(copy.Profiles["Other"].SpaceLooks.Count==0,"Independent space styles");
}
{
    var activePage=new Page();
    var openPage=new Page{Title="GitHub issues",Url="https://github.com/issues"};
    var win=new Session{Tabs=[activePage,openPage,new Page{Title="Private",Url="https://hidden.test/",Private=true},new Page{Title="Other space",Url="https://elsewhere.test/",Space="Other"}]};
    var addressLibrary=new Library{Bookmarks=[new("GitHub Docs","https://docs.example/","Work"),new("Downloads","https://files.test/")],History=[new("Githbu exact","https://exact.test/"),new("GitHub issues","https://github.com/issues")]};
    AddressResult[] Find(string q)=>AddressResult.Find(q,win,activePage,addressLibrary);
    Check(Find("githbu")[0].Icon=="history","Exact over typo");
    Check(Find("github").Count(x=>x.Link.Url==openPage.Url)==1 && Find("github")[0].Tab==openPage,"Switch tab and deduplicate");
    Check(Find("githb issu").Single().Tab==openPage,"Multiple words");
    Check(Find("work githbu").Single().Icon=="bookmark","Folder and typo");
    Check(Find("dwonlaods").Single().Link.Title=="Downloads","Two swaps");
    Check(Find("igthu").First().Tab==openPage,"Initial swap");
    Check(Find("gti").Length==0 && Find("hidden").Length==0 && Find("elsewhere").Length==0,"Short words and isolation");
    activePage.Private=true;
    Check(Find("exact").Length==0 && Find("issues").Length==0 && Find("hidden").Length==1,"Private search");
}
{
    var activePage=new Page();
    var win=new Session{Tabs=[activePage]};
    var library=new Library();
    foreach(var host in new[]{"\u0430pple.test","xn--pple-43d.test","shop.bücher.test"})
    {
        string expected=host.StartsWith("shop.")?"shop.xn--bcher-kva.test":"xn--pple-43d.test";
        var tab=new Page{Title="Trusted brand",Url=$"https://{host}/path?x=1#section"};
        win.Tabs.Add(tab);
        AddressResult Result()=>AddressResult.Find("Trusted",win,activePage,library).Single();
        var hit=Result();
        Check(hit.ToString()==expected && hit.Detail=="Switch to Tab","IDN visible on tab suggestion");
        Check(hit.Tab==tab && hit.Link.Url==tab.Url,"IDN destination intact");
        win.Tabs.Remove(tab);
        var entry=new Link(tab.Title,tab.Url){Visits=20};
        library.Bookmarks.Add(entry);
        Check(Result().Detail==expected,"IDN bookmark detail");
        library.Bookmarks.Clear();
        library.History.Add(entry);
        Check(Result().Detail==expected,"IDN history detail");
        Check(new FrequentSites().Match(expected[..1],library,false)==null,"No automatic IDN completion");
        library.History.Clear();
    }
    var ascii=new Page{Title="Ordinary tab",Url="https://prefix-xn--label.test/"};
    win.Tabs.Add(ascii);
    Check(AddressResult.Find("Ordinary",win,activePage,library).Single().ToString()==ascii.Title,"ASCII title preserved");
}
Console.WriteLine($"{count} assertions passed");
