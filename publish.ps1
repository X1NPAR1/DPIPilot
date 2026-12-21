# DPI Pilot yayın betiği: testler → tek dosya self-contained EXE → SHA256.
# Kullanım: powershell -ExecutionPolicy Bypass -File publish.ps1
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

Write-Host '== Birim testleri' -ForegroundColor Cyan
dotnet test tests/DPIPilot.Tests -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Testler başarısız; yayın durduruldu.' }

Write-Host '== Yayınlanıyor (win-x64, self-contained, single-file, ReadyToRun)' -ForegroundColor Cyan
$out = Join-Path $PSScriptRoot 'artifacts'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish src/DPIPilot.App -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishReadyToRun=true `
    -o $out --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Yayın başarısız.' }

$exe = Join-Path $out 'DPIPilot.exe'
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  DPIPilot.exe" | Set-Content (Join-Path $out 'DPIPilot.exe.sha256') -Encoding ascii
$size = [math]::Round((Get-Item $exe).Length / 1MB, 1)
Write-Host "== Tamam: $exe ($size MB)" -ForegroundColor Green
Write-Host "   SHA256: $hash"
Get-ChildItem $out | Select-Object Name, Length
