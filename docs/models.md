# 模型与运行组件

0.1 版内嵌六份 ONNX 文件，由 `Core/SingTune.Core.csproj` 作为资源编译，推理会话从内存加载。启动和分析无需联网。**内置重唱分离模型仅限非商业使用。**

| 文件 | 字节 | SHA-256 |
|---|---:|---|
| vocals.onnx | 33,442,412 | `B6FBA45A8F856722DB0FF481538A12F3C244B03861876DE44964AAD4B06D9D26` |
| swift.onnx | 135,090 | `6385E8C2EBC3872E82C9FF5946228DE44CD3BE77A750EA53698B7DBFE94B0A22` |
| yamnet.onnx | 8,108,175 | `3B477A7F7E7789EC9CA1F5869C73510809C9F41A46061E7FBFA79BF12AA25DAB` |
| ec8.onnx | 15,785,571 | `9FFB617AB66F48F1D6FB27E6D93FFF5EEACC746C1604E060E59EBFC0A241FB6B` |
| camp.onnx | 14,794,148 | `FD29261A03949216278E39798F2F362C54EC2FE5F66C5EC0057CDDB706265D55` |
| duet.onnx | 114,077,946 | `418F4F5E6D10BBEFF2882DEF106D8652CEE0F48E5FDA32897BBF760B51A71B7E` |

## 声部与乐器复核

- [YAMNet](https://github.com/tensorflow/models/blob/master/research/audioset/yamnet/README.md) 提供音频事件分类线索。[Audio Magic 的 ONNX 版本](https://huggingface.co/audiomagic/yamnet-onnx/tree/f25b741c2f0bdc6d7e6db24b5fddda23347dbafd)（原始 SHA-256 `D3835FFBBD4A1BB3E777F0CA217B5007907F5171DD5D17C4236B95B2AF8F908E`）按 Apache 2.0 许可使用，经 `build/OptimizeModels.py` 将多维较大权重以 FP16 存储并在图入口 `Cast` 回 FP32。程序只取其中的部分人声、音乐和乐器标签。
- [CAM++ 中文音色嵌入模型](https://www.modelscope.cn/models/iic/speech_campplus_sv_zh-cn_16k-common) 由 iic / 3D-Speaker 提供。使用 [sherpa-onnx 导出文件](https://github.com/k2-fsa/sherpa-onnx/releases/tag/speaker-recongition-models) `3dspeaker_speech_campplus_sv_zh-cn_16k-common.onnx`（原始 SHA-256 `E6AF4D4C444F3DAB01D991BB9B7D5AF98EB979E329F6C8880A19D5553561ED25`），经 `build/OptimizeModels.py` 将多维较大权重以 FP16 存储并在图入口 `Cast` 回 FP32（保留全部 1D BatchNormalization 参数为 FP32）。见 [Apache 2.0 与署名](../Models/LICENSE-CAM-YAMNet.txt)。音色向量仅在本次分析中使用。
- [JaesungHuh 的语音分类模型](https://huggingface.co/JaesungHuh/voice-gender-classifier) 基于 ECAPA。取 [VannethYann 的 ONNX 导出](https://huggingface.co/VannethYann/voice-gender-classifier-onnx/tree/7e58fe56a8d5ff6259a15f6ec6d067810673008d)，用 ONNX Runtime 动态量化为 QUInt8。见 [MIT 许可](../Models/LICENSE-ECAPA.txt)。语音和歌唱有差异，仅将类别分数用于辅助判断轮唱。
- [Sucial 的男女重唱分离模型](https://huggingface.co/Sucial/Chorus_Male_Female_BS_Roformer) 为实验性模型，原作者说明适用范围是同时演唱。原始权重 `model_chorus_bs_roformer_ep_267_sdr_24.1275.ckpt` 的 SHA-256 为 `123C00786BDBC6BD462DDDB35CD21FD6AE99AB8319F93F63A8ABC1012E593D94`。使用 [BS-RoFormer 实现](https://github.com/ZFTurbo/Music-Source-Separation-Training) 转换，同时导出男声和女声两个掩码头，400 帧立体声频谱，频谱正逆变换移至应用；随后经 [build/OptimizeModels.py](../build/OptimizeModels.py) 裁剪 16 kHz 重采样奈奎斯特频率以上的输出掩码头（保留全部 62 个输入频带与主干网络，仅输出前 52 个频带 / 384 个频点，覆盖 0–8,269 Hz），并将较大 2D 权重以 64 分组对称 INT8（`DequantizeLinear` + `Reshape`，FP32 缩放因子）存储。改编权重沿用 [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/)，详见[随程序附带的声明](../Models/LICENSE-Duet.txt)。未将此模型用于判断独唱者身份。

可选的 [ONNX 转换脚本](../build/ExportDuet.py) 与 [模型权重瘦身脚本](../build/OptimizeModels.py) 记录了两个声部的掩码头、旋转位置编码、高频输出头裁剪与权重压缩存储的转换过程。普通构建直接使用仓库里的 ONNX 文件。

## 原有模型与运行时

- 人声分离采用 Kimberley Jensen 的 MDX-Net 模型 [Kim_Vocal_2.onnx](https://github.com/TRvlvr/model_repo/releases/download/all_public_uvr_models/Kim_Vocal_2.onnx)（原始 SHA-256 `CE74EF3B6A6024CE44211A07BE9CF8BC6D87728CC852A68AB34EB8E58CDE9C8B`，n_fft=7680、hop=1024、dim_f=3072、dim_t=256、compensate=1.009），经 `build/OptimizeModels.py` 将多维较大权重以 FP16 存储并在图入口 `Cast` 回 FP32 后保存为 `Models/vocals.onnx`；伴奏节拍脉冲由原混音减去补偿后的人声得到。见 [Kim_Vocal_2 与 UVR 许可](../Models/LICENSE-KimVocal2.txt)。
- 音高来自 [SwiftF0 0.3.0](https://pypi.org/project/swift-f0/0.3.0/) 中的 ONNX 模型，作者 Lars Nieradzik。见 [本地许可](../Models/LICENSE-SwiftF0.txt) 和[作者的商业使用提示](https://github.com/lars76/swift-f0#license-and-commercial-use)。公开分发或商用前应核对权重、训练数据及各运行组件的相应条款。
- 运行环境为 .NET 10 / WPF、ONNX Runtime DirectML 1.24.4、DirectML 1.15.4、FftFlat 1.0.1、NAudio 2.2.1 和 Microsoft.Data.Sqlite 10.0.16。依赖记录在各项目的 NuGet 锁文件中。运行时和第三方声明可从应用的「评分说明 → 查看第三方许可」读取。
- 发布脚本将本机 Visual Studio 的 x64 VC 可再发行运行库和其他原生依赖打包。单文件启动会展开必要的 DLL。参见 [.NET 单文件部署](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview) 和 [ONNX Runtime 安装要求](https://onnxruntime.ai/docs/install/#requirements)。数据库使用 [SQLite 回滚日志](https://www.sqlite.org/tempfiles.html)，写入过程中可能短暂出现日志。关闭应用后再复制数据库。

可在根目录运行 `Get-FileHash -Algorithm SHA256 Models/*.onnx` 核对模型。
