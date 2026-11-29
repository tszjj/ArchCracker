# W4-001：随包引擎 manifest 与许可清单 — 预期目标

- 状态：计划稿（2026-11-29），未实现
- 角色：release-engineer + architect
- 分支：`feat/w4-engine-manifest`
- 单一目标：建立可审计、可校验的 UnRAR/hashcat 随包清单
- 依据：`docs/adr/0004-bundled-engines.md`、`docs/licensing.md`、`third_party/README.md`

## 设计目标

把 Windows Full 版所需的外部程序从“口头约定”变成可复核的发布输入：固定版本、来源、SHA-256、许可证文本和文件布局。发布流水线按清单取包并验证，不在运行时自动下载，不把二进制提交进源码仓库。

## 实现目标（参考）

- 新增 `third_party/manifest.json`，记录 `unrar/UnRAR.exe` 与 hashcat 包的版本、来源 URL、SHA-256、目标路径和许可证路径；
- 许可证与第三方声明落到 `THIRD_PARTY_NOTICES.md` 和安装器随包文件列表；
- 提供离线校验脚本/命令，能对下载包和安装目录中的文件复算 SHA-256；
- 清单缺失、哈希不符、许可证缺失时，发布构建失败。

## 验收标准

- manifest 中每个组件都有版本、来源、SHA-256、许可证路径；
- 仓库不包含 `UnRAR.exe`、hashcat 二进制或其他生成物；
- `cargo tree` / `Cargo.lock` 不含 hashcat、CUDA、HIP、OpenCL 绑定；
- 校验脚本对正确清单 PASS，对篡改文件 FAIL；
- 许可复核无新增不兼容依赖；未随包 `WinRAR.exe`、`Rar.exe` 或 GPU 驱动。

## 禁止事项

- 不实现安装器；
- 不实现引擎发现或 GPU 加速；
- 不在运行时下载或自动更新外部程序；
- 不修改 ADR-0004 的已Accepted边界，除非另开 ADR 与独立 PR。

## 验证与交接

验证：manifest schema、哈希正负例、依赖树、许可清单、无二进制入库。

```text
STATUS: planned
CHANGED: 待实现时填写
VERIFIED: 待实现时填写
NOT VERIFIED: 当前全部未实现
NEXT: W4-002 引擎发现/回退；W4-003 发布构建产物
RISKS: 外部版本变更、许可证文本缺失、哈希漂移
```
