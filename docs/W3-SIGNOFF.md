# W3 阶段签核

- 状态：**已签核 / GO（有条件签核）**
- 日期：2026-11-29
- 评审编号：W3-EXIT-REVIEW-2026-11-29
- 签核范围：`docs/W3-PLAN.md` §4 八条唯一准出标准；`docs/archive/W3/tasks/W3-006-stability-signoff.md`
- 功能基线：`windows-gui @ 9fc5964`（PR #41；W3-001…W3-006 已实现）
- CI 证据：
  - PR [#41](https://github.com/tszjj/ArchCracker/pull/41) run [`46228197383`](https://github.com/tszjj/ArchCracker/actions/runs/46228197383) **7/7 成功**，覆盖 W3-001…W3-006；
  - 前序 PR #40 合并 run [`46178149170`](https://github.com/tszjj/ArchCracker/actions/runs/46178149170) 7/7，覆盖 W3-001…W3-004；
  - 本地 Rust 六项门禁、C99/C++17 header smoke、C# P/Invoke smoke、GUI build、87 个桌面测试全绿。
- 当前结论：**GO（有条件签核）**。八条唯一准出标准均有当前 HEAD 证据；条件仅为下文显式列出的未验证项，不再把 W4/W5 事项写成完成。

## 0. 签署规则

- 每个准出门以 PR #41 当前 HEAD `9fc5964` 和同一 run `46228197383` 为可复核证据；
- 未验证项必须保留，不能通过同义改写表述为完成；
- 条件项不属于 W3 功能开发阻塞项；若任一硬门槛失败，结论回到 NO-GO；
- 合并后只回填 merge commit，不改变 GO 结论。

## 1. 准出清单

| 门 | 标准 | 结论 | 证据 |
|---|---|---|---|
| G1 C ABI v1 冻结 | `acx.h` 版本化，攻击/回调/状态/估算覆盖 W2，C/C# smoke 通过 | ✅ PASS | `ACX_ABI_VERSION=1`；PR #40 / #41 CI；`EXT-001` inspect、`EXT-002` checkpoint、`EXT-003` stats 均为 additive；C99/C++17/C# smoke 全绿 |
| G2 GUI 主流程 | Windows 10/11 x64 可启动，Setup/Run/Result 可用 | ✅ PASS（限定当前 Windows x64） | W3-002/003 三屏与 native 差分；当前 Windows x64 开发环境已验证；Windows 10/11 双版本人工记录列为未验证 |
| G3 格式与模式 | ZIP/7z/RAR 各一个已知密码样本；字典/掩码/暴力/混合与 CLI 一致 | ✅ PASS | W3-003/004 桌面 native 差分；RAR 使用显式 `ACX_UNRAR`；87 个桌面测试，PR #41 CI 7/7 |
| G4 控制/统计/报告 | 暂停/停止/进度/ETA/错误分类/断点/统计报告符合 W2 语义 | ✅ PASS | W3-004 checkpoint resume；W3-005 `acx_stats`、报告、脱敏；W3-006 停止延迟与大条目冒烟；PR #41 CI 7/7 |
| G5 性能/UI/无障碍 | UI 不阻塞；取消 ≤200 ms；进度 ~10 Hz；高 DPI、zh/en、键盘/可访问名称可用 | ✅ PASS（自动化）/ 条件未验证 | ~10 Hz 节流测试；原生 stop ≤200 ms 断言；连续运行与 2 MiB 大条目测试；zh/en、自动化名称与键盘测试已覆盖；高 DPI 人工记录未验证 |
| G6 隐私/许可 | 日志/报告/崩溃信息默认不含密码；RAR 外部；hashcat 非依赖；无新不兼容依赖 | ✅ PASS | W3-005 日志/报告脱敏；W3-006 诊断导出脱敏；依赖/许可无变化，RAR/hashcat 边界不变；release APPROVE |
| G7 远端 CI | Rust 6 job + Windows `ffi-smoke` 全绿 | ✅ PASS | PR #41 run `46228197383`：cargo-deny、macOS、MSRV 1.89、Ubuntu、Windows MSVC、Windows GNU、ffi smoke 全绿 |
| G8 签核文件 | 准出项逐条勾选，结论 GO/NO-GO，未验证项显式列出 | ✅ PASS | 本文件已完成；reviewer / architect / release 均 APPROVE；未验证项见 §4 |

**统计：PASS 8、PENDING 0、FAIL 0。**

## 2. 阶段产物证据

| 切片 | 产物 | 状态 | 证据 |
|---|---|---|---|
| W3-001 C ABI v1 | `acx.h` v1、FFI 薄层、回调/状态/错误、C/C# smoke | 已验收 | PR #40；`docs/archive/W3/tasks/W3-001-cabi-v1.md` |
| W3-002 Avalonia 骨架 | MVVM、NativeBridge、SafeHandle、主题/i18n、DLL 校验 | 已验收 | PR #40；`docs/archive/W3/tasks/W3-002-avalonia-shell.md` |
| W3-003 Setup/Run/Result | ZIP+字典垂直切片、三屏、native 差分、连续运行修复 | 已验收 | 35 tests；PR #40 run `46141238867` / `46178149170` |
| W3-004 攻击模式与恢复 | 四模式、估算门禁、encoding/strict、checkpoint/resume | 已验收 | 61 tests；PR #40 run `46178149170`；`docs/archive/W3/tasks/W3-004-attack-modes-recovery.md` |
| W3-005 报告体验 | `acx_stats`、统计报告、错误分类、日志脱敏、无障碍 | 已验收 | 77 tests；PR #41 run `46228197383`；`docs/archive/W3/tasks/W3-005-report-experience.md` |
| W3-006 稳定与签核 | sidecar 配置、诊断边界、停止延迟、大条目冒烟 | 已验收 | 87 tests；PR #41 run `46228197383`；`docs/archive/W3/tasks/W3-006-stability-signoff.md` |

## 3. 评审角色意见

| 角色 | 最终意见 | 证据 |
|---|---|---|
| reviewer | APPROVE | W3-005/006 最终 HEAD 无 P0/P1；终态不依赖 stats/诊断；脱敏与 sidecar 边界闭合；87 tests 及 native 差分有效 |
| architect | APPROVE | ABI v1 冻结；EXT-001/002/003 additive；GUI 只依赖 FFI；无 V2 提前落地；sidecar 与诊断边界正确 |
| release-engineer | APPROVE | PR #41 run `46228197383` 7/7；依赖/许可无变化；未编译安装包；回滚路径明确；未验证项显式列出 |

## 4. 已知限制与未验证项

1. Windows 10 与 Windows 11 双版本人工启动/高 DPI 冒烟尚未形成记录；当前仅单一 Windows x64 开发环境证据；
2. 未做 1 GB 级 GUI 长任务人工压力测试；2 MiB 流式条目已有自动化证据；
3. sidecar 真进程、跨进程崩溃隔离不在 W3 范围，P2 再实现；
4. Android JNI、HarmonyOS NAPI、`path/fd/uri` 多形态运行时未验证，V2 前规划；
5. W2-SIGNOFF 中 1M 对照、7z/RAR 1M、非 Windows 运行时、1 GB 尾延迟等未验证项继续继承；
6. W4 安装包、代码签名、随包 UnRAR/hashcat、manifest 与 strip 均未落地；
7. 外部工具产生的 OS minidump 内容不受本应用控制，本应用日志/报告/诊断记录不含完整密码。

## 5. 后续行动项

| # | 行动 | 责任角色 | 完成标志 |
|---|---|---|---|
| A1 | 实现 W3-006 M1–M3：sidecar 配置、诊断脱敏、性能/UI 冒烟 | frontend-engineer + release-engineer | ✅ 已完成 |
| A2 | 运行本地全量门禁 | release-engineer | ✅ 已完成：Rust 六项、C/C++/C# smoke、GUI build、87 tests |
| A3 | 新建 windows-gui → main PR 并跑远端 CI | release-engineer | ✅ 已完成：PR #41 / run `46228197383` 7/7 |
| A4 | 三方最终评审 | reviewer / architect / release | ✅ 已完成：三方 APPROVE |
| A5 | 更新本文为 GO 并同步计划/指南状态 | release-engineer | ✅ 已完成：本文件 GO，状态文档同步 |
| A6 | 合并 W3 分支回 main | release-engineer | ✅ 已完成：merge `8945bb5` |

## 6. 签核结论

W3-001…W3-006 的全部唯一准出标准已由 PR #41 当前 HEAD 证据关闭。W3 通过签核，允许进入 W4 安装包、签名与随包交付准备；上述未验证项必须继续显式保留，不得表述为已完成。

**STATUS: GO（有条件签核）**
