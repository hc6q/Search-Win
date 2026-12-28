#if SMOKE
namespace Search;

partial class Browser
{
    // Isolated build for the Windows runner. No real user profile or external site.
    public async Task Smoke()
    {
        async Task WaitFor(Func<bool> ready)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(35));
            while (!ready()) await Task.Delay(50,timeout.Token);
        }
        if (live.Count != 0) throw new Exception("Blank tab created a renderer");
        string file = Path.Combine(Program.Root,"article.html");
        File.WriteAllText(file,"<title>Search test</title><article>"+string.Concat(Enumerable.Repeat("<p>"+new string('a',400)+"</p>",5))+"</article>");
        var url = new Uri(file).AbsoluteUri;
        Navigate(url);
        await WaitFor(()=>web?.DocumentTitle=="Search test" && !active!.Loading);
        if (await web!.ExecuteScriptAsync(Resource("reader.js"))!="\"read\"") throw new Exception("Reader");
        var first=current;
        New(url,true);
        await WaitFor(()=>web?.DocumentTitle=="Search test");
        if (!web!.Profile.IsInPrivateModeEnabled || Snapshot().Tabs.Count!=1) throw new Exception("Privacy");
        Split(first);
        if (panes.Count!=2 || !live.Values.All(l=>l.View.Visible)) throw new Exception("Split");
        ClosePage(panes.First(p=>p.Private));
        if (current!=first || live.Count!=1) throw new Exception("Close");
        Program.Save();
        if (State.Load(Path.Combine(Program.Root,"session.json")).Windows.Single().Tabs.Single().Url!=url)
            throw new Exception("Restore");
    }
}
#endif
