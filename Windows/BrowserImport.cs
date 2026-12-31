using System.Runtime.InteropServices;
using System.Text.Json;

namespace Search;

sealed record BrowserProfile(string Browser, string Folder, bool Firefox = false)
{
    public override string ToString() => $"{Browser}   ·   {Path.GetFileName(Folder)}";
    public static List<BrowserProfile> Detect(string local, string roaming)
    {
        var output = new List<BrowserProfile>();
        void Find(string browser, string parent, bool firefox = false)
        {
            try
            {
                if (!Directory.Exists(parent)) return;
                foreach (var dir in Directory.EnumerateDirectories(parent).Prepend(parent))
                {
                    var name = Path.GetFileName(dir);
                    if (name is "System Profile" or "Guest Profile" || File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint)) continue;
                    bool Has(string file) => File.Exists(Path.Combine(dir, file));
                    if (firefox ? Has("places.sqlite") : Has("Bookmarks") || Has("Preferences") || Has("History") || Directory.Exists(Path.Combine(dir,"Sessions")))
                        output.Add(new(browser, dir, firefox));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        foreach (var (browser, path) in new[] {
            ("Chrome","Google/Chrome"), ("Chrome Beta","Google/Chrome Beta"), ("Chrome Canary","Google/Chrome SxS"),
            ("Edge","Microsoft/Edge"), ("Edge Beta","Microsoft/Edge Beta"), ("Brave","BraveSoftware/Brave-Browser"),
            ("Vivaldi","Vivaldi"), ("Chromium","Chromium"), ("Arc","TheBrowserCompany/Arc"),
            ("Yandex","Yandex/YandexBrowser"), ("Thorium","Thorium") })
            Find(browser, Path.Combine(local, path, "User Data"));
        Find("Opera", Path.Combine(roaming,"Opera Software/Opera Stable"));
        Find("Opera GX", Path.Combine(roaming,"Opera Software/Opera GX Stable"));
        Find("Firefox", Path.Combine(roaming,"Mozilla/Firefox/Profiles"), true);
        Find("Zen", Path.Combine(roaming,"zen/Profiles"), true);
        Find("LibreWolf", Path.Combine(roaming,"librewolf/Profiles"), true);
        return output.OrderBy(x => x.ToString()).ToList();
    }
}

// Use the Windows SQLite API in immutable read-only mode. Never create a
// journal, lock, temporary copy or shared-memory file in a source profile.
static class ImportSql
{
    const string Dll = "winsqlite3";
    [DllImport(Dll)] static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string name, out IntPtr db, int flags, IntPtr vfs);
    [DllImport(Dll)] static extern int sqlite3_prepare_v2(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string query, int bytes, out IntPtr stmt, IntPtr tail);
    [DllImport(Dll)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Dll)] static extern IntPtr sqlite3_column_text(IntPtr stmt, int index);
    [DllImport(Dll)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Dll)] static extern int sqlite3_close(IntPtr db);
    public static void Read(string file, string query, Action<Func<int,string>> row)
    {
        if (new FileInfo(file+"-wal") is { Exists:true, Length:>0 } || new FileInfo(file+"-journal") is { Exists:true, Length:>0 })
            throw new IOException("Close the source browser and retry.");
        int status = sqlite3_open_v2(new Uri(Path.GetFullPath(file)).AbsoluteUri+"?mode=ro&immutable=1", out var db, 1|64, IntPtr.Zero);
        try
        {
            if (status != 0 || sqlite3_prepare_v2(db,query,-1,out var stmt,IntPtr.Zero)!=0) throw new IOException();
            try
            {
                while ((status=sqlite3_step(stmt))==100) row(i=>Marshal.PtrToStringUTF8(sqlite3_column_text(stmt,i)) ?? "");
                if(status!=101) throw new IOException();
            }
            finally { sqlite3_finalize(stmt); }
        }
        finally { if(db!=IntPtr.Zero) sqlite3_close(db); }
    }
}

sealed class BrowserImport
{
    public readonly List<Link> Bookmarks=[], History=[], Startup=[];
    public readonly HashSet<string> Folders=[], Pinned=[];
    public readonly List<string> Warnings=[];
    public readonly List<FileInfo> SessionFiles = [];
    public readonly Dictionary<string,string> Extensions=[];
    public bool? Bar, Prompt;
    public string? Engine;
    public int Preferences => (Bar.HasValue?1:0)+(Prompt.HasValue?1:0)+(Engine!=null?1:0);
    static JsonElement Get(JsonElement obj, string name) => obj.ValueKind==JsonValueKind.Object && obj.TryGetProperty(name,out var n)?n:default;
    static string Str(JsonElement obj,string name) => Get(obj,name) is { ValueKind:JsonValueKind.String } s?s.GetString()!:"";
    static bool? Bool(JsonElement obj,string name) => Get(obj,name).ValueKind switch { JsonValueKind.True=>true, JsonValueKind.False=>false,_=>null };
    static string Join(string group,string name) => group.Length==0?name:group+" / "+name;
    static JsonDocument Json(string path)
    {
        if(new FileInfo(path).Length>64*1024*1024) throw new IOException();
        using var input=File.OpenRead(path);
        return JsonDocument.Parse(input,new JsonDocumentOptions{MaxDepth=128});
    }
    void Tree(JsonElement node,string parent)
    {
        string title=Str(node,"name"), url=Str(node,"url");
        if(Get(node,"children") is { ValueKind:JsonValueKind.Array } children)
        {
            string folder=title==""?parent:Join(parent,title);
            if(folder!="")Folders.Add(folder);
            foreach(var child in children.EnumerateArray())Tree(child,folder);
        }
        else if(Address.Web(url)) Bookmarks.Add(new(title,url,parent));
    }
    void Settings(JsonElement prefs)
    {
        Bar=Bool(Get(prefs,"bookmark_bar"),"show_on_all_tabs");
        Prompt=Bool(Get(prefs,"download"),"prompt_for_download");
        var template=Str(Get(Get(prefs,"default_search_provider_data"),"template_url_data"),"url");
        if(Address.Web(template))
        {
            string host=Address.Host(template);
            Engine=Address.Engines.FirstOrDefault(e=>Address.Host(e)==host);
        }
        if(Get(Get(prefs,"session"),"startup_urls") is { ValueKind:JsonValueKind.Array } urls)
            foreach(var item in urls.EnumerateArray())
                if(item.ValueKind==JsonValueKind.String && Address.Web(item.GetString()!))Startup.Add(new("",item.GetString()!));
        if(Get(Get(prefs,"extensions"),"pinned_extensions") is { ValueKind:JsonValueKind.Array } pins)
            foreach(var id in pins.EnumerateArray())if(id.ValueKind==JsonValueKind.String)Pinned.Add(id.GetString()!);
    }
    void Addons(string path)
    {
        foreach(var dir in Directory.EnumerateDirectories(path))
        {
            string id=Path.GetFileName(dir);
            if(StorePackage.ParseId(id)!=id || File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint))continue;
            try
            {
                var version=Directory.EnumerateDirectories(dir).Where(x=>!File.GetAttributes(x).HasFlag(FileAttributes.ReparsePoint)).OrderByDescending(Directory.GetLastWriteTimeUtc).FirstOrDefault();
                if(version==null)continue;
                string manifest=Path.Combine(version,"manifest.json");
                if(File.GetAttributes(manifest).HasFlag(FileAttributes.ReparsePoint))continue;
                using var doc=Json(manifest);
                var obj=doc.RootElement;
                if(Get(obj,"theme").ValueKind!=JsonValueKind.Undefined || !Uri.TryCreate(Str(obj,"update_url"),UriKind.Absolute,out var service) ||
                   service.Scheme!="https" || service.Host!="clients2.google.com")continue;
                var name=Str(obj,"name");
                Extensions[id]=name.StartsWith("__MSG_")||name==""?id:name;
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){Warnings.Add(id);}
        }
    }
    void Places(string file)
    {
        var folders=new Dictionary<string,(string title,string parent)>();
        var links=new List<(string parent,string title,string url)>();
        ImportSql.Read(file,"SELECT b.id,b.parent,b.type,b.title,p.url FROM moz_bookmarks b LEFT JOIN moz_places p ON p.id=b.fk WHERE b.type IN (1,2) ORDER BY b.parent,b.position",r=>{
            if(r(2)=="2") folders[r(0)]=(r(3),r(1));
            else if(Address.Web(r(4)))links.Add((r(1),r(3),r(4)));
        });
        string Group(string id)
        {
            var stack=new Stack<string>();
            for(int i=0;i<64 && folders.TryGetValue(id,out var f);i++){
                if(f.title!="")stack.Push(f.title);
                id=f.parent;
            }
            return string.Join(" / ",stack);
        }
        foreach(var key in folders.Keys)if(Group(key) is { Length:>0 } group)Folders.Add(group);
        foreach(var (parent,title,url) in links)Bookmarks.Add(new(title,url,Group(parent)));
    }
    public static BrowserImport Read(BrowserProfile profile)
    {
        var result=new BrowserImport();
        void Try(string name,Action<string> read)
        {
            string file=Path.Combine(profile.Folder,name);
            if(!File.Exists(file)&&!Directory.Exists(file))return;
            try{
                if(File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))throw new IOException();
                read(file);
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException or DllNotFoundException or EntryPointNotFoundException or FormatException or ArgumentException){
                if(!result.Warnings.Contains(name))result.Warnings.Add(name);
            }
        }
        if (profile.Firefox)
        {
            Try("places.sqlite", result.Places);
            void AddSession(string path)
            {
                var file = new FileInfo(path);
                if (file.Exists && file.Length > 0) result.SessionFiles.Add(file);
            }
            Try("sessionstore.jsonlz4", AddSession);
            Try("sessionstore-backups", _ =>
            {
                foreach (string name in new[] { "recovery.jsonlz4", "previous.jsonlz4", "recovery.baklz4" })
                    Try(Path.Combine("sessionstore-backups", name), AddSession);
            });
            result.SessionFiles.Sort((a,b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
        }
        else{
            void AddSession(string path)
            {
                var file = new FileInfo(path);
                if (file.Exists && file.Length > 8) result.SessionFiles.Add(file);
            }
            Try("Sessions", folder =>
            {
                foreach (var path in Directory.EnumerateFiles(folder, "Session_*").Where(ChromiumSession.IsSession))
                    Try(Path.Combine("Sessions", Path.GetFileName(path)), AddSession);
            });
            Try("Last Session", AddSession);
            Try("Current Session", AddSession);
            result.SessionFiles.Sort((a,b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            Try("Bookmarks",path=>{
                using var doc=Json(path);
                if(Get(doc.RootElement,"roots") is not {ValueKind:JsonValueKind.Object} roots)throw new JsonException();
                foreach(var node in roots.EnumerateObject()) result.Tree(node.Value,"");
            });
            Try("Preferences",path=>{using var doc=Json(path);result.Settings(doc.RootElement);});
            Try("Extensions",result.Addons);
        }
        var query=profile.Firefox?
            "SELECT title,url,last_visit_date,visit_count FROM moz_places WHERE last_visit_date>0 AND hidden=0 ORDER BY last_visit_date DESC LIMIT 5000":
            "SELECT title,url,last_visit_time,visit_count FROM urls WHERE last_visit_time>0 AND hidden=0 ORDER BY last_visit_time DESC LIMIT 5000";
        Try(profile.Firefox?"places.sqlite":"History",path=>ImportSql.Read(path,query,r=>{
            var url=r(1);
            if(!Address.Web(url)||!long.TryParse(r(2),out long ticks))return;
            long epoch=profile.Firefox?0:11644473600000000L;
            if(ticks<epoch||ticks>epoch+253402300799999999L)return;
            int.TryParse(r(3), out int visits);
            var date = DateTimeOffset.FromUnixTimeMilliseconds((ticks-epoch)/1000).LocalDateTime;
            result.History.Add(new(r(0),url,date.ToString("g")) { Visits = Math.Max(1, visits) });
        }));
        return result;
    }
    public string Merge(State state,Session session,bool bookmarks,bool history,bool prefs,IEnumerable<Link> tabs)
    {
        var target=state.Profiles[session.Profile];
        int b=target.Bookmarks.Count,h=target.History.Count,t=session.Tabs.Count;
        if(bookmarks){
            var known=target.Bookmarks.Select(x=>(x.Url,x.Group)).ToHashSet();
            target.Bookmarks.AddRange(Bookmarks.Where(x=>known.Add((x.Url,x.Group))));
            target.BookmarkFolders=target.BookmarkFolders.Union(Folders).ToList();
        }
        if(history){
            var known=target.History.Select(x=>x.Url).ToHashSet();
            target.History.AddRange(History.Where(x=>known.Add(x.Url)).Take(Math.Max(0,5000-h)));
        }
        if(prefs){
            state.BookmarksBar=Bar??state.BookmarksBar;
            state.AskDownload=Prompt??state.AskDownload;
            state.Engine=Engine??state.Engine;
        }
        var open=session.Visible.Where(x=>!x.Private).Select(x=>x.Url).ToHashSet();
        foreach(var link in tabs)
            if(Address.Web(link.Url)&&open.Add(link.Url))session.Tabs.Add(new Page{Url=link.Url,Title=link.Title,Profile=session.Profile,Space=session.Space});
        return $"{target.Bookmarks.Count-b} bookmarks   ·   {target.History.Count-h} history entries   ·   {session.Tabs.Count-t} tabs   ·   {(prefs?Preferences:0)} settings";
    }
}
