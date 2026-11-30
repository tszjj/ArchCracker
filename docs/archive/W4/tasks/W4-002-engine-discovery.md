# W4-002：引擎发现、校验与 CPU 回退 — 预期目标

- 状态：已实现（2026-11-30），待 PR 与安装包接入
- 角色：core-engineer + frontend-engineer + qa
- 分支：`feat/w4-engine-discovery`
- 单一目标：按当前支持范围发现并校验 UnRAR，保证 CPU 路径始终可用
- 依据：`docs/adr/0004-bundled-engines.md`、`docs/W4-PLAN.md`

> 本项目目前**没有支持 hashcat**，也没有 GPU 后端。W4-002 只实现 UnRAR 的发现、随包哈希校验、错误分类与 CPU 路径保持；`ACX_HASHCAT`、GPU 检测、hashcat 缺失提示和 GPU→CPU 回退均不在实现范围，不能写成完成。

## 设计目标

让 Full 版在随包组件存在时开箱可用，在组件缺失或哈希错误时给出明确状态；任何外部引擎异常都不能破坏已验收的 CPU 多线程路径，也不能被误报为“密码错误”。

## 实现目标（参考）

- 发现顺序：随包路径（按 manifest 校验 SHA-256）→ `ACX_UNRAR` → WinRAR 安装位置 → `PATH` → 用户显式路径；
- 记录实际使用路径、来源类别和随包版本；UI/CLI 状态只显示来源类别，不展示可执行任意命令；
- 随包哈希不匹配时硬报错，不静默回退到来源不明程序；
- RAR 引擎缺失映射为引擎错误，不与密码错误混同；
- CPU fallback 路径保持 W3 已验收行为。

实现结果：

| 产物 | 内容 |
|---|---|
| `core/crates/acx-core/src/engines/discovery.rs` | 确定性发现入口、来源枚举、manifest SHA-256 校验、环境构造 |
| `core/crates/acx-core/src/error.rs` | `EngineMissing` / `EngineIntegrity` 专用错误 |
| `core/crates/acx-ffi/src/lib.rs` | 新引擎错误映射到既有 `ACX_ERR_IO`，不改 ABI v1 |
| `core/crates/acx-core/src/engines/external.rs` | `find_unrar()` 兼容包装，接入新的发现顺序 |
| `core/crates/acx-cli/tests/w4_002_engine_discovery.rs` | CPU fallback 与 RAR 引擎缺失端到端测试 |

## 验收标准

- 五种发现来源均有自动化或可复现测试；—— **PASS**
- 篡改随包引擎时报错且不回退；—— **PASS**
- 移除 UnRAR 时非 RAR 功能不受影响，RAR 给出“引擎缺失/需修复安装”而非密码错误；—— **PASS**
- 引擎错误在 FFI 映射到 `ACX_ERR_IO`（GUI Engine 分类）；—— **PASS**
- 不引入 hashcat/CUDA/HIP 的 Cargo 依赖。—— **PASS**

### 当前不适用的原目标

- `ACX_HASHCAT` 发现；
- GPU 检测、无 GPU 提示和 GPU→CPU 回退；
- hashcat 缺失与密码错误区分。

原因：项目当前没有 hashcat/GPU 后端。W4-000 的结论为 `EXPERIMENTAL`，正式 GPU go/no-go 与实现留待后续独立决策和 PR。

## 禁止事项

- 不实现安装器或代码签名；—— 未实现，归 W4-004/W4-005；
- 不承诺 hashcat GPU 加速性能；—— 未承诺；
- 不修改 W3 的 ABI v1 / EXT-001…003 契约；—— 未修改；
- 不把 hashcat GPU 后端的 go/no-go 混进本 PR；—— 未混入。

## 验证与交接

验证：发现顺序矩阵、哈希负例、CPU fallback、错误分类、依赖树。

### 发现顺序测试

```text
bundled verified        -> PASS
bundled hash mismatch   -> EngineIntegrity, no fallback
ACX_UNRAR               -> EnvironmentOverride
WinRAR install dir      -> WinRARInstall
PATH                    -> Path
user explicit path      -> UserSpecified (after auto sources)
no engine               -> EngineMissing
```

测试使用格式化的 `third_party/manifest.json` 与临时文件，未提交外部二进制。

### CPU fallback 与错误分类

```text
ZIP AES dictionary with invalid ACX_UNRAR -> exit 0, FOUND, pure CPU path
RAR with invalid ACX_UNRAR                -> exit 3, engine-missing message, no FOUND
AcxError::EngineMissing                   -> ACX_ERR_IO
AcxError::EngineIntegrity                 -> ACX_ERR_IO
```

ZIP fallback 测试无条件执行；RAR 端到端负例在本机存在 `Rar.exe` 时执行，否则显式 skip，不把未运行写成 PASS。

本地完整门禁：

```text
cargo fmt --all -- --check                              PASS
cargo clippy --workspace --all-targets --locked          PASS
cargo test --workspace --locked                         PASS
cargo +1.89 test --workspace --locked                   PASS
no hashcat/CUDA/HIP/OpenCL Cargo dependency             PASS
```

### 已知限制

- 未接入真实安装包随包路径；当前由 `current_exe` 父目录和当前工作目录寻找 `third_party/unrar/UnRAR.exe`；
- manifest 解析只提取 W4-001 schema 中的 UnRAR 版本与 SHA-256，不做完整 JSON schema 校验；
- Windows 注册表发现未实现；当前使用 `ProgramFiles`、`ProgramFiles(x86)`、`ProgramW6432`、`LOCALAPPDATA`；
- 显式用户路径目前由 core API 参数承载，GUI 尚未新增路径输入框；
- hashcat/GPU 路径不存在，相关目标保持未验证。

```text
STATUS: implemented
CHANGED: engines/discovery.rs, engines/external.rs, engines/mod.rs, error.rs, acx-ffi/src/lib.rs, w4_002_engine_discovery.rs, W4-002-engine-discovery.md, architecture.md
VERIFIED: 7 discovery/error tests + 2 CLI integration tests; fmt/clippy/workspace/MSRV PASS; FFI Engine category PASS; no GPU dependency
NOT VERIFIED: installer bundled path; Windows registry; GUI engine path input; hashcat/GPU behavior (not implemented)
NEXT: W4-003 发布构建产物；W4-004 安装包接入随包 manifest 与校验
RISKS: bundle layout mismatch; manifest schema drift; localized/mutable WinRAR install layout
```
