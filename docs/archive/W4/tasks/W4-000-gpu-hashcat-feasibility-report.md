# W4-000：GPU / hashcat 最小可行验证报告

- 状态：已执行（2026-11-29），仅完成最小可行性验证
- 分支：`eval/w4-000-hashcat-minimal`
- 目标文档：`docs/archive/W4/tasks/W4-000-gpu-hashcat-feasibility.md`（在独立 `docs/w4-000-gpu-hashcat-eval` 分支准备中，当前 `main` 尚无该文件）
- 结论：**EXPERIMENTAL**
- 授权边界：只使用本人在本机临时目录生成的小样本，没有访问任何用户归档

> 本报告不包含密码、哈希、potfile、候选字典或归档样本。所有敏感文件只存在于临时目录，不进入仓库。

## 1. 环境与工具

| 项 | 值 |
|---|---|
| OS | Windows x64 |
| GPU | NVIDIA GeForce RTX 5060，8151 MiB |
| 驱动 | 616.92 |
| GPU 后端 / 运行时 | NVIDIA CUDA 13.4.89 / OpenCL 3.0 |
| hashcat | v8.0.0，官方发布包 `hashcat-8.0.0.7z` |
| 包 SHA-256 | `9fa86e1bfd5dd898d3c83aa38a67b08db1ba5d2f5252dffa2af44a8c62585f49` |
| 包完整性 | hashcat.net HTTPS 下载；SHA-256 与 GitHub 官方 release asset digest 一致 |
| PGP 签名 | 官方 `.asc` 已下载，但本机无 GPG，签名未本地验证 |
| CLI | 当前 `main` 构建的 `acx.exe`，单线程 CPU 对照 |

## 2. 验证范围

完成：

- hashcat v8.0.0 GPU 后端初始化；
- 官方 example hash 的 `13600` / `13000` 模式自检；
- ZIP AES-256 与 RAR5 已知密码小样本生成；
- 从真实归档提取 hashcat 86/13000 哈希；
- GPU 恢复候选；
- 用本项目 CLI 对恢复候选做独立归档复核；
- 100 候选字典的 CPU/GPU 端到端耗时记录。

未完成：

- `1e8` 候选完整基准；
- ≥5 倍加速门槛验证；
- 多 GPU/驱动/Windows 10/11 矩阵；
- hashcat 后端产品化集成；
- 自动提取哈希的正式工具；
- 安装包与随包引擎流程。

## 3. 样例与提取结果

### 3.1 样例

| 格式 | 工具 | 属性 | 归档大小 |
|---|---|---|---:|
| ZIP AES | 7-Zip | AES-256，1 个 36 字节文本条目 | 242 B |
| RAR5 | WinRAR | `-ma5` + `-hp` header encryption | 350 B |

### 3.2 哈希格式结论

| 格式 | hashcat mode | 结论 |
|---|---:|---|
| ZIP AES-256 | 13600 | `$zip2$` 可构造；`mode=3`、salt 16 字节、`verify_bytes` 需按 **big-endian 数值**编码 |
| RAR5 | 13000 | `$rar5$16$...$<kdf_log2>$<zero IV>$8$...` 可从 archive encryption header 构造；本地样本 `kdf_log2=15` |

ZIP AES 的小端 verifier 变体未恢复；大端变体恢复成功。这是本次验证发现的重要实现约束。

## 4. 执行结果

### 4.1 官方 example hash

| mode | 结果 | 备注 |
|---:|---|---|
| 13600 | PASS | GPU 恢复官方示例密码 |
| 13000 | PASS | GPU 恢复官方示例密码 |

GPU 后端实际使用 NVIDIA RTX 5060；CUDA RTC 未安装时自动回落到 OpenCL runtime，功能验证不受影响。

### 4.2 真实小样本恢复

| 格式 | hashcat 恢复 | 项目 CLI 独立复核 | 结果 |
|---|---|---|---|
| ZIP AES | PASS | exit `0`，`FOUND` 行数 `1` | 闭环成立 |
| RAR5 | PASS | exit `0`，`FOUND` 行数 `1` | 闭环成立 |

独立复核使用恢复出的单一候选字典，由 `acx.exe -f <archive> -d <dictionary> -t 1` 完成；命令行输出中的密码已脱敏，不写入本报告。

### 4.3 100 候选端到端耗时

同一 100 行字典，目标密码位于末行；GPU 路径含 hashcat 进程启动、kernel 准备与输出，CPU 路径含 CLI 启动与归档复核。

| 格式 | CPU | GPU | 观察 |
|---|---:|---:|---|
| ZIP AES | 2094 ms | 9896 ms | GPU 明显受启动开销影响 |
| RAR5 | 21222 ms | 7168 ms | GPU 快约 3.0 倍 |

两组 GPU 输出均确认恢复成功。小样本结果证明闭环可用，但不能证明大规模加速门槛。

## 5. 关键发现

1. **技术闭环成立**：两种目标格式都能从真实归档生成 hashcat 可接受的哈希，GPU 恢复结果能由项目 CLI 独立复核。
2. **ZIP verifier 字节序是硬约束**：错误编码会导致 0 命中；正式实现必须有正负例测试。
3. **GPU 启动成本不可忽略**：小字典下 ZIP AES GPU 比 CPU 慢；不能只引用 hashcat 内部 H/s。
4. **RAR5 小样本有加速迹象**：约 3 倍，但低于 W2-001 的 ≥5 倍完整基准门槛，且样本规模太小。
5. **CUDA RTC 缺失不是硬阻断**：hashcat 自动使用 OpenCL 成功完成验证。
6. **hashcat 结果不可直接信任**：必须由归档引擎复核，W4-000 已验证这一闭环。

## 6. 判定

### 6.1 成功标准复核

| W4-000 标准 | 结果 |
|---|---|
| 两种目标哈希格式可构造 | PASS |
| GPU 可恢复已知密码 | PASS |
| 项目 CLI 独立复核命中 | PASS |
| 仓库无进程/临时文件残留 | PASS（验证输出/样本均在临时目录，未入库） |
| 无 Cargo GPU 依赖 | PASS（未改代码） |
| 小样本性能显著优于 CPU | PARTIAL：RAR5 有迹象，ZIP AES 未满足 |
| 可支持进入 W5 完整基准 | PASS |
| 可宣布正式性能 GO | FAIL：缺少 `1e8` 与硬件矩阵 |

### 6.2 结论

```text
STATUS: EXPERIMENTAL
```

含义：

- 可行性和正确性已验证，值得保留实验入口；
- 不能承诺正式 GPU 加速能力；
- W4 继续只做 hashcat 随包、发现、校验与 CPU 回退；
- W5 如启动正式 GPU 后端，必须先完成 `1e8` 同语料基准和硬件矩阵。

## 7. 风险与限制

1. 本机无 GPG，PGP 签名未本地验证；通过官方 HTTPS + GitHub release SHA-256 交叉确认。
2. 单 GPU、单驱动、单次小规模计时，不能外推。
3. hashcat v8.0.0 模式字段可能与旧版本不兼容；正式实现需固定版本并加入 smoke test。
4. 哈希提取脚本只是一次性实验工具，未做恶意归档鲁棒性验证。
5. 没有验证非 ASCII 密码、GPU 取消、长时间运行、多会话 potfile 隔离。
6. 未验证 Windows 10/11 双版本与 CPU fallback 在安装包内的行为。
7. 临时目录中包含敏感候选与恢复结果，不得提交；清理由用户环境负责。

## 8. 后续建议

- W5-000：完整 GPU 基准 go/no-go，使用 `1e8` 同语料、≥5 倍门槛、三次以上重复；
- 正式实现前新增 ZIP verifier 大小端回归测试；
- 先定义 hashcat 会话隔离、potfile 禁用/清理、取消超时与临时文件权限；
- 保留 CPU 一等路径和自动回退；
- 不把本次约 3 倍 RAR5 结果写成正式性能承诺。

## 9. 交接

```text
STATUS: EXPERIMENTAL
CHANGED: 本报告；无代码、依赖、ABI 或安装包变化
VERIFIED: example hash 2/2 PASS；真实归档 GPU 恢复 2/2 PASS；CLI 独立复核 2/2 PASS
NOT VERIFIED: 1e8 基准、≥5x 门槛、多 GPU/驱动矩阵、正式集成
NEXT: W4 按计划继续；GPU 正式实现留 W5 go/no-go
```
