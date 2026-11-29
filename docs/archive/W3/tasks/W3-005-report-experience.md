# W3-005：报告、统计与交互体验 — 设计目标

> 本文件为历史归档，仅用于追溯阶段过程与证据；当前状态以 `docs/PROJECT-GUIDE.md`、对应签核文件和现行架构文档为准。


- 状态：已验收（2026-11-29，`windows-gui`；本地验证、三方复审 APPROVE、PR #41 CI 7/7 run `46228197383`）
- 分支：`windows-gui`
- 前置基线：`windows-gui @ 3fdf330`（PR #40 合并后的 W3-001…W3-004 成果）
- 角色：frontend-engineer 主责，core-engineer 支持统计 ABI，qa-engineer 负责差分与平台冒烟，reviewer/architect/release 评审
- 依据：`docs/W3-PLAN.md` §3 W3-005、`docs/archive/W3/tasks/W3-windows-gui-outline.md` §5/§6、`docs/archive/W3/audit/W3-AUDIT-backend-2026-11-28.md`、W2-007/W2-008 计数口径、`docs/W2-SIGNOFF.md`

> 本文定义 W3-005 的设计目标与审计问题影响分析，不是准出标准。W3 准出仍只按 `docs/W3-PLAN.md` §4 与未来的 `docs/W3-SIGNOFF.md`。

## 1. 目标

在 W3-004 已完成的四种攻击模式、估算门禁与断点续跑上，补齐用户可核验的运行证据和操作体验：

```text
Run 统计 → 终态/错误分类 → Result 报告 → 文本导出 → 键盘/主题/高 DPI/无障碍
```

达到的效果：

- 用户能看懂“试了多少、为什么快筛、做了多少完整验证、调用了多少外部进程”；
- GUI 与 CLI 对同一任务给出一致的统计口径和终态结论；
- 错误明确区分归档级问题、引擎问题和候选级 Miss；
- 日志、报告与崩溃信息默认不泄露完整密码；
- 高频 native 回调不阻塞 UI，键盘与可访问名称可完成主流程。

## 2. 范围与非目标

### 2.1 范围

- 新增非破坏性统计 ABI，向 GUI 暴露 `JobStats` 的只读快照；
- Run 屏展示统计计数，Result 屏展示完整报告；
- 导出 UTF-8 文本报告；
- 归档级错误分类、候选级 Miss、断点拒绝与取消/停止语义呈现；
- 日志脱敏与错误码映射；
- `Ctrl+O` / `F5` / `Esc`、Tab 顺序、可访问名称、高 DPI、深色/浅色、zh/en 冒烟；
- ZIP / 7z / RAR 各一个样本的 GUI↔CLI 统计与终态差分。

### 2.2 非目标

- 批量任务 GUI 队列、包间密码复用；
- GPU/hashcat、新攻击算法、`?b`、通用规则引擎；
- JSON/HTML/SQL 报告格式；W3-005 只做文本报告；
- sidecar 真进程与崩溃转储采集实现（W3-006）；
- 自动解压、RAR 压缩/解压实现、随包 UnRAR；
- W4 安装包、签名、跨前端 i18n 全量迁移。

## 3. 关键设计决策

### 3.1 统计通道：新增 `acx_stats`，不碰 v1 布局

`AUDIT-FFI-03` 必须在本切片关闭。GUI 不解析 CLI stdout，也不从日志文本推断统计。

`acx_stats` 作为 `EXT-003` 登记在 `docs/ABI-EXTENSIONS.md`：它是 ABI v1 兼容 additive extension，不是 v1 布局补丁，也不是 v1.1；`ACX_ABI_VERSION` 保持 `1`，V2 留待多平台完成后统一规划。

新增非破坏性 ABI：

```c
typedef struct AcxStatsInfo {
  uint32_t struct_size;
  uint32_t version;
  uint64_t elapsed_ms;
  uint64_t tried;
  uint64_t completed_through;
  uint64_t total;
  uint64_t encoding_attempts;       /* 按编码变体计 */
  uint64_t encoding_candidates;
  uint64_t encoding_variants_skipped;
  uint64_t fast_rejected;           /* == 三类 by_filter 之和 */
  uint64_t zip_verifier;
  uint64_t sevenz_first_block;
  uint64_t rar5_check_value;
  uint64_t full_attempted;
  uint64_t external_attempts;       /* ⊆ full_attempted */
  uint64_t external_confirmed;
  uint64_t reserved[8];
} AcxStatsInfo;

AcxStatus acx_stats(const AcxHandle* handle, AcxStatsInfo* info);
```

约定：

- `ACX_ABI_VERSION` 不变，`AcxStatusInfo` / `AcxEstimateInfo` 布局不变；
- `struct_size` 与 `version` 必须校验，未知版本返回 `ACX_ERR_INVALID_ARG`；
- `handle` 为 const 语义，不改变运行状态；
- 所有字段为累计快照，单调不减，终态后冻结；
- 数值只来自 `acx_core::job::JobStats`，FFI 不做二次推算；
- 实施前由 architect 复审 ABI 冻结边界，release 复审 C/C++/C# smoke 覆盖。

### 3.2 统计不变量

报告展示必须遵守 W2-007 已冻结口径：

- `fast_rejected == zip_verifier + sevenz_first_block + rar5_check_value`；
- `encoding_attempts == fast_rejected + full_attempted`；
- `external_attempts <= full_attempted`；
- `external_confirmed <= external_attempts`；
- `completed_through <= tried <= total`；
- `encoding_variants_skipped` 是跳过计数，不进入 attempts。

`tried` 是候选水位展示值；`encoding_attempts` 是编码变体尝试数。UI 必须分别标注，不能把两者写成同一个指标。

`measured_rate` / `EtaSec` 继续标注“基线估算”，不得显示为实时测量值。

### 3.3 Run 屏统计展示

- 继续沿用 ~10 Hz UI 限流；
- 统计通过 `KernelService.GetStats(handle)` 获取，不在 UI 线程直接调用 native；
- 展示 `tried/total`、p/s、ETA、快筛否决、完整验证、外部调用；
- 三类 by_filter 计数默认放在折叠面板，避免主视图过载；
- 运行中错误以横幅/状态栏呈现，禁止模态弹窗；
- 统计读数允许落后于进度一个刷新周期，报告以终态冻结快照为准。

### 3.4 Result 报告模型

新增只读 `JobReportViewModel`，由终态时的 `AcxStatsInfo`、`JobStatusSnapshot` 与 Setup 参数摘要组装：

| 字段 | 来源 | 说明 |
|---|---|---|
| 终态 | `acx_status.state` + `last_status` + `on_hit` | 沿用 W3-003/W3-004 判定 |
| 耗时 | `AcxStatsInfo.elapsed_ms` | 格式化为可读时长 |
| tried / total | `AcxStatsInfo` | 水位，不是编码尝试数 |
| completed_through | `AcxStatsInfo` | 断点水位 |
| 编码统计 | `AcxStatsInfo` | attempts/candidates/skipped |
| 快筛统计 | `AcxStatsInfo` | 总数与三个 by_filter |
| 完整验证 / 外部调用 | `AcxStatsInfo` | 含 external_confirmed |
| 归档信息 | `AcxInspectionInfo` | 格式、加密、条目数、验证目标 |
| 攻击摘要 | Setup 参数 | 模式、线程、encoding、strict、RAR5 快筛、自定义字符集是否有值 |
| checkpoint | GUI 路径 + 终态 | 保留/删除/拒绝/未写出 |
| 错误分类 | 结构化状态码 | 不展示英文 raw error 作为唯一信息 |

报告不展示字典内容、候选字节、完整密码或密码 hex。密码仅在 Result 大字区域按需显示并由用户显式复制。

### 3.5 文本报告导出

- 文件名默认 `<archive-basename>-report.txt`，由用户选择保存路径；
- UTF-8 with BOM 可选，默认 UTF-8；
- 内容分区：终态、时间、归档摘要、攻击摘要、统计、断点、错误分类；
- 密码字段固定写 `<redacted>`，不写 hex、不写长度提示；
- 归档路径写 basename，字典路径只写是否存在；
- 不写完整 `acx_last_error`，只写错误分类与错误码；若需诊断，写脱敏后的短句；
- 导出失败以状态栏提示，不弹模态。

### 3.6 错误分类

错误先按结构化来源分类，再本地化：

| 分类 | 触发 | 用户动作 |
|---|---|---|
| Archive | 损坏/截断/格式不支持/头加密/缺卷 | 检查归档或换样本 |
| Engine | 外部 UnRAR 缺失/调用失败 | 检查用户指定引擎路径 |
| Checkpoint | 签名、工具版本、水位、总数不匹配 | 取消续跑或选择新路径 |
| Cancelled / Stopped | 用户控制 | 可续跑或重新开始 |
| Config | 参数非法/估算禁止 | 返回 Setup 修改 |
| Unknown | 未知状态码 | 显示错误码并建议查看日志 |

候选级未命中统一表达为 `NotFound / Miss`，不得承诺逐候选“密码错/损坏”二分。RAR 只保留 `UnRAR t` 复核语义，Result 明确写“不提供自动解压”。

### 3.7 日志与隐私

- 日志只记阶段、错误分类、错误码、统计摘要；
- `LogRedactor` 统一过滤 candidate bytes、password UTF-8、hex、base64 形式；
- native `on_log` 文本先脱敏再入 UI；
- 报告导出复用同一脱敏规则；
- 未来 W3-006 崩溃转储只收集状态码、版本、ABI、线程栈摘要，不收集密码或候选；
- 单元测试必须断言：同一密码命中后，日志与导出报告中均不出现原文、hex 或可还原片段。

### 3.8 键盘、高 DPI 与无障碍

- `Ctrl+O` 选择归档、`F5` 开始、`Esc` 停止/返回；命令禁用时快捷键无副作用；
- Setup/Run/Result 的 Tab 顺序按视觉顺序；焦点可见；
- 所有可交互控件设置 `AutomationProperties.Name` 和稳定自动化 ID；
- 状态变化不只靠颜色：同时有文本、图标或可访问状态；
- 高 DPI 在 100% / 125% / 150% / 175% 下冒烟，布局最小宽度不截断；
- zh/en 与深色/浅色切换后，报告字段和错误分类不出现 key 回退、缺字或溢出。

## 4. 模块与交互设计

### 4.1 NativeBridge / Services

- `IKernelService` 新增 `GetStats(AcxJobHandle)`；
- 调用 `acx_stats` 后立即复制结构体，不缓存 native 指针；
- 结构体大小/版本断言进入 C# 布局测试；
- `report_stats` 继续随 `AcxAttackSpec` 传递，统计事实源仍是 `acx_stats`；
- 不调用 `acx_last_error` 作为业务判断，只在错误分类后取诊断文本并脱敏。

### 4.2 ViewModel

- `MainWindowViewModel` 新增统计集合与报告模型；
- `Run` 定时器限流读取 stats；终态时冻结快照并构造报告；
- 错误分类由状态码 + outcome 映射，UI 不解析英文文本；
- 命令：`ExportReportCommand`、`OpenFolderCommand`、已有复制/控制命令；
- 所有命令暴露 `CanExecute`，连续运行仍依赖 W3-003 的 Reset/generation 机制。

### 4.3 View

- Run 屏增加统计 Expander；
- Result 屏增加报告 Expander 与“导出报告”按钮；
- 保留“打开归档所在目录”“复制密码”“重新开始”；
- 运行中不弹模态；文件保存对话框只在 Result 终态出现。

## 5. 测试设计

| 类别 | 用例 | 验证点 |
|---|---|---|
| ABI | `acx_stats` C99/C++17 header + C# 布局 | struct_size/version、字段偏移、未知版本 |
| 统计不变量 | 四种模式、ZIP/7z/RAR | 六条不变量、单调性、终态冻结 |
| GUI↔CLI 差分 | 每格式一个已知密码样本 | 终态一致、CLI `--report-stats` 与 GUI 统计同口径 |
| 错误矩阵 | 未加密/损坏/缺卷/不支持/头加密/引擎缺失 | 分类与用户动作正确 |
| 断点 | 拒绝旧断点、Stopped 后 resume | 分类提示、不自动删除文件 |
| 隐私 | 命中后日志/报告导出 | 无密码原文、hex、base64 |
| 交互 | Ctrl+O/F5/Esc、Tab、自动化名 | 快捷键与焦点正确 |
| 平台 | 100/125/150/175% DPI、zh/en、深浅色 | 无截断、无 key 回退 |
| 回归 | 连续运行、终态 latch、callback generation | 无旧 job 回调污染 |

测试必须使用精确状态码和结构化字段解析，不写死脆弱字符串数值；条件工具缺失必须显式 skip 并记录原因。

## 6. 审计 P2 影响分析

结论分类：**阻断**、**约束**、**延后**、**已修复**。

### 6.1 阻断本切片

| ID | 问题 | 影响 | 处理 |
|---|---|---|---|
| FFI-03 | ABI 无统计字段通道 | Result 报告与 Run 统计无法实现 | **已修复**：新增 `acx_stats` / `AcxStatsInfo`（EXT-003），不改 v1 布局 |
| CORE-11 | 编码统计瞬时不一致 | 报告公式可能不成立 | **已修复**：skip 不再先加后减；补守恒测试 |
| CLI-06 | Stopped/Cancelled 展示与退出语义不完整 | 破坏 GUI↔CLI 差分 | **已修复**：single CANCELLED 输出、batch cancelled 退出优先级 |
| CLI-08 | 脆弱断言 | 统计差分不可信 | **已修复**：字段片段解析 + CLI 单元测试 |

### 6.2 设计约束

| ID | 问题 | 约束 |
|---|---|---|
| FFI-08 | `measured_rate` 硬编码 | ETA/速率标注“基线估算”，不显示为实时统计 |
| FFI-10 | 文档陈旧 | `acx.h` 是唯一 ABI 事实源；同步架构文档 |
| CORE-07 | 外部引擎 PATH/cwd 劫持面 | 显示引擎类别与是否用户指定，不展示可注入路径；沿用显式 `ACX_UNRAR` |
| CORE-08 | RAR5 高 KDF DoS | 统计 `rar5_check_value` 不改变快筛语义；预算问题留 W3-006/发布前复核 |
| CLI-07 | 工具条件测试静默跳过 | W3-005 新增测试显式 skip；W1 残留统一 helper 留 QA 清理 |
| CLI-09 | CLI 全局控制状态 | GUI 坚持 per-handle ABI，不复用 CLI handler |

### 6.3 可延后

- FFI-08：速率表下沉 core → W4/P2；
- CLI-12：统计字符串解析 helper → P2；
- CORE-12：batch 隐式 resume → 批量 GUI 队列 P2；
- sidecar 真进程、崩溃采集 → W3-006；
- JSON 报告、跨前端 i18n 全量迁移 → P2/W4。

## 7. 验收条件（切片级）

1. `acx_stats` 通过 architect/release 复审，C/C++/C# smoke 覆盖；
2. Result 展示耗时、tried、full_attempted、external_attempts、快筛总数与三类判据；
3. 统计六条不变量在四种模式与三种格式上成立；
4. 错误分类区分归档级、引擎级、断点级、控制级与候选级 Miss；
5. 文本报告可导出，默认不含完整密码、hex 或候选字节；
6. `Ctrl+O`/`F5`/`Esc`、Tab、自动化名称、高 DPI、zh/en、深浅色冒烟通过；
7. 运行中不弹模态，统计刷新 ~10 Hz，UI 不阻塞；
8. 新增测试显式执行或显式 skip；远端 CI 全绿；
9. reviewer/architect/release 评审通过后才能进入 W3-006。

## 7.1 实现记录

- M1 ABI：新增 `acx_stats` / `AcxStatsInfo`，`ACX_ABI_VERSION=1`，C99/C++17/C# 布局与端到端断言通过；
- M2 统计：Run 屏 ~10 Hz 刷新，Result 冻结终态快照，展示 fast/full/external 与 by_filter；
- M3 报告：文本导出包含归档 basename、攻击摘要、统计、断点状态、错误分类，密码固定 `<redacted>`；
- M4 隐私与交互：日志脱敏、错误分类、规则/运行/结果按钮自动化名称、Tab 顺序、`Esc` 停止/返回；
- M5 前置修复：CORE-11、CLI-06、CLI-08；测试进程复制最新 `acx.dll`，避免 stale symbol。

本地验证：Rust fmt / clippy / test / MSRV / cargo-deny / release、C99/C++/C# smoke 全绿；桌面测试 77 passed / 0 failed / 0 skipped（本机 WinRAR/UnRAR 可用）。测试项目构建时复制 `core/target/debug/acx.dll`，原生用例显式加载仓库内最新 DLL。复审补强：进度 hook 转发实时 `JobStats`，`acx_stats` 导出符号缺失时 GUI 隐藏统计而不改变终态。

## 7.2 残留限制

- 高 DPI 只做 Windows 本机人工冒烟，未自动化像素比较；
- 报告仅提供 UTF-8 文本，JSON/HTML 延后；
- sidecar 与崩溃转储采集仍归 W3-006；
- RAR 外部引擎路径设置页仍为 P2。

## 8. 回滚方案

- 未推送：`git reset --hard <W3-004 commit>`；
- 已推送：`git revert <W3-005 commit>`；
- 不改 C ABI v1 结构与函数；若回滚 `acx_stats`，只保留 additive 函数未接入；
- 用户断点、归档和字典文件不删除；报告导出文件由用户管理。

## 9. 交接格式

```text
STATUS: implemented（本地验证通过，待 reviewer/architect/release 复审）
BRANCH: windows-gui
ROLE: frontend-engineer + core-engineer + qa-engineer
NEXT: 独立复审 → 全量门禁 → 提交并推送 windows-gui → 远端 CI → W3-006 稳定与签核
RISKS: EXT-003 为 additive ABI；报告导出必须默认脱敏；高 DPI 需人工冒烟
```
