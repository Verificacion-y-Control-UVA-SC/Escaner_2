# Publica EscanerVC.App (self-contained win-x64) y compila el instalador con Inno Setup.
# Uso: pwsh installer\build.ps1  (o powershell.exe -File installer\build.ps1)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot

Write-Host "== dotnet publish (Release, win-x64, self-contained) ==" -ForegroundColor Cyan
& dotnet publish "$repoRoot\src\EscanerVC.App\EscanerVC.App.csproj" -c Release -p:Platform=x64 -p:PublishProfile=win-x64
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falló (exit $LASTEXITCODE)" }

$iscc = Get-Command ISCC.exe -ErrorAction SilentlyContinue
if (-not $iscc) {
    $candidates = @(
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe"
    )
    $found = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $found) { throw "No se encontró ISCC.exe. Instala Inno Setup 6 (winget install JRSoftware.InnoSetup)." }
    $iscc = $found
} else {
    $iscc = $iscc.Source
}

Write-Host "== Compilando instalador con Inno Setup ==" -ForegroundColor Cyan
& $iscc "$PSScriptRoot\installer.iss"
if ($LASTEXITCODE -ne 0) { throw "ISCC falló (exit $LASTEXITCODE)" }

Write-Host "== Listo: installer\output\ ==" -ForegroundColor Green
Get-ChildItem "$PSScriptRoot\output" -Filter "*.exe" | ForEach-Object { Write-Host $_.FullName }
