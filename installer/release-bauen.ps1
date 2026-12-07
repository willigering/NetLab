$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $root "src\NetLab.App\NetLab.App.csproj"
$text = Get-Content $csproj -Raw
if ($text -notmatch '<Version>([^<]+)</Version>') { throw "Version fehlt" }
$version = $Matches[1].Trim()
$dotnet = Join-Path $env:USERPROFILE ".dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) { $dotnet = "dotnet" }
$env:DOTNET_ROOT = Split-Path $dotnet -Parent
$env:DOTNET_MULTILEVEL_LOOKUP = "0"

$publish = Join-Path $root "publish"
$release = Join-Path $root "release"
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
New-Item -ItemType Directory -Path $publish -Force | Out-Null
& $dotnet publish $csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish fehlgeschlagen" }

Copy-Item (Join-Path $root "src\NetLab.App\Ressourcen\netlab.ico") (Join-Path $publish "netlab.ico") -Force
Copy-Item (Join-Path $root "Versionshinweise.txt") (Join-Path $publish "Versionshinweise.txt") -Force
Copy-Item (Join-Path $root "LICENSE") (Join-Path $publish "LICENSE") -Force

New-Item -ItemType Directory -Path $release -Force | Out-Null
$zip = Join-Path $release "NetLab-Windows.zip"
$setup = Join-Path $release "NetLab-Setup.exe"
if (Test-Path $zip) { Remove-Item $zip -Force }
if (Test-Path $setup) { Remove-Item $setup -Force }

$packen = Join-Path $publish "paket"
if (Test-Path $packen) { Remove-Item $packen -Recurse -Force }
New-Item -ItemType Directory -Path $packen | Out-Null
foreach ($name in @("NetLab.exe", "netlab.ico", "Versionshinweise.txt", "LICENSE")) {
    Copy-Item (Join-Path $publish $name) (Join-Path $packen $name)
}
Compress-Archive -Path (Join-Path $packen "*") -DestinationPath $zip

$nsiQuelle = Join-Path $root "installer\NetLab.nsi"
$utf8bom = New-Object System.Text.UTF8Encoding $true
$nsi = Join-Path $publish "NetLab.nsi"
[IO.File]::WriteAllText($nsi, [IO.File]::ReadAllText($nsiQuelle), $utf8bom)
$makensisKandidaten = @(
    "D:\Coding\SharpLab\tools\nsis\makensis.exe",
    (Join-Path $env:LOCALAPPDATA "nsis\nsis-3.11\makensis.exe"),
    (Join-Path $env:LOCALAPPDATA "nsis\nsis-3.11\Bin\makensis.exe")
)
$makensis = $makensisKandidaten | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $makensis) { throw "makensis fehlt" }
$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = $makensis
$psi.Arguments = "/DVERSION=$version `"/DSRC=$publish`" `"/DOUT=$setup`" `"$nsi`""
$psi.UseShellExecute = $false
$nsis = [Diagnostics.Process]::Start($psi)
$nsis.WaitForExit()
if ($nsis.ExitCode -ne 0) { throw "makensis fehlgeschlagen" }

Get-ChildItem $release -File | Where-Object { $_.Extension -eq ".sha256" -or $_.Name -eq "SHA256SUMS.txt" } | Remove-Item -Force
$summen = New-Object System.Collections.Generic.List[string]
foreach ($datei in @($setup, $zip)) {
    $hash = (Get-FileHash $datei -Algorithm SHA256).Hash.ToLower()
    $name = Split-Path $datei -Leaf
    $zeile = "$hash  $name"
    [IO.File]::WriteAllText("$datei.sha256", "$zeile`n")
    $summen.Add($zeile)
}
[IO.File]::WriteAllText((Join-Path $release "SHA256SUMS.txt"), (($summen -join "`n") + "`n"))
Write-Output "Version $version"
Get-ChildItem $release | Select-Object Name, Length | Format-Table -AutoSize
