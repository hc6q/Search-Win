using System.Text.Json;
namespace Search;

internal static class PortableSettings
{
    // Only portable UI settings. Never bulk-copy a storage database, credentials,
    // or another extension's data. Unknown keys stay with the source extension.
    static readonly string[] BaseKeys = [
        "theme", "darkMode", "colorScheme", "language", "locale", "fontSize", "zoom",
        "enabled", "showBadge", "showIcon", "notifications", "showNotifications",
        "compactMode", "autoUpdate", "autoReload", "accentColor", "sidebarPosition",
        "fontFamily", "fontScale", "textSize", "showToolbar", "showContextMenu",
        "contextMenuEnabled", "showCounter", "badgeColor", "showTooltips", "useSystemTheme",
        "colorMode", "animations", "layout", "sortOrder", "density", "lineHeight", "fontWeight", "textAlign", "tabSize", "wordWrap",
        "showLineNumbers", "reducedMotion", "highContrast", "iconSize", "showLabels",
        "showStatusBar", "showSidebar", "sidebarWidth", "showBookmarks", "showTabCount",
        "letterSpacing", "paragraphSpacing", "pageWidth", "showMinimap", "smoothScrolling",
        "showBadgeText", "showIconBadge", "showTabIcon", "badgeTextColor", "showAdvancedSettings",
        "showHelp", "showSearchBar", "showTabBar", "openInNewTab", "openInBackground",
        "autoHide", "closeOnEscape", "showFavicon", "showPreview", "showDescription",
        "fontStyle", "fontColor", "backgroundColor", "textColor", "contrast", "brightness",
        "sepia", "grayscale", "useFont", "textStroke", "hideScrollbar", "highlightCurrentLine"
    ];

    internal static readonly string[] PortableKeys = BaseKeys.SelectMany(key => new[] {
        key, char.ToUpperInvariant(key[0]) + key[1..], JsonNamingPolicy.SnakeCaseLower.ConvertName(key), JsonNamingPolicy.KebabCaseLower.ConvertName(key)
    }).Distinct(StringComparer.Ordinal).ToArray();
    internal const int PreferenceDepth = 4;
    internal static readonly string[] PreferenceGroups = new[] {
        "options", "settings", "preferences", "appearance", "ui", "config", "display",
        "toolbar", "sidebar", "editor", "reader", "accessibility", "popup", "panel", "general", "interface", "visual", "typography", "layout", "theme"
    }.SelectMany(key => new[] { key, char.ToUpperInvariant(key[0]) + key[1..] }).Append("UI").ToArray();

    // Dark Reader-style theme exports. Names such as "mode" are too
    // ambiguous outside a theme. Do not include CSS, URL lists or presets.
    internal static readonly string[] ThemeFields = [
        "mode", "engine", "darkSchemeBackgroundColor", "darkSchemeTextColor",
        "lightSchemeBackgroundColor", "lightSchemeTextColor",
        "selectionColor", "scrollbarColor", "styleSystemControls"
    ];

    static bool Allowed(string parent,string key,JsonElement value)
    {
        if (PortableKeys.Contains(key)) return true;
        if (parent is not ("theme" or "Theme") || !ThemeFields.Contains(key)) return false;
        if (key=="styleSystemControls") return value.ValueKind is JsonValueKind.True or JsonValueKind.False;
        if (key=="mode") return value.ValueKind==JsonValueKind.Number && value.TryGetInt32(out int mode) && mode is 0 or 1;
        if (value.ValueKind!=JsonValueKind.String) return false;
        string text=value.GetString()!;
        if (key=="engine") return text is "dynamicTheme" or "cssFilter" or "svgFilter" or "staticTheme";
        if ((key is "selectionColor" or "scrollbarColor") && (text is "" or "auto")) return true;
        return text.Length==7 && text[0]=='#' && text.Skip(1).All(Uri.IsHexDigit);
    }

    // Some extensions serialize settings groups before writing them to storage.
    // Decode only named groups and serialize only the filtered children back.
    static bool Encoded(string name, JsonElement value) =>
        PreferenceGroups.Contains(name) && value.ValueKind == JsonValueKind.String &&
        value.GetString()!.TrimStart().StartsWith('{');

    static JsonElement Decode(JsonElement value)
    {
        var text = value.GetString()!;
        if (text.Length > 65536) throw new InvalidDataException("Encoded settings group too large.");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }

    static IEnumerable<string> PreferenceNames(JsonElement values, string group = "", string parent = "")
    {
        foreach (var pair in values.EnumerateObject())
        {
            var value = Encoded(pair.Name,pair.Value) ? Decode(pair.Value) : pair.Value;
            if (group.Count(c => c == '.') < PreferenceDepth && PreferenceGroups.Contains(pair.Name) && value.ValueKind == JsonValueKind.Object)
            {
                foreach (var key in PreferenceNames(value, group + pair.Name + ".",pair.Name)) yield return key;
                continue;
            }
            if (!Allowed(parent,pair.Name,value) ||
                value.ValueKind is not (JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False) ||
                pair.Value.GetRawText().Length > 256)
                throw new InvalidDataException("Unsupported preference: " + group + pair.Name);
            yield return group + pair.Name;
        }
    }

    internal static IEnumerable<string> BackupKeys(JsonElement data)
    {
        foreach (var key in PreferenceNames(data.GetProperty("preferences"))) yield return key;
        if (!data.TryGetProperty("sync",out var sync)) yield break;
        if (sync.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Invalid sync preferences.");
        foreach (var key in PreferenceNames(sync)) yield return "sync." + key;
    }

    // Native exports have no universal identity. Only accept an anonymous file
    // after the user picks a specific extension. Never guess a destination.
    internal static JsonElement Normalize(string id, JsonElement source, bool allowAnonymous, out int skipped)
    {
        if (source.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Expected a JSON object.");
        var identified = source.TryGetProperty("extensionId",out var key);
        if (identified ? key.ValueKind != JsonValueKind.String || key.GetString() != id : !allowAnonymous)
            throw new InvalidDataException("Select the matching extension and choose Import preferences.");
        var local = source;
        JsonElement sync = default;
        bool wrapped = source.TryGetProperty("local",out var localArea);
        bool search = identified && source.TryGetProperty("preferences",out _);
        if (wrapped && search) throw new InvalidDataException("Ambiguous backup format.");
        if (wrapped || search || source.TryGetProperty("sync",out _))
        {
            if (search) local = source.GetProperty("preferences");
            else if (wrapped) local = localArea;
            else if (source.EnumerateObject().All(p => p.Name is "sync" or "extensionId")) local = default;
            else throw new InvalidDataException("Use separate local and sync objects.");
            source.TryGetProperty("sync",out sync);
        }
        int ignored = 0, count = 0;
        Dictionary<string,object> Collect(JsonElement obj, int depth, string parent = "")
        {
            var result = new Dictionary<string,object>();
            if (obj.ValueKind == JsonValueKind.Undefined) return result;
            if (obj.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Expected a settings object.");
            var seen = new HashSet<string>();
            foreach (var entry in obj.EnumerateObject())
            {
                if (!seen.Add(entry.Name)) throw new InvalidDataException("Duplicate preference key.");
                var encoded = Encoded(entry.Name,entry.Value);
                var v = encoded ? Decode(entry.Value) : entry.Value;
                if (depth < PreferenceDepth && PreferenceGroups.Contains(entry.Name) && v.ValueKind == JsonValueKind.Object)
                {
                    var nested = Collect(v,depth+1,entry.Name);
                    if (nested.Count > 0) result.Add(entry.Name,encoded ? JsonSerializer.Serialize(nested) : nested);
                }
                else if (Allowed(parent,entry.Name,v) &&
                    v.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False &&
                    v.GetRawText().Length <= 256 && (v.ValueKind != JsonValueKind.Number || double.IsFinite(v.GetDouble())))
                {
                    if (++count > 2048) throw new InvalidDataException("Too many preferences.");
                    result.Add(entry.Name,v);
                }
                else ignored++;
            }
            return result;
        }
        if (source.EnumerateObject().GroupBy(p=>p.Name).Any(g=>g.Count()>1))
            throw new InvalidDataException("Duplicate backup key.");
        var backup = new Dictionary<string,object> { ["extensionId"]=id, ["preferences"]=Collect(local,0) };
        var synced = Collect(sync,0);
        if (synced.Count>0) backup["sync"]=synced;
        if (search && source.TryGetProperty("syncUnavailable",out var unavailable) && unavailable.ValueKind==JsonValueKind.True)
            backup["syncUnavailable"]=true;
        skipped = ignored;
        if (count == 0) throw new InvalidDataException("No supported UI preferences. Use the extension’s own backup tools.");
        return JsonSerializer.SerializeToElement(backup);
    }

    internal static JsonElement Select(JsonElement backup, HashSet<string> selected)
    {
        Dictionary<string,object> Filter(JsonElement obj, string path)
        {
            var result = new Dictionary<string,object>();
            foreach (var entry in obj.EnumerateObject())
            {
                string key = path + entry.Name;
                var encoded = Encoded(entry.Name,entry.Value);
                var value = encoded ? Decode(entry.Value) : entry.Value;
                if (value.ValueKind == JsonValueKind.Object)
                {
                    var group = Filter(value,key+".");
                    if (group.Count != 0) result.Add(entry.Name,encoded ? JsonSerializer.Serialize(group) : group);
                }
                else if (selected.Contains(key)) result.Add(entry.Name,entry.Value);
            }
            return result;
        }
        var result = new Dictionary<string,object> {
            ["extensionId"] = backup.GetProperty("extensionId"),
            ["preferences"] = Filter(backup.GetProperty("preferences"),"")
        };
        if (backup.TryGetProperty("sync",out var sync))
        {
            var group = Filter(sync,"sync.");
            if (group.Count>0) result["sync"] = group;
        }
        return JsonSerializer.SerializeToElement(result);
    }
}
