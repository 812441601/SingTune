# Changelog / 更新日志

All notable changes to SingTune will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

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
