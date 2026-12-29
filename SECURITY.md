# Security Policy / 安全策略

## Scope & Threat Model

SingTune is a **100% local, offline desktop application** for Windows x64:
- It makes no outbound network requests and collects no telemetry.
- It processes user-selected local audio files (`MP3`, `WAV`, `FLAC`, `M4A`, `AAC`, `WMA`) through Windows media decoders / NAudio and ONNX Runtime, and reads/writes a local SQLite database (`SingTune.db`).

Areas in scope for security reports include:
- Arbitrary code execution or unsafe file handling when parsing malformed audio files or untrusted `SingTune.db` databases
- Unsafe extraction or path traversal in build/fetch scripts (`build/FetchModels.ps1`, `build/Publish.ps1`)
- Supply-chain or dependency vulnerabilities in locked NuGet packages

## Supported Versions

| Version | Supported |
|---|---|
| `0.1.x` | Yes |

## Reporting a Vulnerability

Please do **not** open a public GitHub Issue for undisclosed security vulnerabilities.

Instead, report vulnerabilities privately via GitHub's **Private Vulnerability Reporting** ("Report a vulnerability" under the repository's **Security** tab):
https://github.com/812441601/SingTune/security/advisories/new

Please include:
- SingTune version and Windows version
- Steps to reproduce or a minimal proof-of-concept file
- Expected vs. actual impact

We will acknowledge receipt and follow up with a remediation plan as soon as possible.
