using System.Xml;
using System.Xml.Linq;
using System.Text.Json.Serialization;
namespace Search;

public sealed class Feed
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public string Space { get; set; } = "";
    public List<Link> Posts { get; set; } = [];
    [JsonIgnore] public bool Updating { get; private set; }
    [JsonIgnore] public bool Failed { get; private set; }
    const int Limit = 2 * 1024 * 1024;
    static readonly HttpClient client = new(new HttpClientHandler { UseCookies = false, MaxAutomaticRedirections = 4, MaxConnectionsPerServer = 3 })
    { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = Limit };
    public static List<Link> Parse(Stream input, Uri origin)
    {
        using var xml = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = Limit });
        var root = XDocument.Load(xml).Root;
        if (root?.Name.LocalName is not ("rss" or "feed" or "RDF")) throw new InvalidDataException("Unknown feed");
        List<Link> posts = [];
        foreach (var entry in root.Descendants().Where(e => e.Name.LocalName is "item" or "entry"))
        {
            var link = entry.Elements().FirstOrDefault(e => e.Name.LocalName == "link" && (e.Attribute("rel")?.Value is null or "alternate"));
            var raw = (link?.Attribute("href")?.Value ?? link?.Value)?.Trim();
            if (string.IsNullOrWhiteSpace(raw) || raw.Length > 4096 || !Uri.TryCreate(origin, raw, out var address) || !Address.Web(address.AbsoluteUri) || posts.Any(p => p.Url == address.AbsoluteUri)) continue;
            string title = entry.Elements().FirstOrDefault(e => e.Name.LocalName == "title")?.Value.Trim().Replace('\n', ' ').Replace('\r', ' ') ?? "";
            posts.Add(new(title == "" ? address.Host : title[..Math.Min(title.Length, 120)], address.AbsoluteUri));
            if (posts.Count == 12) break;
        }
        return posts;
    }
    public async Task Refresh()
    {
        if (Updating || !Address.Web(Url) || new Uri(Url).Scheme != "https") return;
        Updating = true;
        try
        {
            using var response = await client.GetAsync(Url);
            response.EnsureSuccessStatusCode();
            using var stream = await response.Content.ReadAsStreamAsync();
            Posts = await Task.Run(() => Parse(stream, response.RequestMessage!.RequestUri!));
            Failed = false;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or OperationCanceledException or XmlException or ArgumentException) { Failed = true; }
        finally { Updating = false; }
    }
}
