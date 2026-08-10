# Publica Escáner V&C como un único .exe autocontenido (nada que instalar: el usuario
# final solo copia el archivo y lo ejecuta). Uso: pwsh publish.ps1

$ErrorActionPreference = "Stop"
$repoRoot = $PSScriptRoot

Write-Host "== dotnet publish (Release, win-x64, un solo .exe) ==" -ForegroundColor Cyan
& dotnet publish "$repoRoot\src\EscanerVC.App\EscanerVC.App.csproj" -c Release -p:Platform=x64 -p:PublishProfile=win-x64
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falló (exit $LASTEXITCODE)" }

$publishDir = "$repoRoot\src\EscanerVC.App\bin\Release\net8.0-windows10.0.26100.0\win-x64\publish"
$distDir = "$repoRoot\dist"
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

$destExe = "$distDir\EscanerVC.App.exe"
Copy-Item "$publishDir\EscanerVC.App.exe" $destExe -Force

Write-Host "== Listo ==" -ForegroundColor Green
$size = (Get-Item $destExe).Length / 1MB
Write-Host ("{0} ({1:N0} MB)" -f $destExe, $size)
