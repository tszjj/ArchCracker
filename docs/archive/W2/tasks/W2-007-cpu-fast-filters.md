# W2-007：CPU 快筛补全 — 设计目标

> 本文件为历史归档，仅用于追溯阶段过程与证据；当前状态以 `docs/PROJECT-GUIDE.md`、对应签核文件和现行架构文档为准。


- 状态：已合入 `main`（2026-11-27，PR #36，merge `c4cdbc2`）；设计目标已按 W2-006 合并后的接口收敛
- 日期：2026-11-27
- 门禁：属于 W2 准出项；界面之前完成
- 角色：core-engineer、reviewer；architect 复核判据边界与断点签名；release 复核 RAR 许可不变
- 分支：`feat/w2-007-cpu-fast-filters`（待创建）
- 依赖：W2-006 编码变体/严格模式/计数（**已完成，PR #33**）、W1-004 7z 首块探测、W1-009 RAR5 校验快筛、W2-005 `run_job` 任务报告；W2-008 负责全量差分语料与 1M 基准（**不作为本切片关闭的前置**）
- 范围：ZIP 安全 verifier 快筛、7z 错误分类与指标补全、RAR4 `-hp` 头加密首头可行性、严格模式/计数契约适配；不含 RAR5/7z 引擎内部重写、内容签名启发式、全量差分/1M 基准、GPU/hashcat、界面、RAR 解压/压缩、断点格式升版

> 本文定义 W2-007 的设计目标与可衡量验收。W2-PLAN §3「CPU 快筛补全」是实现目标参考；准出按本文 §8。W2-008 的全量差分/基准是本切片之后的独立证据，不阻塞本切片关闭。

## 设计目标

解决「批量任务下每个错误候选都要做完整解压或启动外部进程，吞吐被验证成本压死」的问题。当前 ZIP 与 7z 已有部分判错手段（校验字、头 CRC、首块探测），RAR5 已有 ASCII-only 校验快筛，但它们零散、未被统一计数覆盖，RAR4 也没有快筛。本切片在**不重写现有引擎判据**的前提下，把可安全否决的判据接入统一的计数/严格模式契约，补充 ZIP 的密码 verifier 快筛，收敛 7z 的错误分类，并对 RAR4 `-hp` 首头校验给出 go/no-go 结论。

达到的效果是：错误候选尽量在进程内被否决，命中仍走完整复核；每个可表示的编码变体都独立经过快筛；`--strict` 可关闭本切片全部新增判据；默认与严格模式的命中率可对照；快筛否决、完整验证与外部调用可量化。

## 1. 目标用户与使用场景

| 用户 | 场景 | 本切片为其解决什么 |
|---|---|---|
| 恢复大量错误候选的终端用户 | 一本大字典 × 多个归档，绝大多数候选是错的 | 减少 ZIP 完整解压；RAR4 `-hp` 若可行则减少外部 UnRAR 调用 |
| 中文/非 ASCII 密码用户 | 候选需按多种编码尝试 | 每个可表示编码变体都独立经过快筛，不得被错误否决 |
| QA 与审计人员 | 对比默认模式与严格模式的命中率、统计快筛否决次数 | 用计数和小语料证明「0 误杀、0 漏报」；0 误报由完整复核保证 |
| 批量任务用户 | `acx batch` 跑 20+ 包 | 每任务报告带快筛/完整验证/外部调用计数，定位异常包 |

## 2. 定位与 W2-006 的关系

**W2-006 提供「开关与基础计数」，W2-007 提供「判据与缺失指标」。** 两者职责不重叠：

- W2-006 已建立 `--strict`（关闭全部可能漏报快筛）、`--rar-no-fast-reject`（只关 RAR5 校验快筛）、`--report-stats` 与任务报告字段，并规定「快筛只否决、不产生命中」。当前 `JobStats` 包含：编码候选/尝试/跳过变体、`fast_rejected`、`external_confirmed`（仅外部命中）。
- W2-006 **没有**提供「完整验证次数」和「外部进程调用次数」；`external_confirmed` 不是调用次数。W2-007 需要新增 `full_attempted`（完整验证尝试，含 Miss/错误）与 `external_attempts`（外部进程调用），并接入单任务/批量报告。
- W2-007 沿用 `RarSession`/`SevenZSession` 现有内部判据，通过**适配器/统计契约**接入，不做「把所有私有分支重写成同一个 trait」的重构；W1-004/W1-009 的稳定路径不重写。

**接口契约（W2-007 必须遵守）**：

```text
快筛判据 = 对候选的一种「可证明只否决」的判定
  输入: 候选字节 + 归档会话状态 + 运行选项（严格/编码变体）
  输出: Reject（明确不是密码） | PassThrough（无法否决，继续完整验证）
  约束: 永不输出 Hit；命中只能由归档引擎完整复核产生

每个判据必须:
  - 受 --strict 统一关闭（含仅关 RAR5 的精细开关语义）
    例外：可证明精确、不存在漏报的判据不关闭，但必须在本任务文档中显式登记；
    当前唯一例外是 ZIP verifier（zip crate 的 check header / AES verifier），
    F5 的「否决计数为 0」只针对有漏报风险的判据
  - 写入快筛计数（按格式、按判据分别计数）
  - 若判据有可配置参数，纳入断点指纹签名；无可配置参数时不改变默认签名
```

## 3. 核心功能目标（可衡量）

| # | 功能目标 | 衡量方式 |
|---|---|---|
| F1 | 统一快筛计数/严格模式适配层，ZIP（新增）/7z/RAR5（现有）判据接入 | 三种格式的否决都进入同一统计契约，按格式/判据可区分；现有 RAR5/7z 内部判据保留，不强制重写 |
| F2 | ZIP：仅接入可证明安全的密码 verifier 判据 | 实现记录确认 `zip` crate 已在完整验证内部做同样检查，故不新增重复判据，只把其否决计入 `zip_verifier`；负例上被否决的候选经完整验证确认无正确密码；不把未认证头字段/签名启发式当可靠否决 |
| F3 | 7z：保留头 CRC/首块探测，补计数与**归档级**错误分类 | 只区分归档级「结构/损坏、I/O、不支持」；候选级 CRC/首块失败统一按 Miss/候选被拒，**不承诺**逐候选区分密码错与 payload 损坏 |
| F4 | RAR4：评估 `-hp` 头加密首头校验可行性 | 产出 go/no-go 与证据；普通 RAR4（非 `-hp`）继续外部 `UnRAR t`；若 go，不越过「不解压 RAR」边界 |
| F5 | 严格模式覆盖本切片新增判据 | `--strict` 下所有**有漏报风险**的新增判据不执行、其否决计数为 0；ZIP verifier 作为已登记的精确判据例外继续工作（见 §2） |
| F6 | 计数接入单任务与批量报告 | 报告含各判据否决数、`full_attempted`、`external_attempts`；公式见 §4.4 |

## 4. 非功能性目标

### 4.1 性能

- **P1（条件目标）**：先测 ZIP 当前基线与 `zip` crate 是否已在完整验证内部做密码 verifier；只有实测证明新增判据减少完整解压/验证成本时才宣称收益。报告必须给 before/after，不引用未实测数字。
- **P2**：快筛判定耗时相对其替代的完整验证成本可忽略；基准记录快筛耗时占比。
- **P3（条件目标，仅 RAR4 go 时）**：RAR4 `-hp` 负例的外部 UnRAR 调用次数下降，并被 `external_attempts` 计数证实；若 RAR4 no-go，P3 不适用。

### 4.2 可扩展性

- 新判据以适配器接入统一统计/严格模式契约，不改调度器、候选源或 CLI 主流程；
- 判据清单集中维护，新增判据的接入点不超过一处；
- 不为了「统一」重写引擎内部判据。

### 4.3 兼容性

- 断点格式 v2 不升版；判据配置变化通过签名文本体现，`--resume` 拒绝不匹配配置；无可配置参数的判据不改变默认签名；
- 与 W2-006 的编码变体共存：**每个可表示变体**独立经过快筛；不可表示变体计入 `skipped`，不进入验证，不属于「跳过快筛」；
- RAR5 ASCII-only 快筛边界不变，非 ASCII 候选继续回退外部。

### 4.4 可维护性与计数口径

- 判据与引擎会话分离，每个判据有独立单测，含「应否决」「应放行」「不可判定」三类用例；
- 计数与错误分类使用统一枚举，避免各格式自定义字符串；
- 计数公式：

```text
candidates      = 源候选数（水位单位）
tried           = 已完成的源候选数
variant_slots   = 每个候选去重后的变体数之和（含因不可表示而跳过的变体）
attempts        = 实际尝试的编码变体数
                = fast_rejected + full_attempted
variant_slots   = attempts + skipped
candidates <= variant_slots
full_attempted  = 进入完整验证的尝试数（含 Miss、错误；不是成功数）
external_attempts ⊆ full_attempted（RAR 外部路径；不要与 full_attempted 重复相加）
除 candidates/tried 外，各项均按编码变体尝试计数
误杀 false reject = fast_rejected 中错误拒绝了正确密码的数量；必须为 0
误报 false positive = 命中结果不是真密码；快筛不产生 Hit，完整复核保证 0
漏报 false negative = 严格/默认模式漏掉已知密码；必须为 0
```

## 5. 预期交付成果

1. 快筛适配器与统一计数契约（保留 RAR5/7z 内部判据）；
2. ZIP 安全 verifier 判据与负例验证数据（含 `zip` crate 内部重复检查的确认）；
3. 7z 计数 `full_attempted`/错误分类接入，不承诺密码错/损坏区分；
4. RAR4 `-hp` 首头校验可行性报告（go/no-go 与证据）；
5. 严格模式覆盖本切片新增判据；
6. `full_attempted` / `external_attempts` 接入 `--report-stats` 与批量任务报告；
7. 判据配置的断点签名扩展（仅可配置判据）；
8. 单测、端到端测试、小型差分语料清单；全量差分/1M 基准留 W2-008；
9. 本任务文档的实现记录与交接。

## 6. 关键约束与假设

- **正确性优先**：快筛只否决、不产生命中；任何不确定情况一律放行到完整验证。
- **7z 无认证器**：候选级 CRC/解压失败统一按 Miss/候选被拒，不做「密码错/损坏」二分；仅归档级打开/结构/I/O/不支持错误分类。
- **RAR4 范围**：仅评估 `-hp` 头加密；普通 RAR4 无等价首头校验，维持外部进程。若实现需要 RAR4 AES-128 头解密，新增依赖/许可须单独评审。
- **RAR 许可边界**：不解压 RAR、不链接或复制 UnRAR 源码、不做自研 RAR 解码；RAR4 评估越界即 no-go。
- **hashcat 不是 Cargo 依赖**：GPU 不在本切片范围。
- **命中复核路径不变**：ZIP/7z 走内置完整解压，RAR 走外部 `UnRAR t`。
- **时序**：W2-006 已完成（PR #33）；W2-008 的全量语料/差分/1M 基准在本切片之后，不阻塞 W2-007 关闭。

## 7. 里程碑规划

| 里程碑 | 内容 | 依赖 | 完成标志 |
|---|---|---|---|
| M1 契约定稿 | 适配器/计数契约、ZIP 判据清单、7z 分类、签名方案；architect 复核 | W2-006 已完成 | 本文更新为「实现中」并附接口定义 |
| M2 ZIP + 7z | ZIP verifier、7z 分类与 `full_attempted`、单测/小型负例 | M1 | ZIP 负例 0 误杀；计数可在 CLI 输出 |
| M3 RAR4 与 strict | RAR4 `-hp` go/no-go、严格模式覆盖、批量报告计数 | M2 | RAR4 结论归档；`--strict` 下新增判据否决为 0 |
| M4 小语料与基准 | 小型差分、ZIP before/after；全量 1M 留 W2-008 | M2/M3 | W2-007 证据完成；W2-008 另出全量报告 |

## 8. 验收标准（可衡量）

1. **契约统一**：ZIP/7z/RAR5 否决均进入统一统计/严格模式契约；RAR5/7z 内部实现保留，不以「无私有分支」作为验收条件；
2. **0 误杀 / 0 误报**：小型差分语料上被快筛否决的候选，经完整验证确认无一是正确密码；所有命中均经完整复核，无错误命中；
3. **0 漏报**：`--strict` 与默认模式在已知密码语料上命中率一致；
4. **RAR4 结论**：产出 `-hp` go/no-go 文档；若 go，快筛只否决且不越过许可边界；若 no-go，普通 RAR4 与 `-hp` 均继续外部进程；
5. **计数正确**：`--report-stats` 与批量报告按判据给出否决数、`full_attempted`、`external_attempts`；满足 §4.4 公式，`variant_slots >= candidates`；
6. **签名生效**：改变可配置判据参数后 `--resume` 拒绝旧断点；无可配置参数时不改变默认签名；
7. **编码共存**：W2-006 的每个可表示编码变体均独立经过快筛；不可表示变体计入 `skipped`；
8. **性能证据**：给出 ZIP before/after（若实现）与 RAR4 外部调用计数（若 go）；无未实测百分比；
9. **质量门禁**：`cargo fmt`、`clippy -D warnings`、`cargo test --workspace`、MSRV 1.89、release、cargo-deny 全绿；
10. **跨平台说明**：Windows x64 已验证；其他平台写明已验证/未验证；
11. **W2-008 边界**：全量差分/1M 基准不在本切片关闭条件内；W2-008 负责补齐并引用本切片判据清单。

## 许可与评审意见

RAR 仍只通过外部未修改的 UnRAR 进程，不解压、不链接、不复制源码；hashcat 不作为 Cargo 依赖；命中复核路径不变；许可边界相对 W1/W2 不变。`--strict` 关闭范围与 RAR4 `-hp` 可行性结论需 architect 复核，发布前由 release 复核 RAR 许可不变。无新增依赖预期；若 RAR4 评估需要新组件（如 AES 解密）须登记 `docs/licensing.md` 并单独评审。

## 实现记录（2026-11-27）

1. **统一契约**：新增 `acx_core::archive::filters`，以 `FastFilterKind`（`zip_verifier` / `sevenz_first_block` / `rar5_check_value`）与 `FilterCounts` 标识和计数判据；`ArchiveStats` / `JobStats` 增加 `full_attempted`、`external_attempts` 与 `by_filter`，并在 `job_stats()` 中按 baseline 差分汇总。所有值按编码变体计数，满足 `attempts = fast_rejected + full_attempted`、`external_attempts ⊆ full_attempted`。审阅后新增 `ArchiveSession::was_variant_skipped()`：7z 非 UTF-8 与 RAR OEM 不可表示变体由引擎标记跳过，包装层撤销其 `attempts`，避免与 `skipped` 双重计数。
2. **ZIP**：确认 `zip` crate 的 `by_index_decrypt` 已在完整解压前完成 ZipCrypto 12 字节 check header 与 AES 2 字节 verifier 检查（`archive/zip.rs:4-12`）。因此**没有新增重复判据**（无重复 KDF/解压收益，P1 收益前提不成立），改为把 `InvalidPassword` 的否决计入 `zip_verifier` 快筛桶、把通过 verifier 后进入完整读取的尝试计入 `full_attempted`。`ZipFactory` 现在共享计数器并实现 `stats()`；此前 ZIP 计数恒 0 的问题消除。该 verifier 对错误密码是精确的（不会误杀），因此 `--strict` 不关闭它——本切片未新增任何有漏报风险的 ZIP 判据。
3. **7z**：保留首块探测与完整 CRC 两级结构不变；探测否决继续计入 `sevenz_first_block`，进入完整 CRC（含头加密路径的 `Archive::read`）计 `full_attempted`。`--strict` 仍跳过探测（单测验证 `fast_rejected=0`）。候选级错误仍统一按 Miss，归档级错误分类保持原实现，未承诺逐候选区分密码错/损坏。
4. **RAR5**：现有 ASCII-only check 快筛保持不变，以 `rar5_check_value` 桶接入统一契约；外部进程每次调用前计 `external_attempts` 与 `full_attempted`，命中才计 `external_confirmed`。`--strict` / `--rar-no-fast-reject` 语义不变。
5. **RAR4**：产出 no-go 结论与证据，见 [`docs/analysis/rar4-hp-header-feasibility.md`](../../../analysis/rar4-hp-header-feasibility.md)；RAR4 含 `-hp` 继续走外部 `UnRAR t`，无新依赖。
6. **断点签名**：没有引入可配置判据参数，只复用 W2-006 已有的 encoding/strict/rar_no_fast_reject 规范化签名，schema v2 未升版，默认签名不变。
7. **CLI / 批量**：`--report-stats` 与批量每任务报告新增按判据否决数、`full attempted`、`external attempts`；旧字段文本保持兼容。
8. **测试**：新增 `archive/filters.rs` 2 个单测、ZIP 2 个、7z 2 个、RAR 1 个、`encoding.rs` 编码跳过 1 个；E2E `tests/w2_007_filters.rs` 5 个（ZIP 否决/命中、7z 默认/严格、批量字段）与 `w1_rar_external.rs` RAR 计数 1 个（本机 UnRAR 6.24 实跑通过）；调整 `w2_006_encoding.rs` 中旧的「ZIP fast rejects 恒 0」断言为契约检查。全量 `cargo test --workspace --locked` 通过（core 165）。
9. **验证记录**：质量门禁、计数公式、小型差分与实测输出见 [`docs/archive/W2/benchmarks/W2-007.md`](../benchmarks/W2-007.md)。ZIP before/after 前提不成立（crate 已做同样检查），不宣称吞吐收益；全量差分语料与 1M 基准留 W2-008；非 Windows 平台运行时未验证。

## 9. 交接

```text
STATUS: done（已合入 main，PR #36 / merge c4cdbc2；评审记录见 PR）
BRANCH: feat/w2-007-cpu-fast-filters
CHANGED: core/crates/acx-core/src/archive/{filters,mod,zip,sevenz,rar}.rs、
         core/crates/acx-core/src/job.rs、core/crates/acx-cli/src/main.rs、
         core/crates/acx-cli/examples/w1_latency.rs、
         core/crates/acx-cli/tests/w2_007_filters.rs、
         core/crates/acx-cli/tests/w2_006_encoding.rs、
         docs/archive/W2/tasks/W2-007-cpu-fast-filters.md、docs/PROJECT-GUIDE.md、
         docs/analysis/rar4-hp-header-feasibility.md
ROLE: core-engineer + reviewer；architect 复核判据边界；release 复核许可
NEXT: W2-008 补齐全量差分语料、1M 基准与 ZIP/RAR4 前后对照（若届时新增判据）
RISKS: 计数口径漂移、ZIP verifier 1/256 头碰撞导致 fast/full 分配波动、7z 头加密路径未做 probe、RAR4 始终外部调用
```
