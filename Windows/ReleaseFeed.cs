using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Search;

sealed record ReleaseFeed(int Alpha, long Size, string Hash)
{
    public const string Installer = "Search-Setup-x64.exe";
    public string Url => $"https://github.com/hc6q/Search-Win/releases/download/windows-v0.1.0-alpha.{Alpha}/{Installer}";
    public static ReleaseFeed? Latest(string json,int current)
    {
        using var doc=JsonDocument.Parse(json);
        ReleaseFeed? best=null;
        foreach(var release in doc.RootElement.EnumerateArray())
        {
            if(release.GetProperty("draft").GetBoolean()) continue;
            var tag=Regex.Match(release.GetProperty("tag_name").GetString()??"", @"\Awindows-v0\.1\.0-alpha\.([1-9][0-9]*)\z");
            if(!tag.Success || !int.TryParse(tag.Groups[1].Value,out int n) || n <= (best?.Alpha ?? current)) continue;
            foreach(var asset in release.GetProperty("assets").EnumerateArray())
            {
                if(asset.GetProperty("name").GetString()!=Installer || asset.GetProperty("state").GetString()!="uploaded") continue;
                long size=asset.GetProperty("size").GetInt64();
                if(size is <=0 or > 268435456 || !asset.TryGetProperty("digest",out var digest) ||
                   digest.GetString() is not string d || !Regex.IsMatch(d,@"\Asha256:[a-f0-9]{64}\z")) throw new InvalidDataException("Invalid installer metadata.");
                best=new(n,size,d[7..]);
            }
        }
        return best;
    }

    public async Task Verify(Stream file,CancellationToken token)
    {
        if(file.Length!=Size) throw new InvalidDataException("Unexpected installer size.");
        file.Position=0;
        var actual=await SHA256.HashDataAsync(file,token);
        if(!actual.SequenceEqual(Convert.FromHexString(Hash))) throw new InvalidDataException("Installer integrity check failed.");
    }
}
