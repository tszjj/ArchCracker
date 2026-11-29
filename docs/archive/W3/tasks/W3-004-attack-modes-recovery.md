# W3-004：攻击模式扩展与断点续跑 — 设计目标

> 本文件为历史归档，仅用于追溯阶段过程与证据；当前状态以 `docs/PROJECT-GUIDE.md`、对应签核文件和现行架构文档为准。


- 状态：已验收（2026-11-29，`windows-gui`；本地验证通过，reviewer/architect/release APPROVE，PR #40 CI 7/7）
- 分支：`windows-gui`
- 前置基线：`windows-gui @ 33ab781`；W3-001～W3-003 已完成；W3-004 远端 CI run `46178149170` 7/7 全绿
- 角色：frontend-engineer 主责，core-engineer 支持 ABI/估算/断点语义，qa-engineer 负责 GUI↔CLI 差分，architect/release 评审
- 依据：`docs/W3-PLAN.md` §3 W3-004、`docs/archive/W3/tasks/W3-windows-gui-outline.md` §5、`docs/archive/W3/audit/W3-AUDIT-backend-2026-11-28.md`、W2-002/003/004/005/006 任务文档

> 本文定义 W3-004 的设计目标与审计 P2 影响分析，不是准出标准。W3 准出仍只按 `docs/W3-PLAN.md` §4 与未来的 `docs/W3-SIGNOFF.md`。

## 1. 目标

在 W3-003 的 ZIP + 字典垂直切片上，扩展到 W2 已冻结的攻击与恢复语义：

```text
Setup 选择模式/高级参数 → 估算门禁 → 启动攻击 → Run 控制 → Result / 续跑
```

具体开放：

- 字典、掩码、暴力、混合四种模式；
- encoding variants、strict、`rar_no_fast_reject`；
- checkpoint 路径与显式 resume；
- `acx_estimate` 等价的 keyspace / ETA / 24h 容量 / 变体倍数 / 空间警告；
- 签名变化导致旧断点拒绝时的明确提示。

目标不是增加新算法，而是把 CLI 已验证的 W2 能力通过 C ABI v1 暴露给用户，并保证 GUI 与 CLI 的结论一致。

## 2. 范围与非目标

### 2.1 范围

- Setup 增加模式切换与模式专属表单；
- 高级参数折叠区：encoding、strict、RAR5 快筛、checkpoint/resume、threads；
- 调用 `acx_estimate` 并在启动时做成本/内存/24h 警告确认；
- `AttackSpecFactory` 从字典专用扩展为四种模式；
- Checkpoint 文件选择、存在性检查、指纹不兼容提示；
- Run/Result 沿用 W3-003，不改变终态语义；
- ZIP/7z/RAR 各至少一个已知密码样本的 GUI↔CLI 差分。

### 2.2 非目标

- 新攻击算法、`?b`、`--mask-file`、`--export-dictionary`、`--increment`、通用规则引擎；
- 批量任务 GUI 队列、包间密码复用；
- GPU/hashcat、sidecar 真进程、自动解压；
- 统计字段展示与报告导出（W3-005）；
- 安装包与签名（W4）。

## 3. 关键设计决策

### 3.1 攻击模式映射

C ABI v1 已定义 `AcxAttackMode`，GUI 只做参数封送，不解析/生成候选：

| GUI 模式 | ABI 模式 | 必填参数 | 可选参数 |
|---|---|---|---|
| 字典 | `ACX_ATTACK_DICT=0` | `DictionaryPath` | 无 |
| 掩码 | `ACX_ATTACK_MASK=1` | `Masks`（至少 1 条） | `Custom[4]` |
| 暴力 | `ACX_ATTACK_BRUTE=2` | `Charset`、`MinLen`、`MaxLen` | `Custom[4]` |
| 混合 | `ACX_ATTACK_HYBRID=3` | `DictionaryPath` + `Rules`/`PrefixMask`/`SuffixMask` 至少一项 | `Custom[4]` |

互斥规则与 CLI 一致：

- mask / brute / hybrid 三者互斥；
- mask 不接受 dictionary；
- brute 不接受 dictionary，且必须给 min/max；
- hybrid 必须给 dictionary，且必须给至少一种变体来源；
- dict 不接受 mask/brute/hybrid 专属字段。

这些校验先在 ViewModel/服务层给出即时错误，再由 `acx_estimate` / `acx_start` 做内核最终校验；前端不得自行实现候选生成或规则解释。

### 3.2 掩码与规则输入契约

- 内置字符集：`?d/?l/?u/?s/?a`、`?1..?4`、`??`；`?b` 明确不支持；
- 自定义字符集：4 个输入，每个展开后 ≤256 字节；
- 掩码：固定长度，多掩码可添加多条；每条 ≤128 位置，表达式 ≤512 字节；>16 位置给出警告；
- 混合规则：仅 W2 命名变换集 `identity/lower/upper/capitalize/toggle/reverse/append:<literal>/prepend:<literal>`，`|` 串联，≤8 段；
- 规则字面量只允许 ASCII 可打印字符，展开后 ≤64 字节；
- 混合前后缀掩码沿用掩码语法；字典行 ≤1 MiB；
- GUI 表单提供常用变换勾选按钮，同时保留规则原文输入框供高级用户编辑；两者编辑同一文本字段，不引入第二套规则语义。

### 3.3 估算门禁

`acx_estimate` 返回的 `AcxEstimateInfo` 是唯一估算事实源：

- `total_low/total_high` 组成 128 位 keyspace；`fits_usize=0` 时禁止开始；
- `encoding_variants` 显示“每候选最多尝试 N 种编码”，并注明 ETA 按候选数而非变体数计算；
- `watermark_bytes/estimated_peak_bytes/in_flight_batches` 用于空间警告；
- `measured_rate` 是同机基线速率，UI 必须标注“基线估算”，不得写成实时测量；
- ETA 与 24h 容量由 GUI 基于 keyspace 与基线速率计算，公式与 CLI `main.rs` 一致。

超过 24h、峰值内存超阈值、`fits_usize=0` 时：

1. Setup 以警告横幅显示原因；
2. 开始按钮仍可点，但必须弹一次确认（不用模态阻塞运行；确认在 Start 之前完成）；
3. `fits_usize=0` 直接禁用开始，不提供强行执行。

### 3.4 Encoding / Strict / RAR5 快筛

- `encoding` 字段允许 `auto`（默认）、`utf8/gbk/cp437/oem` 及逗号组合；
- `auto` 按归档格式解析，UI 只显示最终生效的变体数，不猜测格式；
- `strict=1` 关闭所有可能漏报快筛；`rar_no_fast_reject=1` 只关闭 RAR5 校验快筛；两者可叠加；
- 这些都是断点指纹的一部分。若检测到已有 checkpoint 且签名不一致，Setup 显示“参数变化，旧断点将被拒绝”，用户明确选择“不使用旧断点”后才能开始。

### 3.5 Checkpoint / Resume

- W3-003 使用隐式临时 checkpoint；W3-004 改为用户可见的 checkpoint 路径：
  - 默认值：归档同目录 `<archive>.acx-checkpoint`；
  - 用户可显式选择路径；
  - 仅单任务，不做批量断点根目录。
- `resume=1` 只在用户明确勾选且 checkpoint 存在时设置；
- 续跑依据是 `completed_through`，不是 `tried`；UI 在 Run 屏显示“从已完成水位恢复”；
- 指纹/工具版本/总候选数不一致时，内核拒绝续跑；GUI 展示分类提示，不自动删除文件；
- checkpoint 写失败只记 warning，不改变 STOPPED 终态（W3-003 前置修复已闭合）。

## 4. 模块与交互设计

### 4.1 Setup

- 模式 Tab：字典 / 掩码 / 暴力 / 混合；
- 模式专属表单放在现有 Setup 页面高级区内，不新增第四屏；
- 高级参数默认折叠：`encoding`、`strict`、`rar_no_fast_reject`、`checkpoint/resume`；
- “估算”按钮显式触发 `acx_estimate`，结果区展示 keyspace、可索引性、变体倍数、ETA、24h 容量、峰值内存与警告；
- 参数变更使估算结果失效，要求重新估算；开始按钮在估算未通过或参数失效时禁用。

### 4.2 NativeBridge / Services

- `AttackSpecFactory` 按模式构造 `AcxAttackSpec`；
- 所有 native 字符串使用 `Marshal.StringToCoTaskMemUTF8`，数组使用固定长度非托管内存；
- `Free(spec)` 必须释放全部指针，失败路径也不能泄漏；
- `masks/rules` 数量设置 GUI 上限，防止 `AUDIT-FFI-07` 的裸指针越界风险；
- `acx_estimate` 与 `acx_start` 共用同一份 spec 构造逻辑，避免估算与执行参数漂移；
- 运行控制仍使用 per-handle ABI，不复用 CLI 全局 handler。

### 4.3 Run / Result

- Run 屏沿用 W3-003 的进度、限流、暂停/继续/停止；
- Resume 启动时显示“续跑”标签，进度起点使用内核返回的 `completed_through`；
- Result 屏不新增统计字段（W3-005）；本切片只在 Result 显示 checkpoint 是否保留，便于用户再次续跑；
- 密码始终按字节处理，日志与估算输出不含候选或密码。

## 5. 测试设计

| 类别 | 用例 | 验证点 |
|---|---|---|
| 参数校验 | 四种模式必填/互斥字段 | GUI 即时错误与 `ACX_ERR_INVALID_ARG` 一致 |
| 估算 | mask/brute/hybrid keyspace、`fits_usize`、encoding variants | 与 CLI `--estimate` 的数值/警告一致 |
| 命中 | 四种模式各一个已知密码 ZIP | GUI 命中与 CLI FOUND 一致 |
| 未找到 | 四种模式各一个错密码字典/小键空间 | GUI NotFound 与 CLI exit 1 一致 |
| 编码 | ZIP GBK/CP437、7z UTF-16LE；strict 对照 | 变体生效且不误拒 |
| 断点 | 停止→resume→命中；参数变化拒绝旧断点 | `completed_through` 语义、指纹提示 |
| 差分 | ZIP/7z/RAR 各一个样本 | GUI 与 CLI FOUND/MISS/错误分类一致 |
| 生命周期 | 切换模式后重置、估算后启动、连续运行 | 无残留 handle/指针/临时文件 |
| ABI | 结构体字段/数组上限 | C/C++ header smoke、C# 布局测试 |

测试不得依赖工具版本，不得静默跳过；差分使用 CLI 退出码 0/1/3/4，不解析 stdout 子串。

## 6. 审计 P2 影响分析

结论分类：**阻断**、**约束**、**延后**、**已修复**。

### 6.1 阻断本切片

无已确认 P0。以下为 W3-004 前必须关闭的 P2：

| ID | 问题 | 影响 | 处理 |
|---|---|---|---|
| FFI-09 | `encoding_variants as u8` 截断 | W3-004 首次展示编码变体数，虽当前上限为 3，但 ABI 输出必须防静默截断 | **已修复**：`saturating_u8` + 单测 |
| CLI-04 | single `--estimate` 拒绝 dict | W3-004 若开放字典估算，GUI 与 CLI 差分无等价口径 | **已修复**：CLI 允许 dict + `--estimate` + E2E |
| CORE-12 | batch 隐式自动续跑 | batch 不在 W3-004，但 resume 语义易被误复用 | GUI 显式 `resume`，不读取 batch 隐式行为 |

### 6.2 设计约束

| ID | 问题 | 约束 |
|---|---|---|
| FFI-07 | 裸指针无边界 | masks/rules/custom 数量与字符串长度设 GUI 上限；数组内存在 job 期间保持有效 |
| FFI-08 | `measured_rate` 硬编码 | UI 标注“基线估算”；字段名不改 ABI，文档明确 baseline |
| CORE-11 | encoding 计数瞬时不一致 | W3-004 不显示统计字段；但相关单测必须先修正，避免 W3-005 继承错误口径 |
| CORE-07 | 外部引擎 PATH/cwd 劫持 | RAR 差分使用用户显式 UnRAR 路径，记录实际 engine path；不信任 cwd |
| CORE-08 | RAR5 高 KDF | `rar_no_fast_reject` 只作开关；预算/回退策略在 W3-006/发布前复核 |
| CLI-08 | 脆弱断言 | GUI↔CLI 差分使用退出码与 ABI 字段 |
| CLI-13 | threads 0 口径 | GUI 固定 1…可用并发数，不使用 0 |

### 6.3 可延后

- FFI-03：统计字段 ABI 通道 → W3-005；
- CORE-12 batch 语义 → 批量 GUI 队列 P2；
- CORE-13/14：重复逻辑与性能热点 → W3-006/后续；
- sidecar 真进程、自动解压、GPU/hashcat → 不在项目范围或 P2。

## 7. 验收条件（切片级）

1. 四种攻击模式在 GUI 可配置、可估算、可启动；
2. 参数互斥/必填规则与 CLI 一致，非法参数不进入 native；
3. 估算展示与 CLI `--estimate` 对齐，超长 ETA/空间问题有警告与确认；
4. encoding/strict/`rar_no_fast_reject` 生效，签名变化拒绝旧断点；
5. checkpoint/resume 显式可控，续跑从 `completed_through` 开始；
6. 四种模式各有命中/未找到用例，ZIP/7z/RAR 各有 GUI↔CLI 差分；
7. 无 native 指针泄漏、无 UI 阻塞、无完整密码日志；
8. 新增测试显式执行或显式 skip；CI 全绿；
9. 实施前经 reviewer/architect/release 评审，评审通过后才进入 W3-005。

## 7.1 实现记录

- M1 四种模式：Setup 模式 Tab、模式专属字段、统一 `AttackConfig` 与 `AttackSpecFactory`；
- M2 估算门禁：`EstimateCommand`、`AcxEstimateInfo` 展示、24h/内存/长掩码警告、确认勾选、`fits_usize=0` 禁止开始；
- M3 高级参数：encoding、strict、`rar_no_fast_reject`、自定义字符集、规则链白名单（≤8 段）；
- M4 checkpoint/resume：显式路径、存在性门禁、续跑日志、结果页保留状态；
- M5 差分：四种模式 + ZIP/7z/RAR 格式覆盖；RAR 依赖外部 UnRAR 时显式 skip。

本地验证：Rust fmt / clippy / test / MSRV / cargo-deny / release、C99/C++17 header smoke、C# P/Invoke smoke、GUI build 全绿；桌面测试 61 passed / 0 failed / 0 skipped（本机 WinRAR/UnRAR 可用）。测试进程输出改为并发排空并带可达超时，夹具改由预构建 example 二进制生成，避免 stderr 管道写满导致挂起。远端首轮发现两项工具链差异并已修复：CI 分步构建 cdylib 与 example；GNU 下 deflate 错密码产生的 `UnexpectedEof` 归类为 Miss，存储型条目的短读仍归类为 Truncated。

## 7.2 残留限制

- `report_stats` 字段仍未在 Run/Result 展示，按计划归 W3-005；
- sidecar 仍是开关预留，P2 实现；
- RAR 引擎仍来自显式 `ACX_UNRAR` 或用户安装路径，GUI 尚未提供路径设置页；
- 未编译安装包或自包含预览包；旧预览产物 `artifacts/w3-preview/` 在本次收尾时清除，不随 PR 提交。

## 8. 回滚方案

- 未推送：`git reset --hard <W3-003 commit>`；
- 已推送：`git revert <W3-004 commit>`；
- 不改 C ABI 结构布局；若回滚 CLI `--estimate` 修复，保留 ABI 兼容的 `acx_estimate`；
- 数据影响：用户显式 checkpoint 不被删除；临时文件尽力清理；无 schema/落盘格式变化。

## 9. 交接格式

```text
STATUS: implemented（本地验证通过，待 reviewer/architect/release 复审）
BRANCH: windows-gui
ROLE: frontend-engineer + core-engineer + qa-engineer
NEXT: 独立复审 → 全量门禁 → 提交并推送 windows-gui（更新既有 PR #40）→ 等待远端 7/7 → W3-005 报告与体验
RISKS: 统计字段仍延后到 W3-005；RAR 依赖外部 UnRAR；GUI 尚未提供 UnRAR 路径设置页
```
