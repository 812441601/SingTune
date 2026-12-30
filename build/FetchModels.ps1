<#
.SYNOPSIS
    Downloads (or reads locally) the SingTune release EXE and extracts & verifies all 6 offline ONNX models.
.DESCRIPTION
    To keep both the Git repository and GitHub Releases clean (Release page ships only the portable EXE + source archives),
    this script extracts the 6 embedded ONNX models (~178 MB uncompressed) directly from SingTune-v0.1.1-win-x64.exe
    without executing it, and verifies every model against its expected SHA-256 checksum.
    The bundled duet separation model (duet.onnx) is licensed under CC BY-NC-SA 4.0 (Non-Commercial Only).
    See docs/models.md and THIRD_PARTY_NOTICES.md for full details.
#>
[CmdletBinding()]
param(
    [string]$Url = 'https://github.com/812441601/SingTune/releases/download/v0.1.1/SingTune-v0.1.1-win-x64.exe',
    [string]$ExePath,
    [string]$ModelsDir = (Join-Path $PSScriptRoot '..\Models'),
    [switch]$Force
)

$ErrorActionPreference = 'Stop'

$expected = [ordered]@{
    'vocals.onnx' = 'B6FBA45A8F856722DB0FF481538A12F3C244B03861876DE44964AAD4B06D9D26'
    'swift.onnx'  = '6385E8C2EBC3872E82C9FF5946228DE44CD3BE77A750EA53698B7DBFE94B0A22'
    'yamnet.onnx' = '3B477A7F7E7789EC9CA1F5869C73510809C9F41A46061E7FBFA79BF12AA25DAB'
    'ec8.onnx'    = '9FFB617AB66F48F1D6FB27E6D93FFF5EEACC746C1604E060E59EBFC0A241FB6B'
    'camp.onnx'   = 'FD29261A03949216278E39798F2F362C54EC2FE5F66C5EC0057CDDB706265D55'
    'duet.onnx'   = '418F4F5E6D10BBEFF2882DEF106D8652CEE0F48E5FDA32897BBF760B51A71B7E'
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

$extractorType = @'
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

public static class SingTuneModelExtractor
{
    static readonly byte[] BundleSig = new byte[] {
        0x8b, 0x12, 0x02, 0xb9, 0x6a, 0x61, 0x20, 0x38,
        0x72, 0x7b, 0x93, 0x02, 0x14, 0xd7, 0xa0, 0x32,
        0x13, 0xf5, 0xb9, 0xe6, 0xef, 0xae, 0x33, 0x18,
        0xee, 0x3b, 0x2d, 0xce, 0x24, 0xb3, 0x6a, 0xae
    };

    static int Read7BitInt(BinaryReader br)
    {
        int res = 0, shift = 0;
        while (true)
        {
            byte b = br.ReadByte();
            res |= (b & 0x7F) << shift;
            if ((b & 0x80) == 0) return res;
            shift += 7;
        }
    }

    static long FindBundleSignature(FileStream fs)
    {
        // Bundle signature lives inside the apphost/singlefilehost binary near the front (~8-12 MB)
        long limit = Math.Min(fs.Length, 32L * 1024 * 1024);
        byte[] buf = new byte[1024 * 1024];
        long pos = 0;
        int overlap = BundleSig.Length - 1;
        while (pos < limit)
        {
            fs.Position = pos;
            int read = fs.Read(buf, 0, (int)Math.Min(buf.Length, limit - pos));
            if (read < BundleSig.Length) break;
            for (int i = 0; i <= read - BundleSig.Length; i++)
            {
                if (buf[i] != BundleSig[0]) continue;
                bool ok = true;
                for (int j = 1; j < BundleSig.Length; j++)
                    if (buf[i + j] != BundleSig[j]) { ok = false; break; }
                if (ok) return pos + i;
            }
            if (read < buf.Length) break;
            pos += read - overlap;
        }
        throw new InvalidDataException("Not a valid .NET single-file bundle.");
    }

    static byte[] ExtractCoreDll(string exePath)
    {
        using (var fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var br = new BinaryReader(fs, Encoding.UTF8, true))
        {
            long sigPos = FindBundleSignature(fs);
            fs.Position = sigPos - 8;
            long headerOffset = br.ReadInt64();
            fs.Position = headerOffset;
            uint major = br.ReadUInt32();
            br.ReadUInt32(); // minor
            int count = br.ReadInt32();
            int idLen = Read7BitInt(br);
            br.ReadBytes(idLen);
            if (major >= 2) br.ReadBytes(40);

            for (int i = 0; i < count; i++)
            {
                long off = br.ReadInt64();
                long sz = br.ReadInt64();
                long csz = major >= 6 ? br.ReadInt64() : 0;
                br.ReadByte(); // type
                int nameLen = Read7BitInt(br);
                string name = Encoding.UTF8.GetString(br.ReadBytes(nameLen));
                if (string.Equals(name, "SingTune.Core.dll", StringComparison.OrdinalIgnoreCase))
                {
                    fs.Position = off;
                    byte[] raw = br.ReadBytes((int)(csz > 0 ? csz : sz));
                    if (csz <= 0) return raw;
                    byte[] dst = new byte[sz];
                    using (var ms = new MemoryStream(raw))
                    using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
                    {
                        int got = 0;
                        while (got < dst.Length)
                        {
                            int n = ds.Read(dst, got, dst.Length - got);
                            if (n <= 0) break;
                            got += n;
                        }
                        if (got != dst.Length) throw new InvalidDataException("Truncated SingTune.Core.dll stream.");
                    }
                    return dst;
                }
            }
        }
        throw new InvalidDataException("SingTune.Core.dll not found in bundle.");
    }

    static int RvaToOffset(byte[] pe, int secTableOff, int numSec, uint rva)
    {
        for (int i = 0; i < numSec; i++)
        {
            int o = secTableOff + i * 40;
            uint vSize = BitConverter.ToUInt32(pe, o + 8);
            uint vAddr = BitConverter.ToUInt32(pe, o + 12);
            uint rawSize = BitConverter.ToUInt32(pe, o + 16);
            uint rawPtr = BitConverter.ToUInt32(pe, o + 20);
            uint span = Math.Max(vSize, rawSize);
            if (rva >= vAddr && rva < vAddr + span)
                return (int)(rawPtr + (rva - vAddr));
        }
        throw new InvalidDataException("Failed to map RVA 0x" + rva.ToString("X"));
    }

    public static int ExtractModels(string exePath, string modelsDir, Dictionary<string, string> hashToFile)
    {
        byte[] dll = ExtractCoreDll(exePath);
        int peOff = BitConverter.ToInt32(dll, 0x3C);
        if (dll[peOff] != 'P' || dll[peOff + 1] != 'E') throw new InvalidDataException("Invalid PE header.");
        int numSec = BitConverter.ToUInt16(dll, peOff + 6);
        int optSize = BitConverter.ToUInt16(dll, peOff + 20);
        int optOff = peOff + 24;
        ushort magic = BitConverter.ToUInt16(dll, optOff);
        int dataDirOff = optOff + (magic == 0x20B ? 112 : 96);
        int secTableOff = optOff + optSize;

        uint clrRva = BitConverter.ToUInt32(dll, dataDirOff + 14 * 8);
        int clrOff = RvaToOffset(dll, secTableOff, numSec, clrRva);
        uint resRva = BitConverter.ToUInt32(dll, clrOff + 24);
        uint resSize = BitConverter.ToUInt32(dll, clrOff + 28);
        int resStart = RvaToOffset(dll, secTableOff, numSec, resRva);
        int resEnd = resStart + (int)resSize;

        int extracted = 0;
        using (var sha = SHA256.Create())
        {
            int pos = resStart;
            while (pos + 4 <= resEnd)
            {
                int len = BitConverter.ToInt32(dll, pos);
                pos += 4;
                if (len < 0 || pos + len > resEnd) break;
                string hash = BitConverter.ToString(sha.ComputeHash(dll, pos, len)).Replace("-", "");
                string fileName;
                if (hashToFile.TryGetValue(hash, out fileName))
                {
                    string target = Path.Combine(modelsDir, fileName);
                    using (var outFs = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None))
                        outFs.Write(dll, pos, len);
                    extracted++;
                }
                pos += len;
                pos = resStart + (((pos - resStart) + 3) & ~3);
            }
        }
        return extracted;
    }
}
'@

if (-not ('SingTuneModelExtractor' -as [type])) {
    Add-Type -TypeDefinition $extractorType -Language CSharp
}

$hashToFile = [System.Collections.Generic.Dictionary[string, string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($entry in $expected.GetEnumerator()) {
    $hashToFile[$entry.Value] = $entry.Key
}

$tempExe = $null
try {
    $sourceExe = $ExePath
    if (-not $sourceExe) {
        $tempExe = Join-Path ([IO.Path]::GetTempPath()) ("SingTune-release-" + [guid]::NewGuid().ToString('N') + '.exe')
        Write-Host "Downloading SingTune release binary from $Url ..."
        if (Get-Command curl.exe -ErrorAction SilentlyContinue) {
            & curl.exe -fL --retry 3 --retry-delay 2 --progress-bar "$Url" -o "$tempExe"
            if ($LASTEXITCODE -ne 0) { throw "curl.exe failed with exit code $LASTEXITCODE." }
        } else {
            $ProgressPreference = 'SilentlyContinue'
            Invoke-WebRequest -Uri $Url -OutFile $tempExe -UseBasicParsing
        }
        $sourceExe = $tempExe
    } else {
        $sourceExe = (Resolve-Path -LiteralPath $sourceExe).Path
        Write-Host "Extracting ONNX models from local binary $sourceExe ..."
    }

    Write-Host "Extracting and verifying 6 ONNX models into $ModelsDir ..."
    $count = [SingTuneModelExtractor]::ExtractModels($sourceExe, (Resolve-Path -LiteralPath $ModelsDir).Path, $hashToFile)
    if ($count -ne $expected.Count) {
        throw "Extracted $count of $($expected.Count) expected models."
    }

    $failed = Test-Models
    if ($failed.Count -gt 0) {
        throw "Model verification failed after extraction: $($failed -join ', ')"
    }
    Write-Host 'Successfully extracted and SHA-256 verified all 6 ONNX models.'
} finally {
    if ($tempExe -and (Test-Path -LiteralPath $tempExe)) {
        Remove-Item -LiteralPath $tempExe -Force -ErrorAction SilentlyContinue
    }
}
