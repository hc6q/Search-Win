using System.Text.Json;
using System.Text.RegularExpressions;

namespace Search;

// Portable subset of SpacesExport.swift and SettingsTransfer.swift.
public static class Transfer
{
    public static string Spaces(IEnumerable<Page> pages, State? data = null)
    {
        var profiles = pages.Where(p => !p.Private && !p.Draft && (p.Url=="" || Address.Web(p.Url)))
            .GroupBy(p => p.Profile).Select(profile =>
        {
            var library = data?.Profiles.GetValueOrDefault(profile.Key);
            var groups = profile.GroupBy(p => p.Space).ToDictionary(g => g.Key);
            var order = (library?.SpaceOrder ?? []).Concat(groups.Keys).Distinct().Where(groups.ContainsKey);
            var spaces = order.Select(name =>
            {
                var space = groups[name].Where(p => p.Url!="").ToList();
                var look = library?.SpaceLooks.GetValueOrDefault(name);
                return new
                {
                    name,
                    colour = SpacePalette.MacColour(look?.Rgb ?? 0),
                    icon = SpacePalette.MacIcon(look?.Symbol),
                    windowsStyle = look == null ? null : new {look.Symbol,look.Rgb},
                    gradient = look?.Gradient is { Valid:true } g ? new { colours=g.Colours, angle=g.Angle, grain=g.Grain } : null,
                    windowsStrength = look?.Gradient?.Strength,
                    groups = space.Where(p => !p.Pinned && p.Group != "").Select(p => p.Group).Distinct().Select(g => new { id = g, name = g }),
                    folders = space.Where(p => p.Pinned && p.Group != "").Select(p => p.Group).Distinct().Select(g => new { id = g, name = g }),
                    pins = space.Where(p => p.Pinned).Select(p => new { title = p.Label, url = Address.Web(p.Home) ? p.Home : p.Url, listed = p.PinRow, folder = p.Group == "" ? null : p.Group, letter = p.PinLetter }),
                    tabs = space.Where(p => !p.Pinned).Select(p => new { title = p.Label, url = p.Url, group = p.Group == "" ? null : p.Group })
                };
            });
            return new { name = profile.Key, everySpace = Array.Empty<object>(), spaces };
        });
        return JsonSerializer.Serialize(new { format = "search-spaces", version = 1, exported = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"), profiles });
    }
    static string Text(JsonElement e, string key) => e.TryGetProperty(key, out var value) ? value.GetString() ?? "" : "";
    static IEnumerable<JsonElement> Rows(JsonElement e, string key) => e.TryGetProperty(key, out var items) ? items.EnumerateArray() : [];
    static JsonElement Validate(JsonDocument doc, string format)
    {
        var root = doc.RootElement;
        if (Text(root, "format") != format || root.GetProperty("version").GetInt32() != 1) throw new InvalidDataException("Formato ou versão incompatível.");
        return root;
    }
    public static List<Page> ReadSpaces(string json) => ReadBundle(json).SelectMany(x=>x.Pages).ToList();
    public sealed record ImportedSpace(string Profile,string Name,SpaceLook? Look,List<Page> Pages);
    public static List<ImportedSpace> ReadBundle(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var bundle = new List<ImportedSpace>();
        int total=0;
        foreach (var profile in Rows(Validate(doc, "search-spaces"), "profiles"))
        {
            string name = Regex.Replace(Text(profile, "name"), "[^a-zA-Z0-9_-]", "_");
            if (name.Length == 0 || name.Length > 48) throw new InvalidDataException("Nome de perfil inválido.");
            foreach (var space in Rows(profile, "spaces"))
            {
                string spaceName = Text(space, "name");
                if (string.IsNullOrWhiteSpace(spaceName)) spaceName="Principal";
                var pages = new List<Page>();
                foreach (bool pin in new[] { true, false })
                {
                    var groups = Rows(space, pin ? "folders" : "groups").ToDictionary(g => Text(g, "id"), g => Text(g, "name"));
                    var items = pin ? Rows(profile, "everySpace").Concat(Rows(space, "pins")) : Rows(space, "tabs");
                    foreach (var item in items)
                    {
                        var url = Text(item, "url");
                        if (!Address.Web(url)) continue;
                        pages.Add(new Page
                        {
                            Url = url,
                            Title = Text(item, "title"),
                            Home = pin ? url : "",
                            Pinned = pin,
                            PinLetter = pin && Text(item,"letter") is {Length:>0 and <=16} letter ? System.Globalization.StringInfo.GetNextTextElement(letter) : "",
                            PinRow = pin && item.TryGetProperty("listed", out var listed) && listed.ValueKind == JsonValueKind.True,
                            Space = spaceName,
                            Profile = name,
                            Group = groups.GetValueOrDefault(Text(item, pin ? "folder" : "group"), "")
                        });
                        if (++total > 20000) throw new InvalidDataException("Limite de abas excedido.");
                    }
                }
                if (bundle.Count>=20000) throw new InvalidDataException("Limite de espaços excedido.");
                var look=SpacePalette.Read(space);
                if(SpaceGradient.Read(space) is {} gradient) look=(look??new SpaceLook("square.stack",0)) with { Gradient=gradient };
                bundle.Add(new(name,spaceName,look,pages));
            }
        }
        return bundle;
    }
    // Reserve names across every window sharing the target profile. Keep
    // existing shortcuts stable and append imported spaces in file order.
    public static List<Page> AddSpaces(State state, IEnumerable<Page> existing, IEnumerable<ImportedSpace> spaces)
    {
        var pages = new List<Page>();
        var occupied = existing.ToLookup(x=>x.Profile,x=>x.Space,StringComparer.OrdinalIgnoreCase);
        foreach (var group in spaces.GroupBy(x=>x.Profile,StringComparer.OrdinalIgnoreCase))
        {
            string profile = state.Profiles.Keys.FirstOrDefault(x=>StringComparer.OrdinalIgnoreCase.Equals(x,group.Key)) ?? group.Key;
            if (!state.Profiles.TryGetValue(profile,out var library)) state.Profiles[profile]=library=new Library();
            var order = library.SpaceOrder.Concat(occupied[profile]).Distinct().ToList();
            var taken = order.Concat(library.SpaceLooks.Keys).Concat(library.Routes.Values).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var suffixes = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            foreach (var space in group)
            {
                string name = space.Name;
                int suffix = suffixes.GetValueOrDefault(name,1);
                while (!taken.Add(name)) name = $"{space.Name} ({++suffix})";
                suffixes[space.Name] = suffix;
                order.Add(name);
                if (space.Look!=null) library.SpaceLooks.Add(name,space.Look);
                if (space.Pages.Count==0) pages.Add(new Page{Space=name,Profile=profile});
                foreach (var tab in space.Pages)
                {
                    var copy=tab.Copy();
                    copy.Profile=profile;
                    copy.Space=name;
                    pages.Add(copy);
                }
            }
            library.SpaceOrder=order;
        }
        return pages;
    }
    public static string Settings(State data, Session s) => JsonSerializer.Serialize(new
    {
        format = "search-settings",
        version = 1,
        look = data.Theme switch { "Escuro" => "dark", "Claro" => "light", _ => "system" },
        showsBookmarksBar = data.BookmarksBar,
        sidebar = s.Side,
        sidebarHides = s.Folded,
        sideIcons = s.SideIcons,
        bookmarksInIcons = data.BookmarksInIcons,
        spaceNameAboveTabs = data.SpaceNameAboveTabs,
        collapseSpacePins = data.CollapseSpacePins,
        floatOnScroll = data.FloatOnScroll,
        smoothSpeed = data.SmoothSpeed,
        horizontalPinFolders = data.HorizontalPinFolders,
        reduceAnimations = data.ReduceAnimations,
        windowButtonsRight = data.WindowButtonsRight,
        showToolbar = data.Toolbar,
        sideWidth = s.SideWidth,
        sleepsTabs = data.SleepMinutes > 0,
        strictTracking = data.StrictTracking,
        limitFontEnumeration = data.LimitFontEnumeration,
        limitFingerprinting = data.LimitFingerprinting,
        blocksAdsAndTrackers = data.Shield
    });
    public static void Apply(string json, State data, Session session)
    {
        using var doc = JsonDocument.Parse(json);
        var root = Validate(doc, "search-settings");
        bool? Flag(string key) => root.TryGetProperty(key, out var flag) && flag.ValueKind is JsonValueKind.True or JsonValueKind.False ? flag.GetBoolean() : null;
        data.Theme = Text(root, "look") switch { "dark" => "Escuro", "light" => "Claro", "system" => "Sistema", _ => data.Theme };
        data.BookmarksBar = Flag("showsBookmarksBar") ?? data.BookmarksBar;
        data.BookmarksInIcons = Flag("bookmarksInIcons") ?? data.BookmarksInIcons;
        data.SpaceNameAboveTabs = Flag("spaceNameAboveTabs") ?? data.SpaceNameAboveTabs;
        data.CollapseSpacePins = Flag("collapseSpacePins") ?? data.CollapseSpacePins;
        data.FloatOnScroll = Flag("floatOnScroll") ?? data.FloatOnScroll;
        data.SmoothSpeed = Flag("smoothSpeed") ?? data.SmoothSpeed;
        data.HorizontalPinFolders = Flag("horizontalPinFolders") ?? data.HorizontalPinFolders;
        data.ReduceAnimations = Flag("reduceAnimations") ?? data.ReduceAnimations;
        data.WindowButtonsRight = Flag("windowButtonsRight") ?? data.WindowButtonsRight;
        data.Toolbar = Flag("showToolbar") ?? data.Toolbar;
        session.SideIcons = Flag("sideIcons") ?? session.SideIcons;
        if (root.TryGetProperty("sideWidth", out var width) && width.ValueKind == JsonValueKind.Number && width.TryGetDouble(out double points) && points is >= 120 and <= 440) session.SideWidth = (int)Math.Round(points);
        session.Side = Flag("sidebar") ?? session.Side;
        session.Folded = Flag("sidebarHides") ?? session.Folded;
        data.StrictTracking = Flag("strictTracking") ?? data.StrictTracking;
        data.LimitFontEnumeration = Flag("limitFontEnumeration") ?? data.LimitFontEnumeration;
        data.LimitFingerprinting = Flag("limitFingerprinting") ?? data.LimitFingerprinting;
        data.Shield = Flag("blocksAdsAndTrackers") ?? data.Shield;
        if (Flag("sleepsTabs") is bool enabled) data.SleepMinutes = enabled ? (data.SleepMinutes > 0 ? data.SleepMinutes : 30) : 0;
    }
}

static class SpacePalette
{
    internal static readonly (string symbol,string label)[] SpaceIcons = [
        ("square.stack","Stack"),("globe","Globe"),("folder","Folder"),("bookmark","Bookmark"),
        ("sparkle","Star"),("mail","Mail"),("reader","Reading"),("paintbrush","Design"),
        ("keyboard","Keyboard"),("lock","Lock"),("photo.artframe","Photo"),("grid","Grid")];
    internal static readonly (string name,int rgb)[] SpaceColors = [
        ("Default",0),("Red",0xe45349),("Orange",0xe47726),("Gold",0xc89412),
        ("Green",0x249c60),("Teal",0x139caa),("Blue",0x3384ee),("Indigo",0x7267e8),
        ("Purple",0xab59d8),("Pink",0xe24783)];

    // Search for macOS v1 uses palette indices. Keep the exact Windows
    // selection separately for colors and icons with no direct equivalent.
    internal static int MacColour(int rgb) => rgb switch
    {
        0x3384ee or 0x139caa => 1, 0x249c60 => 2, 0xe47726 or 0xc89412 => 3,
        0xe45349 or 0xe24783 => 4, 0xab59d8 or 0x7267e8 => 5, _ => 0
    };
    internal static string? MacIcon(string? symbol) => symbol switch
    {
        "sparkle"=>"sparkles", "reader" or "bookmark"=>"book", "paintbrush"=>"paintpalette",
        "photo.artframe"=>"camera", "keyboard"=>"terminal", "folder"=>"briefcase",
        "globe"=>"airplane", "mail"=>"building.2", "grid"=>"desktopcomputer", _=>null
    };
    internal static SpaceLook? Read(JsonElement space)
    {
        if(space.TryGetProperty("windowsStyle",out var style) && style.ValueKind==JsonValueKind.Object &&
            style.TryGetProperty("Symbol",out var symbol) && symbol.ValueKind==JsonValueKind.String &&
            style.TryGetProperty("Rgb",out var value) && value.ValueKind==JsonValueKind.Number && value.TryGetInt32(out var rgb) &&
            SpaceIcons.Any(x=>x.symbol==symbol.GetString()) && SpaceColors.Any(x=>x.rgb==rgb))
            return new(symbol.GetString()!,rgb);
        var color=space.TryGetProperty("colour",out var index) && index.ValueKind==JsonValueKind.Number && index.TryGetInt32(out var n)
            ? n switch { 1=>0x3384ee,2=>0x249c60,3=>0xe47726,4=>0xe45349,5=>0xab59d8,_=>0 } : 0;
        var icon=space.TryGetProperty("icon",out var key) && key.ValueKind==JsonValueKind.String ? key.GetString() : null;
        var mapped=icon switch
        {
            "briefcase" or "building.2"=>"folder","sparkles" or "lightbulb" or "heart"=>"sparkle",
            "paintpalette"=>"paintbrush","camera" or "film"=>"photo.artframe",
            "book" or "graduationcap"=>"reader","airplane"=>"globe",
            "laptopcomputer" or "terminal" or "chevron.left.forwardslash.chevron.right"=>"keyboard",
            "desktopcomputer"=>"grid", _=>null
        };
        return mapped==null && color==0 ? null : new(mapped??"square.stack",color);
    }
}
