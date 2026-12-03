# Compila SomeMail y genera un paquete MSIX firmado en packaging\out.
# Uso (desde Windows Terminal, no desde Claude):
#   powershell -ExecutionPolicy Bypass -File packaging\Build-Msix.ps1 [-Version 1.0.0.0] [-NoSign]
param(
    [string]$Version = '1.0.0.0',
    [switch]$NoSign
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$outDir = Join-Path $PSScriptRoot 'out'
$layoutDir = Join-Path $outDir 'layout'
$publisher = 'CN=SomeMail Local'
$packagePath = Join-Path $outDir "SomeMail_${Version}_x64.msix"

$sdkBin = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64" -Directory |
    Where-Object { Test-Path (Join-Path $_.FullName 'makeappx.exe') } |
    Sort-Object { [version]$_.Parent.Name } -Descending |
    Select-Object -First 1
if (-not $sdkBin) { throw 'No se encuentra el Windows SDK (makeappx.exe). Instálalo con el instalador de Visual Studio.' }
$makeAppx = Join-Path $sdkBin.FullName 'makeappx.exe'
$makePri = Join-Path $sdkBin.FullName 'makepri.exe'
$signTool = Join-Path $sdkBin.FullName 'signtool.exe'

function Invoke-Tool([string]$tool, [string[]]$arguments) {
    & $tool @arguments
    if ($LASTEXITCODE -ne 0) { throw "$([IO.Path]::GetFileName($tool)) falló con código $LASTEXITCODE" }
}

Write-Host '1/5 Limpiando salida anterior' -ForegroundColor Cyan
if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }
New-Item -ItemType Directory $layoutDir | Out-Null

Write-Host '2/5 Publicando la app (self-contained: no necesita .NET instalado)' -ForegroundColor Cyan
$fileVersion = ([version]$Version).ToString(3)
Invoke-Tool 'dotnet' @('publish', (Join-Path $root 'SomeMail.csproj'), '-c', 'Release', '-r', 'win-x64',
    '--self-contained', 'true', "-p:Version=$fileVersion", '-o', $layoutDir, '-nologo')

Write-Host '3/5 Copiando manifiesto e imágenes' -ForegroundColor Cyan
Copy-Item (Join-Path $PSScriptRoot 'Images') (Join-Path $layoutDir 'Images') -Recurse
[xml]$manifest = Get-Content (Join-Path $PSScriptRoot 'AppxManifest.xml') -Raw
$manifest.Package.Identity.Version = $Version
$manifest.Package.Identity.Publisher = $publisher
$manifest.Save((Join-Path $layoutDir 'AppxManifest.xml'))

Write-Host '4/5 Generando resources.pri y empaquetando' -ForegroundColor Cyan
# resources.pri permite a Windows elegir la imagen adecuada (scale-200, targetsize-32, unplated...)
$priConfig = Join-Path $outDir 'priconfig.xml'
Invoke-Tool $makePri @('createconfig', '/cf', $priConfig, '/dq', 'es-ES', '/pv', '10.0.0', '/o')
Invoke-Tool $makePri @('new', '/pr', $layoutDir, '/cf', $priConfig, '/mn', (Join-Path $layoutDir 'AppxManifest.xml'),
    '/of', (Join-Path $layoutDir 'resources.pri'), '/o')
Invoke-Tool $makeAppx @('pack', '/d', $layoutDir, '/p', $packagePath, '/o')

if ($NoSign) {
    Write-Host "Paquete sin firmar: $packagePath" -ForegroundColor Yellow
    return
}

Write-Host '5/5 Firmando con el certificado local' -ForegroundColor Cyan
$cert = Get-ChildItem Cert:\CurrentUser\My |
    Where-Object { $_.Subject -eq $publisher -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) } |
    Sort-Object NotAfter -Descending |
    Select-Object -First 1
if (-not $cert) {
    Write-Host '   Creando certificado autofirmado (solo la primera vez)'
    $cert = New-SelfSignedCertificate -Type Custom -Subject $publisher -FriendlyName 'SomeMail (firma local)' `
        -KeyUsage DigitalSignature -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears(5) `
        -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
}
Invoke-Tool $signTool @('sign', '/fd', 'SHA256', '/sha1', $cert.Thumbprint, '/s', 'My', $packagePath)

$cerPath = Join-Path $outDir 'SomeMail.cer'
Export-Certificate -Cert $cert -FilePath $cerPath | Out-Null

Write-Host ''
Write-Host "Paquete listo: $packagePath" -ForegroundColor Green
Write-Host "Certificado público: $cerPath"
Write-Host 'Si es la primera vez, confía en el certificado (PowerShell como administrador):'
Write-Host "   Import-Certificate -FilePath '$cerPath' -CertStoreLocation Cert:\LocalMachine\TrustedPeople"
Write-Host 'Después instala el paquete con doble clic o con:'
Write-Host "   Add-AppxPackage '$packagePath'"
