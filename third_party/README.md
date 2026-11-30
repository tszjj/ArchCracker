# third_party — Full 版外部程序

本目录只保存清单/说明，**不提交 UnRAR/hashcat 二进制**。

Windows Full 安装包在发布流水线中按 [`manifest.json`](manifest.json) 获取：

```text
third_party/unrar/UnRAR.exe   # UnRAR 7.23，未修改，附 license.txt
third_party/hashcat/          # hashcat 8.0.0，附 MIT/第三方声明
```

版本、来源、SHA-256 和随包文件清单见 `manifest.json`；人类可读的许可摘要见 [`LICENSES.md`](LICENSES.md)。

规则：

- 固定版本、来源 URL、SHA-256；构建/发布按清单取包，运行时不在线更新；
- 用 `powershell -ExecutionPolicy Bypass -File .\scripts\verify-third-party.ps1 -SourceDirectory <下载目录> -InstallDirectory <安装暂存目录>` 离线校验。
- UnRAR 只作为独立进程；不链接、不调用 `unrar.dll`、不复制源码。
- hashcat 只作为独立进程；不加入 Cargo 依赖，不复制内核。
- 不随包 WinRAR、CUDA/HIP/OpenCL 运行时或 GPU 驱动。
- 见 `docs/adr/0004-bundled-engines.md`、`docs/licensing.md`。
