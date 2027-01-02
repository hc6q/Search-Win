namespace Search;

sealed record AddressResult(Link Link, Page? Tab, string Icon)
{
    // A tab row uses its secondary label for "Switch to Tab", so a site
    // title alone could otherwise hide an internationalized hostname.
    public string Host { get; } = Address.Host(Link.Url);
    public string Detail => Tab == null ? Host : "Switch to Tab";
    public override string ToString()
    {
        if (Tab!=null && (Host.StartsWith("xn--",StringComparison.OrdinalIgnoreCase) ||
            Host.Contains(".xn--",StringComparison.OrdinalIgnoreCase))) return Host;
        return Link.Title.Length == 0 ? Link.Url : Link.Title;
    }

    public static AddressResult[] Find(string query, Session session, Page current, Library library)
    {
        var words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return [];
        var exact = new List<AddressResult>(7);
        var near = new List<AddressResult>(7);
        var seen = new HashSet<string>();
        bool Add(Link link, Page? tab, string icon)
        {
            if (seen.Contains(link.Url)) return false;
            bool typo = false;
            foreach (var word in words)
            {
                if (link.Title.Contains(word,StringComparison.OrdinalIgnoreCase) ||
                    link.Url.Contains(word,StringComparison.OrdinalIgnoreCase) ||
                    icon!="history" && link.Group.Contains(word,StringComparison.OrdinalIgnoreCase)) continue;
                if (near.Count == 7 || !Nearly(word,link.Title) && !Nearly(word,link.Url) && (icon=="history" || !Nearly(word,link.Group))) return false;
                typo = true;
            }
            if (!Address.Web(link.Url)) return false;
            if (!typo) seen.Add(link.Url);
            (typo ? near : exact).Add(new(link,tab,icon));
            return exact.Count == 7;
        }
        foreach (var p in session.Visible)
            if (p != current && p.Private == current.Private && !p.Draft &&
                Add(new(p.Label,p.Url,p.Group),p,"square.on.square")) return exact.ToArray();
        foreach (var link in library.Bookmarks)
            if (Add(link,null,"bookmark")) return exact.ToArray();
        if (!current.Private)
            foreach (var link in library.History)
                if (Add(link,null,"history")) return exact.ToArray();
        return exact.Concat(near).DistinctBy(x=>x.Link.Url).Take(7).ToArray();
    }

    // Fuzzy.swift: prefix distance at word boundaries, counting adjacent
    // transposition as one edit. Long pasted strings use exact lookup only.
    static bool Nearly(ReadOnlySpan<char> typed, ReadOnlySpan<char> text)
    {
        int n=typed.Length;
        if (n is <4 or >64) return false;
        int limit=n<8?1:2;
        Span<int> previous=stackalloc int[67], above=stackalloc int[67], row=stackalloc int[67];
        static bool Same(char a,char b)=>a==b || char.ToUpperInvariant(a)==char.ToUpperInvariant(b);
        while (!text.IsEmpty)
        {
            int start=0;
            while(start<text.Length && !char.IsLetterOrDigit(text[start]))start++;
            int end=start;
            while(end<text.Length && char.IsLetterOrDigit(text[end]))end++;
            var word=text[start..end];
            text=text[end..];
            if(word.Length<n-limit || !Same(word[0],typed[0]) && !(Same(word[0],typed[1]) && Same(word[1],typed[0]))) continue;
            int width=Math.Min(word.Length,n+limit);
            for(int j=0;j<=width;j++)above[j]=j;
            for(int i=1;i<=n;i++)
            {
                int low=Math.Max(1,i-limit), high=Math.Min(width,i+limit), best=i;
                row[low-1]=low==1?i:limit+1;
                if(high<width)row[high+1]=limit+1;
                for(int j=low;j<=high;j++)
                {
                    int cost=Math.Min(Math.Min(above[j],row[j-1])+1,above[j-1]+(Same(typed[i-1],word[j-1])?0:1));
                    if(i>1 && j>1 && Same(typed[i-1],word[j-2]) && Same(typed[i-2],word[j-1]))
                        cost=Math.Min(cost,previous[j-2]+1);
                    row[j]=cost;
                    best=Math.Min(best,cost);
                }
                if(best>limit) break;
                if(i==n)return true;
                var swap=previous; previous=above; above=row; row=swap;
            }
        }
        return false;
    }
}

sealed record SiteCompletion(string Display, string Destination, long Visits);

// History is newest first. Keep that order as the tie-breaker between sites.
sealed class FrequentSites
{
    Link[] snapshot = [];
    SiteCompletion[] ranked = [];

    public SiteCompletion? Match(string prefix, Library library, bool isPrivate)
    {
        if (isPrivate || prefix.Length is 0 or > 253 ||
            prefix.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '.')) return null;
        var history = library.History;
        if (snapshot.Length != history.Count || !Unchanged(history))
        {
            snapshot = history.ToArray();
            var sites = new Dictionary<string, SiteCompletion>();
            foreach (var link in snapshot)
            {
                if (!Address.Web(link.Url)) continue;
                var uri = new Uri(link.Url);
                if (!uri.IsDefaultPort || uri.HostNameType != UriHostNameType.Dns ||
                    !uri.Host.Contains('.') || uri.IsLoopback) continue;
                string host = uri.IdnHost;
                string display = host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
                if (!display.Contains('.') || display.Contains("xn--", StringComparison.Ordinal)) continue;
                long visits = Math.Max(1, link.Visits);
                if (sites.TryGetValue(display, out var existing))
                    sites[display] = existing with { Visits = existing.Visits + visits };
                else
                    sites.Add(display, new(display, uri.GetLeftPart(UriPartial.Authority) + "/", visits));
            }
            ranked = sites.Values.Where(site => site.Visits >= 2).OrderByDescending(site => site.Visits).ToArray();
        }
        return ranked.FirstOrDefault(site => site.Display.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    bool Unchanged(List<Link> history)
    {
        for (int i = 0; i < snapshot.Length; i++)
            if (!ReferenceEquals(history[i], snapshot[i])) return false;
        return true;
    }
}
