using System.Text.Json;
using System.Buffers.Binary;
using K4os.Compression.LZ4;

namespace Search;

// A session export is only a source of tab layout and web addresses.
// Construct new pages so foreign profile, script and form state cannot enter Search.
sealed record SessionImport(string Name, List<Session> Windows)
{
    public int Count => Windows.Sum(window => window.Tabs.Count);
    public int Pins => Windows.Sum(window => window.Tabs.Count(tab => tab.Pinned));

    static JsonElement Field(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value) ? value : default;
    static string Text(JsonElement item, string name) =>
        Field(item, name) is { ValueKind: JsonValueKind.String } value ? value.GetString()!.Trim() : "";
    static int Number(JsonElement item, string name, int fallback) =>
        Field(item, name) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt32(out int n) ? n : fallback;
    static bool Flag(JsonElement item, string name) => Field(item, name).ValueKind == JsonValueKind.True;
    static bool Private(JsonElement item) => Flag(item, "incognito") || Flag(item, "isPrivate") || Flag(item, "private");

    static IEnumerable<JsonElement> Values(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Array)
            foreach (var item in value.EnumerateArray()) yield return item;
        if (value.ValueKind == JsonValueKind.Object)
            foreach (var item in value.EnumerateObject()) yield return item.Value;
    }

    static Session ReadWindow(JsonElement window, Session destination)
    {
        var result = new Session
        {
            Profile = destination.Profile, Space = destination.Space,
            Side = destination.Side, RightSide = destination.RightSide,
            SideWidth = destination.SideWidth, SideIcons = destination.SideIcons
        };
        var tabs = window.ValueKind == JsonValueKind.Array ? window : Field(window, "tabs");
        var groups = new Dictionary<string, string>();
        foreach (var group in Values(Field(window, "groups")))
        {
            string id = Field(group, "id").ToString();
            if (id.Length > 0) groups[id] = Text(group, "name");
        }
        int selected = Number(window, "selected", 0);
        int position = 0;
        foreach (var tab in Values(tabs))
        {
            position++;
            if (Private(tab)) continue;
            var entry = tab;
            // Firefox uses one-based indices into the tab's navigation history.
            if (Field(tab, "entries") is { ValueKind: JsonValueKind.Array } entries)
            {
                int index = Number(tab, "index", entries.GetArrayLength());
                if (index < 1 || index > entries.GetArrayLength()) continue;
                entry = entries[index - 1];
            }
            string url = Text(entry, "url");
            if (!Address.Web(url) || url.Any(char.IsControl)) continue;
            bool pinned = Flag(tab, "pinned");
            if (Flag(tab, "active") || selected == position) result.Selected = result.Tabs.Count;
            result.Tabs.Add(new Page
            {
                Profile = result.Profile, Space = result.Space, Url = url, Title = Text(entry, "title"),
                Pinned = pinned, Home = pinned ? url : "", Group = groups.GetValueOrDefault(Field(tab, "groupId").ToString(), Text(tab, "groupName"))
            });
        }
        return result;
    }

    public static List<SessionImport> Read(string file, Session destination)
    {
        using var stream = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        long length = stream.Length;
        if (length > 16 * 1024 * 1024) throw new InvalidDataException("File exceeds 16 MB.");
        if (ChromiumSession.IsSession(file)) return [ChromiumSession.Read(stream, destination)];
        if (!Compressed(file))
        {
            using var plain = JsonDocument.Parse(stream);
            return Parse(plain, file, destination);
        }

        // Mozilla stores one raw LZ4 block after an eight-byte signature
        // and a little-endian size. Bound both sizes before allocating.
        Span<byte> header = stackalloc byte[12];
        if (length <= header.Length) throw new InvalidDataException("Incomplete Firefox session.");
        stream.ReadExactly(header);
        if (!header[..8].SequenceEqual("mozLz40\0"u8)) throw new InvalidDataException("Invalid Firefox session header.");
        int size = BinaryPrimitives.ReadInt32LittleEndian(header[8..]);
        if (size is <= 0 or > 64 * 1024 * 1024) throw new InvalidDataException("Invalid session size or over 64 MB expanded.");
        var packed = new byte[(int)length - header.Length];
        var bytes = new byte[size];
        try
        {
            stream.ReadExactly(packed);
            if (LZ4Codec.Decode(packed, bytes) != size) throw new InvalidDataException("Damaged Firefox session.");
            using var document = JsonDocument.Parse(bytes);
            return Parse(document, file, destination);
        }
        finally
        {
            Array.Clear(packed);
            Array.Clear(bytes);
        }
    }

    public static bool Compressed(string path) =>
        path.EndsWith(".jsonlz4", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".baklz4", StringComparison.OrdinalIgnoreCase);

    static List<SessionImport> Parse(JsonDocument document, string file, Session destination)
    {
        var root = document.RootElement;
        var sessions = Field(root, "sessions");
        if (root.ValueKind == JsonValueKind.Array) sessions = root;
        IEnumerable<JsonElement> records = sessions.ValueKind == JsonValueKind.Undefined ? [root] : Values(sessions);
        var result = new List<SessionImport>();
        foreach (var record in records)
        {
            if (Private(record)) continue;
            var windows = new List<Session>();
            foreach (var window in Values(Field(record, "windows")))
            {
                if (Private(window)) continue;
                var restored = ReadWindow(window, destination);
                if (restored.Tabs.Count > 0) windows.Add(restored);
            }
            if (windows.Count == 0) continue;
            string name = Text(record, "name");
            if (name.Length == 0) name = Path.GetFileName(file) + " #" + (result.Count + 1);
            result.Add(new SessionImport(name, windows));
        }
        if (result.Count == 0) throw new InvalidDataException("No supported sessions with web tabs found.");
        return result;
    }

    public List<Session> MissingWindows(IEnumerable<Session> open)
    {
        // Match a window once so two intentionally identical windows survive a retry.
        var available = open.ToList();
        var missing = new List<Session>();
        foreach (var window in Windows)
        {
            var tabs = window.Visible;
            int match = available.FindIndex(existing => existing.Profile == window.Profile && existing.Space == window.Space &&
                existing.Visible.Select(tab => (tab.Url, tab.Pinned, tab.Group, tab.Private))
                    .SequenceEqual(tabs.Select(tab => (tab.Url, tab.Pinned, tab.Group, tab.Private))));
            if (match < 0) missing.Add(window);
            else available.RemoveAt(match);
        }
        return missing;
    }
}
