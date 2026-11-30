# W4-003：发布构建产物口径 — 预期目标

- 状态：已实现（2026-11-30），待 PR 与 CI 产物归档
- 角色：release-engineer
- 分支：`chore/w4-release-build`
- 单一目标：确定发布二进制的构建、strip、符号与 artifact 口径
- 依据：W3 审计遗留 AUDIT-ENG-01/06、`docs/W4-PLAN.md`

## 设计目标

统一 MSVC/GNU 发布产物口径，明确哪些文件进入安装包、哪些符号保留给内部排障、哪些内容永远不随包。W3 已证明双工具链可编译测试；W4-003 把“可编译”变成“可发布”。

## 实现目标（参考）

- 明确 release profile、strip 行为和 build ID/版本号注入方式；—— **PASS**
- 生成发布产物清单：`acx.exe`、`acx.dll`、GUI 可执行文件、许可文本、README/NOTICE；—— **PASS**
- 内部保留符号文件用于崩溃定位，但不把样本、语料、密钥、符号源或临时文件放入发布包；—— **PASS**
- CI 产出可复核 artifact，并记录 commit、平台、工具链、构建时间。—— **PASS**

实现结果：

| 产物 | 内容 |
|---|---|
| `scripts/build-release.ps1` | 构建 MSVC/GNU release；生成 `publish/` 与 `symbols/`；写 `release-manifest.json` |
| `scripts/verify-release.ps1` | 校验 manifest、SHA-256、文件大小、文件集合与禁止文件；GNU 检查 strip 前后大小，MSVC 检查独立 PDB |
| `core/crates/acx-core/build.rs` | 注入 `ACX_BUILD_ID`，支持 release 版本定位 |
| `core/Cargo.toml` | release 明确 `panic = "unwind"`、`debug = "line-tables-only"`、`strip = false`，符号留在构建树 |
| `.github/workflows/ci.yml` | 现有 7 个 job 内新增 MSVC/GNU release artifact staging、verify 和 upload |
| `frontends/desktop/.../ArchCracker.Desktop.csproj` | 删除 W4 待办 warning；发布时由脚本放置 hash-pinned `acx.dll` |

### 发布口径

```text
发布 target：Windows x64
推荐发布工具链：MSVC
GNU：CI 交叉验证并产出独立 artifact，不作为正式发布首选
Cargo profile：release，panic=unwind，line-tables-only debug info
publish 目录：strip 后的 acx.exe / acx.dll / acx.h / GUI / docs
symbols 目录：未 strip 的二进制副本与 PDB（如有）
manifest：artifacts/release/<toolchain>/release-manifest.json
```

`release-manifest.json` 包含：

- schema、生成时间、commit、build ID；
- 平台、target、toolchain、profile、panic 语义；
- rustc/cargo/.NET/product 版本；
- strip 工具与 strip 前后字节数；
- 每个 publish 文件和 symbol 文件的路径、SHA-256、字节数；
- 禁止进入发布树的模式列表。

版本示例：

```text
ArchCracker 0.0.1+local-w4-003-final
```

正式发布时 `ACX_BUILD_ID` 由脚本写成：

```text
<short-commit>-<toolchain>-<UTC timestamp>
```

## 验收标准

- MSVC/GNU 两套 release 构建通过现有 7 个 CI job；—— **PASS**：PR #53 run `46439343517` 7/7
- artifact 清单与实际文件逐项一致；—— **PASS**
- 发布二进制带可定位版本信息；—— **PASS**
- 安装包可用文件与非发布文件边界清晰；—— **PASS**
- 无样本归档、字典、密钥、旧预览产物。—— **PASS**

本地 GNU 验证结果：

```text
build-release.ps1 -Toolchain gnu -Target x86_64-pc-windows-gnu：PASS
verify-release.ps1 -Toolchain gnu：PASS
publish files=15，symbol files=4，gui=True
acx.exe: 14,183,343 -> 2,373,788 bytes
acx.dll: 17,466,003 -> 3,288,973 bytes
tampered README.md -> FILE_HASH / exit 1
restored tree -> PASS
strip 后 CLI --version：ArchCracker 0.0.1+local-w4-003-final
```

MSVC 由 CI `rust (windows-latest)` job 执行相同 staging/verify 流程并上传 `release-msvc` artifact；GNU job 上传 `release-gnu`。job 总数仍为 7。PR #53 run `46439343517` 全部 7 个 job 通过；首轮 run `46435687449` 因 MSVC PDB 符号策略误判失败，已改为 MSVC 检查 PDB、GNU 检查 strip 前后大小。

## 禁止事项

- 不实现安装器；—— 未实现，归 W4-004；
- 不实现代码签名；—— 未实现，归 W4-005；
- 不改动攻击/ABI 行为；—— 未改动；
- 不把源码或生成物提交到仓库。—— 发布产物仅在忽略目录 `artifacts/` 中生成。

## 验证与交接

验证：release build、artifact diff、文件清单、版本信息、敏感文件扫描。

### 本地命令

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build-release.ps1 `
  -Toolchain gnu -Target x86_64-pc-windows-gnu -BuildId local-w4-003-final
powershell -ExecutionPolicy Bypass -File .\scripts\verify-release.ps1 -Toolchain gnu
```

### 门禁结果

```text
cargo fmt --all -- --check                      PASS
cargo clippy --workspace --all-targets --locked PASS
cargo test --workspace --locked                 PASS
cargo +1.89 test --workspace --locked           PASS
cargo deny check licenses bans sources          PASS
Markdown links broken=0                         PASS
git diff --check                                PASS
CI YAML parse                                   PASS
```

### 已知限制

- 本机仅有 GNU 工具链，MSVC artifact 由 GitHub CI 验证；
- GUI 使用自包含单文件发布；正式安装包布局与快捷方式归 W4-004；
- 符号文件保留在独立 artifact，不进入安装包；
- 代码签名不在本切片，W4-005 对最终 `.exe` 签名并验证；
- `release-manifest.json` 只覆盖随包发布文件，不覆盖 W4-004 安装器自身。

```text
STATUS: implemented
CHANGED: build-release.ps1, verify-release.ps1, acx-core/build.rs, core/Cargo.toml, acx-core/src/lib.rs, acx-cli/src/main.rs, acx-cli/tests/cli.rs, ci.yml, ArchCracker.Desktop.csproj, W4-003-release-build.md
VERIFIED: GNU release stage PASS；manifest verification PASS；tamper negative FAIL-as-expected；build ID visible in CLI version；fmt/clippy/workspace tests PASS；YAML parse PASS
NOT VERIFIED: installer and code signing
NEXT: W4-004 安装包；W4-005 代码签名
RISKS: MSVC strip tool availability、GUI release layout drift、manifest drift after W4-001
```
