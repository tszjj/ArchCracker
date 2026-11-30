# W4 阶段预期目标与验证报告

本目录按用户要求位于 `docs/archive/W4`。其中 W4-001…W4-009 是 **W4 尚未实施时的预期目标**（`STATUS: planned`）；`W4-000-gpu-hashcat-feasibility-report.md` 是已执行的最小验证报告（`STATUS: EXPERIMENTAL`）。两者都不是历史实现记录，也不代表阶段签核结论。W4 正式准出依据是 [`../../W4-PLAN.md`](../../W4-PLAN.md) 与后续 `docs/W4-SIGNOFF.md`。

## 1. 目录结构

```text
docs/archive/W4/
├─ README.md                         # 本索引
└─ tasks/                            # W4-000 目标/报告 + W4-001…W4-009 预期目标
   ├─ W4-000-gpu-hashcat-feasibility.md # GPU/hashcat 可行性评估目标
   ├─ W4-000-gpu-hashcat-feasibility-report.md # GPU/hashcat 最小验证报告
   ├─ W4-001-engine-manifest.md      # 随包引擎 manifest 与许可
   ├─ W4-002-engine-discovery.md     # 引擎发现、校验与 CPU 回退
   ├─ W4-003-release-build.md        # 发布构建产物口径
   ├─ W4-004-installer.md            # Inno Setup 单一 Full 安装包
   ├─ W4-005-code-signing.md         # Authenticode 签名与验证
   ├─ W4-006-first-run.md            # 首次启动授权与引擎健康提示
   ├─ W4-007-crash-privacy.md        # 崩溃诊断与隐私边界
   ├─ W4-008-clean-machine-evidence.md # Windows 10/11 干净机器验收
   └─ W4-009-signoff.md              # W4-SIGNOFF 签核
```

## 2. 编写口径

- 每个切片可独立描述、独立验证、独立回滚；
- W4-001…W4-009 写“预期目标”，不写实现完成记录；W4-000 报告只写已执行的验证结论；
- 每份文档只描述一个目标，避免把多个 PR 目标混在一起；
- W4 的实现依赖顺序见 [`../../W4-PLAN.md`](../../W4-PLAN.md) §5；这些目标文档本身可一次性编写完成；
- 无 W4 内部前置开发要求；所有目标均基于 W3 已签核产物、`ADR-0004` 与现行许可边界；
- 阶段任务完成后可直接创建 PR，无需事先询问；合并 `main` 前必须取得用户二次确认。

## 3. 引用规则

- 引用 W4-001…W4-009 时必须写“W4 预期目标”；引用 W4-000 报告时必须写“已执行的最小验证，`STATUS: EXPERIMENTAL`”；二者都不得写成“历史实现记录”；
- 实现开始后，状态与验收证据回填到对应任务文档；
- 若本文与 `W4-PLAN.md`、`W4-SIGNOFF.md` 冲突，以后两者为准；
- 本目录是用户明确指定的预写例外；W5 起新文档默认按 `PROJECT-GUIDE.md` 的目录规则创建。
