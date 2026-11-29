# W4-003：发布构建产物口径 — 预期目标

- 状态：计划稿（2026-11-29），未实现
- 角色：release-engineer
- 分支：`chore/w4-release-build`
- 单一目标：确定发布二进制的构建、strip、符号与 artifact 口径
- 依据：W3 审计遗留 AUDIT-ENG-01/06、`docs/roadmap.md` W4 发布目标；正式准出标准待独立分支的 `docs/W4-PLAN.md` 合并后适用

## 设计目标

统一 MSVC/GNU 发布产物口径，明确哪些文件进入安装包、哪些符号保留给内部排障、哪些内容永远不随包。W3 已证明双工具链可编译测试；W4 需要把“可编译”变成“可发布”。

## 实现目标（参考）

- 明确 release profile、strip 行为和 build ID/版本号注入方式；
- 生成发布产物清单：`acx.exe`、`acx.dll`、GUI 可执行文件、许可文本、README/NOTICE；
- 内部保留符号文件用于崩溃定位，但不把样本、语料、密钥、符号源或临时文件放入发布包；
- CI 产出可复核 artifact，并记录 commit、平台、工具链、构建时间。

## 验收标准

- MSVC/GNU 两套 release 构建通过现有 7 个 CI job；
- artifact 清单与实际文件逐项一致；
- 发布二进制带可定位版本信息；
- 安装包可用文件与非发布文件边界清晰；
- 无样本归档、字典、密钥、旧预览产物。

## 禁止事项

- 不组装 Inno Setup 安装包；
- 不实现代码签名；
- 不改动攻击/ABI 行为；
- 不把源码或生成物提交到仓库。

## 验证与交接

验证：release build、artifact diff、文件清单、版本信息、敏感文件扫描。

```text
STATUS: planned
CHANGED: 待实现时填写
VERIFIED: 待实现时填写
NOT VERIFIED: 当前全部未实现
NEXT: W4-004 安装包
RISKS: MSVC/GNU 口径漂移、strip 后 dump 不可定位、敏感文件误入包
```
