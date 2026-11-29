# C ABI v1 兼容扩展与 V2 规划登记

- 状态：现行登记（2026-11-29；W3 已签核，EXT-001/002/003 均已实现）
- 适用范围：`core/crates/acx-ffi/include/acx.h` 及所有 FFI 绑定
- 基线：`ACX_ABI_VERSION = 1`
- 原则：**v1 冻结契约不变；v1 之外的能力单独登记；多平台完成后再规划 V2**

> 本文是 v1 之外 ABI 能力的唯一登记处。新增 additive endpoint、新结构体、新枚举值或新状态语义前，必须先在此登记，并经 architect / release 复审。
>
> “v1 之外的能力”指不在 W3-001 冻结契约内的能力，不代表 `ACX_ABI_VERSION` 要改成 `1.1` 或 `2`。当前所有扩展都仍以 ABI v1 兼容方式提供。

## 1. 冻结边界

### 1.1 v1 冻结内容

以下属于 v1 冻结契约，不得在 W3/W4 中直接改布局或改语义：

- `ACX_ABI_VERSION = 1`
- 已有结构体字段、顺序、大小、对齐：
  - `AcxConfig`
  - `AcxInput`
  - `AcxAttackSpec`
  - `AcxCallbacks`
  - `AcxStatusInfo`
  - `AcxEstimateInfo`
- 已有函数签名和成功/失败语义：
  - `acx_abi_version`
  - `acx_product`
  - `acx_version`
  - `acx_status_name`
  - `acx_create`
  - `acx_destroy`
  - `acx_start`
  - `acx_pause`
  - `acx_resume`
  - `acx_stop`
  - `acx_status`
  - `acx_estimate`
  - `acx_last_error`
- 已冻结的错误码 `0..=9`
- `reserved[]` 字段保持保留语义，不得私自填充为新字段

### 1.2 允许的 v1 兼容扩展

在不改变上述冻结内容的前提下，可以追加：

- 新函数；
- 新结构体，且带 `struct_size` 与 `version`；
- 新枚举值，追加在现有最大值之后；
- 新状态名的字符串返回；
- 不影响旧调用方的新能力。

每个扩展都必须满足：

```text
旧客户端 + 新 DLL：可运行
新客户端 + 旧 DLL：可检测并降级
不复用 reserved[] 伪装结构扩展
不修改 ACX_ABI_VERSION
```

## 2. 扩展登记表

| ID | 能力 | 类型 | 状态 | 引入切片 | 兼容机制 | 证据 |
|---|---|---|---|---|---|---|
| EXT-001 | `acx_inspect` / `AcxInspectionInfo` | 新增函数 + 新增结构体 | **已实现** | W3-003 | 独立 endpoint；结构体带 `struct_size/version`；不改 `AcxStatusInfo` | `acx.h:202`；W3-003 任务文档；C# smoke `inspect=True` |
| EXT-002 | `ACX_ERR_CHECKPOINT = 10` | 新增枚举值 | **已实现** | W3-004 | 追加在 `ACX_ERR_UNKNOWN = 9` 之后；旧绑定未知值回退 `Unknown` | `acx.h:46`；`AcxStatusMap.cs`；W3-004 测试 |
| EXT-003 | `acx_stats` / `AcxStatsInfo` | 新增函数 + 新增结构体 | **已实现** | W3-005 | 独立 endpoint；结构体自描述；能力检测失败时 GUI 隐藏统计但攻击流程继续 | `docs/archive/W3/tasks/W3-005-report-experience.md`；C/C++/C# smoke |

### 2.1 EXT-001：`acx_inspect`

用途：在不启动攻击、不返回密码或明文条目的前提下，提供归档格式、加密类型、条目数、验证目标、头加密状态等只读元数据。

兼容约定：

- 不返回密码、明文条目或日志；
- 未加密或无验证目标返回 `ACX_ERR_UNSUPPORTED`；
- 新增函数不改变 `ACX_ABI_VERSION`；
- 旧客户端不调用该函数即可保持原行为。

### 2.2 EXT-002：`ACX_ERR_CHECKPOINT`

用途：把断点签名、工具版本、水位或总候选数不匹配，从通用 `ACX_ERR_INTERNAL` 中拆出，供 GUI 做分类提示。

兼容约定：

- 追加枚举值 `10`，不重排已有枚举；
- 旧客户端遇到未知值应回退为 `Unknown`，不得崩溃；
- 新 GUI 用该状态显示“断点已被拒绝”分类；
- 不改变任何结构体布局。

### 2.3 EXT-003：`acx_stats` / `AcxStatsInfo`

用途：向 GUI 暴露 `acx_core::job::JobStats` 的只读快照，支持 Run 屏统计与 Result 报告。

计划字段：

```c
typedef struct AcxStatsInfo {
  uint32_t struct_size;
  uint32_t version;
  uint64_t elapsed_ms;
  uint64_t tried;
  uint64_t completed_through;
  uint64_t total;
  uint64_t encoding_attempts;
  uint64_t encoding_candidates;
  uint64_t encoding_variants_skipped;
  uint64_t fast_rejected;
  uint64_t zip_verifier;
  uint64_t sevenz_first_block;
  uint64_t rar5_check_value;
  uint64_t full_attempted;
  uint64_t external_attempts;
  uint64_t external_confirmed;
  uint64_t reserved[8];
} AcxStatsInfo;

AcxStatus acx_stats(const AcxHandle* handle, AcxStatsInfo* info);
```

兼容约定：

- `ACX_ABI_VERSION` 仍为 `1`；
- `AcxStatusInfo` / `AcxEstimateInfo` 布局不变；
- 调用方必须设置 `struct_size` 与 `version = 1`；
- 未知版本返回 `ACX_ERR_INVALID_ARG` 或 `ACX_ERR_UNSUPPORTED`；
- GUI 必须能力检测；旧 DLL 无该符号时隐藏统计，不阻断攻击；
- 统计事实源仍是 `core`，FFI 只做结构复制，不二次推算；
- W3-005 实施前需 architect 复审 ABI 边界，release 复审 C/C++/C# smoke 覆盖。

## 3. 新扩展登记流程

任何 v1 之外的 ABI 能力必须按以下顺序进入：

1. 在本文登记 ID、用途、类型、兼容机制和验证方式；
2. 更新 `acx.h`，保持已有结构、函数、错误码不变；
3. 更新 Rust FFI 实现与 C# 绑定；
4. 更新 C99 / C++17 header smoke 与 C# P/Invoke smoke；
5. 更新 W3 任务文档和 `docs/PROJECT-GUIDE.md`；
6. reviewer 审正确性，architect 审 ABI 边界，release 审兼容与许可；
7. 远端 CI 全绿后标记状态从“计划中”改为“已实现”。

未登记的新 ABI 能力不得合入 `windows-gui` 或 `main`。

## 4. V2 规划原则

V2 不是为逐个 additive extension 升级，而是在多平台开发完成、需要破坏性 reorganize 时统一规划。

### 4.1 V2 启动条件

仅在以下条件满足后才启动 V2 设计：

1. Windows x64 GUI 与 CLI 完成 W3 验收；
2. Android JNI 入口实际实现并通过运行时验证；
3. HarmonyOS NAPI 入口实际实现并通过运行时验证；
4. `AcxInput` 的 `path/fd/uri` 三种形态都有真实平台证据；
5. sidecar 崩溃隔离或跨进程执行形成稳定需求；
6. 现有 v1 + extensions 已无法承载新能力，必须改布局、改语义或重排错误模型。

### 4.2 V2 可能处理的内容

仅作为候选，不进入当前实现：

- 统一跨平台错误分类与稳定数值码；
- 结构化 callback payload，替代多个独立 callback；
- batch / job queue 的 ABI 化；
- 长生命周期句柄与跨进程控制权语义；
- 统计、报告、诊断字段的一次性布局重整；
- 32/64 位与不同 ABI 对齐的系统性定义。

### 4.3 V2 禁止事项

在 V2 正式设计批准前，禁止：

- 把新字段塞进 v1 `reserved[]`；
- 修改 `AcxAttackSpec` / `AcxStatusInfo` / `AcxEstimateInfo` 的字段含义；
- 复用或重排 `0..=9` 错误码；
- 仅因新增 additive function 就把 `ACX_ABI_VERSION` 改成 2。

## 5. 与 W3 准出标准的关系

W3 准出仍按 `docs/W3-PLAN.md` §4：

- v1 冻结契约保持；
- additive extensions 必须有 smoke 与绑定测试；
- 未实现的能力必须标注“计划中”，不得写成 v1 已完成；
- V2 只能作为后续计划，不得写入 W3-SIGNOFF 的完成项。

## 6. 交接格式

```text
ABI_BASELINE: v1
ABI_VERSION_VALUE: 1
EXTENSIONS: EXT-001(acx_inspect, implemented), EXT-002(ACX_ERR_CHECKPOINT, implemented), EXT-003(acx_stats, implemented)
V2_POLICY: start after Windows/Android/HarmonyOS runtime evidence and only for breaking reorganization
NEXT: W3-006 stability/signoff; V2 only after multi-platform runtime evidence
```
