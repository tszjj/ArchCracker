# W4-005：Authenticode 代码签名与验证 — 预期目标

- 状态：计划稿（2026-11-29），未实现
- 角色：release-engineer
- 分支：`chore/w4-code-signing`
- 单一目标：建立签名、验证和误报处理流程
- 依据：`docs/adr/0004-bundled-engines.md` §10、`docs/roadmap.md` W4 签名目标；正式准出标准待独立分支的 `docs/W4-PLAN.md` 合并后适用

## 设计目标

让安装包和可执行文件具备可验证的 Authenticode 签名，证书私钥不入库；在正式证书不可用时，产物必须明确标注为测试签名版，不得冒充正式发布。

## 实现目标（参考）

- 签名脚本从 CI secret 或受控环境读取证书，不从源码读取私钥；
- 对安装包和关键 exe/dll 执行签名；
- 提供签名验证命令与输出证据；
- 记录 Defender/SmartScreen 检查、误报提交和复查路径；
- 测试签名构建带清晰水印/说明，避免误传为正式版。

## 验收标准

- 签名验证输出包含主体、时间戳/算法和结果；
- 证书、私钥、密码不进入仓库、artifact 清单和日志；
- 正式签名版或测试签名版的标识清楚；
- Defender/SmartScreen 检查有记录；
- 许可与 manifest 不受签名流程影响。

## 禁止事项

- 不修改安装器逻辑；
- 不在本 PR 中获取证书或对外发布；
- 不把签名失败静默跳过；
- 不处理 SmartScreen 信誉积累结果之外的云服务端流程。

## 验证与交接

验证：签名正负例、secret 扫描、artifact 验证输出、Defender 记录。

```text
STATUS: planned
CHANGED: 待实现时填写
VERIFIED: 待实现时填写
NOT VERIFIED: 正式证书与 SmartScreen 信誉待确认
NEXT: W4-008 干净机器验收
RISKS: 证书不可用、签名泄露、AV 误报、测试版误传
```
