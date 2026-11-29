# W4 阶段目标划分（计划）

- 状态：计划稿（2026-11-29）；W3 已签核 GO（有条件），W4 待启动
- 基线：`main @ 7e10d8b`；上游证据见 [`W3-SIGNOFF.md`](W3-SIGNOFF.md)
- 工作规则：从最新 `main` 创建短生命周期分支；**一分支一目标、一 PR 一目标**；阶段任务完成后可直接创建 PR，合并 `main` 前必须取得用户二次确认
- 平台：Windows 10/11 x64；Linux/macOS/Android/HarmonyOS 继续 Deferred
- 设计依据：[`ADR-0004`](adr/0004-bundled-engines.md)、[`roadmap.md`](roadmap.md) W4、[`windows-plan.md`](windows-plan.md) §7、[`licensing.md`](licensing.md)
- W4 产出：`docs/W4-SIGNOFF.md`；本文只是目标与准出依据，**最终结论只以签核文件为准**

> W4 的目标不是新增攻击能力，而是把已验收的 CLI/GUI 变成可安装、可签名、可卸载且许可清楚的单一 Full 版。代码、测试与直接相关文档可属于同一 PR；其他目标必须另开分支/PR，不得顺手混入。

## 1. W4 目标

1. 发布单一 Windows Full 安装包，不分 Lite/Full，不依赖用户预先安装 WinRAR 或 GPU 驱动。
2. 按固定 manifest 随包未修改 `UnRAR.exe` 与 hashcat 二进制，附许可证、版本和 SHA-256；不随包 `WinRAR.exe`、`Rar.exe`、CUDA/HIP/OpenCL 运行时或 GPU 驱动。
3. 安装包支持安装、升级、卸载；便携模式作为独立可验证产物，不混入选定安装包目标。
4. 建立代码签名与发布验证流程；无正式证书时只能发布明确标注的测试签名版，不得把“已签名”写成完成。
5. 首次启动显示授权边界提示；引擎发现顺序按 ADR-0004 执行，缺失或哈希不匹配时明确报错，CPU 路径始终完整可用。
6. 崩溃信息、日志和诊断默认脱敏；不记录完整密码、hex、base64 或候选内容。
7. 在 Windows 10/11 x64 干净环境完成安装→启动→恢复→结果→卸载冒烟；没有 GPU、没有 hashcat 或没有外部引擎时必须给出正确降级/错误提示。
8. 修复 W3 签核中可在 W4 关闭的验证缺口；无法关闭的继续列入 W4-SIGNOFF，不得写成完成。

## 2. 切片与一 PR 一目标

每个切片从最新 `main` 单独开分支，合并后立即删除。下表是 PR 目标边界，不是实现细节；若某 PR 中发现独立问题，记录为后续切片。

| 切片 | 分支 | 单一目标 | 主要产物 | 不与以下内容合并 |
|---|---|---|---|---|
| W4-001 | `feat/w4-engine-manifest` | 建立随包引擎 manifest 与许可清单 | `third_party/manifest.json`、版本/来源/SHA-256、许可证与第三方声明、校验脚本 | 安装器代码、签名、GUI |
| W4-002 | `feat/w4-engine-discovery` | 实现随包引擎发现、校验与 CPU 回退 | canonical 发现顺序、`ACX_UNRAR`/`ACX_HASHCAT` 覆盖、哈希失败硬报错、缺失提示、CPU fallback 测试 | 安装包、首次启动 UI、GPU 性能承诺 |
| W4-003 | `chore/w4-release-build` | 确定发布构建产物口径 | release profile、strip/符号策略、CLI/ABI/GUI 产物清单、CI artifact | 安装包组装、代码签名 |
| W4-004 | `feat/w4-installer` | 生成单一 Full 安装包 | Inno Setup 安装/升级/卸载，随包二进制与许可文件布局，便携模式评估记录 | 签名、首次启动、引擎实现 |
| W4-005 | `chore/w4-code-signing` | 建立 Authenticode 签名与验证流程 | 签名脚本/流水线、证书秘密配置说明、签名验证、SmartScreen/Defender 处理记录 | 安装器逻辑、许可清单 |
| W4-006 | `feat/w4-first-run` | 实现首次启动授权与引擎健康提示 | 授权确认、引擎版本/状态展示、GPU 不可用时 CPU 提示、错误分类复用 | 安装包构建、崩溃转储 |
| W4-007 | `feat/w4-crash-privacy` | 建立崩溃诊断与隐私边界 | 可选 dump、脱敏日志尾部、崩溃元数据、诊断导出约束、隐私测试 | sidecar 真进程、GUI 重构 |
| W4-008 | `docs/w4-clean-machine-evidence` | 完成干净机器验收证据 | Windows 10/11 双版本安装/运行/卸载记录、无 GPU/无 hashcat/无 UnRAR 降级记录、截图与命令输出 | 新功能实现 |
| W4-009 | `docs/w4-signoff` | 形成 W4 签核结论 | `docs/W4-SIGNOFF.md`、G1–G8 证据、未验证项、GO/NO-GO | 功能修补；发现问题另开 PR |

## 3. 实现目标（参考）

### W4-001：随包引擎 manifest 与许可

- Role: release-engineer + architect
- Scope: `third_party/`、`docs/licensing.md`、`THIRD_PARTY_NOTICES.md`、校验脚本
- Inputs: ADR-0004、UnRAR license、hashcat MIT/第三方声明
- Acceptance:
  - manifest 固定 UnRAR/hashcat 版本、来源 URL、SHA-256、许可文本路径；
  - 仓库不提交外部二进制；
  - 校验脚本能验证下载包和随包文件哈希；
  - `cargo tree`/`Cargo.lock` 不含 hashcat/CUDA/HIP/OpenCL 绑定。
- Out of scope: 安装器、运行时下载、自动更新、GPU 性能承诺。

### W4-002：引擎发现与 CPU 回退

- Role: core-engineer + frontend-engineer + qa
- Scope: 外部引擎发现、版本校验、状态映射、UI 错误呈现、测试
- Inputs: ADR-0004 §9、`tasks/W2-001-hashcat-spike.md`
- Acceptance:
  - 发现顺序：随包校验 → `ACX_UNRAR`/`ACX_HASHCAT` → WinRAR 安装位置 → `PATH` → 用户指定；
  - 随包哈希不匹配明确报错，不静默回退到来源不明程序；
  - 无 GPU/无 hashcat 时 CPU 路径完整可用；
  - RAR 引擎缺失不报告为“密码错误”。
- Out of scope: hashcat 后端性能达标证明；该问题由 W2-001 解除条件单独评审。

### W4-003：发布构建产物

- Role: release-engineer
- Scope: Cargo release profile、构建脚本、CI artifact、产物清单
- Acceptance:
  - 明确 MSVC/GNU 口径、strip 与符号保留策略；
  - 不把源码、语料、样本、密钥或临时产物打进发布包；
  - CI artifact 可复核版本与目标平台。
- Out of scope: Inno Setup 组装和签名。

### W4-004：安装包

- Role: frontend-engineer + release-engineer
- Scope: Inno Setup 工程、安装/升级/卸载、文件布局、便携模式评估
- Inputs: W4-001 manifest、W4-003 产物清单
- Acceptance:
  - 单一 Full 安装包含 `acx.exe`、`acx.dll`、GUI、LICENSE/NOTICE/第三方声明和随包引擎；
  - 普通用户权限可安装/运行/卸载；升级不丢失用户配置；
  - 不随包 WinRAR/GPU 驱动；无运行时联网下载。
- Out of scope: 代码签名、首次启动交互。

### W4-005：代码签名

- Role: release-engineer
- Scope: 签名脚本、CI secret、验证命令、误报处理记录
- Acceptance:
  - 安装包 Authenticode 签名可验证；
  - 证书/私钥不入库；
  - 无正式证书时产物明确标注“测试签名版”，并在 W4-SIGNOFF 列为未验证/条件项；
  - 记录 Defender/SmartScreen 检查和误报提交路径。
- Out of scope: 获取证书、对外发布渠道。

### W4-006：首次启动与引擎健康

- Role: frontend-engineer
- Scope: 首次授权提示、引擎状态、CPU 回退提示
- Acceptance:
  - 首次启动明确“仅用于本人或已授权归档”；
  - 显示实际引擎路径与状态，不展示可注入的任意命令；
  - GPU/外部引擎不可用时提示原因并保留 CPU 操作。
- Out of scope: 遥测、强制更新、在线授权。

### W4-007：崩溃诊断与隐私

- Role: frontend-engineer + release-engineer + reviewer
- Scope: dump 开关、日志/诊断脱敏、崩溃元数据
- Acceptance:
  - 默认不记录完整密码、候选字节、hex/base64；
  - dump 只在用户明确启用时生成，路径和保留策略清楚；
  - 诊断导出仍只含版本、ABI、状态码、错误分类和非敏感运行状态。
- Out of scope: sidecar 真进程；该能力继续列 P2，除非单独 ADR/切片决定启动。

### W4-008：干净机器验收

- Role: qa-engineer + release-engineer
- Scope: Windows 10/11 x64 干净环境冒烟证据
- Acceptance:
  - 安装→启动→授权→拖放→恢复→复制/报告→卸载；
  - 普通用户权限；高 DPI、zh/en、键盘/读屏基础；
  - 无 GPU、无 hashcat、无 UnRAR 三种降级场景；
  - 截图、命令、版本、run id 可追溯。
- Out of scope: 1M×1GB 性能矩阵与完整兼容性矩阵，继续归 W5。

### W4-009：签核

- Role: reviewer / architect / release-engineer
- Scope: `W4-SIGNOFF.md`
- Acceptance:
  - §4 八条准出标准逐条勾选；
  - 所有未验证项显式保留；
  - 给出 GO / NO-GO。
- Out of scope: 在签核 PR 中修功能；发现问题另开分支/PR。

## 4. 准出标准（唯一）

以下八条是 W4 唯一准出依据；§3 的实现目标只是参考。

| 门 | 准出条件 | 证据来源 |
|---|---|---|
| G1 单一 Full 与安装 | Windows 10/11 x64 可安装、运行、升级、卸载；无 Lite/Full 分层 | W4-004/W4-008 安装包与干净机器记录 |
| G2 外部引擎与许可 | UnRAR/hashcat 版本、来源、SHA-256、许可证齐全；未修改；不随包 WinRAR/GPU 运行时；Cargo 依赖干净 | W4-001 manifest、`licensing.md`、release 审计 |
| G3 发现与回退 | ADR-0004 canonical 顺序成立；哈希不匹配不静默回退；无 GPU/hashcat/UnRAR 时行为正确 | W4-002/W4-008 测试与冒烟记录 |
| G4 发布产物与签名 | 产物口径、strip/符号策略明确；签名或明确标注测试签名；证书不入库 | W4-003/W4-005 CI artifact、签名验证 |
| G5 隐私与诊断 | 日志、报告、dump/诊断不泄露密码；首次启动授权提示存在 | W4-006/W4-007 测试与人工记录 |
| G6 质量门禁 | 本地 Rust/C/C++/C#/GUI 全绿；相关 PR 远端 CI 全绿；文档链接无断裂 | 各 PR run id、`git diff --check`、链接检查 |
| G7 可追溯证据 | 每个 PR 单一目标、合并 `main` 的二次确认记录、评审意见、产物版本和 SHA-256 可追溯 | PR 描述、reviewer/architect/release 意见、用户确认消息 |
| G8 签核文件 | `W4-SIGNOFF.md` 逐条给出 PASS/FAIL/未验证与 GO/NO-GO；无 P0/P1 | W4-009 |

## 5. 工作顺序与依赖

```text
W4-001 manifest/许可
   ├─► W4-003 发布产物 ──► W4-004 安装包 ──► W4-005 签名 ──────┐
   └─► W4-002 引擎发现/回退 ──► W4-006 首次启动 ─────────────┤
                                                                ├─► W4-008 干净机器验收 ──► W4-009 签核
W4-007 崩溃隐私 ─────────────────────────────────────────────┘
```

W4-008 汇聚 W4-002/W4-004/W4-005/W4-006/W4-007 的证据后才可执行，不依赖单一前置切片。

顺序约束：

1. W4-001 是随包和许可门禁前置；未完成不得声明 Full 安装包就绪；
2. W4-002 的 CPU fallback 必须在安装包验收前成立；
3. W4-005 可以在 W4-004 产物稳定后独立推进，但不得与安装器逻辑混 PR；
4. W4-008 只能在安装器、签名与引擎回退产物确定后执行；
5. W4-009 只能在所有证据归档后创建。

## 6. W3 遗留项继承

| W3 未验证项 | W4 处理 |
|---|---|
| Windows 10/11 双版本人工启动/高 DPI | W4-008 必须形成独立记录 |
| 1 GB GUI 长任务人工压力测试 | 继续列 W5；不得在 W4 写成完成 |
| sidecar 真进程与跨进程崩溃隔离 | 继续列 P2；W4-007 只做脱敏诊断与可选 dump |
| GNU/MSVC 发布产物口径、strip | W4-003 关闭 |
| 随包 UnRAR/hashcat、manifest、签名、安装包 | W4-001…W4-005 关闭 |
| Android/HarmonyOS、`path/fd/uri` 多形态运行时 | 继续 Deferred，V2 前规划 |
| W2 的 1M 对照、7z/RAR 1M、非 Windows、1 GB 尾延迟 | 继续继承，W4 不冒充完成 |

## 7. 风险登记

| 风险 | 影响 | 缓解 |
|---|---|---|
| 外部引擎许可/哈希变更 | 发布阻塞 | manifest 固定版本，发布前重跑校验与许可复核 |
| 证书或签名流水线不可用 | 无法形成正式签名版 | 明确标注测试签名；W4-SIGNOFF 写条件项，不冒充正式发布 |
| hashcat/GPU 矩阵不足 | 无法承诺 GPU 加速 | W2-001 单独 go/no-go；默认 CPU 完整可用，不写性能承诺 |
| 安装包误报 | 用户无法安装 | Defender/SmartScreen 流程、签名、误报提交记录 |
| 崩溃 dump 泄露敏感数据 | 隐私风险 | 默认关闭、脱敏测试、用户显式启用、诊断边界复核 |
| 范围漂移 | 一 PR 多目标、评审困难 | 发现独立问题另开分支/PR；阶段任务完成后直接创建 PR，但合并 `main` 前必须二次确认 |

## 8. W5 边界

以下内容不属于 W4，不得混入 W4 PR：

- 1M×1GB、多格式、多线程与 KDF 完整性能矩阵；
- 模糊测试与恶意归档兼容性矩阵；
- 完整 Windows 10/11 版本/硬件/驱动矩阵；
- Android JNI、HarmonyOS NAPI 与 `path/fd/uri` 运行时；
- ABI V2；
- sidecar 真进程与跨进程崩溃隔离。

## 9. 交接

```text
STATUS: planned
BASELINE: main @ 7e10d8b
ROLE: release-engineer + frontend-engineer + core-engineer + qa + reviewer + architect
NEXT: W4-001 third_party manifest/许可（单独分支、单独 PR；创建 PR 无需询问，合并 main 前二次确认）
GATE: W4 准出只按本文 §4 + W4-SIGNOFF，不按局部任务清单自动判定
```
