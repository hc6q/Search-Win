#if SMOKE
namespace Search;

partial class Browser
{
    // Isolated build for the Windows runner. No real user profile or external site.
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
        if (live.Count != 0) throw new Exception("Blank tab created a renderer");
        string file = Path.Combine(Program.Root,"article.html");
        File.WriteAllText(file,"<title>Search test</title><article>"+string.Concat(Enumerable.Repeat("<p>"+new string('a',400)+"</p>",5))+"</article>");
        var url = new Uri(file).AbsoluteUri;
        Navigate(url);
        await WaitFor(()=>web?.DocumentTitle=="Search test" && !active!.Loading);
        if (await web!.ExecuteScriptAsync(Resource("reader.js"))!="\"read\"") throw new Exception("Reader");
        var first=current;
        string md=Path.Combine(Program.Root,"test.md");
        File.WriteAllText(md,"# Markdown test\n\n<script>document.title='fail'</script>");
        Navigate(new Uri(md).AbsoluteUri);
        await WaitFor(()=>web?.DocumentTitle=="test.md" && !active!.Loading);
        if(await web!.ExecuteScriptAsync("document.querySelector('h1').textContent")!="\"Markdown test\"") throw new Exception("Markdown");
        Navigate(url);
        await WaitFor(()=>web?.DocumentTitle=="Search test" && !active!.Loading);
        New(url,true);
        await WaitFor(()=>web?.DocumentTitle=="Search test");
        if (!web!.Profile.IsInPrivateModeEnabled || Snapshot().Tabs.Count!=1) throw new Exception("Privacy");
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
        File.WriteAllText("timings.log",result);
        session.Tabs.RemoveRange(1,1000);
        SelectPage(first);
        Program.Save();
        if (State.Load(Path.Combine(Program.Root,"session.json")).Windows.Single().Tabs.Single().Url!=url)
            throw new Exception("Restore");
    }
}
#endif
