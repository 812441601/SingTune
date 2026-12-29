[CmdletBinding()]
param([string]$Destination = (Join-Path $PSScriptRoot '..\release'), [string]$CrtDir)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (-not $CrtDir) {
    $vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $vs= & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    $crt=Get-ChildItem -Path (Join-Path $vs 'VC\Redist\MSVC\14.*\x64\Microsoft.VC*.CRT') -Directory |
        Where-Object {Test-Path -LiteralPath (Join-Path $_.FullName 'msvcp140_1.dll')} |
        Sort-Object FullName -Descending | Select-Object -First 1
    $CrtDir=$crt.FullName
}
if(-not $CrtDir){throw 'Supply -CrtDir with the x64 Visual C++ CRT redistribution folder.'}
Push-Location $root
try {
    if(-not (Test-Path -LiteralPath App/SingTune.ico)){ & "$PSScriptRoot\Icon.ps1" }
    $stage=Join-Path $root '.work\publish'
    dotnet publish App/SingTune.csproj -c Release -r win-x64 --self-contained -p:CrtDir="$CrtDir" -p:UiSmoke=false -o "$stage" -v:minimal
    if ($LASTEXITCODE -ne 0) {throw 'Publish failed.'}
    New-Item -ItemType Directory -Force -Path $Destination | Out-Null
    Copy-Item -LiteralPath (Join-Path $stage 'SingTune.exe') -Destination (Join-Path $Destination 'SingTune.exe') -Force
    Get-ChildItem -LiteralPath $Destination -File | Select-Object Name,Length
} finally { Pop-Location }
