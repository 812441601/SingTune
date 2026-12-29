# 模型与运行组件

0.1 版内嵌六份 ONNX 文件，由 `Core/SingTune.Core.csproj` 作为资源编译，推理会话从内存加载。启动和分析无需联网。**内置重唱分离模型仅限非商业使用。**

| 文件 | 字节 | SHA-256 |
|---|---:|---|
| vocals.onnx | 66,759,214 | `CE74EF3B6A6024CE44211A07BE9CF8BC6D87728CC852A68AB34EB8E58CDE9C8B` |
| swift.onnx | 135,090 | `6385E8C2EBC3872E82C9FF5946228DE44CD3BE77A750EA53698B7DBFE94B0A22` |
| yamnet.onnx | 16,093,355 | `D3835FFBBD4A1BB3E777F0CA217B5007907F5171DD5D17C4236B95B2AF8F908E` |
| ec8.onnx | 15,785,571 | `9FFB617AB66F48F1D6FB27E6D93FFF5EEACC746C1604E060E59EBFC0A241FB6B` |
| camp.onnx | 28,281,139 | `E6AF4D4C444F3DAB01D991BB9B7D5AF98EB979E329F6C8880A19D5553561ED25` |
| duet.onnx | 264,959,172 | `1E1E68844EF01867B923C864DB9298861822B5DBFC14B3ABDD9C9E084FDA64A0` |

## 声部与乐器复核

- [YAMNet](https://github.com/tensorflow/models/blob/master/research/audioset/yamnet/README.md) 提供音频事件分类线索。[Audio Magic 的 ONNX 版本](https://huggingface.co/audiomagic/yamnet-onnx/tree/f25b741c2f0bdc6d7e6db24b5fddda23347dbafd) 按 Apache 2.0 许可使用。程序只取其中的部分人声、音乐和乐器标签。
- [CAM++ 中文音色嵌入模型](https://www.modelscope.cn/models/iic/speech_campplus_sv_zh-cn_16k-common) 由 iic / 3D-Speaker 提供。使用 [sherpa-onnx 导出文件](https://github.com/k2-fsa/sherpa-onnx/releases/tag/speaker-recongition-models) `3dspeaker_speech_campplus_sv_zh-cn_16k-common.onnx`。见 [Apache 2.0 与署名](../Models/LICENSE-CAM-YAMNet.txt)。音色向量仅在本次分析中使用。
- [JaesungHuh 的语音分类模型](https://huggingface.co/JaesungHuh/voice-gender-classifier) 基于 ECAPA。取 [VannethYann 的 ONNX 导出](https://huggingface.co/VannethYann/voice-gender-classifier-onnx/tree/7e58fe56a8d5ff6259a15f6ec6d067810673008d)，用 ONNX Runtime 动态量化为 QUInt8。见 [MIT 许可](../Models/LICENSE-ECAPA.txt)。语音和歌唱有差异，仅将类别分数用于辅助判断轮唱。
- [Sucial 的男女重唱分离模型](https://huggingface.co/Sucial/Chorus_Male_Female_BS_Roformer) 为实验性模型，原作者说明适用范围是同时演唱。原始权重 `model_chorus_bs_roformer_ep_267_sdr_24.1275.ckpt` 的 SHA-256 为 `123C00786BDBC6BD462DDDB35CD21FD6AE99AB8319F93F63A8ABC1012E593D94`。使用 [BS-RoFormer 实现](https://github.com/ZFTurbo/Music-Source-Separation-Training) 转换，同时导出男声和女声两个掩码头，400 帧立体声频谱，较大张量以 FP16 存储，频谱正逆变换移至应用。改编权重沿用 [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/)，详见[随程序附带的声明](../Models/LICENSE-Duet.txt)。未将此模型用于判断独唱者身份。

可选的 [ONNX 转换脚本](../build/ExportDuet.py) 记录了两个声部的掩码头、旋转位置编码、注意力和权重存储的转换过程。普通构建直接使用仓库里的 ONNX 文件。

## 原有模型与运行时

- 人声分离采用 Kimberley Jensen 的 MDX-Net 模型 [Kim_Vocal_2.onnx](https://github.com/TRvlvr/model_repo/releases/download/all_public_uvr_models/Kim_Vocal_2.onnx)（n_fft=7680、hop=1024、dim_f=3072、dim_t=256、compensate=1.009），重命名为 `Models/vocals.onnx`；伴奏节拍脉冲由原混音减去补偿后的人声得到。见 [Kim_Vocal_2 与 UVR 许可](../Models/LICENSE-KimVocal2.txt)。
- 音高来自 [SwiftF0 0.3.0](https://pypi.org/project/swift-f0/0.3.0/) 中的 ONNX 模型，作者 Lars Nieradzik。见 [本地许可](../Models/LICENSE-SwiftF0.txt) 和[作者的商业使用提示](https://github.com/lars76/swift-f0#license-and-commercial-use)。公开分发或商用前应核对权重、训练数据及各运行组件的相应条款。
- 运行环境为 .NET 10 / WPF、ONNX Runtime DirectML 1.24.4、DirectML 1.15.4、FftFlat 1.0.1、NAudio 2.2.1 和 Microsoft.Data.Sqlite 10.0.16。依赖记录在各项目的 NuGet 锁文件中。运行时和第三方声明可从应用的「评分说明 → 查看第三方许可」读取。
- 发布脚本将本机 Visual Studio 的 x64 VC 可再发行运行库和其他原生依赖打包。单文件启动会展开必要的 DLL。参见 [.NET 单文件部署](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview) 和 [ONNX Runtime 安装要求](https://onnxruntime.ai/docs/install/#requirements)。数据库使用 [SQLite 回滚日志](https://www.sqlite.org/tempfiles.html)，写入过程中可能短暂出现日志。关闭应用后再复制数据库。

可在根目录运行 `Get-FileHash -Algorithm SHA256 Models/*.onnx` 核对模型。
