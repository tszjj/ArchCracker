# W4-009：W4 签核 — 预期目标

- 状态：计划稿（2026-11-29），未执行
- 角色：reviewer + architect + release-engineer
- 分支：`docs/w4-signoff`
- 单一目标：按唯一准出标准形成 W4 GO/NO-GO 结论
- 依据：`docs/roadmap.md` W4 退出标准、`docs/W3-SIGNOFF.md` 继承项；正式 G1–G8 编号待独立分支的 `docs/W4-PLAN.md` 合并后适用

## 设计目标

汇总 W4-001…W4-008 的证据，按当前 `docs/roadmap.md` W4 退出标准逐条作出事实源结论；待 `docs/W4-PLAN.md` 合并后，正式签核采用其 G1–G8 编号。签核文件只做判断和证据归档，不顺手修功能；任何待修问题都必须另开分支/PR。

## 实现目标（参考）

- 新增 `docs/W4-SIGNOFF.md`，包含状态、基线、PR/run id、逐项准出证据、角色意见、未验证项、GO/NO-GO；`W4-PLAN.md` 合并后改用其 G1–G8 编号；
- 绑定最终安装包版本、SHA-256、签名状态、manifest 与许可复核证据；
- 继承 W3/W2 中仍未关闭的项，不得悄悄删除；
- 明确 W5 与 P2 后续项：性能矩阵、模糊/兼容性矩阵、移动端、ABI V2、sidecar 真进程。

## 验收标准

- `roadmap.md` W4 退出标准全部有可复核证据；W4-PLAN 合并后 G1–G8 全部有可复核证据；
- reviewer/architect/release 均给出 APPROVE 或明确阻塞项；
- 无 P0/P1；
- 未验证项显式列出；
- 结论只能是 GO、有条件 GO 或 NO-GO，不得用模糊措辞替代。

## 禁止事项

- 不把预期目标写成已验收；
- 不在签核 PR 中混入功能修复；
- 不删除前序签核未验证项；
- 不把 W5 工作提前写成 W4 完成。

## 验证与交接

验证：证据路径、PR/run id、角色意见、未验证项、结论一致性。

```text
STATUS: planned
CHANGED: 待执行时填写
VERIFIED: 待执行时填写
NOT VERIFIED: W4-001…W4-008 尚未完成
NEXT: 合并 W4；启动 W5 Beta 或按签核结论处理
RISKS: 证据缺失、条件项误写为完成、范围漂移
```
