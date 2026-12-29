using System.Text.Json;
using System.Text.RegularExpressions;

namespace Search;

// Portable subset of SpacesExport.swift and SettingsTransfer.swift.
public static class Transfer
{
    public static string Spaces(IEnumerable<Page> pages)
    {
        var profiles = pages.Where(p => !p.Private && !p.Draft && Address.Web(p.Url)).GroupBy(p => p.Profile).Select(profile => new
        {
            name = profile.Key,
            everySpace = Array.Empty<object>(),
            spaces = profile.GroupBy(p => p.Space).Select(space => new
            {
                name = space.Key,
                colour = 0,
                groups = space.Where(p => !p.Pinned && p.Group != "").Select(p => p.Group).Distinct().Select(g => new { id = g, name = g }),
                folders = space.Where(p => p.Pinned && p.Group != "").Select(p => p.Group).Distinct().Select(g => new { id = g, name = g }),
                pins = space.Where(p => p.Pinned).Select(p => new { title = p.Label, url = Address.Web(p.Home) ? p.Home : p.Url, listed = p.PinRow, folder = p.Group == "" ? null : p.Group }),
                tabs = space.Where(p => !p.Pinned).Select(p => new { title = p.Label, url = p.Url, group = p.Group == "" ? null : p.Group })
            })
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
    public static List<Page> ReadSpaces(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var pages = new List<Page>();
        foreach (var profile in Rows(Validate(doc, "search-spaces"), "profiles"))
        {
            string name = Regex.Replace(Text(profile, "name"), "[^a-zA-Z0-9_-]", "_");
            if (name.Length == 0 || name.Length > 48) throw new InvalidDataException("Nome de perfil inválido.");
            foreach (var space in Rows(profile, "spaces"))
            {
                string spaceName = Text(space, "name");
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
                            PinRow = pin && item.TryGetProperty("listed", out var listed) && listed.ValueKind == JsonValueKind.True,
                            Space = spaceName,
                            Profile = name,
                            Group = groups.GetValueOrDefault(Text(item, pin ? "folder" : "group"), "")
                        });
                        if (pages.Count > 20000) throw new InvalidDataException("Limite de abas excedido.");
                    }
                }
            }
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
        sideWidth = s.SideWidth,
        sleepsTabs = data.SleepMinutes > 0,
        blocksAdsAndTrackers = data.Shield
    });
    public static void Apply(string json, State data, Session session)
    {
        using var doc = JsonDocument.Parse(json);
        var root = Validate(doc, "search-settings");
        bool? Flag(string key) => root.TryGetProperty(key, out var flag) && flag.ValueKind is JsonValueKind.True or JsonValueKind.False ? flag.GetBoolean() : null;
        data.Theme = Text(root, "look") switch { "dark" => "Escuro", "light" => "Claro", "system" => "Sistema", _ => data.Theme };
        data.BookmarksBar = Flag("showsBookmarksBar") ?? data.BookmarksBar;
        session.SideIcons = Flag("sideIcons") ?? session.SideIcons;
        if (root.TryGetProperty("sideWidth", out var width) && width.ValueKind == JsonValueKind.Number && width.TryGetDouble(out double points) && points is >= 120 and <= 440) session.SideWidth = (int)Math.Round(points);
        session.Side = Flag("sidebar") ?? session.Side;
        session.Folded = Flag("sidebarHides") ?? session.Folded;
        data.Shield = Flag("blocksAdsAndTrackers") ?? data.Shield;
        if (Flag("sleepsTabs") is bool enabled) data.SleepMinutes = enabled ? (data.SleepMinutes > 0 ? data.SleepMinutes : 30) : 0;
    }
}
