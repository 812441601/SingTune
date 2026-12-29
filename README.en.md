<div align="center">

# SingTune `v0.1`

**Offline Original-Key Cover Difficulty Analyzer for Windows x64**

[![Platform](https://img.shields.io/badge/Platform-Windows%20x64-0078D6?style=flat-square&logo=windows)](https://github.com/812441601/SingTune/releases/latest)
[![Runtime](https://img.shields.io/badge/.NET-10%20WPF-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![Inference](https://img.shields.io/badge/ONNX%20Runtime-DirectML%20%2F%20CPU-16A57D?style=flat-square)](https://onnxruntime.ai/)
[![License](https://img.shields.io/badge/Code%20License-Apache--2.0-blue?style=flat-square)](LICENSE)
[![CI](https://github.com/812441601/SingTune/actions/workflows/ci.yml/badge.svg)](https://github.com/812441601/SingTune/actions/workflows/ci.yml)
[![Release](https://img.shields.io/badge/Release-v0.1.0-orange?style=flat-square)](https://github.com/812441601/SingTune/releases/tag/v0.1.0)

[简体中文](README.md) · **English** · [Download v0.1.0](https://github.com/812441601/SingTune/releases/tag/v0.1.0) · [Models & Licensing](docs/models.md) · [HD Demo Video (MP4)](https://github.com/812441601/SingTune/releases/download/v0.1.0/SingTune-v0.1.0-demo.mp4)

</div>

> [!IMPORTANT]
> **Licensing Notice**: SingTune's original source code is open-sourced under the **[Apache License 2.0](LICENSE)** (see [NOTICE](NOTICE)). The adapted [Sucial male/female duet separation model](https://huggingface.co/Sucial/Chorus_Male_Female_BS_Roformer) bundled inside prebuilt releases and the companion model archive is licensed under **CC BY-NC-SA 4.0** and is strictly **for non-commercial use only**. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) and [docs/models.md](docs/models.md) for full details.

---

## Overview

**SingTune** is a **100% local, offline Windows desktop application** for singers, vocal learners, and cover artists. Drop a single audio track or an entire music folder into the window to run local **vocal separation, male/female duet detection & stereo separation, fundamental-frequency (F0) tracking, diction/rhythm estimation, and 7-dimension cover difficulty scoring**—visualized with an interactive pitch contour and a full 88-key piano keyboard.

- **Original key & register preserved**: Songs are never transposed; all pitches, curves, and piano keys match the original recording.
- **Analyze once, rescore instantly**: Switch between **Male**, **Female**, and **Custom Vocal Range** in the top bar without re-reading audio or running neural inference. Library scores, reports, and multi-song rankings update within milliseconds.
- **Completely offline & portable**: No internet connection, no account, and no cloud upload. Raw audio and separated vocal stems are never stored in the database.

### Interactive Walkthrough

> Showcase: Drag-and-drop import → Single-song report & live 88-key piano playback cursor → Pitch distribution & 7-dimension breakdown → Instant Male / Female / Custom range switching → Multi-song comparison table & overlaid pitch chart → One-click Chinese / English UI toggle.
> For a higher-resolution, pausable video, download [`SingTune-v0.1.0-demo.mp4`](https://github.com/812441601/SingTune/releases/download/v0.1.0/SingTune-v0.1.0-demo.mp4) from the v0.1.0 Release.

![SingTune v0.1 Demo](docs/demo.gif)

---

## Key Features

| Area | Capabilities |
|---|---|
| **Offline ONNX Inference** | Bundles 6 ONNX models (vocal separation, F0 pitch tracking, audio event classification, speaker timbre embeddings, vocal role aid, stereo duet separation). Uses **DirectML** GPU acceleration (NVIDIA / AMD / Intel) by default and falls back seamlessly to CPU. |
| **Voice Profiles & Custom Range** | Instant switching among **Male**, **Female**, and **Custom** vocal range (pick your lowest and highest reliable notes with live purple keyboard preview). UI language and active voice profile persist in `SingTune.db`. |
| **Duet Detection & Separation** | Detects alternating and overlapping male/female duets, separates stereo overlaps with a dual-mask model, scores each part independently, and lets you inspect excluded/re-estimated clips in **Parts & Review**. |
| **Pitch Contour + 88-Key Piano** | 16 ms pitch contour highlighting high notes and doubtful detections, paired with an 88-key piano (`A0`–`C8`). Displays the fixed selected note (orange diamond) and real-time playback note (green key) independently, with ~2 s pre-roll auditioning on click. |
| **7-Dimension Trial Scoring** | Scores High Load, High Density, Peak Note, Low & Range, Pitch Motion, Phrase Load, and Diction & Rhythm (syllable rate, fast runs, rhythm contrast, breath margins, passaggio articulation), plus top 3 **Key Passages** for one-click auditioning. |
| **Multi-Song Comparison** | Check 2+ songs to rank and compare 18 metrics side by side with horizontal column navigation, plus paginated overlaid pitch distribution charts (up to 8 songs per page on a shared scale). |
| **Bilingual UI & Portable Library** | One-click `中 / EN` language switch in the header. Compact SQLite database (`SingTune.db`) sits beside `SingTune.exe` for effortless portability across machines. |

---

## Screenshots

### 1. Start Screen & Drag-and-Drop Import
Drop individual songs or nested folders directly onto the window, or use **Add Songs** / **Import Folder**. Supports `MP3`, `WAV`, `FLAC`, `M4A`, `AAC`, and `WMA` (mono or stereo).

![Start Screen](docs/en/start.png)

### 2. Single-Song Report (Overview, Pitch Contour & 88-Key Piano)
Example on the male/female duet *Elope to the Moon (私奔到月球)* in Male mode: overall difficulty ring (`60 · Hard`), peak note `B4`, vocal range `F3 – B4` (18 semitones), high-note share `35.5%`, longest continuous high run `3.8 s`, and the interactive contour + 88-key piano below.

![Single-Song Report Overview](docs/en/overview.png)

### 3. Instant Voice Profile Switching & Custom Vocal Range
Switch the same duet to **Female** mode to instantaneously inspect the female vocal part (`14 · Very Easy`, range `G3 – A4`) with updated library rankings—zero re-analysis required. Click **Custom** to set your own reliable lowest and highest notes with a live purple piano preview.

![Female Mode Duet Report](docs/en/modes.png)

![Custom Vocal Range Editor](docs/en/range.png)

### 4. Pitch Distribution, 7-Dimension Breakdown & Diction / Rhythm
Scroll down for the sung-duration **Pitch Distribution** chart (hover any note for cumulative duration, share, and count), clickable **Difficulty Breakdown** bars, the **Diction & Rhythm** panel (e.g., *Listen to Mom / 听妈妈的话*: `6.0 syl/s` peak 3 s rate, `9.8 s` fast run, `90%` 4 s windows without pause), and **Key Passages** audition buttons.

![Pitch Distribution, Breakdown, Diction & Key Passages](docs/en/detail.png)

### 5. Interactive 88-Key Piano & Pitch Contour Close-Up
Click anywhere on the contour (or Peak Note / Vocal Range) to pin the selected key with an **orange diamond**, while the **green key & vertical cursor** track live audio playback from ~2 s prior.

![Pitch Contour and 88-Key Piano](docs/en/piano.png)

### 6. Multi-Song Side-by-Side Comparison
Select 2 or more songs and click **Compare Selected** to inspect ranked difficulty scores, vocal parts, ranges, cumulative high-note thresholds, leaps, phrases, and diction metrics across your repertoire.

![Multi-Song Metric Comparison](docs/en/comparison-table.png)

---

## User Guide

### Quick Start (Portable App)

1. Download `SingTune-v0.1.0-win-x64.exe` from [GitHub Releases](https://github.com/812441601/SingTune/releases/latest) (or follow [Building from Source](#building-from-source)) and place it in any **writable folder**.
2. Launch `SingTune.exe`. The single-file binary includes the .NET runtime and neural models; on first launch it extracts native components to a system temporary folder with no network access required.
   - **Playback requirements**: Windows media decoders for your audio formats and an active audio output device.
3. **Import Audio**:
   - Drag and drop files or folders into the window, or click **Add Songs** (`Ctrl+O`) / **Import Folder**.
   - Files named **`Artist - Title.ext`** (separated by ` - `) are automatically split into Artist and Title; otherwise Artist defaults to `Local Audio`.
   - Batch imports save each track as soon as it finishes; canceling keeps all completed records. Re-importing an identical file (matched by SHA-256 content hash) reuses the existing report and updates its path.
   - Click **Details** on the bottom queue bar if any files fail to decode.

### Exploring Reports & Auditioning

- **Search & Sort**: Press `Ctrl+F` to filter by title or artist. Sort by 7 modes: Recently Added, Hardest First, Easiest First, Highest Peak, Most High Notes, By Title, or By Artist.
- **Library Management**: Right-click any song to **View report**, **Relocate audio file** (relink a moved file with the same content hash), **Re-analyze**, or **Remove** (**never deletes your original audio file**). Use the `⋯` menu for bulk actions.
- **Auditioning**: Click **Play Original** to play from the start, or click **Peak Note**, **Vocal Range**, **High Share**, **Longest High Run**, any point on the **Pitch Contour**, breakdown bars, diction buttons, **Key Passages**, **Doubtful** spots, or **Parts & Review** clips. Auditioning pre-rolls by ~2 seconds and continues to the end of the track unless paused or stopped.

### Switching Voice Profiles

- First launch defaults to **Male**; subsequent launches remember your UI language and voice profile (stored in `SingTune.db`).
- **Female** rescores the entire library against the female preset thresholds.
- **Custom** opens the range editor where you pick your reliable lowest and highest notes on the 88-key range, previewing the span in purple. Clicking **Save & Apply** estimates your comfort zone and passaggio proportionally without transposing any song. Notes beyond your selected endpoints still count toward difficulty.
- **Duet part inheritance**: Solos always analyze the lead vocal. For detected male/female duets, Male and Female modes score their respective parts; Custom mode inherits whichever part was most recently active (Male by default) and remembers it across restarts. To evaluate the female duet part with your custom range, select **Female** first, then click **Custom**.

### Reading the 88-Key Piano View

Below the Pitch Contour sits a full **88-key piano** (`A0` = Key 1 through `C8` = Key 88; Middle C `C4` = Key 40) with subtle note labels on every key:

- **Light-blue range bar**: Connects the lead vocal's lowest and highest reliable notes. Check **Pitch Distribution** to see which intermediate notes are actually sung.
- **Orange diamond (Selected)**: Locks onto the key you clicked on the contour, Peak Note, or Vocal Range.
- **Green key & dot (Playing)**: Tracks the current sung pitch during playback. When the selected and playing notes coincide, both markers appear on the same key.
- **Independent tracking**: During instrumentals, breaths, or doubtful detections, the green key turns off while the range bar and orange selection stay visible. Seeking does not overwrite the selected key; pausing preserves both indicators; stopping keeps the selected key.

### Keyboard Shortcuts

| Shortcut / Action | Description |
|---|---|
| `Ctrl + O` | Open file dialog to add songs |
| `Ctrl + F` | Focus and select the library search box |
| `Space` | Play / Pause auditioning (outside search input and comparison view) |
| `Esc` | Close active modal → exit comparison view → stop playback |
| Right-click song row | View report / Relocate audio file / Re-analyze / Remove record |
| Drag & drop files/folders | Enqueue audio files for local analysis |

---

## Portability, Privacy & Hardware Acceleration

- **Local-First Privacy**: All decoding and ONNX inference run locally with zero network calls or telemetry. `SingTune.db` stores file paths, content SHA-256 hashes, notes, 16 ms pitch contours, per-voice features, syllable timestamps, and statistics—never raw audio or separated stems.
- **Portability**: Copy `SingTune.exe` alone to a writable folder to start a fresh library, or close the app normally and copy **`SingTune.exe` + `SingTune.db`** together to migrate your library. **Do not distribute your personal `SingTune.db` publicly**, as it contains local file paths.
- **Read-Only & Offline Inspection**: Opening a read-only database enters Temporary mode (all charts, mode switches, and comparisons work; new results apply to the current session only). Moving to another PC preserves all visual reports; if audio files moved, right-click to relocate them.
- **DirectML GPU & CPU Fallback**:
  - Attempts DirectML GPU acceleration (adapter `0`) by default and falls back to CPU automatically on error.
  - To force CPU execution (e.g., on incompatible GPU drivers), launch from PowerShell with:
    ```powershell
    $env:SINGTUNE_CPU = '1'
    .\SingTune.exe
    ```
  - On multi-GPU systems, select a specific DirectML adapter via `$env:SINGTUNE_GPU = '1'` (or another index).
  - Analysis buffers single-track audio in memory; import individual songs rather than multi-hour concert recordings.

---

## Scoring Methodology & Limitations

The **0 – 100** score is an **experimental trial reference** for full original-key covers (reasonable falsetto allowed). Higher scores indicate heavier vocal demand. Differences of a few points are minor—always combine the breakdown metrics with audio auditioning.

### 7 Scoring Dimensions (100 Points Total)

| Dimension | Max | What It Measures |
|---|---:|---|
| **High Load** | 26 | Nonlinear vocal load starting near the passaggio, weighted by chest/belt strength and soft-mix control. |
| **High Density** | 18 | Densest 15-second high-note window relative to the song + longest continuous high run. |
| **Peak Note** | 10 | Reliable vocal peak (weighted by upper-register closure strength) + 99th-percentile pitch. |
| **Low & Range** | 12 | Range breadth (7 pts: full semitone span, central 98%, central 90%) + low-register depth (5 pts: lowest note & 1st percentile). |
| **Pitch Motion** | 12 | Register-weighted pitch changes per second and melodic leaps (≥ 7 semitones/min), emphasizing passaggio crossings. |
| **Phrase Load** | 10 | Phrases split at 0.25 s catch-breath pauses, weighted by pitch effort, plus uninterrupted breath chains lacking a 0.65 s recovery pause. |
| **Diction & Rhythm** | 12 | Peak 3 s syllable rate (3.6) + sustained fast run (2.4) + interval contrast & syncopation (1.8) + 4 s no-pause breath margin (1.2) + continuous passaggio/high articulation (3.0). |

> **Sustained High-Register Floor**: A narrow melody sung almost continuously in the extreme upper register triggers a minimum floor score derived from sustained vocal load (`max(componentSum, floor)`—never double-counted).

### Voice Profile Reference Anchors

| Profile | Reference Endpoints | Cumulative High-Note Thresholds | Duet Part Scored |
|---|---|---|---|
| **Male** | `G2 – C♯5` | `F4+` / `G4+` / `A4+` | Male part |
| **Female** | `C3 – F♯5` | `A♯4+` / `C5+` / `D5+` | Female part |
| **Custom** | User lowest – highest | Interpolated proportionally across chosen span | Most recently active part (defaults to Male) |

- High-note bands are **cumulative** (each includes that note and everything above it) relative to effective sung duration—do not sum bands together.
- **Difficulty Tiers**: `0–19` Very Easy · `20–39` Easy · `40–59` Moderate · `60–79` Hard · `80–100` Very Hard · insufficient lead vocal data remains `Unrated`.

### Known Limitations

- The Female preset and Custom range estimator have not been calibrated via large-scale human singing trials.
- Stereo duet separation handles simultaneous male/female overlap best; mono recordings and dense unison/chorus overlaps may be partially missed or marked unassignable.
- Live crowds, backing choirs, prominent melodic instruments, brief falsetto spikes, and octave harmonics can introduce errors—audition any track flagged **Check**.
- Syllable counts are acoustic estimates; legato slurs may undercount while melismas/runs may overcount.
- SingTune does **not** judge tone imitation, enunciation clarity, musical emotion, chest/head aesthetics, or whether an individual singer can personally nail a song.

---

## Building from Source

### Prerequisites

- **OS**: Windows 10 / 11 x64
- **SDK**: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`global.json` pins `10.0.404` with `rollForward: latestFeature`)
- **Shell**: PowerShell 7 (`pwsh`) or Windows PowerShell 5.1
- **Single-file publishing only**: Visual Studio or Build Tools for Visual Studio with the **x64 MSVC C++ Redistributable CRT** (`Microsoft.VisualStudio.Component.VC.Tools.x86.x64`), or specify `-CrtDir` manually.

### Repository Layout

```text
SingTune/
├── SingTune.slnx            # .NET solution file (projects flattened at root)
├── Directory.Build.props    # Shared TargetFramework (net10.0-windows / win-x64) & Version (0.1.0)
├── App/                     # WPF desktop UI (MainWindow, 88-key piano, charts, comparison, playback, localization)
│   ├── Assets/              # Embedded WPF image resources
│   └── Notices/             # Third-party runtime & NuGet license texts
├── Core/                    # Audio decoding, vocal/duet separation, F0 guard, diction meter, scoring, SQLite library
├── Models/                  # 6 offline ONNX models & upstream license texts
├── Tests/                   # Self-tests (selftest), multi-mode verification, and WPF UI smoke checks
├── build/                   # Single-file publish scripts (Publish.ps1 / Publish.cmd), icon & ONNX export script
└── docs/                    # Documentation, model manifest, bilingual screenshots & demo media
```

### Restore, Build, Test & Run

To keep the Git repository lightweight, the 6 ONNX weights (~374 MB total) are hosted on GitHub Releases. Run from the repository root in PowerShell:

```powershell
# 1. Download and SHA-256 verify all 6 offline ONNX models into Models/
& .\build\FetchModels.ps1

# 2. Restore locked NuGet packages
dotnet restore SingTune.slnx --locked-mode

# 3. Build the solution in Release configuration
dotnet build SingTune.slnx -c Release --no-restore

# 4. Run all 97 core, scoring, localization, and library self-tests
dotnet run --project Tests -c Release --no-build -- selftest

# 5. Run the desktop app in development mode (uses its own output folder & DB)
dotnet run --project App -c Release --no-build
```

### Publish Portable Single-File Executable

```powershell
# Auto-detect Visual Studio x64 VC++ CRT and publish to release/SingTune.exe
& .\build\Publish.ps1

# Or pass a custom CRT folder and output destination
& .\build\Publish.ps1 -CrtDir "C:\Path\To\Microsoft.VC143.CRT" -Destination ".\dist"
```

You can also run `.\build\Publish.cmd`. The publish script replaces only `SingTune.exe` in the target folder and preserves any existing `SingTune.db`.

### UI Regression Checks

```powershell
# Empty-library UI check (bilingual toggle, drop overlay, compact window, custom range validation)
& .\Tests\UiChecks.ps1

# Full UI & silent-playback regression against a Revision-8 test database (outputs to .work/ui-*/shots)
& .\Tests\UiChecks.ps1 -Library "path\to\test-SingTune.db" -Playback
```

---

## Bundled Models & Licensing

Verify model checksums at any time from the repository root with `Get-FileHash -Algorithm SHA256 Models/*.onnx`. Full SHA-256 hashes, conversion details, and license texts are documented in [docs/models.md](docs/models.md) and accessible inside the app via **Scoring → Third-Party Licenses**.

| Model File | Role | Size | Upstream Source | License |
|---|---|---:|---|---|
| `vocals.onnx` | Lead vocal separation | 63.7 MB | [Kim_Vocal_2 (MDX-Net)](https://github.com/TRvlvr/model_repo/releases/download/all_public_uvr_models/Kim_Vocal_2.onnx) | Free use granted by author / UVR MIT |
| `swift.onnx` | Vocal pitch (F0) tracking | 132 KB | [SwiftF0 0.3.0](https://pypi.org/project/swift-f0/0.3.0/) | MIT ([check dataset commercial-use note](https://github.com/lars76/swift-f0#license-and-commercial-use)) |
| `yamnet.onnx` | Audio event & instrument check | 15.3 MB | [YAMNet ONNX](https://huggingface.co/audiomagic/yamnet-onnx) | Apache 2.0 |
| `camp.onnx` | Speaker / timbre embeddings | 27.0 MB | [CAM++ (3D-Speaker / sherpa-onnx)](https://www.modelscope.cn/models/iic/speech_campplus_sv_zh-cn_16k-common) | Apache 2.0 |
| `ec8.onnx` | Alternating voice-part cue | 15.1 MB | [ECAPA Voice Gender (QUInt8)](https://huggingface.co/JaesungHuh/voice-gender-classifier) | MIT |
| `duet.onnx` | Stereo male/female duet separation | 252.7 MB | [Sucial Chorus BS-RoFormer (adapted)](https://huggingface.co/Sucial/Chorus_Male_Female_BS_Roformer) | **CC BY-NC-SA 4.0 (Non-Commercial Only)** |

- The optional conversion script [build/ExportDuet.py](build/ExportDuet.py) documents how `duet.onnx` is exported from the upstream PyTorch checkpoint (dual male/female masks, 400 stereo spectral frames, FP16 parameter storage).
- Runtime & library dependencies: `.NET 10 / WPF`, `Microsoft.ML.OnnxRuntime.DirectML 1.24.4`, `Microsoft.AI.DirectML 1.15.4`, `FftFlat 1.0.1`, `NAudio 2.2.1`, and `Microsoft.Data.Sqlite 10.0.16` (pinned via `packages.lock.json`).

---

## License & Project Docs

- **Source Code License**: [Apache License 2.0](LICENSE) · [NOTICE](NOTICE) (Copyright 2026 Saber)
- **Third-Party & Model Notices**: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) · [Model Manifest (`docs/models.md`)](docs/models.md)
- **Changelog & Contributing**: [CHANGELOG.md](CHANGELOG.md) · [CONTRIBUTING.md](CONTRIBUTING.md) · [SECURITY.md](SECURITY.md)
