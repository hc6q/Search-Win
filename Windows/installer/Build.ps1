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
Invoke-WebRequest -Uri 'https://github.com/hc6q/Search-Win/releases/download/windows-v0.1.0-alpha.37/Search-Setup-x64.exe' -OutFile $old
if ((Get-FileHash $old).Hash -ne '506492af06194c22eeea623f8a57d3b51fd5e4092ce72a5eae35f703dd6a2d62') { throw 'Unexpected baseline' }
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
Write-Host 'Upgrade from Alpha 37, automatic relaunch and restored tab OK'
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
