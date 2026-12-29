# Contributing to SingTune / 参与贡献

Thank you for your interest in contributing to **SingTune**! / 感谢关注并参与 **SingTune** 的开源建设！

## Code & License Expectations

- SingTune's original source code is licensed under **Apache License 2.0** (see [LICENSE](LICENSE) and [NOTICE](NOTICE)). By submitting a pull request, you agree that your contributions are licensed under Apache-2.0.
- Do **not** commit copyrighted audio files, personal `SingTune.db` libraries, local path manifests, or large binary `.onnx` weights into Git.

## Local Development Setup

### Prerequisites
- Windows 10 / 11 x64
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (see `global.json`)
- PowerShell 7 (`pwsh`) or Windows PowerShell 5.1
- Optional (only for single-file publishing): Visual Studio / Build Tools with x64 MSVC C++ CRT

### Fetch Models & Build
ONNX model weights (~374 MB total) are distributed via GitHub Releases rather than tracked in Git. Fetch and verify them once after cloning:

```powershell
& .\build\FetchModels.ps1
dotnet restore SingTune.slnx --locked-mode
dotnet build SingTune.slnx -c Release --no-restore
dotnet run --project Tests -c Release --no-build -- selftest
```

To run the app locally during development:
```powershell
dotnet run --project App -c Release --no-build
```

## Architecture & Conventions

- **Solution layout**: Projects are flattened at the solution root. Add any new project with `dotnet sln SingTune.slnx add <path> --in-root`.
- **Core vs. App separation**:
  - `Core/`: Audio decoding & separation (`AudioEngine.cs`), voice turn detection (`VoiceMap.cs`), duet separation (`DuetModel.cs`), pitch verification (`PitchGuard.cs`), diction/rhythm (`DictionMeter.cs`), scoring (`Analysis.cs`, `VocalProfile.cs`), and SQLite library (`Library.cs`).
  - `App/`: WPF styling (`App.xaml`), shell (`MainWindow.xaml`), single-song summary/report (`SongSummary.cs`, `ReportView.cs`), comparison (`ComparisonView.cs`), 88-key keyboard (`PianoKeyboard.cs`), playback (`Playback.cs`), voice mode switching (`VoiceModes.cs`), and bilingual strings (`Localization.cs`).
- **Offline mode switching invariant**: Switching between Male, Female, and Custom profiles must strictly recompute from cached `Report` features via `Report.For(...)` and must never read audio files or invoke ONNX inference. Always persist the original unmodified canonical report to `SingTune.db`.
- **Report schema revision**: If your change alters scoring semantics, contour encoding, or cached feature layout, increment `Report.Revision` in `Core/Analysis.cs` and update affected tests.
- **Localization**: Keep all user-facing strings localized in both Chinese and English inside `App/Localization.cs` (`UiSmoke.cs` verifies no untranslated CJK text leaks into English mode).

## Verification Before Opening a PR

1. Run `dotnet restore SingTune.slnx --locked-mode` and `dotnet build SingTune.slnx -c Release --no-restore` with zero warnings.
2. Run `dotnet run --project Tests -c Release --no-build -- selftest` — all tests must pass.
3. For UI or localization changes, run empty-library checks (`& .\Tests\UiChecks.ps1`) and, if you have a Revision-8 local test database, `& .\Tests\UiChecks.ps1 -Library <path> -Playback`.
4. Clean up `.work/` and verify `git status` contains no `.db`, `.onnx`, or audio files.
