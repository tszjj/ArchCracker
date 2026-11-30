# W4-001：随包引擎 manifest 与许可清单 — 预期目标

- 状态：已实现（2026-11-30），待 PR 与发布流水线接入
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

实现结果：

| 产物 | 内容 |
|---|---|
| `third_party/manifest.json` | UnRAR 7.23 与 hashcat 8.0.0 的来源、包哈希、文件哈希、许可路径、禁止随包路径 |
| `third_party/LICENSES.md` | 人类可读许可清单、来源、SHA-256 与许可要点 |
| `scripts/verify-third-party.ps1` | 离线校验来源包、安装暂存文件、许可文件和 forbidden paths |
| `THIRD_PARTY_NOTICES.md` | 随包外部程序的版本化摘要 |
| `third_party/README.md` | manifest、许可清单与校验命令入口 |

## 验收标准

- manifest 中每个组件都有版本、来源、SHA-256、许可证路径；—— **PASS**
- 仓库不包含 `UnRAR.exe`、hashcat 二进制或其他生成物；—— **PASS**
- `cargo tree` / `Cargo.lock` 不含 hashcat、CUDA、HIP、OpenCL 绑定；—— **PASS**
- 校验脚本对正确清单 PASS，对篡改文件 FAIL；—— **PASS**
- 许可复核无新增不兼容依赖；未随包 `WinRAR.exe`、`Rar.exe` 或 GPU 驱动。—— **PASS**

## 禁止事项

- 不实现安装器；—— 未实现，归 W4-004；
- 不实现引擎发现或 GPU 加速；—— 未实现，归 W4-002/W5；
- 不在运行时下载或自动更新外部程序；—— manifest 明确 `runtime_download=false`；
- 不修改 ADR-0004 的已Accepted边界，除非另开 ADR 与独立 PR。—— 未修改。

## 验证与交接

验证：manifest schema、哈希正负例、依赖树、许可清单、无二进制入库。

### 锁定版本与来源

| 组件 | 版本 | 来源 | 来源包 SHA-256 | 关键随包文件 SHA-256 |
|---|---|---|---|---|
| UnRAR | 7.23 x64 | `https://www.rarlab.com/rar/winrar-x64-723.exe` | `8ff0daf3ed564cc743c0e23ff2e253997ffc74460f9673f0b6dd037b2db4ce7b` | `UnRAR.exe` = `0d3715001790f0fd18d3e850f947b540530b2d2deb9a2e6a9e84f2ed7b234235` |
| UnRAR license | 7.23 | 同一 RARLAB 安装包 `License.txt` | — | `9fc8aa33ccafa04c1ce4c0a61047b341297d720adab1b77f67b5fe59f43bb59f` |
| hashcat | 8.0.0 Windows x64 | `https://hashcat.net/files/hashcat-8.0.0.7z` | `9fa86e1bfd5dd898d3c83aa38a67b08db1ba5d2f5252dffa2af44a8c62585f49` | `hashcat.exe` = `1af92a590ecfaf94d772f622cf6e6731bb33a46a7a0029783417a6ffcb3c7083` |
| hashcat license | 8.0.0 | `docs/license.txt` | — | `718ba734d328a69a9041867709e5d23ec44e86cc3bcfc25c91fab958acb5ffe7` |

hashcat 来源包 SHA-256 同时与 GitHub release `v8.0.0` asset digest 交叉确认。UnRAR 使用 RARLAB 官方稳定安装包中的未修改 `UnRAR.exe`，不随包 `WinRAR.exe` / `Rar.exe` / `unrar.dll`。

### 校验命令

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\verify-third-party.ps1 `
  -SourceDirectory <下载目录> `
  -InstallDirectory <安装暂存目录>
```

执行结果：

```text
positive: PASS third-party verification: packages=2 files=24
negative: tampered hashcat.exe -> FILE_HASH ... verification failed (exit 1)
```

验证覆盖：来源包 2 个、安装暂存文件 24 个、禁止路径 6 项；许可文本包含 UnRAR license、hashcat MIT 与 14 个 hashcat 第三方许可文件。

### 依赖与仓库检查

```text
cargo tree / Cargo.lock: no hashcat, CUDA, HIP, or OpenCL binding dependency
git status: no UnRAR.exe, hashcat binary, package archive, potfile, dictionary, or sample committed
JSON parse: third_party/manifest.json PASS
git diff --check: PASS
```

### 已知限制

- PGP 签名未在 W4-001 本地验证；当前以官方 HTTPS 下载 + 双来源发布摘要交叉校验。正式发布门禁可在具备 GPG 的环境追加签名验证。
- W4-004 发布流水线仍需按 manifest 下载、解包、复制文件，并在构建中调用校验脚本。
- W4-002 负责随包路径发现、哈希失败硬报错与 CPU 回退；本 PR 不实现运行时逻辑。

```text
STATUS: implemented
CHANGED: third_party/manifest.json, third_party/LICENSES.md, scripts/verify-third-party.ps1, third_party/README.md, THIRD_PARTY_NOTICES.md, docs/archive/W4/tasks/W4-001-engine-manifest.md
VERIFIED: manifest JSON parse; official package SHA cross-check; positive verification PASS; tamper negative FAIL-as-expected; license inventory complete; no binary committed; no Cargo GPU dependency
NOT VERIFIED: PGP signature verification; installer integration; runtime engine discovery; CPU fallback; full release pipeline
NEXT: W4-002 引擎发现/回退；W4-003 发布构建产物；W4-004 安装包
RISKS: 外部版本变更、许可证文本缺失、哈希漂移、发布流水线未接入校验
```
