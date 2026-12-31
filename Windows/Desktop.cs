using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Markdig;

namespace Search;

static class Desktop
{
    static readonly string PipeName = "SearchWin-" + Process.GetCurrentProcess().SessionId;
    public static void Send(string? url)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(2500);
            using var writer = new StreamWriter(client);
            writer.Write(url != null && Address.Web(url) && url.Length <= 16000 ? url : "");
        }
        catch (IOException) { MessageBox.Show("Falha ao abrir o link."); }
        catch (TimeoutException) { MessageBox.Show("A janela do Search não respondeu."); }
    }
    public static async Task Listen()
    {
        while (Program.Open.Count > 0)
        {
            try
            {
                using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync();
                using var reader = new StreamReader(server);
                using var timeout = new CancellationTokenSource(3000);
                var buffer = new char[16001];
                int length = await reader.ReadBlockAsync(buffer.AsMemory(), timeout.Token);
                if (Program.Open.Count == 0) return;
                string url = new(buffer, 0, length);
                var window = Form.ActiveForm as Browser ?? Program.Open[0];
                if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
                window.Activate();
                if (length <= 16000 && Address.Web(url)) window.OpenLink(url);
            }
            catch (OperationCanceledException) { }
            catch (IOException) { await Task.Delay(1000); }
            catch (UnauthorizedAccessException) { return; }
        }
    }
    public static void Register()
    {
        string exe = Environment.ProcessPath!;
        const string root = @"Software\Clients\StartMenuInternet\SearchWin";
        const string id = "SearchWin.Url";
        using var app = Registry.CurrentUser.CreateSubKey(root);
        app.SetValue("", "Search");
        using (var cmd = app.CreateSubKey(@"shell\open\command")) cmd.SetValue("", "\"" + exe + "\"");
        using var capabilities = app.CreateSubKey("Capabilities");
        capabilities.SetValue("ApplicationName", "Search");
        capabilities.SetValue("ApplicationDescription", "Search para Windows");
        capabilities.SetValue("ApplicationIcon", exe + ",0");
        using var protocols = capabilities.CreateSubKey("URLAssociations");
        using var handler = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + id);
        handler.SetValue("", "Search URL"); handler.SetValue("URL Protocol", "");
        using (var cmd = handler.CreateSubKey(@"shell\open\command")) cmd.SetValue("", "\"" + exe + "\" \"%1\"");
        foreach (string scheme in new[] { "http", "https" }) protocols.SetValue(scheme, id);
        using var apps = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications");
        apps.SetValue("SearchWin", root + @"\Capabilities");
        Process.Start(new ProcessStartInfo("ms-settings:defaultapps?registeredAppUser=SearchWin") { UseShellExecute = true });
    }
}

partial class Browser
{
    public void OpenLink(string url)
    {
        var name = Address.RouteLink(url, library.Routes, SpaceNames());
        if (name != null) session.Space = name;
        New(url);
    }
    // Render local Markdown as an isolated document, never as active file HTML.
    static void LoadDocument(CoreWebView2 c, Live l, string url)
    {
        l.Preview = false;
        if (Program.Data.PreviewMarkdown && Uri.TryCreate(url, UriKind.Absolute, out var u) && u.IsFile && !u.IsUnc &&
            Path.GetExtension(u.LocalPath).ToLowerInvariant() is ".md" or ".markdown" &&
            File.Exists(u.LocalPath) && new FileInfo(u.LocalPath).Length < 500000)
        {
            string text = File.ReadAllText(u.LocalPath, Encoding.UTF8);
            var pipeline = new MarkdownPipelineBuilder().UsePipeTables().UseTaskLists().DisableHtml().Build();
            string html = """
              <!doctype html><meta charset="utf-8">
              <meta http-equiv="Content-Security-Policy" content="default-src 'none';style-src 'unsafe-inline';base-uri 'none';form-action 'none'">
              <style>:root{color-scheme:light dark}body{font:18px/1.65 Georgia;max-width:40em;margin:4em auto;padding:0 2em;overflow-wrap:anywhere}
              pre,code{font-family:Consolas;white-space:pre-wrap;background:#8882}pre,td,th{padding:.6em}td,th{border:1px solid #8885}table{border-collapse:collapse}</style>
              """ + "<title>" + System.Net.WebUtility.HtmlEncode(Path.GetFileName(u.LocalPath)) + "</title>" + Markdown.ToHtml(text, pipeline);
            if (Encoding.UTF8.GetByteCount(html) < 1900000)
            {
                l.StartingPreview = l.Preview = true;
                c.NavigateToString(html);
                return;
            }
        }
        l.PendingGet=Address.Web(url) ? new Uri(url).AbsoluteUri : null;
        l.Attempts=0;
        c.Navigate(url);
    }
}
