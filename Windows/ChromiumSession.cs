using System.Buffers.Binary;
using System.Text;
namespace Search;

// Chromium components/sessions/core/session_service_commands.cc.
// Replay layout and navigation commands only. Never deserialize page state.
static class ChromiumSession
{
    sealed class Tab
    {
        public int? Window;
        public int Position, Selected = -1;
        public bool Pinned;
        public Guid Group;
        public SortedDictionary<int, Link?> Entries = [];

        public void Prune(int start, int count)
        {
            if (start < 0 || count < 1) return;
            long end = (long)start + count;
            var remaining = new SortedDictionary<int, Link?>();
            foreach (var (index, link) in Entries)
            {
                if (index < start) remaining[index] = link;
                else if (index >= end) remaining[index - count] = link;
            }
            Entries = remaining;
            if (Selected >= end) Selected -= count;
            else if (Selected >= start) Selected = start - 1;
        }
    }

    public static bool IsSession(string path)
    {
        string name = Path.GetFileName(path);
        return name is "Last Session" or "Current Session" ||
            name.StartsWith("Session_", StringComparison.OrdinalIgnoreCase) && long.TryParse(name.AsSpan(8), out _);
    }

    static int Int(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadInt32LittleEndian(data[offset..]);

    static string Title(ReadOnlySpan<byte> data, int offset)
    {
        if (offset > data.Length - 4) return "";
        int length = Int(data, offset);
        if (length < 0 || length > (data.Length - offset - 4) / 2) return "";
        return Encoding.Unicode.GetString(data.Slice(offset + 4, Math.Min(1024, length) * 2));
    }

    public static SessionImport Read(Stream stream, Session destination)
    {
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen:true);
        if (reader.ReadUInt32() != 0x53534E53 || reader.ReadInt32() is not (1 or 3))
            throw new InvalidDataException("Unsupported or protected Chromium session. Use exported tabs instead.");
        var tabs = new Dictionary<int, Tab>();
        var selected = new Dictionary<int,int>();
        var groups = new Dictionary<Guid,string>();
        Tab Get(int id)
        {
            if (!tabs.TryGetValue(id, out var tab)) tabs.Add(id, tab = new Tab());
            return tab;
        }

        long end = stream.Length;
        var buffer = new byte[ushort.MaxValue];
        while (stream.Position < end)
        {
            int size = reader.ReadUInt16();
            if (size < 1 || size > end - stream.Position) throw new InvalidDataException("Incomplete session record.");
            int command = reader.ReadByte();
            var data = buffer.AsSpan(0, size - 1);
            stream.ReadExactly(data);
            if (data.Length < 4) continue;
            int id = Int(data, 0);
            int value = data.Length >= 8 ? Int(data, 4) : 0;
            switch (command)
            {
                case 0 when data.Length >= 8: Get(value).Window = id; break;
                case 2 when data.Length >= 8: Get(id).Position = value; break;
                case 5: Get(id).Prune(value, int.MaxValue); break;
                case 6 when data.Length >= 16:
                    // Pickle header, tab ID, history index, UTF-8 URL, aligned UTF-16 title.
                    int length = Int(data, 12);
                    if (length < 0 || length > data.Length - 16) throw new InvalidDataException("Invalid navigation record.");
                    var url = Encoding.UTF8.GetString(data.Slice(16, length));
                    Get(value).Entries[Int(data, 8)] = Address.Web(url) && !url.Any(char.IsControl)
                        ? new Link(Title(data, 16 + ((length + 3) & ~3)), url) : null;
                    break;
                case 7: Get(id).Selected = value; break;
                case 8: selected[id] = value; break;
                case 11: Get(id).Prune(0, value); break;
                case 12 when data.Length >= 5: Get(id).Pinned = data[4] != 0; break;
                case 16: tabs.Remove(id); break;
                case 17:
                    foreach (var key in tabs.Where(t => t.Value.Window == id).Select(t => t.Key).ToArray()) tabs.Remove(key);
                    selected.Remove(id);
                    break;
                case 24 when data.Length >= 12: Get(id).Prune(value, Int(data, 8)); break;
                case 25 when data.Length >= 21:
                    int offset = data.Length >= 25 ? 8 : 4;
                    Get(id).Group = data[offset + 16] == 0 ? Guid.Empty : new Guid(data.Slice(offset, 16));
                    break;
                case 27 when data.Length >= 24: groups[new Guid(data.Slice(4, 16))] = Title(data, 20); break;
            }
        }

        var windows = new List<Session>();
        foreach (var group in tabs.Values.Where(t => t.Window.HasValue).GroupBy(t => t.Window!.Value))
        {
            var window = new Session
            {
                Profile = destination.Profile, Space = destination.Space, Side = destination.Side,
                SideWidth = destination.SideWidth, SideIcons = destination.SideIcons, RightSide = destination.RightSide
            };
            foreach (var tab in group.OrderBy(t => t.Position))
            {
                if (tab.Entries.Count == 0) continue;
                var entry = tab.Selected < 0 ? tab.Entries.Last().Value : tab.Entries.GetValueOrDefault(tab.Selected);
                if (entry == null) continue;
                if (tab.Position == selected.GetValueOrDefault(group.Key, -1)) window.Selected = window.Tabs.Count;
                window.Tabs.Add(new Page
                {
                    Profile = window.Profile, Space = window.Space, Url = entry.Url, Title = entry.Title,
                    Pinned = tab.Pinned, Home = tab.Pinned ? entry.Url : "", Group = groups.GetValueOrDefault(tab.Group, "")
                });
            }
            if (window.Tabs.Count > 0) windows.Add(window);
        }
        if (windows.Count == 0) throw new InvalidDataException("No open web tabs found in this snapshot.");
        return new SessionImport("Chromium session", windows);
    }
}
