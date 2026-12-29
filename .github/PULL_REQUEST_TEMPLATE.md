## Summary / 变更说明

<!-- Briefly describe what this PR changes and why. -->

## Type of Change / 变更类型

- [ ] Bug fix / 缺陷修复
- [ ] Feature / 新功能
- [ ] Scoring or audio pipeline / 评分或音频分析改进
- [ ] UI / Localization / 界面或双语本地化
- [ ] Documentation / Build / CI / 文档与工程配置

## Verification Checklist / 提交前自检

- [ ] `dotnet restore SingTune.slnx --locked-mode` and `dotnet build SingTune.slnx -c Release --no-restore` succeeded with 0 warnings
- [ ] `dotnet run --project Tests -c Release --no-build -- selftest` passed completely
- [ ] UI / localization changes verified via `& .\Tests\UiChecks.ps1` (if applicable)
- [ ] If scoring semantics or cached report features changed, `Report.Revision` was incremented
- [ ] No copyrighted audio, personal `SingTune.db`, `.work/`, or `Models/*.onnx` binaries are included in this PR
