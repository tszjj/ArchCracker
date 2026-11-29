# W4 阶段预期目标（预写）

本目录按用户要求位于 `docs/archive/W4`，但内容是 **W4 尚未实施时的预期目标**，不是已完成阶段的历史证据，也不代表签核结论。当前可复核的退出依据是 `docs/roadmap.md` 的 W4 退出标准；正式准出标准将由独立分支中的 `docs/W4-PLAN.md` 与后续 `docs/W4-SIGNOFF.md` 定义，二者当前都不在 `main` 上。

## 1. 目录结构

```text
docs/archive/W4/
├─ README.md                         # 本索引
└─ tasks/                            # W4-001…W4-009 预期目标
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
- 每份文档写“预期目标”，不写实现完成记录；
- 每份文档只描述一个目标，避免把多个 PR 目标混在一起；
- W4 的实现依赖顺序由独立分支中的 `docs/W4-PLAN.md` 定义，但这些目标文档本身可一次性编写完成；当前先按本文 §1 的切片顺序理解；
- 无 W4 内部前置开发要求；所有目标均基于 W3 已签核产物、`ADR-0004` 与现行许可边界；
- 准备分支、提交和 push 不代表 PR 已创建；创建/合并 PR 前仍需用户逐次确认。

## 3. 引用规则

- 引用这些文档时必须写“W4 预期目标”，不得写成“历史实现记录”；
- 实现开始后，状态与验收证据回填到对应任务文档；
- 若本文与未来合并后的 `W4-PLAN.md`、`W4-SIGNOFF.md` 冲突，以后两者为准；当前以 `docs/roadmap.md` 和已签核文档为边界；
- 本目录是用户明确指定的预写例外；W5 起新文档默认按 `PROJECT-GUIDE.md` 的目录规则创建。
