using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Search;

partial class Browser
{
    // Query availability only. Authentication, biometric data and saved
    // passkeys remain under the control of Windows and the WebView2 runtime.
    [DllImport("webauthn.dll", ExactSpelling=true)]
    static extern int WebAuthNIsUserVerifyingPlatformAuthenticatorAvailable(
        [MarshalAs(UnmanagedType.Bool)] out bool available);

    static bool? PlatformAuthenticator()
    {
        try
        {
            return WebAuthNIsUserVerifyingPlatformAuthenticatorAvailable(out bool available)==0 ? available : null;
        }
        catch (DllNotFoundException) { return null; }
        catch (EntryPointNotFoundException) { return null; }
    }

    void OpenSignInSettings(bool passkeys)
    {
        try
        {
            Process.Start(new ProcessStartInfo(passkeys ? "ms-settings:passkeys" : "ms-settings:signinoptions")
                { UseShellExecute=true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this,"Open Windows Settings → Accounts to manage sign-in options.","Search");
        }
    }

    async void CheckWindowsHello()
    {
        var available = await Task.Run(PlatformAuthenticator);
        if (IsDisposed || Disposing) return;
        string message = available switch
        {
            true => "Windows reports that a built-in authenticator is available for this account.",
            false => "Windows reports no built-in authenticator ready for this account. Check your Windows Hello setup.",
            null => "The availability check could not be completed on this version of Windows."
        };
        if (Confirm(message+"\n\nThis check does not test external security keys. To manage Windows Hello and security keys, continue to Windows sign-in options."))
            OpenSignInSettings(false);
    }
}
