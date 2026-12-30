using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Search;

static class ImportTests
{
    [DllImport("winsqlite3")] static extern int sqlite3_open([MarshalAs(UnmanagedType.LPUTF8Str)]string file,out IntPtr db);
    [DllImport("winsqlite3")] static extern int sqlite3_exec(IntPtr db,string sql,IntPtr callback,IntPtr arg,IntPtr error);
    [DllImport("winsqlite3")] static extern int sqlite3_close(IntPtr db);
    static void Database(string path,string sql)
    {
        if(sqlite3_open(path,out var db)!=0)throw new IOException();
        try{if(sqlite3_exec(db,sql,0,0,0)!=0)throw new IOException();}
        finally{sqlite3_close(db);}
    }
    public static void Run(Action<bool,string> check)
    {
        if(OperatingSystem.IsLinux())NativeLibrary.SetDllImportResolver(typeof(ImportTests).Assembly,(name,_,_)=>name=="winsqlite3"?NativeLibrary.Load("libsqlite3.so.0"):0);
        var root=Directory.CreateTempSubdirectory("Search import #").FullName;
        try{
            var chrome=Directory.CreateDirectory(Path.Combine(root,"Google/Chrome/User Data/Profile 2")).FullName;
            var file27 = Path.Combine(root, "sessions.json");
            File.WriteAllText(file27, """
                {"sessions":[{"name":"Work","windows":[
                  {"selected":3,"groups":[{"id":"g","name":"Reports"}],"tabs":[
                    {"entries":[{"url":"https://first.test/","title":"Current"},{"url":"https://later.test/"}],"index":1,"pinned":true},
                    {"entries":[{"url":"about:config"}]},
                    {"entries":[{"url":"https://last.test/"}],"groupId":"g"},
                    {"isPrivate":true,"url":"https://private.test/"}]},
                  {"incognito":true,"tabs":[{"url":"https://hidden.test/"}]},
                  {"tabs":[{"url":"https://user:password@example.test/"},{"url":"file:///home/document"}]}]},
                  {"name":"Two","windows":{"4":[{"url":"https://one.test/"}],"5":[{"url":"https://one.test/"}]}}]}
                """);
            string original27 = File.ReadAllText(file27);
            var target27 = new Session { Profile="Test", Space="Desk", SideIcons=true };
            var layouts27 = SessionImport.Read(file27,target27);
            check(layouts27.Count==2 && layouts27[0].Name=="Work","Session list");
            var work27 = layouts27[0].Windows.Single();
            check(work27.Tabs.Count==2 && work27.Selected==1,"Filtered session selection");
            check(work27.Tabs[0].Url=="https://first.test/" && work27.Tabs[0].Home==work27.Tabs[0].Url && layouts27[0].Pins==1,"Selected history item and pin");
            check(work27.Tabs[1].Group=="Reports","Session group");
            check(work27.SideIcons && work27.Visible.All(t=>t.Profile=="Test" && t.Space=="Desk"),"Destination window");
            check(layouts27[0].MissingWindows([work27]).Count==0,"Repeat import");
            check(layouts27[1].MissingWindows([layouts27[1].Windows[0]]).Count==1,"Partial window retry");
            check(layouts27[1].MissingWindows(layouts27[1].Windows).Count==0,"Intentional duplicate windows");
            check(File.ReadAllText(file27)==original27 && target27.Tabs.Count==0,"Read-only preview");
            var firefox=Directory.CreateDirectory(Path.Combine(root,"Mozilla/Firefox/Profiles/example.default")).FullName;
            File.WriteAllText(Path.Combine(chrome,"Bookmarks"),"""
                {"roots":{"bookmark_bar":{"name":"Toolbar","children":[{"name":"Work","children":[{"name":"One","url":"https://example.org/a"},{"url":"file:///skip"},{"url":"javascript:alert(1)"}]},{"name":"Empty","children":[]}]}}}
                """);
            File.WriteAllText(Path.Combine(chrome,"Preferences"),"""
                {"bookmark_bar":{"show_on_all_tabs":true},"download":{"prompt_for_download":true},"session":{"startup_urls":["https://example.org/start","file:///skip"]},"extensions":{"pinned_extensions":["aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"]},"default_search_provider_data":{"template_url_data":{"url":"https://www.bing.com/search?q={searchTerms}"}}}
                """);
            var version=Directory.CreateDirectory(Path.Combine(chrome,"Extensions",new string('a',32),"1.0")).FullName;
            File.WriteAllText(Path.Combine(version,"manifest.json"),"""{"name":"Example","update_url":"https://clients2.google.com/service/update2/crx"}""");
            Database(Path.Combine(chrome,"History"),"CREATE TABLE urls(title,url,last_visit_time,hidden,visit_count); INSERT INTO urls VALUES('Seen','https://example.org/visit',13360000000000000,0,8),('Hidden','https://example.org/hidden',13360000000000000,1,2);");
            Database(Path.Combine(firefox,"places.sqlite"),"CREATE TABLE moz_places(id,title,url,last_visit_date,hidden,visit_count); INSERT INTO moz_places VALUES(10,'Firefox','https://mozilla.org/',1700000000000000,0,5); CREATE TABLE moz_bookmarks(id,parent,type,title,fk,position); INSERT INTO moz_bookmarks VALUES(1,0,2,'Work',NULL,0),(2,1,1,'Mozilla',10,1);");
            string backups = Directory.CreateDirectory(Path.Combine(firefox, "sessionstore-backups")).FullName;
            var compressed = FirefoxFixture.Session();
            string recovery = Path.Combine(backups, "recovery.jsonlz4");
            File.WriteAllBytes(recovery, compressed);
            string backup = Path.Combine(backups, "recovery.baklz4");
            File.WriteAllBytes(backup, compressed);
            File.SetLastWriteTimeUtc(backup,DateTime.UtcNow.AddDays(-1));
            File.WriteAllBytes(Path.Combine(backups, "unrelated.jsonlz4"), compressed);
            void Reject(byte[] bytes, string reason)
            {
                string path = Path.Combine(root, "invalid.jsonlz4");
                File.WriteAllBytes(path, bytes);
                try { SessionImport.Read(path, target27); }
                catch (InvalidDataException) { check(true, reason); return; }
                throw new Exception(reason);
            }
            Reject(compressed[..10], "Short Mozilla header");
            Reject(compressed[..^4], "Truncated LZ4");
            var malformed = compressed.ToArray();
            malformed[0] = 0;
            Reject(malformed, "Invalid Mozilla signature");
            malformed = compressed.ToArray();
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(malformed.AsSpan(8), int.MaxValue);
            Reject(malformed, "Expanded size limit");
            string sessionFolder = Directory.CreateDirectory(Path.Combine(chrome,"Sessions")).FullName;
            File.WriteAllBytes(Path.Combine(sessionFolder,"Session_1234"),ChromiumFixture.Build());
            File.WriteAllBytes(Path.Combine(sessionFolder,"Tabs_1234"),ChromiumFixture.Build());
            File.WriteAllBytes(Path.Combine(chrome,"Last Session"),ChromiumFixture.Build(1));
            using (var encrypted = new MemoryStream(ChromiumFixture.Build(5)))
            {
                try { ChromiumSession.Read(encrypted,target27); throw new Exception("Accepted unknown SNSS version"); }
                catch (InvalidDataException) { check(true,"Protected session rejected"); }
            }
            string[] Fingerprints()=>Directory.GetFiles(root,"*",SearchOption.AllDirectories).Order().Select(f=>f+Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))+File.GetLastWriteTimeUtc(f).Ticks).ToArray();
            var before=Fingerprints();
            var profiles=BrowserProfile.Detect(root,root);
            check(profiles.Count==2,"Browser discovery");
            var src=profiles.Single(x=>!x.Firefox);
            var result=BrowserImport.Read(src);
            check(result.SessionFiles.Count == 2,"Current and legacy Chromium sessions");
            foreach (var file in result.SessionFiles)
            {
                var layout = SessionImport.Read(file.FullName,target27).Single();
                check(layout.Count == 3 && layout.Windows.Count == 2 && layout.Pins == 1,"SNSS windows and closure");
                var first = layout.Windows[0];
                check(first.Visible[0].Pinned && first.Tabs[first.Selected].Url=="https://work.example/","SNSS position and navigation");
                check(layout.Windows[1].Tabs.Single().Title=="Test","SNSS pruning and UTF16");
            }
            check(result.Warnings.Count==0,"Read safe SQLite snapshot");
            check(result.History.Single().Title=="Seen","Chrome history");
            check(result.Bookmarks.Single().Group=="Toolbar / Work"&&result.Folders.Contains("Toolbar / Empty"),"Nested and empty bookmark folders");
            check(result.Extensions.Single().Value=="Example"&&result.Pinned.Contains(result.Extensions.Single().Key),"Store extension and pin");
            check(result.Startup.Single().Url.EndsWith("start"),"Only web startup pages");
            var ff=BrowserImport.Read(profiles.Single(x=>x.Firefox));
            check(ff.Bookmarks.Single().Group=="Work"&&ff.History.Single().Title=="Firefox","Firefox places");
            check(ff.SessionFiles.Select(x => x.FullName).SequenceEqual(new[]{ recovery, backup }), "Firefox session order and scope");
            foreach (var candidate in ff.SessionFiles)
            {
                var layout = SessionImport.Read(candidate.FullName, target27).Single();
                check(layout.Windows.Count == 2 && layout.Count == 3 && layout.Pins == 1, "Mozilla public web tabs");
                var first = layout.Windows[0];
                check(first.Tabs[0].Title == "Notícias" && first.Tabs[first.Selected].Url == "https://work.example/", "Mozilla selection and title");
            }
            check(ff.History.Single().Visits==5 && result.History.Single().Visits==8,"Browser visit counts");
            var state=new State();
            var session=new Session();
            var library=state.Profiles["Default"];
            library.Bookmarks.Add(new("Keep","https://kept.example/"));
            result.Merge(state,session,false,false,false,[]);
            check(library.Bookmarks.Count==1&&library.History.Count==0&&!state.AskDownload,"Opt out");
            for(int i=0;i<2;i++)result.Merge(state,session,true,true,true,result.Startup);
            check(library.Bookmarks.Count==2&&library.Bookmarks[0].Title=="Keep"&&library.History.Count==1&&session.Visible.Count==1,"Merge twice without duplicates");
            check(state.Engine==Address.Engines[2]&&state.AskDownload&&state.BookmarksBar,"Mapped preferences");
            check(before.SequenceEqual(Fingerprints()),"Source files remain identical");
            File.WriteAllText(Path.Combine(chrome,"History-wal"),"in use");
            File.WriteAllText(Path.Combine(chrome,"Preferences"),"{invalid");
            var partial=BrowserImport.Read(src);
            check(partial.Warnings.Count==2&&partial.History.Count==0&&partial.Bookmarks.Count==1,"Skip dirty history and broken settings");
        }finally{Directory.Delete(root,true);}
    }
}
