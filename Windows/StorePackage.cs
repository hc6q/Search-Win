using System.Buffers.Binary;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Search;

// Mirrors Crx.swift. The publisher key, the signed id and the requested id must agree.
public sealed record StorePackage(string Id, string DirectoryPath, string Name, string Version, string[] Permissions)
{
    const int MB = 1024 * 1024;
    static readonly HttpClient Client = new(new HttpClientHandler { UseCookies = false })
    {
        MaxResponseContentBufferSize = 64 * MB,
        Timeout = TimeSpan.FromSeconds(90)
    };

    public static string? ParseId(string input)
    {
        string value = input.Trim();
        if (Regex.IsMatch(value, @"\A[a-p]{32}\z")) return value;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var url) || url.Scheme != "https" ||
            url.UserInfo != "" || !url.IsDefaultPort || value.Contains('\\')) return null;
        string prefix = url.IdnHost switch
        {
            "chromewebstore.google.com" => "/detail/",
            "chrome.google.com" => "/webstore/detail/",
            _ => ""
        };
        if (prefix == "" || !url.AbsolutePath.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var match = Regex.Match(url.AbsolutePath[prefix.Length..], @"\A(?:[^/]+/)?([a-p]{32})/?\z");
        return match.Success ? match.Groups[1].Value : null;
    }

    public static async Task<StorePackage> Fetch(string id, string root, CancellationToken token)
    {
        if (ParseId(id) != id) throw new InvalidDataException("ID de extensão inválido.");
        var request = "https://clients2.google.com/service/update2/crx?response=redirect&prodversion=156.0.0.0&acceptformat=crx3&x="
            + Uri.EscapeDataString("id=" + id + "&installsource=ondemand&uc");
        byte[] bytes = await Client.GetByteArrayAsync(request, token).ConfigureAwait(false);
        if (bytes.Length == 0) throw new InvalidDataException("Extensão indisponível na loja.");
        return await Task.Run(() => Prepare(bytes, id, root), token).ConfigureAwait(false);
    }

    static void Require(bool ok)
    {
        if (!ok) throw new InvalidDataException("Pacote CRX3 inválido ou assinatura incompatível com o ID solicitado.");
    }

    // CRX3 uses length-delimited protobuf fields. Reject truncated or oversized records.
    static List<(int Number, byte[] Value)> Fields(ReadOnlySpan<byte> bytes)
    {
        static int ReadInt(ref ReadOnlySpan<byte> source)
        {
            int result = 0;
            for (int shift = 0; shift <= 28; shift += 7)
            {
                Require(source.Length > 0);
                byte next = source[0];
                source = source[1..];
                Require(shift < 28 || next < 8);
                result |= (next & 127) << shift;
                if (next < 128) return result;
            }
            throw new InvalidDataException();
        }
        var result = new List<(int, byte[])>();
        while (!bytes.IsEmpty)
        {
            int tag = ReadInt(ref bytes);
            Require(tag >= 10 && (tag & 7) == 2 && result.Count < 128);
            int length = ReadInt(ref bytes);
            Require(length <= bytes.Length);
            result.Add((tag >> 3, bytes[..length].ToArray()));
            bytes = bytes[length..];
        }
        return result;
    }
    static byte[] One(List<(int Number, byte[] Value)> fields, int key)
    {
        var matches = fields.Where(x => x.Number == key).ToArray();
        Require(matches.Length == 1);
        return matches[0].Value;
    }
    internal static string Letters(ReadOnlySpan<byte> bytes) =>
        new(Convert.ToHexString(bytes).Select(c => (char)('a' + (c <= '9' ? c - '0' : c - 'A' + 10))).ToArray());

    static (int Offset, byte[] Key) Verify(byte[] data, string id)
    {
        Require(data.Length is > 12 and <= 64 * MB && data.AsSpan(0, 4).SequenceEqual("Cr24"u8)
            && BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(4)) == 3);
        int size = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(8));
        Require(size is > 0 and <= MB && size < data.Length - 12);
        var fields = Fields(data.AsSpan(12, size));
        var header = One(fields, 10000);
        var signedId = One(Fields(header), 1);
        Require(signedId.Length == 16 && Letters(signedId) == id);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData("CRX3 SignedData\0"u8);
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(length, header.Length);
        hash.AppendData(length);
        hash.AppendData(header);
        hash.AppendData(data.AsSpan(12 + size));
        var digest = hash.GetHashAndReset();
        foreach (var field in fields.Where(x => x.Number is 2 or 3))
        {
            var proof = Fields(field.Value);
            byte[] key = One(proof, 1);
            if (!SHA256.HashData(key).AsSpan(0, 16).SequenceEqual(signedId)) continue;
            byte[] signature = One(proof, 2);
            if (field.Number == 2)
            {
                using var rsa = RSA.Create();
                rsa.ImportSubjectPublicKeyInfo(key, out int read);
                Require(read == key.Length && rsa.VerifyHash(digest, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
            }
            else
            {
                using var ec = ECDsa.Create();
                ec.ImportSubjectPublicKeyInfo(key, out int read);
                Require(read == key.Length && ec.VerifyHash(digest, signature, DSASignatureFormat.Rfc3279DerSequence));
            }
            return (12 + size, key);
        }
        throw new InvalidDataException("A chave do editor não corresponde à extensão.");
    }

    static void Extract(ZipArchive zip, string dir)
    {
        Require(zip.Entries.Count is > 0 and <= 20000);
        long remaining = 256L * MB;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var buffer = new byte[81920];
        foreach (var entry in zip.Entries)
        {
            string path = entry.FullName;
            Require(path.Length is > 0 and <= 512 && !path.Contains('\\') && !path.Contains(':')
                && ((entry.ExternalAttributes >> 16) & 0xf000) != 0xa000);
            var parts = path.TrimEnd('/').Split('/');
            foreach (string part in parts)
                Require(part.Length > 0 && !part.EndsWith('.') && !part.EndsWith(' ') &&
                    !Regex.IsMatch(part, @"^(?:CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³])(?:\.|$)", RegexOptions.IgnoreCase)
                    && part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0);
            // Store metadata is reserved by Chromium for packaged extensions.
            if (parts[0] == "_metadata" || path.EndsWith('/')) continue;
            string destination = Path.GetFullPath(Path.Combine(dir, path));
            Require(destination.StartsWith(dir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                && seen.Add(destination) && entry.Length <= remaining);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            using var input = entry.Open();
            using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write);
            int n;
            while ((n = input.Read(buffer)) > 0)
            {
                remaining -= n;
                Require(remaining >= 0);
                output.Write(buffer, 0, n);
            }
            Require(output.Length == entry.Length);
        }
    }

    public static StorePackage Prepare(byte[] crx, string id, string root)
    {
        var (offset, key) = Verify(crx, id);
        string dir = Path.GetFullPath(Path.Combine(root, id, Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(dir);
        try
        {
            using var archive = new ZipArchive(new MemoryStream(crx, offset, crx.Length - offset, false), ZipArchiveMode.Read);
            Extract(archive, dir);
            string file = Path.Combine(dir, "manifest.json");
            Require(File.Exists(file) && new FileInfo(file).Length <= MB);
            var obj = JsonNode.Parse(File.ReadAllBytes(file)) as JsonObject ?? throw new InvalidDataException("Manifesto inválido.");
            if (obj.ContainsKey("theme")) throw new InvalidDataException("O Search não aceita temas do Chrome.");
            string name = obj["name"]?.GetValue<string>() ?? "";
            if (Regex.Match(name, @"^__MSG_([a-zA-Z0-9_@]+)__$") is { Success: true } keyMatch)
            {
                var locale = obj["default_locale"]?.GetValue<string>() ?? "en";
                if (Regex.IsMatch(locale, @"^[a-zA-Z0-9_-]+$"))
                {
                    var messages = Path.Combine(dir, "_locales", locale, "messages.json");
                    if (File.Exists(messages) && new FileInfo(messages).Length <= MB)
                    {
                        try
                        {
                            var localized = JsonNode.Parse(File.ReadAllBytes(messages))?[keyMatch.Groups[1].Value]?["message"]?.GetValue<string>();
                            if (!string.IsNullOrWhiteSpace(localized)) name = localized;
                        }
                        catch (JsonException) { }
                        catch (InvalidOperationException) { }
                    }
                }
            }
            string version = obj["version"]?.GetValue<string>() ?? "";
            Require(name.Length > 0 && version.Length > 0);
            // WebView2 installs a folder. Preserve the identity of the verified package.
            obj["key"] = Convert.ToBase64String(key);
            File.WriteAllText(file, obj.ToJsonString());
            var permissions = new HashSet<string>();
            void Add(JsonNode? items)
            {
                if (items is JsonArray list) foreach (var item in list) permissions.Add(item!.GetValue<string>());
            }
            Add(obj["permissions"]); Add(obj["host_permissions"]);
            if (obj["content_scripts"] is JsonArray scripts) foreach (var script in scripts) Add(script?["matches"]);
            return new(id, dir, name, version, permissions.Order().ToArray());
        }
        catch { Directory.Delete(dir, true); throw; }
    }
}
