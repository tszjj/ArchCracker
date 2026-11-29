# W4-007：崩溃诊断与隐私边界 — 预期目标

- 状态：计划稿（2026-11-29），未实现
- 角色：frontend-engineer + release-engineer + reviewer
- 分支：`feat/w4-crash-privacy`
- 单一目标：建立可定位但不泄露密码的崩溃诊断边界
- 依据：`docs/archive/W3/tasks/W3-006-stability-signoff.md`、`docs/W3-SIGNOFF.md`

## 设计目标

让正式安装版在出现崩溃或异常时有可定位的元数据与可选 dump，同时延续 W3 已验收的红线：日志、报告和诊断导出不记录完整密码、候选字节、hex 或 base64。

## 实现目标（参考）

- 定义崩溃元数据：产品版本、commit/build id、平台、ABI、运行状态、错误分类、时间戳；
- dump 默认关闭，仅用户显式启用，并说明路径、大小与保留策略；
- dump 文件名和日志不含密码或归档路径中的敏感内容；
- 外部工具产生的 OS minidump 内容不受本应用控制，需在文档中明确边界；
- 复用 W3 `DiagnosticSnapshot` / `DiagnosticFormatter` 的脱敏契约。

## 验收标准

- 自动化测试覆盖原文、hex、base64 与 URL-safe base64 脱敏；
- 默认配置不生成 dump；
- 启用 dump 后有清晰路径、开关说明和清理方式；
- 崩溃元数据可定位版本但不暴露密码；
- reviewer 复核隐私边界无 P0/P1。

## 禁止事项

- 不实现 sidecar 真进程；
- 不实现跨进程崩溃隔离；
- 不加入遥测或自动上传；
- 不把完整环境、命令行或候选内容写入诊断记录。

## 验证与交接

验证：脱敏测试、dump 开关正负例、元数据字段审查、隐私复核。

```text
STATUS: planned
CHANGED: 待实现时填写
VERIFIED: 待实现时填写
NOT VERIFIED: 外部工具 minidump 内容不受本应用控制
NEXT: W4-008 干净机器验收
RISKS: 隐私泄露、dump 过大、符号不足导致不可定位
```
