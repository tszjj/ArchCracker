# Full 版随包引擎许可清单

本清单是 [`manifest.json`](manifest.json) 的人类可读摘要。版本、来源与 SHA-256 以 manifest 为事实源；发布构建必须按 manifest 校验。仓库不提交 `UnRAR.exe`、hashcat 二进制或其他生成物。

## 1. UnRAR 7.23 x64

| 项 | 值 |
|---|---|
| 组件 | `UnRAR.exe` |
| 许可 | UnRAR freeware license（非 OSI；`LicenseRef-UnRAR-7.23`） |
| 来源 | RARLAB 官方稳定安装包 `https://www.rarlab.com/rar/winrar-x64-723.exe` |
| 来源包 SHA-256 | `8ff0daf3ed564cc743c0e23ff2e253997ffc74460f9673f0b6dd037b2db4ce7b` |
| 随包文件 | `third_party/unrar/UnRAR.exe` |
| 文件 SHA-256 | `0d3715001790f0fd18d3e850f947b540530b2d2deb9a2e6a9e84f2ed7b234235` |
| 许可证文件 | `third_party/unrar/license.txt` |
| 许可证 SHA-256 | `9fc8aa33ccafa04c1ce4c0a61047b341297d720adab1b77f67b5fe59f43bb59f` |
| 分发方式 | 未修改二进制；仅外部进程；密码走 stdin；不链接、不调用 `unrar.dll` |

许可要点：

- 允许在软件包中分发未修改的 UnRAR；
- 不使用或反编译 UnRAR/RAR 二进制与源码重建 RAR 压缩算法；
- 不随包 `WinRAR.exe`、`Rar.exe`；
- 明确标注为独立组件，不表示采用 Apache-2.0。

## 2. hashcat 8.0.0（Windows x64）

| 项 | 值 |
|---|---|
| 组件 | hashcat 8.0.0 |
| 许可 | MIT（Copyright © 2015–2026 Jens Steube） |
| 来源 | `https://hashcat.net/files/hashcat-8.0.0.7z` |
| GitHub 镜像 | `https://github.com/hashcat/hashcat/releases/download/v8.0.0/hashcat-8.0.0.7z` |
| 来源包 SHA-256 | `9fa86e1bfd5dd898d3c83aa38a67b08db1ba5d2f5252dffa2af44a8c62585f49` |
| 主许可文件 | `third_party/hashcat/docs/license.txt` |
| 主许可 SHA-256 | `718ba734d328a69a9041867709e5d23ec44e86cc3bcfc25c91fab958acb5ffe7` |
| 第三方声明目录 | `third_party/hashcat/docs/license_libs/` |
| 分发方式 | 外部进程；不是 Cargo 依赖；不复制内核；不随包 GPU 驱动 |

### hashcat 主二进制

| 文件 | SHA-256 |
|---|---|
| `hashcat.exe` | `1af92a590ecfaf94d772f622cf6e6731bb33a46a7a0029783417a6ffcb3c7083` |
| `hashcat.dll` | `a43c2dd1045286e0d6f8d6dbe9862d7b02820db350b650b1819c1df23fc89d93` |
| `hashcat.bin` | `f8fc2a9e28834c634815089eb6c3aab7e5063a35727049dcbfbdd3260395da85` |
| `hashcat.hcstat2` | `50d6758a0160becc39d6c51f7ccaae7e3ebdb54ff971d70e39ff6a9f6ba34f63` |
| `zlib1.dll` | `fc6179ffb4ae925c10747224d110f53249a7eea9a117dd150f6584f72b2423cd` |
| `liblzma.dll` | `85d05c202f48e7037af781ea9c893a655adf113ce1c6c7f683d2a855b32e1157` |
| `libzstd.dll` | `fe880e7303c426c7f61a105e6007593541fd74d0759d649b4735793e4c6a28f6` |

### hashcat 第三方许可

| 文件 | SHA-256 |
|---|---|
| `ARGON2_LICENSE.txt` | `0aa8446f159d45f4f25313e815db8f45f13ac69d161d8fc7205ce3425e23bf35` |
| `LITEPCIE_LICENSE.txt` | `27b21cc74d128c0a5948f4dc40e403edeeda6eadf7263fbef70f5a18c043cf48` |
| `MINIZ_LICENSE.txt` | `0115478d567121238cf6cc1c0c361926cf07a49d9e4c9e66da97fac6a01646b3` |
| `OPENCL_HEADERS_LICENSE.txt` | `3ddf9be5c28fe27dad143a5dc76eea25222ad1dd68934a047064e56ed2fa40c5` |
| `PPMD_LICENSE.txt` | `13144e4b5f269ee8e89d6514b23f14d106ee248738ede3456ddef7a9d6f6fa5a` |
| `SCRYPT_JANE_LICENSE.txt` | `42cb8651bc0db9512bc2577001ff6f68e3744912184064d024a24348f80ca630` |
| `SSE2NEON_LICENSE.txt` | `619b163dd5cd5e34e4747b951bb629cbfb060b48df7e1976b06efb0e4d88fb32` |
| `XILINX_FSBL_LICENSE.txt` | `ce1a2ed60e909cedf937decbdf05f973f2ee464b3e1bf2a05fe7c860c1bb0296` |
| `XZ_LICENSE.txt` | `f807bc0b1a456382066dd1b1398d9b75796a7e7fc7cd6dcc502d31ea5c898c71` |
| `YESCRYPT_LICENSE.txt` | `030b1366d700cd13b07f848921d5d2482ea45c5e8a040e31121d751a69f25858` |
| `ZLIB_LICENSE.txt` | `480a04228d6f679bb4ad6d88fd196ee9921a02960c284e74a1da03933bbfcf2e` |
| `ZSTD_LICENSE.txt` | `d3baadc2e1dd7a7e0b483633e6b39743c16a16f28d696baff507fcd451f3d4ad` |
| `ZTEX_BITSTREAM_LICENSE.txt` | `34ab11ea5da91844a7d886b6a7b78160e416ce530b4c0143b0e551cda2be65ce` |
| `ZTEX_SOLDERPAD_LICENSE.txt` | `dc4b21d27b013639280ab045660e046e5cc0f0652f28ecf3ff2115a8ad8529c1` |

## 3. 明确不随包

- `WinRAR.exe`、`Rar.exe`；
- CUDA Toolkit、HIP SDK、GPU 驱动；
- `unrar.dll` 或其他 RAR 链接库；
- RAR 源码、hashcat 内核源码、样本档案、字典、密钥。

## 4. 发布门禁

发布流水线必须：

1. 从 manifest 的 HTTPS URL 获取来源包；
2. 校验来源包 SHA-256；
3. 只提取 manifest 列出的文件；
4. 校验每个随包文件 SHA-256；
5. 确认许可证文件存在且哈希匹配；
6. 确认 `forbidden_paths` 不存在。

任一步失败即终止发布构建。
