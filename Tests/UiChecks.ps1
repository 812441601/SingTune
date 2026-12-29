[CmdletBinding()]
param([string]$Library, [switch]$Batch, [switch]$Playback)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
if($Library){$Library=(Resolve-Path -LiteralPath $Library).Path}
if(($Batch -or $Playback) -and !$Library){throw 'Provide a test database with -Library.'}
$dir=Join-Path $root ('.work\ui-'+[guid]::NewGuid().ToString('N'))
$out=Join-Path $dir 'bin'
$shots=Join-Path $dir 'shots'
$oldShots=$env:SINGTUNE_SHOTS
$oldBatch=$env:SINGTUNE_TEST_BATCH
$oldPlay=$env:SINGTUNE_TEST_PLAY
Push-Location $root
try{
    dotnet build App/SingTune.csproj -p:UiSmoke=true -c Release -o "$out" -v:q
    if($LASTEXITCODE -ne 0){throw 'UI test build failed.'}
    if($Library){Copy-Item -LiteralPath $Library -Destination (Join-Path $out 'SingTune.db')}
    $env:SINGTUNE_SHOTS=$shots
    $env:SINGTUNE_TEST_BATCH=[string][int]$Batch.IsPresent
    $env:SINGTUNE_TEST_PLAY=[string][int]$Playback.IsPresent
    $pr=Start-Process -FilePath (Join-Path $out 'SingTune.exe') -PassThru -WindowStyle Hidden
    if(!$pr.WaitForExit(180000)){throw "UI check timeout, PID $($pr.Id)"}
    $result=Get-Content -LiteralPath (Join-Path $shots 'result.txt') -Raw -Encoding UTF8
    if($result -ne 'PASS'){throw $result}
    "PASS  $shots"
}finally{
    $env:SINGTUNE_SHOTS=$oldShots
    $env:SINGTUNE_TEST_BATCH=$oldBatch
    $env:SINGTUNE_TEST_PLAY=$oldPlay
    Pop-Location
}
