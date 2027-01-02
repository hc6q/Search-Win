# Run only on the disposable Windows VM, never on a developer desktop.
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:RUNNER_OS -ne 'Windows') {
    throw 'A GitHub-hosted Windows runner is required'
}
Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
public static class ContrastTest {
    [StructLayout(LayoutKind.Sequential)]
    public struct Settings {
        public uint size, flags;
        public IntPtr scheme;
    }
    [DllImport("user32.dll", SetLastError=true, EntryPoint="SystemParametersInfoW")]
    static extern bool SPI(uint action, uint size, ref Settings settings, uint change);
    public static uint Read() {
        Settings s = new Settings { size=(uint)Marshal.SizeOf(typeof(Settings)) };
        if (!SPI(0x42,s.size,ref s,0)) throw new Win32Exception();
        return s.flags;
    }
    public static void Apply(uint flags) {
        Settings s = new Settings { size=(uint)Marshal.SizeOf(typeof(Settings)), flags=flags };
        // Notify the desktop without persisting preferences to the user profile.
        if (!SPI(0x43,s.size,ref s,2)) throw new Win32Exception();
    }
}
'@
$original = [ContrastTest]::Read()
try {
    if (($original -band 1) -eq 0) { [ContrastTest]::Apply($original -bor 1) }
    if (([ContrastTest]::Read() -band 1) -eq 0) { throw 'Windows did not enable high contrast' }
    $app = Start-Process '.\bin\Debug\net8.0-windows\win-x64\Search.exe' -ArgumentList 'contrast-test' -PassThru
    if (!$app.WaitForExit(30000)) { throw 'High contrast test timeout' }
    if ($app.ExitCode -ne 0) {
        if (Test-Path failure.log) { Get-Content failure.log }
        throw 'High contrast test failed'
    }
    Get-Content contrast.log
} finally {
    if (($original -band 1) -eq 0) { [ContrastTest]::Apply($original) }
    if (([ContrastTest]::Read() -band 1) -ne ($original -band 1)) { throw 'High contrast state not restored' }
    Write-Host 'Windows high contrast state restored'
}
