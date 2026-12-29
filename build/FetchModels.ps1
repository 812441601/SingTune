<#
.SYNOPSIS
    Downloads and verifies the 6 offline ONNX models required to build SingTune from source.
.DESCRIPTION
    Models are hosted on GitHub Releases rather than tracked in Git due to size (~374 MB total).
    The bundled duet separation model (duet.onnx) is licensed under CC BY-NC-SA 4.0 (Non-Commercial Only).
    See docs/models.md and THIRD_PARTY_NOTICES.md for full details.
#>
[CmdletBinding()]
param(
    [string]$Url = 'https://github.com/812441601/SingTune/releases/download/v0.1.0/SingTune-models-v0.1.0.zip',
    [string]$ModelsDir = (Join-Path $PSScriptRoot '..\Models'),
    [switch]$Force
)

$ErrorActionPreference = 'Stop'

$expected = [ordered]@{
    'vocals.onnx' = 'CE74EF3B6A6024CE44211A07BE9CF8BC6D87728CC852A68AB34EB8E58CDE9C8B'
    'swift.onnx'  = '6385E8C2EBC3872E82C9FF5946228DE44CD3BE77A750EA53698B7DBFE94B0A22'
    'yamnet.onnx' = 'D3835FFBBD4A1BB3E777F0CA217B5007907F5171DD5D17C4236B95B2AF8F908E'
    'ec8.onnx'    = '9FFB617AB66F48F1D6FB27E6D93FFF5EEACC746C1604E060E59EBFC0A241FB6B'
    'camp.onnx'   = 'E6AF4D4C444F3DAB01D991BB9B7D5AF98EB979E329F6C8880A19D5553561ED25'
    'duet.onnx'   = '1E1E68844EF01867B923C864DB9298861822B5DBFC14B3ABDD9C9E084FDA64A0'
}

New-Item -ItemType Directory -Force -Path $ModelsDir | Out-Null

function Test-Models {
    $bad = @()
    foreach ($entry in $expected.GetEnumerator()) {
        $path = Join-Path $ModelsDir $entry.Key
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
            $bad += $entry.Key
            continue
        }
        $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash
        if ($actual -ne $entry.Value) {
            $bad += "$($entry.Key) (checksum mismatch)"
        }
    }
    return $bad
}

if (-not $Force) {
    $missing = Test-Models
    if ($missing.Count -eq 0) {
        Write-Host 'All 6 ONNX models are already present and SHA-256 verified.'
        return
    }
    Write-Host "Missing or mismatched models: $($missing -join ', ')"
}

$zipPath = Join-Path ([IO.Path]::GetTempPath()) ("SingTune-models-" + [guid]::NewGuid().ToString('N') + '.zip')
try {
    Write-Host "Downloading ONNX model bundle from $Url ..."
    if (Get-Command curl.exe -ErrorAction SilentlyContinue) {
        & curl.exe -fL --retry 3 --retry-delay 2 --progress-bar "$Url" -o "$zipPath"
        if ($LASTEXITCODE -ne 0) { throw "curl.exe failed with exit code $LASTEXITCODE." }
    } else {
        $ProgressPreference = 'SilentlyContinue'
        Invoke-WebRequest -Uri $Url -OutFile $zipPath -UseBasicParsing
    }

    Write-Host "Extracting models to $ModelsDir ..."
    Expand-Archive -LiteralPath $zipPath -DestinationPath $ModelsDir -Force

    $failed = Test-Models
    if ($failed.Count -gt 0) {
        throw "Model verification failed after extraction: $($failed -join ', ')"
    }
    Write-Host 'Successfully downloaded and SHA-256 verified all 6 ONNX models.'
} finally {
    if (Test-Path -LiteralPath $zipPath) {
        Remove-Item -LiteralPath $zipPath -Force -ErrorAction SilentlyContinue
    }
}
