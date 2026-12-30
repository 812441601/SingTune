# Changelog / 更新日志

All notable changes to SingTune will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.1] - 2026-12-30

### Changed
- **42.4% smaller portable single-file executable**: reduced `SingTune-v0.1.1-win-x64.exe` from **353.2 MiB (370.4 MB)** down to **203.5 MiB (213.4 MB)** while preserving 100% offline execution, DirectML GPU acceleration, and full scoring parity across 76 benchmark tracks (0 duet detection diffs, 0 peak note diffs across 87 male/female parts, max score delta ≤ ±1, ~55 s faster overall).
- **Compact ONNX weight storage (`build/OptimizeModels.py`)**:
  - `duet.onnx` (252.7 → 108.8 MB): pruned output mask heads ≥ 8,269 Hz (bands 52–61, discarded by downstream 16 kHz resampling) while keeping all 62 input bands and transformer backbone intact, plus group-64 symmetric INT8 weight storage (`DequantizeLinear` + `Reshape`, FP32 scales). Updated `Core/DuetModel.cs` for 384-bin mask output.
  - `vocals.onnx` (63.7 → 31.9 MB), `camp.onnx` (27.0 → 14.1 MB), and `yamnet.onnx` (15.3 → 7.7 MB): multidimensional weights ≥ 4 KB stored in FP16 with entry `Cast` to FP32 (1D parameters/BatchNorm stats kept FP32).
- **Asset & bundle cleanup**: resized `App/Assets/Record.png` (2.03 MB → 196 KB lossless 2× PNG) and replaced `Twilight.png` (1.81 MB) with `Twilight.jpg` (81 KB 4:4:4 JPEG); trimmed unused WPF/BCL satellite cultures via `<SatelliteResourceLanguages>zh-Hans;en</SatelliteResourceLanguages>` and disabled embedded Release PDBs.
- **Streamlined Releases & model fetcher**: GitHub Releases now ship only the single portable EXE (plus GitHub's auto-generated source archives). `build/FetchModels.ps1` extracts and SHA-256 verifies all 6 ONNX models directly from the release EXE (or a local `-ExePath`) without executing it.

## [0.1.0] - 2026-12-29

### Added
- **Initial public preview** of SingTune for Windows x64 (.NET 10 / WPF).
- **100% offline audio analysis pipeline** powered by ONNX Runtime with DirectML GPU acceleration and automatic CPU fallback (`SINGTUNE_CPU=1`, `SINGTUNE_GPU=<index>`):
  - Lead vocal separation (`Kim_Vocal_2` MDX-Net)
  - Fundamental frequency (F0) tracking (`SwiftF0`) with harmonic/octave & instrument verification (`YAMNet`, `CAM++`, `ECAPA`)
  - Male/female alternating and overlapping duet detection with stereo dual-mask separation (`duet.onnx`, CC BY-NC-SA 4.0 non-commercial)
- **Three instant offline voice profiles**: Male preset (`G2–C♯5`), Female preset (`C3–F♯5`), and Custom Vocal Range (`A0–C8` picker with live purple piano preview), with automatic preference persistence in `SingTune.db`.
- **Interactive Pitch Contour & 88-Key Piano View**: independent orange selected key and real-time green playback cursor with ~2 s pre-roll auditioning on original recordings.
- **7-dimension trial difficulty scoring (0–100)**: High Load, High Density, Peak Note, Low & Range, Pitch Motion, Phrase Load, and Diction & Rhythm (syllable rate, fast runs, rhythm contrast, breath margins, passaggio articulation), plus sustained high-register floor and Key Passages audition links.
- **Multi-song comparison**: side-by-side ranked comparison table with horizontal column navigation and paginated overlaid pitch distribution charts (up to 8 songs per page).
- **Bilingual UI (中文 / English)** with one-click header toggle and persistent language preference.
- **Portable SQLite library (`SingTune.db`)** with SHA-256 content deduplication, read-only fallback, and file relocation without storing raw audio.
- **Open-source build & verification tooling**: locked NuGet dependencies, 97 automated self-tests (`selftest`), WPF UI regression harness (`Tests/UiChecks.ps1`), ONNX model fetcher (`build/FetchModels.ps1`), single-file publisher (`build/Publish.ps1`), and GitHub Actions CI.
