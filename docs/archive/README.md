# 文档归档区

本目录主要保存 W1–W3 已完成阶段的**历史过程文档**。归档文档仍可作为追溯证据引用，但不再代表当前项目状态，也不作为新工作的准出依据。

`docs/archive/W4/` 是用户明确指定的例外：保存 W4 各切片的**预期目标**及已执行的 W4-000 验证报告。除 `W4-000-gpu-hashcat-feasibility-report.md`（`STATUS: EXPERIMENTAL`）外，其余目标均为 `STATUS: planned`，不代表实现完成或签核完成。

## 1. 目录结构

```text
docs/archive/
├─ W1/
│  ├─ W1-ASSESSMENT.md       # W1 交付物历史评估
│  ├─ tasks/                 # W1-001…W1-010 任务/交付记录
│  └─ benchmarks/            # W1 非正式基线
├─ W2/
│  ├─ W2-CL-007.md           # W2-007 变更记录
│  ├─ W2-DEV-ARCHIVE-*.md    # W1→W2-007 冻结快照
│  ├─ tasks/                 # W2-002…W2-008 任务/交付记录
│  └─ benchmarks/            # W2 历史基准
├─ W3/
│  ├─ audit/                 # W3 后端审计历史
│  └─ tasks/                 # W3-001…W3-006 与早期 GUI 设计大纲
└─ W4/                       # 用户指定的 W4 预期目标与验证报告区
   ├─ README.md              # W4 切片目标索引与引用规则
   └─ tasks/                 # W4-000 目标/报告 + W4-001…W4-009 预期目标
```

## 2. 现行事实源

归档后，以下目录/文件仍是当前事实源，不得把归档文档当作它们的替代：

- `docs/PROJECT-GUIDE.md`：项目状态与文档地图；
- `docs/architecture.md`、`docs/ABI-EXTENSIONS.md`：架构与 ABI 契约；
- `docs/roadmap.md`、`docs/windows-plan.md`、`docs/cross-platform.md`：阶段与平台规划；
- `docs/W1-SIGNOFF.md`、`docs/W2-SIGNOFF.md`、`docs/W3-SIGNOFF.md`：阶段签核；
- `docs/W2-PLAN.md`、`docs/W3-PLAN.md`：签核范围与历史计划基线；
- `docs/benchmarks/W1-008.md`、`W1-009.md`、`W1-010.md`：仍被引用的准出性能证据；
- `docs/tasks/W2-001-hashcat-spike.md`：W4 启动前 GPU/hashcat 评审输入；
- `docs/adr/`、`docs/agents/`、`docs/analysis/`：决策、协作规范与研究资料。

## 3. 引用规则

- 引用 W1–W3 归档文档时必须注明“历史记录”或“签核证据”，不得写成当前计划；
- 若归档文档与签核/架构/项目指南冲突，以后者为准；
- 除用户明确指定的 `docs/archive/W4/` 预期目标与 W4-000 验证报告外，不再向归档目录添加新工作文档；W5 起新文档按 `docs/PROJECT-GUIDE.md` 的目录规则创建；
- 归档区内链接可以指向现行事实源，现行文档引用归档文档必须说明用途。
