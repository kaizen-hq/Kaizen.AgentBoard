$ErrorActionPreference = "Stop"

$root = Split-Path $PSScriptRoot -Parent
$version = (Get-Content (Join-Path $root "VERSION") -Raw).Trim()
$out = Join-Path $root "artifacts\release"
$stageName = "board-$version-win-x64"
$stage = Join-Path $out $stageName
$zip = Join-Path $out "$stageName.zip"

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null

dotnet publish (Join-Path $root "board.cs") -c Release -r win-x64 -o $stage --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Get-ChildItem $stage -Filter *.pdb | Remove-Item -Force

if (Test-Path $zip) { Remove-Item $zip -Force }
tar -a -c -f $zip -C $out $stageName
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
Set-Content -Encoding ascii -Path (Join-Path $out "SHA256SUMS") -Value "$hash  $stageName.zip"

Write-Output $zip
