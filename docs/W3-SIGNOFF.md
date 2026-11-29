# W3 阶段签核

- 状态：**草案 / NO-GO（待 W3-006 完成后签署）**
- 日期：2026-11-29
- 评审编号：W3-EXIT-REVIEW-2026-11-29
- 签核范围：`docs/W3-PLAN.md` §4 八条唯一准出标准；`docs/tasks/W3-006-stability-signoff.md`
- 功能基线：`windows-gui @ 47f6a89`（W3-001…W3-005 已实现并推送）
- CI 证据：
  - PR #40 合并 run [`46178149170`](https://github.com/tszjj/ArchCracker/actions/runs/46178149170) **7/7 成功**，覆盖 W3-001…W3-004；
  - W3-005 新代码本地全绿，**尚未在 windows-gui → main 新 PR 上运行远端 CI**；
  - W3-006 尚未实现。
- 当前结论：**NO-GO / PENDING**。在 W3-006 完成、W3-005/006 新 PR CI 7/7、三方评审 APPROVE 之前，不得写成 W3 已签核或 GO。

## 0. 签署规则

- 每个准出门只有具备**当前 HEAD 的可复核证据**时才能勾选 PASS；
- 本地结果不能替代远端 CI；
- 未验证项必须保留，不能通过同义改写表述为完成；
- 若 W3-006 任一硬门槛失败，本文件结论保持 NO-GO；
- 最终签署时替换本文档顶部的状态、日期、基线与 run id。

## 1. 准出清单

| 门 | 标准 | 当前结论 | 证据 / 缺口 |
|---|---|---|---|
| G1 C ABI v1 冻结 | `acx.h` 版本化，攻击/回调/状态/估算覆盖 W2，C/C# smoke 通过 | ✅ PASS（本地）/ ⏳ 待新 PR CI | W3-001；PR #40 run `46178149170`；`EXT-001` inspect、`EXT-002` checkpoint、`EXT-003` stats；C99/C++17/C# smoke 本地全绿 |
| G2 GUI 主流程 | Windows 10/11 x64 可启动，Setup/Run/Result 可用 | ⏳ PENDING | W3-002/003 已实现；当前仅单一 Windows x64 开发环境证据；W3-006 需补 Windows 10/11 冒烟记录 |
| G3 格式与模式 | ZIP/7z/RAR 各一个已知密码样本；字典/掩码/暴力/混合与 CLI 一致 | ✅ PASS（本地）/ ⏳ 待新 PR CI | W3-003/004 桌面 native 差分；RAR 使用显式 `ACX_UNRAR`；77 个桌面测试本地全绿 |
| G4 控制/统计/报告 | 暂停/停止/进度/ETA/错误分类/断点/统计报告符合 W2 语义 | ✅ PASS（本地）/ ⏳ 待新 PR CI | W3-004 checkpoint resume；W3-005 `acx_stats`、报告、脱敏；需远端 CI 验证当前 HEAD |
| G5 性能/UI/无障碍 | UI 不阻塞；取消 ≤200 ms；进度 ~10 Hz；高 DPI、zh/en、键盘/可访问名称可用 | ⏳ PENDING | 键盘和 AutomationProperties 已有测试；取消延迟/长任务/高 DPI 人工证据待 W3-006 |
| G6 隐私/许可 | 日志/报告/崩溃信息默认不含密码；RAR 外部；hashcat 非依赖；无新不兼容依赖 | ⏳ PENDING | W3-005 日志/报告脱敏已有测试；诊断边界与 release 许可复核待 W3-006 |
| G7 远端 CI | Rust 6 job + Windows `ffi-smoke` 全绿 | ⏳ PENDING | W3-004 PR #40 run `46178149170` 7/7；W3-005/006 新 PR run id 待回填 |
| G8 签核文件 | 准出项逐条勾选，结论 GO/NO-GO，未验证项显式列出 | ⏳ PENDING | 本文件为草案；最终状态待 W3-006 完成后更新 |

**当前统计：PASS 3（均带本地/远端限定）、PENDING 5、FAIL 0。**

## 2. 阶段产物证据

| 切片 | 产物 | 状态 | 证据 |
|---|---|---|---|
| W3-001 C ABI v1 | `acx.h` v1、FFI 薄层、回调/状态/错误、C/C# smoke | 已验收 | PR #40；`docs/tasks/W3-001-cabi-v1.md` |
| W3-002 Avalonia 骨架 | MVVM、NativeBridge、SafeHandle、主题/i18n、DLL 校验 | 已验收 | PR #40；`docs/tasks/W3-002-avalonia-shell.md` |
| W3-003 Setup/Run/Result | ZIP+字典垂直切片、三屏、native 差分、连续运行修复 | 已验收 | 35 tests；PR #40 run `46141238867` / `46178149170` |
| W3-004 攻击模式与恢复 | 四模式、估算门禁、encoding/strict、checkpoint/resume | 已验收 | 61 tests；PR #40 run `46178149170`；`docs/tasks/W3-004-attack-modes-recovery.md` |
| W3-005 报告体验 | `acx_stats`、统计报告、错误分类、脱敏、无障碍 | 本地复审 APPROVE，待远端 CI | 77 tests；`docs/tasks/W3-005-report-experience.md`；`docs/ABI-EXTENSIONS.md` |
| W3-006 稳定与签核 | sidecar 配置、诊断边界、性能/UI 冒烟、CI、签核 | 未实现 | `docs/tasks/W3-006-stability-signoff.md` |

## 3. 评审角色意见

| 角色 | 当前意见 | 需最终确认 |
|---|---|---|
| reviewer | W3-001…W3-005 逐切片 correctness 复审 APPROVE；W3-005 最终修复项已确认 | W3-006 后再做一次整体 correctness 复核 |
| architect | ABI v1 冻结边界成立；`acx_inspect` / `ACX_ERR_CHECKPOINT` / `acx_stats` 均为 additive extensions；V2 延后 | W3-006 后确认 sidecar 仅配置、诊断边界、平台边界 |
| release-engineer | W3-004 前 CI 7/7；无新增依赖；许可边界未变化 | W3-005/006 新 PR CI 7/7；许可、依赖、文档状态最终复核 |

最终签署时，将上表替换成具体评审日期、提交哈希和 APPROVE 链接。

## 4. 已知限制与未验证项

1. `windows-gui @ 47f6a89` 的 W3-005 新代码尚未有远端 CI run；
2. Windows 10 与 Windows 11 双版本人工启动/高 DPI 冒烟尚未形成记录；
3. 取消 ≤200 ms、进度 ~10 Hz 的最终测量记录待 W3-006；
4. 长任务、连续运行、大归档性能/UI 冒烟待 W3-006；
5. sidecar 真进程、跨进程崩溃隔离不在 W3 范围，P2 再实现；
6. Android JNI、HarmonyOS NAPI、`path/fd/uri` 多形态运行时未验证，V2 前规划；
7. W2-SIGNOFF 中 1M 对照、7z/RAR 1M、非 Windows 运行时、1 GB 尾延迟等未验证项继续继承；
8. W4 安装包、代码签名、随包 UnRAR/hashcat、manifest 与 strip 均未落地；
9. 外部工具产生的 OS minidump 内容不受本应用控制，本应用日志/报告/诊断记录不含完整密码。

## 5. 后续行动项

| # | 行动 | 责任角色 | 完成标志 |
|---|---|---|---|
| A1 | 实现 W3-006 M1–M3：sidecar 配置、诊断脱敏、性能/UI 冒烟 | frontend-engineer + release-engineer | 任务文档中的验收项有记录 |
| A2 | 运行本地全量门禁 | release-engineer | Rust 六项、C/C++/C# smoke、GUI build、桌面测试全绿 |
| A3 | 新建 windows-gui → main PR 并跑远端 CI | release-engineer | PR 编号、run id、7/7 状态写入本文 |
| A4 | 三方最终评审 | reviewer / architect / release | APPROVE 意见归档，P0/P1 全部关闭 |
| A5 | 更新本文为 GO 并同步计划/指南状态 | release-engineer | 顶部状态改为 GO，准出清单全部可勾选 |
| A6 | 合并 W3 分支回 main | release-engineer | merge commit 回填本文 |

## 6. 签核结论

当前 W3-001…W3-005 已具备本地实现与逐切片复审证据，但 W3-006 未实现，且 W3-005/006 当前 HEAD 尚无远端 CI 7/7 证据。按 `docs/W3-PLAN.md` §4，W3 尚未满足唯一准出标准。

**STATUS: NO-GO / PENDING（草案，待 W3-006 完成后重新签署）**
