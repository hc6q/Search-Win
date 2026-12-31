using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;
namespace Search;

sealed record ExtensionPages(Uri? Popup, Uri? Options, Uri? Side = null, bool Storage = false)
{
    public static ExtensionPages Read(string id, string directory)
    {
        if (StorePackage.ParseId(id) != id) throw new InvalidDataException("Invalid extension ID");
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "manifest.json")), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        Uri? Page(params string[] keys)
        {
            var node = doc.RootElement;
            foreach (var key in keys)
                if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty(key, out node)) return null;
            if (node.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(node.GetString())) return null;
            return Uri.TryCreate(new Uri($"chrome-extension://{id}/"), node.GetString(), out var url) && Owns(url, id) ? url : null;
        }
        return new(Page("action", "default_popup") ?? Page("browser_action", "default_popup") ?? Page("page_action", "default_popup"),
            Page("options_ui", "page") ?? Page("options_page"), Page("side_panel", "default_path"),
            doc.RootElement.TryGetProperty("permissions", out var permissions) && permissions.ValueKind == JsonValueKind.Array &&
            permissions.EnumerateArray().Any(p => p.ValueKind == JsonValueKind.String && p.GetString() == "storage"));
    }
    public static bool Owns(Uri uri, string id) => uri.Scheme == "chrome-extension" && uri.Host == id && uri.UserInfo == "" && uri.IsDefaultPort;
}

partial class Browser
{
    async Task<WebView2> LoadExtensionPage(Form host, string profileName, string id, Uri page, Func<Uri, bool>? openOptions = null)
    {
        if (!ExtensionPages.Owns(page, id)) throw new InvalidDataException("Invalid extension page");
        var view = new WebView2 { Dock = DockStyle.Fill, AllowExternalDrop = false, DefaultBackgroundColor = paper };
        host.Controls.Add(view);
        var env = await Program.Engine.Value;
        var options = env.CreateCoreWebView2ControllerOptions();
        options.ProfileName = profileName;
        await view.EnsureCoreWebView2Async(env, options);
        var core = view.CoreWebView2;
        core.Settings.AreHostObjectsAllowed = false;
        core.Settings.IsWebMessageEnabled = false;
        var loaded = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        host.FormClosed += (_, _) => loaded.TrySetCanceled();
        core.NavigationStarting += (_, e) =>
        {
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) && ExtensionPages.Owns(uri, id))
            {
                if (e.IsUserInitiated && openOptions?.Invoke(uri) == true) e.Cancel = true;
                return;
            }
            e.Cancel = true;
            if (SameProfile(profileName) && e.IsUserInitiated && Address.Web(e.Uri)) New(e.Uri);
        };
        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            if (!e.IsUserInitiated || !SameProfile(profileName)) return;
            if (Address.Web(e.Uri)) New(e.Uri);
            else if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var target) && ExtensionPages.Owns(target, id)
                     && openOptions?.Invoke(target) != true) core.Navigate(e.Uri);
        };
        core.NavigationCompleted += (_, e) =>
        {
            if (e.IsSuccess) loaded.TrySetResult(true);
            else loaded.TrySetException(new IOException("WebView2: " + e.WebErrorStatus));
        };
        core.WindowCloseRequested += (_, _) => host.Close();
        core.Navigate(page.AbsoluteUri);
        await loaded.Task.WaitAsync(TimeSpan.FromSeconds(15));
        return view;
    }
}
