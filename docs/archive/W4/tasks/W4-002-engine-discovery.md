# W4-002：引擎发现、校验与 CPU 回退 — 预期目标

- 状态：计划稿（2026-11-29），未实现
- 角色：core-engineer + frontend-engineer + qa
- 分支：`feat/w4-engine-discovery`
- 单一目标：按 ADR-0004 的 canonical 顺序发现并校验外部引擎，保证 CPU 路径始终可用
- 依据：`docs/adr/0004-bundled-engines.md`、`docs/tasks/W2-001-hashcat-spike.md`

## 设计目标

让 Full 版在随包组件存在时开箱可用，在组件缺失、哈希错误、无 GPU 或用户覆盖时给出明确状态；任何外部引擎异常都不能破坏已验收的 CPU 多线程路径，也不能被误报为“密码错误”。

## 实现目标（参考）

- 发现顺序：随包路径（按 manifest 校验 SHA-256）→ `ACX_UNRAR`/`ACX_HASHCAT` → WinRAR 安装位置 → `PATH` → 用户手动指定；
- 记录实际使用路径和版本，UI 只显示状态，不展示可执行任意命令；
- 随包哈希不匹配时硬报错，不静默回退到来源不明程序；
- RAR 引擎缺失、hashcat 缺失、无 GPU 时映射到明确错误/状态类别；
- CPU fallback 路径保持 W3 已验收行为。

## 验收标准

- 五种发现来源均有自动化或可复现测试；
- 篡改随包引擎时报错且不回退；
- 移除 hashcat、无 GPU 或驱动不满足时，字典攻击继续走 CPU 并命中；
- 移除 UnRAR 时非 RAR 功能不受影响，RAR 给出“引擎缺失/需修复安装”而非密码错误；
- 不引入 hashcat/CUDA/HIP 的 Cargo 依赖。

## 禁止事项

- 不实现安装器或代码签名；
- 不承诺 hashcat GPU 加速性能；
- 不修改 W3 的 ABI v1 / EXT-001…003 契约；
- 不把 hashcat GPU 后端的 go/no-go 混进本 PR；该项按 W2-001 解除条件独立评审。

## 验证与交接

验证：发现顺序矩阵、哈希负例、CPU fallback、错误分类、依赖树。

```text
STATUS: planned
CHANGED: 待实现时填写
VERIFIED: 待实现时填写
NOT VERIFIED: 当前全部未实现
NEXT: W4-006 首次启动；W4-004 安装包验收
RISKS: 用户环境变量注入、随包哈希漂移、无 GPU 机器矩阵不足
```
