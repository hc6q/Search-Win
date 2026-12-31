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
foreach ($phase in @('Install','Reinstall')) {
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
