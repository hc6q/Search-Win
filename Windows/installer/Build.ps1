param([Parameter(Mandatory)][int]$Alpha)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') {
    throw 'Installation checks require a disposable GitHub-hosted Windows runner'
}
$compiler = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if (!(Test-Path $compiler)) {
    choco install innosetup -y --no-progress
    if ($LASTEXITCODE) { throw 'Inno Setup unavailable' }
}
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /define:SETUP /optimize+ `
    "/win32icon:$PSScriptRoot\..\Search.ico" "/resource:$PSScriptRoot\..\Search.ico,Search.Drop.ico" `
    "/out:$PSScriptRoot\DropPrompt.exe" "$PSScriptRoot\DropWindow.cs"
if ($LASTEXITCODE) { throw 'Prompt compilation failed' }
& $compiler /Qp "/DAlpha=$Alpha" "$PSScriptRoot\Search.iss"
if ($LASTEXITCODE) { throw 'Installer compilation failed' }
$dest = "$env:LOCALAPPDATA\Programs\SearchWin"
$profileDir = "$env:LOCALAPPDATA\SearchWin"
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'Search.lnk'
if ((Test-Path $dest) -or (Test-Path $profileDir) -or (Test-Path $link)) { throw 'Expected clean runner' }
New-Item $profileDir -ItemType Directory | Out-Null
$marker = "$profileDir\profile-test.txt"
Set-Content $marker 'keep'
function Invoke-SetupTest([string]$File) {
    $p = Start-Process -FilePath $File -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-' -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "Setup failed with $($p.ExitCode)" }
    if ((Get-Content $marker) -ne 'keep') { throw 'Profile changed' }
}
# Pin the published baseline and verify it before invoking it on the disposable runner.
$old = "$PWD\baseline.exe"
Invoke-WebRequest -Uri 'https://github.com/hc6q/Search-Win/releases/download/windows-v0.1.0-alpha.53/Search-Setup-x64.exe' -OutFile $old
if ((Get-FileHash $old).Hash -ne 'bbbd2c5a5ea0f9b87fc4840ccac78e3bd0cb6be41bce28b111146f40c3181073') { throw 'Unexpected baseline' }
Invoke-SetupTest $old
$previous = Start-Process "$dest\Search.exe" -ArgumentList 'https://example.org/' -PassThru
if (!$previous.WaitForInputIdle(15000)) { throw 'Baseline launch failed' }
Start-Sleep -Seconds 4
$previous.Refresh()
if (!$previous.CloseMainWindow() -or !$previous.WaitForExit(15000)) { throw 'Baseline close failed' }
$state = "$profileDir\session.json"
if (!(Select-String -Path $state -SimpleMatch 'example.org' -Quiet)) { throw 'Baseline tab missing' }
$setup = Start-Process "$PWD\Search-Setup-x64.exe" -ArgumentList '/SILENT /NORESTART /SP- /SEARCHUPDATE=1' -PassThru
if (!$setup.WaitForExit(90000) -or $setup.ExitCode) { throw 'Update failed' }
Start-Sleep -Seconds 5
$updated = Get-Process Search | Where-Object { $_.Path -eq "$dest\Search.exe" }
if (!$updated.MainWindowHandle -or !$updated.CloseMainWindow() -or !$updated.WaitForExit(15000)) { throw 'Automatic relaunch failed' }
if (!(Select-String -Path $state -SimpleMatch 'example.org' -Quiet)) { throw 'Updated tab missing' }
Write-Host 'Upgrade from Alpha 53, automatic relaunch and restored tab OK'
foreach ($phase in @('Reinstall')) {
    Invoke-SetupTest "$PWD\Search-Setup-x64.exe"
    if (!(Test-Path $link)) { throw 'Start menu shortcut not found' }
    foreach ($file in @('Search.exe','Search.dll','hardware.html','WebView2Loader.dll','coreclr.dll','Fonts\Inter_18pt-Regular.ttf')) {
        if ((Get-FileHash "$dest\$file").Hash -ne (Get-FileHash "full\Search\$file").Hash) { throw "Mismatch $file" }
    }
    Write-Host "$phase OK"
}
$app = Start-Process "$dest\Search.exe" -PassThru
if (!$app.WaitForInputIdle(15000)) { throw 'Launch timed out' }
Start-Sleep -Seconds 2
$app.Refresh()
if (!$app.MainWindowHandle -or !$app.CloseMainWindow() -or !$app.WaitForExit(15000)) { throw 'Launch or close failed' }
if (!(Test-Path "$profileDir\session.json")) { throw 'Session missing' }
$session = (Get-FileHash "$profileDir\session.json").Hash
Invoke-SetupTest "$dest\unins000.exe"
if ((Test-Path "$dest\Search.exe") -or (Test-Path $link) -or (Get-FileHash "$profileDir\session.json").Hash -ne $session) {
    throw 'Uninstall or session preservation failed'
}
Write-Host 'Launch, uninstall and session preservation OK'

# Exercise the interactive embedded helper, including the Inno exit-code boundary.
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public class DropInput {
    [DllImport("user32.dll")] public static extern IntPtr FindWindow(string cls, IntPtr title);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out System.Drawing.Rectangle bounds);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd, int msg, int key, int point);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hwnd, out System.Drawing.Rectangle rect);
}
'@ -ReferencedAssemblies System.Drawing.Primitives
function Test-InteractivePrompt([bool]$Confirm) {
    $log = "$PWD\interactive.log"
    $process = Start-Process "$PWD\Search-Setup-x64.exe" -ArgumentList "/LOG=$log" -PassThru
    for ($i=0; $i -lt 120; $i++) {
        Start-Sleep -Milliseconds 250
        $prompt = Get-Process DropPrompt -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } | Select-Object -First 1
        if ($prompt) { break }
    }
    if (!$prompt) { throw 'Missing interactive setup prompt' }
    # Keep the process handle alive so Get-Process can read ExitCode after the window closes.
    $null = $prompt.Handle
    $handle = $prompt.MainWindowHandle
    $rect = [Drawing.Rectangle]::Empty
    if (![DropInput]::GetClientRect($handle,[ref]$rect)) { throw 'Missing prompt bounds' }
    function Send-Pointer([int]$Msg,[int]$X,[int]$Y) {
        $point = [int]($X*$rect.Width/640) + 65536*[int]($Y*$rect.Height/394)
        if (![DropInput]::PostMessage($handle,$Msg,[int]($Msg -ne 514),$point)) { throw 'Pointer test failed' }
        Start-Sleep -Milliseconds 120
    }
    Send-Pointer 513 175 175
    Send-Pointer 512 315 175
    Send-Pointer 514 315 175
    if ($prompt.HasExited) { throw 'Missed drop accepted' }
    if ($Confirm) {
        Send-Pointer 513 175 175
        Send-Pointer 512 465 175
        Send-Pointer 514 465 175
    } else {
        Send-Pointer 513 19 17
        Send-Pointer 514 19 17
    }
    if (!$prompt.WaitForExit(10000)) { throw 'Prompt timeout' }
    Write-Host "Drop returned $($prompt.ExitCode)"
    if ($Confirm) {
        Add-Type -AssemblyName System.Drawing
        for ($i=0; $i -lt 100 -and !$process.HasExited; $i++) {
            Start-Sleep -Milliseconds 40
            $wizard = [DropInput]::FindWindow('TWizardForm',[IntPtr]::Zero)
            if (![DropInput]::IsWindowVisible($wizard)) { continue }
            $bounds = [Drawing.Rectangle]::Empty
            if (![DropInput]::GetWindowRect($wizard,[ref]$bounds)) { continue }
            # Native RECT stores right and bottom in the last two fields.
            $image = [Drawing.Bitmap]::new(($bounds.Width-$bounds.X),($bounds.Height-$bounds.Y))
            $g = [Drawing.Graphics]::FromImage($image)
            Start-Sleep -Milliseconds 280
            $g.CopyFromScreen($bounds.Location,[Drawing.Point]::Empty,$image.Size)
            $image.Save("$PWD/progress.png",[Drawing.Imaging.ImageFormat]::Png)
            $g.Dispose()
            $image.Dispose()
            break
        }
    }
    if (!$process.WaitForExit(45000)) {
        Get-Content $log -Tail 22
        Get-Process | Where-Object MainWindowTitle | Select-Object ProcessName, MainWindowTitle | Out-Host
        throw 'Interactive setup timeout'
    }
    Write-Host "Prompt status $($prompt.ExitCode), installer status $($process.ExitCode), confirmed $Confirm"
    if (!$Confirm) {
        if ($prompt.ExitCode -ne 0 -or (Test-Path "$dest\Search.exe")) { throw 'Cancel installed Search' }
        Write-Host 'Missed drop and cancel OK'
        return
    }
    if ($prompt.ExitCode -ne 101 -or $process.ExitCode -or !(Test-Path "$dest\Search.exe")) { throw 'Interactive installation failed' }
    Write-Host 'Drag to Applications and install OK'
}
Test-InteractivePrompt $false
Test-InteractivePrompt $true
