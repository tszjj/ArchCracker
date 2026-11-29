# W4-004：Inno Setup 单一 Full 安装包 — 预期目标

- 状态：计划稿（2026-11-29），未实现
- 角色：frontend-engineer + release-engineer
- 分支：`feat/w4-installer`
- 单一目标：生成 Windows 单一 Full 安装/升级/卸载包
- 依据：`docs/adr/0004-bundled-engines.md`、`docs/roadmap.md` W4

## 设计目标

把发布产物、随包引擎和许可文本组装成一个可安装、可升级、可卸载的 Full 安装包。Inno Setup 是 W4 首选；MSIX 不在 W4 范围。便携模式可作为评估记录，不得与安装包目标混 PR。

## 实现目标（参考）

- 新增 Inno Setup 脚本，按 W4-001 manifest 和 W4-003 产物清单布局文件；
- 安装目录包含 `acx.exe`、`acx.dll`、GUI 运行文件、`LICENSE`、`NOTICE`、`THIRD_PARTY_NOTICES.md`、`third_party/unrar/`、`third_party/hashcat/`；
- 支持安装、覆盖升级和卸载；用户配置不因升级丢失；
- 普通用户权限可运行；不请求管理员权限，除非有明确且可解释的需要；
- 不随包 WinRAR/GPU 驱动，不运行时下载。

## 验收标准

- 安装包在 Windows 10/11 x64 完成安装→启动→卸载；
- 升级保留用户设置，不残留重复入口；
- 文件清单与 W4-001/W4-003 一致；
- 许可文本随包可见；
- 无 RAR 样本、字典、密钥或临时产物；
- 便携模式仅作为独立评估项，不阻塞 Full 安装包验收。

## 禁止事项

- 不实现签名逻辑；
- 不实现首次启动 UI；
- 不实现外部引擎发现；
- 不把 MSIX 混入本 PR。

## 验证与交接

验证：安装/升级/卸载冒烟、文件清单对比、许可文件检查、敏感文件扫描。

```text
STATUS: planned
CHANGED: 待实现时填写
VERIFIED: 待实现时填写
NOT VERIFIED: 当前全部未实现
NEXT: W4-005 代码签名
RISKS: 权限模型、升级残留、随包路径错误、Defender 误报
```
