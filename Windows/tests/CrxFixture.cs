using System.IO.Compression;
using System.Security.Cryptography;
using Search;

internal static class CrxFixture
{
    const string Manifest = """
        {"name":"Search fixture","version":"1.0","manifest_version":3,
         "action":{"default_popup":"panel.html"},"options_ui":{"page":"options.html"},
         "side_panel":{"default_path":"side.html"},"background":{"service_worker":"worker.js"},"permissions":["storage","sidePanel","contextMenus","tts"],"host_permissions":["https://fixture.test/*"],
         "content_scripts":[{"matches":["https://fixture.test/*"],"js":["content.js"]}]}
        """;
    static byte[] Number(int n)
    {
        var result = new List<byte>();
        while (n >= 128) { result.Add((byte)(128 | (n & 127))); n >>= 7; }
        result.Add((byte)n);
        return result.ToArray();
    }
    static byte[] Field(int key, byte[] data) => [.. Number(key * 8 + 2), .. Number(data.Length), .. data];
    public static (string Id, byte[] Bytes) Make(bool elliptic = false, string path = "content.js", string manifest = Manifest)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            void Put(string name, string text)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open());
                writer.Write(text);
            }
            Put("manifest.json", manifest);
            Put(path, "document.documentElement.dataset.searchFixture='on';");
            Put("panel.html","<title>Panel</title><button id='toggle'>Enable</button><script src='panel.js'></script>");
            Put("panel.js","document.querySelector('button').onclick=()=>chrome.storage.local.set({enabled:true},()=>document.title='Saved');");
            Put("worker.js","""
                chrome.runtime.onInstalled.addListener(() => {
                    chrome.contextMenus?.create({id:'test-page',title:'Fixture page command',contexts:['page']});
                });
                chrome.contextMenus?.onClicked.addListener(async (info, tab) => {
                    if (info.menuItemId !== 'test-page') return;
                    // Report capability flags only, never URLs or tab identifiers.
                    const result = {hasId:Number.isInteger(tab?.id) && tab.id>=0,
                        matchesPage:!!info.pageUrl && tab?.url===info.pageUrl, lookup:false, action:false};
                    if (result.hasId) {
                        try {
                            const found = await chrome.tabs.get(tab.id);
                            result.lookup = found.id===tab.id && !!info.pageUrl && found.url===info.pageUrl;
                        } catch {}
                        try {
                            const popup = await chrome.action.getPopup({tabId:tab.id});
                            result.action = popup===chrome.runtime.getURL('panel.html');
                            await chrome.action.setPopup({tabId:tab.id,popup:'side.html'});
                            result.changed = (await chrome.action.getPopup({tabId:tab.id}))===chrome.runtime.getURL('side.html');
                        } catch {}
                    }
                    await chrome.storage.local.set({commandRan:true,tabSupport:result});
                });
                """);
            Put("side.html","<title>Side panel</title>");
            Put("options.html","<title>Options</title><script src='options.js'></script>");
            Put("options.js","chrome.storage.local.get('enabled',v=>document.title=v.enabled?'Verified':'Missing');");
            Put("_metadata/test", "metadata");
        }
        byte[] zip = stream.ToArray();
        using AsymmetricAlgorithm signer = elliptic ? ECDsa.Create(ECCurve.NamedCurves.nistP256) : RSA.Create(2048);
        var key = signer.ExportSubjectPublicKeyInfo();
        var id = SHA256.HashData(key)[..16];
        byte[] signed = Field(1, id);
        byte[] message = [.. "CRX3 SignedData\0"u8, .. BitConverter.GetBytes(signed.Length), .. signed, .. zip];
        byte[] signature = signer is RSA rsa
            ? rsa.SignData(message, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            : ((ECDsa)signer).SignData(message, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        byte[] header = [.. Field(elliptic ? 3 : 2, [.. Field(1, key), .. Field(2, signature)]), .. Field(10000, signed)];
        return (StorePackage.Letters(id), [.. "Cr24"u8, .. BitConverter.GetBytes(3), .. BitConverter.GetBytes(header.Length), .. header, .. zip]);
    }
}
