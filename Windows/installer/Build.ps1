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
Invoke-WebRequest -Uri 'https://github.com/hc6q/Search-Win/releases/download/windows-v0.1.0-alpha.70/Search-Setup-x64.exe' -OutFile $old
if ((Get-FileHash $old).Hash -ne 'db9b411e6f0fe89f8577dcb4508a9a4073ba356480a3f09435b5acb876f49be3') { throw 'Unexpected baseline' }
Invoke-SetupTest $old
# Seed only the clean, disposable profile checked above. A changed title proves
# the renderer actually loaded the document after the upgrade.
$state = "$profileDir\session.json"
$pages = 0..2 | ForEach-Object { Join-Path $profileDir "pane-$_.html" }
function Write-Panes([string]$phase) {
    foreach ($i in 0..2) {
        Set-Content $pages[$i] "<title>loading</title><script>document.title='$phase-$i'</script>" -Encoding utf8
    }
}
function Assert-Panes([Diagnostics.Process]$app, [string]$phase) {
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    do {
        Start-Sleep -Milliseconds 350
        $app.Refresh()
        if ($app.HasExited) { throw "Process exited during $phase" }
        $window = (Get-Content $state -Raw | ConvertFrom-Json -AsHashtable).Windows[0]
        if (($window.Tabs.Title -join ',') -eq "$phase-0,$phase-1,$phase-2,Background") { break }
    } while ([DateTime]::UtcNow -lt $deadline)
    if (($window.Tabs.Title -join ',') -ne "$phase-0,$phase-1,$phase-2,Background") {
        throw "Pane titles during $phase were $($window.Tabs.Title -join ',')"
    }
    if ($window.Selected -ne 1 -or ($window.SplitTabs -join ',') -ne '0,1,2' -or
        $window.Dividers.Count -ne 2 -or [Math]::Abs($window.Dividers[0] - 0.3) -gt 0.001 -or
        [Math]::Abs($window.Dividers[1] - 0.7) -gt 0.001 -or !$window.Tabs[0].Pinned -or
        !$window.Tabs[2].Muted -or $window.Tabs[3].Url -ne 'https://example.org/') {
        throw "Split state changed during $phase"
    }
    Write-Host "Three rendered panes, active tab, dividers, pin, mute and background tab OK ($phase)"
}
Write-Panes 'before'
$tabs = @(foreach ($i in 0..2) {
    @{ Url=([Uri]$pages[$i]).AbsoluteUri; Pinned=($i -eq 0); Muted=($i -eq 2) }
})
$tabs += @{ Url='https://example.org/'; Title='Background' }
@{ SessionFormat=1; Profiles=@{Default=@{}}; Windows=@(@{
    Tabs=$tabs; Selected=1; SplitTabs=@(0,1,2); Dividers=@(0.3,0.7)
}) } | ConvertTo-Json -Depth 10 | Set-Content $state -Encoding utf8
$previous = Start-Process "$dest\Search.exe" -PassThru
if (!$previous.WaitForInputIdle(15000)) { throw 'Baseline launch failed' }
Assert-Panes $previous 'before'
if (!$previous.CloseMainWindow() -or !$previous.WaitForExit(15000)) { throw 'Baseline close failed' }
Write-Panes 'after'
$setup = Start-Process "$PWD\Search-Setup-x64.exe" -ArgumentList '/SILENT /NORESTART /SP- /SEARCHUPDATE=1' -PassThru
if (!$setup.WaitForExit(90000) -or $setup.ExitCode) { throw 'Update failed' }
Start-Sleep -Seconds 5
$updated = Get-Process Search | Where-Object { $_.Path -eq "$dest\Search.exe" }
Assert-Panes $updated 'after'
if (!$updated.MainWindowHandle -or !$updated.CloseMainWindow() -or !$updated.WaitForExit(15000)) { throw 'Automatic relaunch failed' }
if (!(Select-String -Path $state -SimpleMatch 'example.org' -Quiet)) { throw 'Updated tab missing' }
Write-Host 'Upgrade from Alpha 70, automatic relaunch and restored tab OK'
# Use only the disposable fixture. Never package the fault-injection build.
dotnet build "$PSScriptRoot/../Search.csproj" -c Debug -p:DefineConstants=SMOKE
if ($LASTEXITCODE) { throw 'Recovery test build failed' }
foreach ($mode in 'upgrade','upgrade-manual','upgrade-close') {
    $env:SEARCH_RECOVERY_TEST = [guid]::NewGuid().ToString('N')
    try {
        $root = Join-Path ([IO.Path]::GetTempPath()) "SearchTest-$env:SEARCH_RECOVERY_TEST"
        New-Item $root -ItemType Directory | Out-Null
        Copy-Item $state "$root/session.json"
        Write-Panes 'retry'
        $test = Start-Process "$PSScriptRoot/../bin/Debug/net8.0-windows/win-x64/Search.exe" -ArgumentList $mode -PassThru
        if (!$test.WaitForExit(45000) -or $test.ExitCode -ne 0 -or (Get-Content "$root/verified") -ne $mode) {
            if (Test-Path failure.log) { Get-Content failure.log }
            throw 'Upgraded split recovery failed'
        }
        if ($mode -eq 'upgrade') {
            Write-Host 'Upgraded snapshot E_ABORT before controller and after scripts, attempts 2/2/1, selection and layout OK'
        } elseif ($mode -eq 'upgrade-close') {
            Write-Host 'Upgraded snapshot close failed pane 1/2/1, focus, both documents and saved half split OK'
            Write-Host 'Ctrl+Shift+T reopened 1/3/1, neighbor state and unique saved active tab OK'
        } else {
            Write-Host 'Upgraded snapshot repeated E_ABORT, manual retry 1/3/1, both neighbor documents preserved OK'
        }
    } finally {
        Remove-Item Env:SEARCH_RECOVERY_TEST
    }
}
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
