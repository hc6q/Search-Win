using System.Text.Json;
using System.Text.RegularExpressions;

namespace Search;

public sealed record PopupSize(int Width, int Height, bool Manual);

public record Link(string Title, string Url, string Group = "")
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Visits { get; init; }
    public bool Matches(string term) =>
        Title.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
        Url.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
        Group.Contains(term, StringComparison.CurrentCultureIgnoreCase);
    public override string ToString() => (Group.Length > 0 ? Group + "   /   " : "") + Title + "    " + Url;
}

public class Page
{
    string url = "", cachedHost = "";
    bool hostReady;
    string? cachedLabel, cachedInitial;
    public string Url
    {
        get => url;
        set
        {
            if (url == value) return;
            AddressDraft=null;
            url = value; hostReady = false; cachedInitial = null;
        }
    }
    public DateTime Touched { get; set; } = DateTime.UtcNow;
    public bool CanArchive(DateTime now, int hours) => hours > 0 && !Private && !Draft && !Pinned && Alias == "" && Group == "" && Address.Web(Url) && (now - Touched).TotalHours >= hours;
    public string Title { get; set; } = "";
    public string Alias { get; set; } = "";
    public string Home { get; set; } = "";
    public bool PinRow { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public byte[]? IconPixels { get; set; }
    public string PinLetter { get; set; } = "";
    public bool Pinned { get; set; }
    public bool Muted { get; set; }
    public string Space { get; set; } = "Principal";
    public string Group { get; set; } = "";
    public string Profile { get; set; } = "Default";
    public int ScrollY { get; set; }
    public double Zoom { get; set; } = 1;
    public bool Private;
    public bool Draft;
    // Unsubmitted text never belongs in a saved session or an exported space.
    [System.Text.Json.Serialization.JsonIgnore]
    public string? AddressDraft { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string Label => Alias.Length > 0 ? Alias : Title.Length > 0 ? Title : Url.Length > 0 ? Url : "New Tab";
    [System.Text.Json.Serialization.JsonIgnore]
    public string Host
    {
        get
        {
            if (!hostReady) { cachedHost = Address.Host(Url); hostReady = true; }
            return cachedHost;
        }
    }
    [System.Text.Json.Serialization.JsonIgnore]
    public string Initial
    {
        get
        {
            if (cachedInitial != null && cachedLabel == Label) return cachedInitial;
            cachedLabel = Label;
            string domain = Host;
            if (domain.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) domain = domain[4..];
            string name = domain.Length > 0 ? domain : cachedLabel.TrimStart();
            return cachedInitial = System.Globalization.StringInfo.GetNextTextElement(name.Length == 0 ? "·" : name).ToUpperInvariant();
        }
    }
    public Page Copy()
    {
        var copy=(Page)MemberwiseClone();
        copy.AddressDraft=null;
        return copy;
    }
}

public readonly record struct FolderKey(string Profile, string Space, string Group)
{
    public static FolderKey Of(Page p) => new(p.Profile,p.Space,p.Group);
}

public class Session
{
    public HashSet<FolderKey> CollapsedPins { get; set; } = [];

    // Reorder listed pins without touching other profiles, spaces or ordinary tabs.
    public Action? MovePinFolder(FolderKey source, Page target)
    {
        bool Listed(Page p) => p.Pinned && p.PinRow && !p.Private && p.Space == Space && p.Profile == Profile;
        if (source.Group == "" || source.Space != Space || source.Profile != Profile ||
            !Listed(target) || FolderKey.Of(target) == source) return null;
        var slots = Enumerable.Range(0,Tabs.Count).Where(i => Listed(Tabs[i])).ToArray();
        var before = slots.Select(i => Tabs[i]).ToArray();
        if (!before.Contains(target)) return null;
        // The strip groups interleaved pins by first occurrence. Loose pins each own a slot.
        var blocks = before.GroupBy(p => (p.Group, Loose: p.Group == "" ? p : null)).ToList();
        int from = blocks.FindIndex(b => b.Key.Group == source.Group);
        int to = blocks.FindIndex(b => b.Contains(target));
        if (from < 0 || to < 0 || from == to) return null;
        var moving = blocks[from];
        blocks.RemoveAt(from);
        blocks.Insert(to,moving);
        var after = blocks.SelectMany(b => b).ToArray();
        for (int i=0; i<slots.Length; i++) Tabs[slots[i]] = after[i];
        return () =>
        {
            if (Profile != source.Profile || Space != source.Space) return;
            for (int i=0; i<slots.Length; i++)
                if (slots[i] >= Tabs.Count || Tabs[slots[i]] != after[i] || !Listed(after[i])) return;
            for (int i=0; i<slots.Length; i++) Tabs[slots[i]] = before[i];
        };
    }

    public List<Page> Tabs { get; set; } = [];
    public List<int> SplitTabs { get; set; } = [];
    public List<double> Dividers { get; set; } = [];
    public static bool ValidDividers(IReadOnlyList<double> cuts, int count)
    {
        if (count is < 2 or > 4 || cuts.Count != count - 1) return false;
        double prior = 0;
        foreach (double cut in cuts)
        {
            if (!double.IsFinite(cut) || cut < prior + .08999 || cut > .91001) return false;
            prior = cut;
        }
        return true;
    }
    public int Selected { get; set; }
    public string Space { get; set; } = "Principal";
    public string Profile { get; set; } = "Default";
    public bool Side { get; set; } = true;
    public double PanelRatio { get; set; } = .32;
    public bool Folded { get; set; }
    public bool RightSide { get; set; }
    public bool SideIcons { get; set; }
    public int SideWidth { get; set; } = 232;
    [System.Text.Json.Serialization.JsonIgnore]
    public List<Page> Visible
    {
        get
        {
            // Stable partition without sorting or allocating an index for every tab.
            var result = new List<Page>(Math.Min(Tabs.Count, 128));
            foreach (var page in Tabs)
                if (page.Pinned && !page.PinRow && page.Profile == Profile && page.Space == Space) result.Add(page);
            foreach (var page in Tabs)
                if (page.Pinned && page.PinRow && page.Profile == Profile && page.Space == Space) result.Add(page);
            foreach (var page in Tabs)
                if (!page.Pinned && page.Profile == Profile && page.Space == Space) result.Add(page);
            return result;
        }
    }
    public Session Snapshot(Page? current, IEnumerable<Page>? panes = null, IReadOnlyList<double>? cuts = null)
    {
        var copy = (Session)MemberwiseClone();
        copy.Tabs = Tabs.Where(t => !t.Private && !t.Draft).ToList();
        copy.CollapsedPins = CollapsedPins.Count == 0 ? [] : copy.Tabs
            .Where(p => p.Pinned && p.PinRow && p.Group != "")
            .Select(FolderKey.Of).Where(CollapsedPins.Contains).ToHashSet();
        copy.SplitTabs = (panes ?? []).Where(t => !t.Private).Select(t => copy.Tabs.IndexOf(t)).Where(i => i >= 0).ToList();
        copy.Dividers = cuts != null && ValidDividers(cuts, copy.SplitTabs.Count) ? [.. cuts] : [];
        int selected = copy.Tabs.IndexOf(current!);
        copy.Selected = selected >= 0 ? selected : copy.SplitTabs.FirstOrDefault();
        return copy;
    }
}

public class Site
{
    public bool DisablePiP { get; set; }
    public bool Darken { get; set; }
    public bool AllowFontEnumeration { get; set; }
    public bool AllowPixelReadback { get; set; }
    public bool NoShield { get; set; }
    public bool Awake { get; set; }
    public bool Popups { get; set; }
    public List<string> Hidden { get; set; } = [];
    public string Css { get; set; } = "";
    public string Script { get; set; } = "";
}

public record Archived(string Title, string Url, DateTime Closed);
public sealed record SpaceLook(string Symbol, int Rgb, SpaceGradient? Gradient=null);
public class Library
{
    public Dictionary<string,string> Replacements { get; set; } = [];
    public HashSet<string> FoldedSpaces { get; set; } = [];
    public Dictionary<string,SpaceLook> SpaceLooks { get; set; } = [];
    public List<string> SpaceOrder { get; set; } = [];
    public IEnumerable<string> OrderedSpaces(Session session)
    {
        var present=session.Tabs.Where(t=>t.Profile==session.Profile).Select(t=>t.Space).Distinct().ToList();
        if(SpaceOrder.Count==0)return present;
        var names=present.ToHashSet();
        return SpaceOrder.Where(names.Contains).Concat(present).Distinct();
    }
    public Dictionary<string, string> Routes { get; set; } = [];
    public Dictionary<string, string> LastDownloadFolders { get; set; } = [];
    public string DownloadFolder { get; set; } = "";
    public List<Archived> Archive { get; set; } = [];
    public Dictionary<string, string> SearchKeys { get; set; } = [];
    public string? SearchSite(string input)
    {
        var parts = input.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !SearchKeys.TryGetValue(parts[0].ToLowerInvariant(), out var template) || !template.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return null;
        string target = template.Replace("%s", Uri.EscapeDataString(parts[1]));
        return Address.Web(target) ? target : null;
    }
    public Dictionary<string, string> ExtensionFolders { get; set; } = [];
    public Dictionary<string, PopupSize> PopupSizes { get; set; } = [];
    public Dictionary<string, string> ExtensionPins { get; set; } = [];
    public Dictionary<string, int> ExtensionShortcuts { get; set; } = [];
    public List<Link> PanelSites { get; set; } = [];
    public void TrimArchive(DateTime now)
    {
        Archive.RemoveAll(x => (now - x.Closed).TotalDays > 30);
        if (Archive.Count > 500) Archive.RemoveRange(500, Archive.Count - 500);
    }
    public List<Feed> Feeds { get; set; } = [];
    public List<Link> History { get; set; } = [];
    public List<string> BookmarkFolders { get; set; } = [];
    public List<Link> Bookmarks { get; set; } = [];
    public List<Link> Downloads { get; set; } = [];
    public Dictionary<string, Site> Sites { get; set; } = [];
    public Site For(string host)
    {
        if (!Sites.TryGetValue(host, out var value)) Sites[host] = value = new();
        return value;
    }
}

public class State : System.Text.Json.Serialization.IJsonOnDeserializing
{
    // Distinguish an incomplete file from a fresh session without parsing the
    // full history and every icon twice.
    void System.Text.Json.Serialization.IJsonOnDeserializing.OnDeserializing()
    {
        Windows=null!;
        Profiles=null!;
    }
    public List<Session> Windows { get; set; } = [];
    public Dictionary<string, Library> Profiles { get; set; } = new() { ["Default"] = new() };
    public string Engine { get; set; } = Address.Engines[0];
    public string Theme { get; set; } = "Sistema";
    public string Wallpaper { get; set; } = "";
    public bool StrictTracking { get; set; }
    public bool LimitFontEnumeration { get; set; }
    public bool LimitFingerprinting { get; set; }
    public bool Shield { get; set; } = true;
    public bool MemoryHint { get; set; }
    public bool HomeGrid { get; set; } = true;
    public bool LiveFolders { get; set; } = true;
    public bool AutoUpdates { get; set; } = true;
    public bool BookmarksInIcons { get; set; } = true;
    public bool SpaceNameAboveTabs { get; set; }
    public bool CollapseSpacePins { get; set; }
    public bool FloatOnScroll { get; set; }
    public bool SmoothSpeed { get; set; }
    public bool HorizontalPinFolders { get; set; }
    public bool ReduceAnimations { get; set; }
    public bool WindowButtonsRight { get; set; }
    public bool Toolbar { get; set; }
    public bool Cards { get; set; } = true;
    public string MailClient { get; set; } = Webmail.Clients[0];
    public bool PreviewMarkdown { get; set; } = true;
    public bool KeepScreenshots { get; set; }
    public bool ConfirmQuit { get; set; }
    public bool RememberDownloadFolder { get; set; }
    public bool AskDownload { get; set; }
    public bool BookmarksBar { get; set; }
    public bool GlobalKey { get; set; }
    public bool Suggestions { get; set; }
    public bool Passwords { get; set; }
    public bool Forms { get; set; }
    public int CloseAfterHours { get; set; }
    public int CpuPercent { get; set; }
    public int RamMiB { get; set; }
    public int CpuRate { get; set; } = 1;
    public int NetworkKbps { get; set; }
    public int SleepMinutes { get; set; } = 15;
    public List<string> Blocked { get; set; } = [];
    public Dictionary<string, string> Shortcuts { get; set; } = [];
    public int SessionFormat { get; set; } = 1;
    static State ReadSnapshot(string path)
    {
        var state=JsonSerializer.Deserialize<State>(File.ReadAllBytes(path)) ?? throw new JsonException("Empty session");
        if (state.SessionFormat>1)
            throw new NotSupportedException("This session needs a newer version of Search.");
        if (state.Windows==null || state.Profiles==null) throw new JsonException("Incomplete session");
        if (state.Windows.Any(w=>w==null || w.Tabs==null || !state.Profiles.ContainsKey(w.Profile)))
            throw new JsonException("Invalid window or profile");
        return state;
    }
    public static State Load(string path)
    {
        for(int attempt=0;;attempt++)
        {
            try { return ReadSnapshot(path); }
            catch(FileNotFoundException) when(!File.Exists(path+".tmp")) { return new(); }
            catch(IOException) when(attempt<3) { Thread.Sleep(50*(attempt+1)); }
            catch(Exception ex) when((ex is IOException or JsonException) && File.Exists(path+".tmp"))
            {
                return ReadSnapshot(path+".tmp");
            }
        }
    }
    public void Save(string path) => Write(path, JsonSerializer.SerializeToUtf8Bytes(this));
    public Task SaveAsync(string path)
    {
        // The live session is UI-owned. Pass immutable bytes to the disk worker.
        byte[] snapshot = JsonSerializer.SerializeToUtf8Bytes(this);
        return Task.Run(() => Write(path, snapshot));
    }
#if SMOKE
    internal static Action? AfterStage;
#endif
    static void Write(string path, byte[] snapshot)
    {
        // Keep a valid recovery file intact until the replacement has reached disk.
        string staged=path+".writing";
        using(var file=new FileStream(staged,FileMode.Create,FileAccess.Write,FileShare.None))
        {
            file.Write(snapshot);
            file.Flush(true);
        }
        File.Move(staged,path+".tmp",true);
#if SMOKE
        AfterStage?.Invoke();
#endif
        File.Move(path + ".tmp", path, true);
    }
}

public static class Address
{
    public static readonly string[] Engines = [
        "https://www.google.com/search?q=%s",
        "https://duckduckgo.com/?q=%s",
        "https://www.bing.com/search?q=%s",
        "https://www.ecosia.org/search?q=%s",
        "https://www.startpage.com/sp/search?query=%s",
        "https://kagi.com/search?q=%s",
        "https://search.brave.com/search?q=%s",
        "https://www.qwant.com/?q=%s"];
    public static string SelectedAddress(string text)
    {
        var value=text.Trim();
        if(value.Length is 0 or >8192 || value.Any(c=>char.IsControl(c) || char.IsWhiteSpace(c)) ||
           value.Contains('\\') || value.StartsWith("//")) return "";
        try
        {
            var url=Resolve(value,"");
            return Web(url) ? url : "";
        }
        catch(UriFormatException) { return ""; }
    }

    public static string SelectionSearch(string text,string engine)
    {
        var term=text.Trim();
        if(term.Length is 0 or >8192 || !engine.Contains("%s")) return "";
        var url=engine.Replace("%s",Uri.EscapeDataString(term));
        return url.StartsWith("https://",StringComparison.OrdinalIgnoreCase) && Web(url) ? url : "";
    }

    public static string HighlightLink(string source,string text)
    {
        var term=text.Trim();
        if(!Web(source) || term.Length is 0 or >1024 || term.Any(char.IsControl)) return "";
        var fragment=source.IndexOf('#');
        var baseUrl=fragment<0?source:source[..fragment];
        var anchor=fragment<0?"":source[(fragment+1)..].Split(":~:",2)[0];
        return baseUrl+"#"+anchor+":~:text="+Uri.EscapeDataString(term).Replace("-","%2D");
    }

    public static string? Internal(string url)
    {
        if (!url.StartsWith("search://", StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(url, UriKind.Absolute, out var parsed) || parsed.UserInfo != "" || !parsed.IsDefaultPort) return null;
        return parsed.Host switch
        {
            "settings" => "Settings",
            "bookmarks" => "Bookmarks",
            "history" => "History",
            "downloads" => "Downloads",
            _ => null
        };
    }
    public static bool Web(string s) => Uri.TryCreate(s, UriKind.Absolute, out var u)
        && u.Scheme is "https" or "http" && u.UserInfo.Length == 0 && !s.Contains('\\');
    public static string Host(string s) => Web(s) ? new Uri(s).IdnHost : "";
    public static string Resolve(string s, string engine)
    {
        s = s.Trim();
        if (Web(s)) return new Uri(s).AbsoluteUri;
        if (s.Contains("://") || Regex.IsMatch(s, @"^(javascript|file|data|vbscript|about|blob):", RegexOptions.IgnoreCase)) return "";
        if (!s.Any(char.IsWhiteSpace) && Uri.TryCreate("https://" + s, UriKind.Absolute, out var url)
            && url.UserInfo.Length == 0 && (url.Host.Contains('.') || url.IsLoopback || url.HostNameType == UriHostNameType.IPv6))
            return new UriBuilder(url) { Scheme = url.IsLoopback ? "http" : "https", Port = url.IsDefaultPort ? -1 : url.Port }.Uri.AbsoluteUri;
        // A missing scheme must not turn user:password@host into a search query.
        int colon = s.IndexOf(':');
        if (colon >= 0 && s.AsSpan(0, colon).IndexOfAny(" \t\r\n/?#") < 0 &&
            s.IndexOf('@', colon + 1) >= 0) return "";
        return s == "" ? "" : engine.Replace("%s", Uri.EscapeDataString(s));
    }
    public static bool Suggestible(string s) => s.Length is >= 3 and <= 80 && Regex.IsMatch(s, @"^[\p{L} ]+$") && s.Split(' ').All(w => w.Length <= 20);
    public static bool Matches(string host, string domain) => host == domain || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
    // Use only the destination host for rule selection. Open the intact Microsoft URL.
    public static string? RouteLink(string url, Dictionary<string,string> routes, IEnumerable<string> spaces)
    {
        if (!Web(url) || routes.Count==0) return null;
        var outer=new Uri(url);
        string host=outer.IdnHost;
        if (Matches(host,"safelinks.protection.outlook.com") ||
            host=="statics.teams.cdn.office.net" && outer.AbsolutePath.EndsWith("/atp-safelinks.html",StringComparison.Ordinal))
        {
            var values=outer.Query.TrimStart('?').Split('&').Select(part=>part.Split('=',2))
                .Where(pair=>Uri.UnescapeDataString(pair[0]).Equals("url",StringComparison.OrdinalIgnoreCase))
                .Take(2).ToArray();
            if (values is [{Length:2} pair])
            {
                string target=Uri.UnescapeDataString(pair[1]);
                if (Web(target) && !target.Any(char.IsControl) && target==target.Trim() &&
                    !Regex.IsMatch(target,@"^https?://[^/?#]*[@%]",RegexOptions.IgnoreCase))
                {
                    var match=Route(Host(target),routes,spaces);
                    if(match!=null)return match;
                }
            }
        }
        return Route(host,routes,spaces);
    }
    public static string? Route(string host, Dictionary<string, string> routes, IEnumerable<string> spaces)
        => routes.Where(x => Matches(host, x.Key) && spaces.Contains(x.Value)).OrderByDescending(x => x.Key.Length)
            .Select(x => x.Value).FirstOrDefault();
    public static string Clean(string url)
    {
        if (!Web(url)) return url;
        var b = new UriBuilder(url);
        b.Query = string.Join('&', b.Query.TrimStart('?').Split('&').Where(p =>
            !Regex.IsMatch(p, @"^(utm_[^=]+|fbclid|gclid|msclkid|mc_eid)=", RegexOptions.IgnoreCase)));
        return b.Uri.AbsoluteUri;
    }
}

public static class BookmarkFile
{
    public static IEnumerable<Link> Parse(string html)
    {
        var stack = new Stack<string>();
        string folder = "";
        foreach (Match m in Regex.Matches(html, """<H3[^>]*>(.*?)</H3>|<(/?)DL\b[^>]*>|<A\s+[^>]*?\bHREF\s*=\s*["']([^"']*)["'][^>]*>(.*?)</A>""",
            RegexOptions.IgnoreCase | RegexOptions.Singleline, TimeSpan.FromSeconds(3)))
        {
            if (m.Groups[1].Success) folder = System.Net.WebUtility.HtmlDecode(m.Groups[1].Value);
            else if (m.Groups[2].Success)
            {
                if (m.Groups[2].Value == "/") stack.TryPop(out _);
                else { stack.Push(folder); folder = ""; }
            }
            else
            {
                string url = System.Net.WebUtility.HtmlDecode(m.Groups[3].Value);
                if (Address.Web(url)) yield return new(System.Net.WebUtility.HtmlDecode(m.Groups[4].Value), url,
                    string.Join(" / ", stack.Reverse().Where(x => x.Length > 0)));
            }
        }
    }
    public static string Render(IEnumerable<Link> links)
    {
        static string Encode(string s) => System.Net.WebUtility.HtmlEncode(s);
        var b = new System.Text.StringBuilder("<!DOCTYPE NETSCAPE-Bookmark-file-1>\n<meta charset=utf-8>\n<TITLE>Search</TITLE>\n<H1>Search</H1>\n<DL><p>\n");
        foreach (var group in links.GroupBy(x => x.Group))
        {
            if (group.Key != "") b.AppendLine($"<DT><H3>{Encode(group.Key)}</H3><DL><p>");
            foreach (var x in group) b.AppendLine($"<DT><A HREF=\"{Encode(x.Url)}\">{Encode(x.Title)}</A>");
            if (group.Key != "") b.AppendLine("</DL><p>");
        }
        return b.AppendLine("</DL>").ToString();
    }
}
