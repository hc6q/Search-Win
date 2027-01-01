#if SMOKE
using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Authentication;

namespace Search;
partial class Browser
{
    async Task CheckLocalTls()
    {
        using var key=RSA.Create(2048);
        var request=new CertificateRequest("CN=localhost",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        var names=new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        foreach(bool expired in new[]{false,true})
        {
            var now=DateTimeOffset.UtcNow;
            using var generated=request.CreateSelfSigned(now.AddDays(-2),now.AddDays(expired?-1:1));
            // Schannel requires a key container for the server credential.
            // Import only in this disposable process, without installing any trust root.
            using var certificate=new X509Certificate2(generated.Export(X509ContentType.Pfx));
            using var server=new TcpListener(IPAddress.Loopback,0);
            server.Start();
            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(10));
            int attempts=0, requests=0;
            async Task Serve()
            {
                while(!stop.IsCancellationRequested)
                {
                    using var client=await server.AcceptTcpClientAsync(stop.Token);
                    using var tls=new SslStream(client.GetStream());
                    Interlocked.Increment(ref attempts);
                    try
                    {
                        await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{ServerCertificate=certificate},stop.Token);
                        var buffer=new byte[1024];
                        if(await tls.ReadAsync(buffer,stop.Token)>0)
                        {
                            Interlocked.Increment(ref requests);
                            await tls.WriteAsync("HTTP/1.1 200 OK\r\nConnection: close\r\n\r\n<title>TLS accepted</title>"u8.ToArray(),stop.Token);
                        }
                    }
                    catch(Exception ex) when(ex is IOException or AuthenticationException)
                    {
                        File.AppendAllText("trace.log","TLS fixture "+ex.GetBaseException().Message+Environment.NewLine);
                    }
                }
            }
            var serving=Serve();
            var url="https://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port+"/";
            var result=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Complete(object? sender,Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
                => result.TrySetResult(e.IsSuccess?"accepted":e.WebErrorStatus.ToString());
            var core=web!;
            string detected="";
            void Certificate(object? sender,Microsoft.Web.WebView2.Core.CoreWebView2ServerCertificateErrorDetectedEventArgs e)
            {
                if(e.RequestUri==url) detected=e.ErrorStatus.ToString();
            }
            core.ServerCertificateErrorDetected+=Certificate;
            core.NavigationCompleted+=Complete;
            try
            {
                Navigate(url);
                string status=await result.Task.WaitAsync(stop.Token);
                if(attempts==0 || requests!=0 || status=="accepted" || active?.Failure==null ||
                    (!status.Contains("Certificate") && !detected.Contains("Certificate")) || core.DocumentTitle=="TLS accepted")
                    throw new Exception($"TLS result {status} detected={detected} attempts={attempts} requests={requests} overlay={active?.Failure!=null}");
                File.AppendAllText("compatibility.log",$"EDGE self-signed expired={expired} status={status} detected={detected} overlay={active?.Failure!=null}"+Environment.NewLine);
            }
            finally
            {
                core.NavigationCompleted-=Complete;
                core.ServerCertificateErrorDetected-=Certificate;
                stop.Cancel();
                try {await serving;} catch(OperationCanceledException){}
            }
        }
    }
}
#endif
