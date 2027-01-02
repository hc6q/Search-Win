#if SMOKE
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.Web.WebView2.Core;

namespace Search;
partial class Browser
{
    async Task CheckHttpsCookieHeaders(CoreWebView2 core)
    {
        using var key=RSA.Create(2048);
        var req=new CertificateRequest("CN=localhost",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        var names=new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        names.AddDnsName("localhost");
        req.CertificateExtensions.Add(names.Build());
        var now=DateTimeOffset.UtcNow;
        using var generated=req.CreateSelfSigned(now.AddMinutes(-1),now.AddMinutes(15));
        using var cert=new X509Certificate2(generated.Export(X509ContentType.Pfx));
        using var server=new TcpListener(IPAddress.Loopback,0);
        server.Start();
        int port=((IPEndPoint)server.LocalEndpoint).Port;
        string origin=$"https://127.0.0.1:{port}";
        using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token=limit.Token;
        var observed=new Dictionary<string,string>();
        var tasks=new List<Task>();
        string[] markers=["Strict","Lax","None","Hidden"];
        async Task Reply(TcpClient client)
        {
            using var socket=client;
            using var tls=new SslStream(client.GetStream());
            try
            {
                await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{ServerCertificate=cert},token);
                using var reader=new StreamReader(tls,Encoding.ASCII);
                var line=await reader.ReadLineAsync(token);
                if(line==null) return;
                var path=line.Split(' ')[1];
                var cookies=new HashSet<string>();
                while(await reader.ReadLineAsync(token) is {Length:>0} header)
                    if(header.StartsWith("Cookie:",StringComparison.OrdinalIgnoreCase))
                        cookies.UnionWith(header[7..].Split(';',StringSplitOptions.TrimEntries));
                if(path.StartsWith("/check/"))
                    observed[path]=string.Concat(markers.Select(m=>cookies.Contains("tlsProbe"+m+"=fixture")?"1":"0"));
                var body="<title>"+path+"</title>";
                await tls.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nConnection: close\r\n"+
                    "Content-Type: text/html\r\nCache-Control: no-store\r\nContent-Length: "+body.Length+"\r\n\r\n"+body),token);
            }
            catch(Exception ex) when(ex is IOException or System.Security.Authentication.AuthenticationException) {}
        }
        async Task Serve()
        {
            while(!token.IsCancellationRequested) tasks.Add(Reply(await server.AcceptTcpClientAsync(token)));
        }
        // Test-only trust scoped to this transient certificate and loopback listener.
        // Do not install a root or change the user's browser configuration.
        void Pin(object? sender,CoreWebView2ServerCertificateErrorDetectedEventArgs e)
        {
            var uri=new Uri(e.RequestUri);
            if(uri.Port!=port || uri.Scheme!="https" || uri.Host is not ("127.0.0.1" or "localhost")) return;
            using var presented=X509Certificate2.CreateFromPem(e.ServerCertificate.ToPemEncoding());
            if(cert.RawData.AsSpan().SequenceEqual(presented.RawData))
                e.Action=CoreWebView2ServerCertificateErrorAction.AlwaysAllow;
        }
        var serving=Serve();
        var seeded=new List<CoreWebView2Cookie>();
        var previous=data.StrictTracking;
        core.ServerCertificateErrorDetected+=Pin;
        try
        {
            foreach(var marker in markers)
            {
                var c=core.CookieManager.CreateCookie("tlsProbe"+marker,"fixture","127.0.0.1","/check");
                c.IsSecure=true;
                c.IsHttpOnly=marker=="Hidden";
                c.SameSite=c.IsHttpOnly?CoreWebView2CookieSameSiteKind.None:Enum.Parse<CoreWebView2CookieSameSiteKind>(marker);
                core.CookieManager.AddOrUpdateCookie(c);
                seeded.Add(c);
            }
            foreach(bool strict in new[]{false,true})
            {
                data.StrictTracking=strict;
                Configure(current,core);
                var level=core.Profile.PreferredTrackingPreventionLevel;
                if(level!=(strict?CoreWebView2TrackingPreventionLevel.Strict:CoreWebView2TrackingPreventionLevel.Balanced))
                    throw new Exception("Tracking level mismatch");
                foreach(bool third in new[]{false,true})
                {
                    var label=$"/{level}-{third}";
                    Navigate((third?$"https://localhost:{port}":origin)+label);
                    while(core.DocumentTitle!=label || active!.Loading) await Task.Delay(40,token);
                    foreach(string credentials in new[]{"include","omit"})
                    {
                        var path="/check"+label+"-"+credentials;
                        await core.ExecuteScriptAsync($"void fetch('{origin}{path}',{{mode:'no-cors',credentials:'{credentials}'}})");
                        while(!observed.ContainsKey(path)) await Task.Delay(40,token);
                        var flags=observed[path];
                        File.AppendAllText("trace.log",$"EDGE TLS headers {level} third={third} {credentials} Strict/Lax/None/HttpOnly={flags}"+Environment.NewLine);
                        File.AppendAllText("compatibility.log",$"EDGE TLS headers {level} third={third} {credentials} Strict/Lax/None/HttpOnly={flags}"+Environment.NewLine);
                        if(credentials=="omit"?flags!="0000":third?flags is not ("0011" or "0000"):flags!="1111")
                            throw new Exception("Unexpected cookie header "+path+" "+flags);
                    }
                }
            }
        }
        finally
        {
            core.ServerCertificateErrorDetected-=Pin;
            limit.Cancel();
            data.StrictTracking=previous;
            Configure(current,core);
            foreach(var cookie in seeded) core.CookieManager.DeleteCookie(cookie);
            await core.ClearServerCertificateErrorActionsAsync();
            try { await serving; } catch(OperationCanceledException) {}
            try { await Task.WhenAll(tasks); } catch(OperationCanceledException) {}
        }
    }
}
#endif
