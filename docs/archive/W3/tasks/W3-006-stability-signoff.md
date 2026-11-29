# W3-006：稳定性、崩溃隔离与 W3 签核 — 阶段目标

> 本文件为历史归档，仅用于追溯阶段过程与证据；当前状态以 `docs/PROJECT-GUIDE.md`、对应签核文件和现行架构文档为准。


- 状态：已验收（2026-11-29，`windows-gui`；本地验证与三方复审 APPROVE，PR #41 CI 7/7 run `46228197383`）
- 分支：`windows-gui`
- 前置基线：`windows-gui @ 47f6a89`（W3-001…W3-005 已实现并推送）
- 角色：release-engineer 主责，frontend-engineer 支持，reviewer / architect 评审
- 依据：`docs/W3-PLAN.md` §3 W3-006、§4 唯一准出标准；`docs/W2-SIGNOFF.md` 与 `docs/W3-SIGNOFF.md` 的签核口径；`docs/ABI-EXTENSIONS.md`

> 本文定义 W3-006 的阶段目标与执行顺序。W3 是否准出只按 `docs/W3-PLAN.md` §4 与最终 `docs/W3-SIGNOFF.md`，不以本阶段的局部任务清单替代。

## 1. 目标

W3-006 不扩展用户功能，而是把 W3-001…W3-005 的成果收敛成可签核证据：

```text
稳定性证据 → 隐私边界 → CI 证据 → 许可复核 → 三方评审 → W3-SIGNOFF → 合并 main
```

完成后应能回答：

- 进程内 DLL 是否仍是唯一主路径，sidecar 是否只配置不实现；
- 长任务 UI 是否不阻塞，取消请求是否可观察且 ≤200 ms，进度是否 ~10 Hz；
- 连续运行与大归档场景是否有记录；
- 日志、报告、诊断信息是否默认不含完整密码；
- Rust / C / C++ / C# / GUI 的所有门禁是否在同一 PR 上全绿；
- W3 准出八条是否逐条有证据，未验证项是否显式保留。

## 2. 范围与非目标

### 2.1 范围

- sidecar 开关与配置预留：默认值、配置模型、UI 只读/禁用说明、文档边界；
- 崩溃/诊断边界：结构化诊断记录、脱敏规则、错误码/版本/ABI 信息；
- 性能与 UI 冒烟：长任务、连续运行、取消延迟、进度刷新、窗口交互；
- CI 与远端证据：W3-005/W3-006 新代码开 PR 到 `main`，7 个 job 全绿；
- 许可与依赖复核：RAR 外部边界、hashcat 非依赖、无新不兼容依赖；
- 状态同步：`W3-PLAN.md`、`PROJECT-GUIDE.md`、`W3-SIGNOFF.md`、任务文档；
- 最终 reviewer / architect / release 评审与 GO/NO-GO 结论。

### 2.2 非目标

- 真实 sidecar 子进程、跨进程 crash isolation（P2）；
- W4 安装包、代码签名、随包 UnRAR/hashcat；
- Android JNI、HarmonyOS NAPI 工程和运行时；
- GPU/hashcat 实测；
- 新攻击模式、新 ABI 能力、报告格式扩展；
- 把 W2 未验证项表述为已完成。

## 3. 执行顺序

| 里程碑 | 内容 | 完成标志 |
|---|---|---|
| M1 | sidecar 配置预留 | 默认关闭；配置存在但不启动进程；UI/文档明确“W3 不实现真实 sidecar” |
| M2 | 诊断边界 | 诊断记录只含版本、ABI、状态码、脱敏日志摘要；单测断言无密码原文/hex/base64 |
| M3 | 性能/UI 冒烟 | 长任务、连续运行、取消 ≤200 ms、进度 ~10 Hz、高 DPI / zh-en / 深浅色记录完整 |
| M4 | 门禁与许可 | 本地六项 Rust 门禁 + C/C++/C# smoke + GUI build + 77+ 桌面测试；依赖清单无新增 |
| M5 | 远端 CI | windows-gui → main 新 PR；Rust 6 job + ffi-smoke 全绿；run id 写入 `W3-SIGNOFF.md` |
| M6 | 三方评审 | reviewer / architect / release 出具 APPROVE；无未关闭 P0/P1 |
| M7 | 签核与状态同步 | `W3-SIGNOFF.md` 给出 GO/NO-GO；计划与指南状态一致；允许合并 main |

## 4. 关键设计决策

### 4.1 sidecar：只预留，不实现

- 进程内加载 `acx.dll` 是 W3 唯一主路径；
- sidecar 仅作为配置字段、默认值与文档说明存在；
- UI 不得提供会启动真实子进程的按钮；
- 配置变更不得影响当前 job、checkpoint 签名或统计口径；
- P2 实现真实 sidecar 时必须重新做架构评审。

### 4.2 诊断：结构化、脱敏、可复核

诊断记录允许包含：

- 产品版本、git commit、ABI version；
- `AcxStatusKind`、native error code、错误分类；
- 归档格式、攻击模式、checkpoint 状态；
- 脱敏后的日志尾部。

诊断记录禁止包含：

- 密码原文、UTF-8 bytes、hex、base64、URL-safe base64；
- 字典内容、候选列表；
- 完整环境变量、命令行明文参数；
- 未经脱敏的 native `last_error`。

不主动生成 OS minidump；如外部崩溃工具产生 dump，W3 文档只声明应用日志/报告不含密码，不对外部 dump 内容作保证。

### 4.3 性能/UI 冒烟

必须留下可复核记录：

| 项 | 目标 | 记录方式 |
|---|---|---|
| 取消延迟 | 用户点击 Stop 到 UI 观察 ≤200 ms | 测试时间戳 + 日志 |
| 进度刷新 | ~10 Hz，UI 不被 native 回调淹没 | callback 计数 + 测试 |
| 长任务 | 运行中可切换 Tab、查看统计、滚动日志、无模态 | 手动冒烟记录 |
| 连续运行 | Found/NotFound/Stopped 后回 Setup 再次启动 | 自动化测试 + 手动记录 |
| 大归档 | 至少一个流式大条目样本 | 计时、RSS、结果一致性 |

如果某环境无法执行，必须在 `W3-SIGNOFF.md` 写为未验证，不得补写为 PASS。

### 4.4 CI 与准出证据

- 本地结果不能替代远端 CI；
- W3-005/W3-006 代码必须在新 PR 上跑完整 CI；
- 需要记录 PR 编号、run id、7 个 job 状态；
- 若 CI 因基础设施失败，需重跑并保留最终成功 run；
- W3-SIGNOFF 中“远端 CI”门只有在同一 HEAD 全绿后才可勾选。

## 5. 审计与限制影响

### 5.1 审计项闭合

| ID | 关联 | 处理 |
|---|---|---|
| AUDIT-ENG-02 | windows-gui PR CI 7/7 | **已满足**：PR #41 run `46228197383` 7/7 |
| AUDIT-ENG-01 | GNU/MSVC 发布产物口径 | CI 双工具链编译/测试通过；正式发布产物口径留 W4 |
| AUDIT-ENG-06 | 打包 strip | 不打包；W4 处理 |
| AUDIT-FFI-03 | 统计 ABI | EXT-003 `acx_stats` 已实现；远端 CI 待新 PR |
| AUDIT-CLI-07 | 工具条件 skip | 差分测试显式 skip；记录工具版本与 skip 原因 |
| W2-SIGNOFF 未验证项 | 移动端/非 Windows/1M 对照等 | 原样继承，不得写成完成 |

### 5.2 已知非阻塞限制

- sidecar 真进程与崩溃隔离留 P2；
- W4 之前无正式安装包、代码签名和随包引擎；
- Android/HarmonyOS 运行时未验证；
- Windows 10/11 双版本高 DPI 冒烟需人工执行并记录；
- RAR 运行时仍依赖机器上的 UnRAR 或显式 `ACX_UNRAR`。

## 6. 验收标准

1. sidecar 默认关闭，且代码与 UI 均无真实子进程启动路径；
2. 诊断记录脱敏测试通过，日志/报告/诊断导出不含密码原文、hex、base64；
3. 取消请求 ≤200 ms、进度 ~10 Hz、连续运行与大归档冒烟有证据；
4. 本地 Rust / C / C++ / C# / GUI 全部门禁通过；
5. W3-005/W3-006 新 PR 远端 CI 7/7 全绿；
6. 许可复核无新增不兼容依赖，hashcat 非 Cargo 依赖，RAR 仍为外部边界；
7. reviewer / architect / release 均为 APPROVE；
8. `docs/W3-SIGNOFF.md` 逐条给出结论，列出未验证项并给出 GO/NO-GO。

## 6.1 实现记录

- M1：sidecar 配置继续由 `ACX_DESKTOP_SIDECAR` 加载，UI 改为只读 CheckBox + 明确说明；没有任何子进程启动路径；
- M2：新增 `DiagnosticSnapshot` / `DiagnosticFormatter` 与“导出诊断信息”，只输出版本、ABI、状态码、错误分类、归档格式、攻击模式、checkpoint 状态、脱敏日志尾部；
- M3：新增停止延迟观测、原生停止 ≤200 ms 断言、2 MiB 流式条目命中冒烟；复用 ~10 Hz 节流、连续运行与无障碍测试；
- M4：本地 Rust fmt / clippy / test / MSRV / cargo-deny / release、C99/C++17 header smoke、C# P/Invoke smoke、GUI build 全绿；
- M5：桌面测试 **87 passed / 0 failed / 0 skipped**。

### 6.2 稳定性记录

| 项 | 证据 |
|---|---|
| 取消延迟 | fake 25 ms 停止测试记录 UI 观测；原生 stop→resume→hit 测试中显式断言请求 ≤200 ms |
| 进度刷新 | `CallbackThrottleTests` 覆盖首帧、100 ms 节流、终态快照 |
| 连续运行 | W3-003/004 的 Found/Stopped 后回 Setup 再启动测试 |
| 大归档 | 2 MiB ZipCrypto 条目流式命中测试，验证统计快照与 <60 s 完成 |
| 隐私 | `W3_006StabilityTests` 断言诊断导出不含密码原文、hex、base64 |
| 高 DPI / 主题 / 语言 | Avalonia 高 DPI 属性与 zh/en、深浅色切换沿用现有实现；人工双 Windows 版本冒烟仍列为未验证 |

## 7. 回滚方案

- 未推送：`git reset --hard <W3-005 commit>`；
- 已推送：`git revert <W3-006 commit>`；
- sidecar 配置回滚不影响 DLL 加载和已有 checkpoint；
- 不删除用户归档、字典、checkpoint 和导出报告；
- 若远端 CI 失败，先修复或 revert，签核文件结论必须回到 NO-GO。

## 8. 交接格式

```text
STATUS: signed-off（GO 有条件签核；PR #41 CI 7/7）
BRANCH: windows-gui
ROLE: release-engineer + frontend-engineer + reviewer + architect
NEXT: 合并 main → 回填 merge commit → W4 安装包/签名/随包交付准备
RISKS: 远端 CI 需新 PR；高 DPI/长任务需人工证据；sidecar 真进程明确不在 W3 范围
GATE: W3 准出只按 W3-PLAN §4 + W3-SIGNOFF，不按本阶段局部任务清单
```
