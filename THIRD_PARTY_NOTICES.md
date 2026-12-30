# Third-Party Notices & Model Licensing / 第三方组件与模型许可声明

SingTune's original source code is licensed under the **Apache License, Version 2.0** (see [LICENSE](LICENSE) and [NOTICE](NOTICE)).

That license covers SingTune's own source code only and **does not override** the upstream licenses of third-party neural network models, libraries, or runtime redistributables.

> [!WARNING]
> **Non-Commercial Notice / 非商业使用限制**
> Prebuilt `SingTune` single-file executables include `Models/duet.onnx`, an adapted ONNX export of `Sucial/Chorus_Male_Female_BS_Roformer` licensed under **CC BY-NC-SA 4.0**. Accordingly, any build or binary embedding `duet.onnx` is distributed for **non-commercial use only**.

---

## 1. Bundled Neural Network Models (`Models/`)

| Model | Upstream Project | License | Local License File | Notes |
|---|---|---|---|---|
| `vocals.onnx` | Kimberley Jensen — [Kim_Vocal_2.onnx](https://github.com/TRvlvr/model_repo/releases/download/all_public_uvr_models/Kim_Vocal_2.onnx) / Ultimate Vocal Remover (MDX-Net) | Free commercial & non-commercial use granted by model author; UVR MIT | [Models/LICENSE-KimVocal2.txt](Models/LICENSE-KimVocal2.txt) | Lead vocal separation (FP16 weight storage) |
| `swift.onnx` | Lars Nieradzik — [SwiftF0 0.3.0](https://pypi.org/project/swift-f0/0.3.0/) | MIT ([author's commercial-use note](https://github.com/lars76/swift-f0#license-and-commercial-use)) | [Models/LICENSE-SwiftF0.txt](Models/LICENSE-SwiftF0.txt) | Review training-dataset terms prior to commercial distribution |
| `yamnet.onnx` | Google TensorFlow [YAMNet](https://github.com/tensorflow/models/blob/master/research/audioset/yamnet/README.md) / [Audio Magic ONNX](https://huggingface.co/audiomagic/yamnet-onnx) | Apache-2.0 | [Models/LICENSE-CAM-YAMNet.txt](Models/LICENSE-CAM-YAMNet.txt) | Audio event & instrument cues (FP16 weight storage) |
| `camp.onnx` | iic / 3D-Speaker [CAM++](https://www.modelscope.cn/models/iic/speech_campplus_sv_zh-cn_16k-common) via [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx/releases/tag/speaker-recongition-models) | Apache-2.0 | [Models/LICENSE-CAM-YAMNet.txt](Models/LICENSE-CAM-YAMNet.txt) | Speaker timbre embeddings (FP16 weight storage) |
| `ec8.onnx` | [JaesungHuh/voice-gender-classifier](https://huggingface.co/JaesungHuh/voice-gender-classifier) via [VannethYann ONNX](https://huggingface.co/VannethYann/voice-gender-classifier-onnx) | MIT | [Models/LICENSE-ECAPA.txt](Models/LICENSE-ECAPA.txt) | Dynamically quantized to QUInt8 with ONNX Runtime |
| `duet.onnx` | [Sucial/Chorus_Male_Female_BS_Roformer](https://huggingface.co/Sucial/Chorus_Male_Female_BS_Roformer) (adapted via [BS-RoFormer](https://github.com/ZFTurbo/Music-Source-Separation-Training)) | **CC BY-NC-SA 4.0 (Non-Commercial Only)** | [Models/LICENSE-Duet.txt](Models/LICENSE-Duet.txt) | Adapted: dual male/female mask heads, 400 stereo frames, external STFT/ISTFT, bands ≥ 8,269 Hz pruned, group-64 INT8 weight storage; see [build/ExportDuet.py](build/ExportDuet.py) & [build/OptimizeModels.py](build/OptimizeModels.py) |

See [docs/models.md](docs/models.md) for exact byte sizes and SHA-256 checksums.

---

## 2. Runtime & NuGet Dependencies

| Component | Version | License | Notice File |
|---|---|---|---|
| .NET 10 Runtime & WPF (`Microsoft.NETCore.App`, `Microsoft.WindowsDesktop.App`) | 10.0.16 | MIT | Embedded from NuGet package in single-file build |
| `Microsoft.ML.OnnxRuntime.DirectML` | 1.24.4 | MIT | Embedded from NuGet package (`LICENSE`, `ThirdPartyNotices.txt`) |
| `Microsoft.AI.DirectML` | 1.15.4 | Microsoft DirectML License | Embedded from NuGet package (`LICENSE.txt`, `ThirdPartyNotices.txt`) |
| `FftFlat` | 1.0.1 | MIT | [App/Notices/FftFlat.txt](App/Notices/FftFlat.txt) |
| `NAudio` (`NAudio.Wasapi`, `NAudio.WinMM`) | 2.2.1 | MIT | [App/Notices/NAudio.txt](App/Notices/NAudio.txt) |
| `Microsoft.Data.Sqlite` | 10.0.16 | MIT | [App/Notices/EFCore.txt](App/Notices/EFCore.txt) |
| `SQLitePCLRaw` (`e_sqlite3`) | 2.1.14 | Apache-2.0 (SQLite core is Public Domain) | [App/Notices/SQLitePCLRaw.txt](App/Notices/SQLitePCLRaw.txt) |
| Visual C++ x64 CRT (`vcruntime140*.dll`, `msvcp140*.dll`) | MSVC 14.x | Microsoft Visual Studio Redistributable Terms | Bundled at publish time only via `build/Publish.ps1`; not committed to source control |

All bundled license texts can also be read directly inside SingTune via **Scoring → Third-Party Licenses** (**评分说明 → 查看第三方许可**).
