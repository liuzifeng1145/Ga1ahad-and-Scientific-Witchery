# 基线安装包（只读）

本目录保存 GASW 重改的**原始参照物**：Excαlibur 1.2 的官方安装包。它们只用于对照、回归与溯源，**任何构建、签名、重打包都不得写入这里**。

| 文件 | 大小 | SHA-256 |
| --- | ---: | --- |
| `installers/Excalibur-Setup-1.2.exe` | 99,123,200 B | `998751FE4B730AF1FAFE4BFDE94B4F25D6D3EDFF4E6A30FFA0167F21E24E95A2` |
| `installers/Excalibur-android-1.2.apk` | 23,827,546 B | `7E99F4F20BA049D125C3E95A698F8CD5D7852F276196B1FED1607BEDD848CBD0` |

来源：

- 仓库：`G:\Users\liuzi\Documents\deepseek-harness\default-workspace\Excalibur`
- 路径：`release/Excalibur-Setup-1.2.exe`、`release/Excalibur-android-1.2.apk`
- 上游提交：`90c5d34a42da74fa14060db167be90460ec2cd0b`（2026-12-01）
- 复制时间：2026-12-01（UTC+8）

约束：

1. `installers/` 下的文件已置为只读，并加入 `.gitignore`（体积原因不重复入库）。
2. 需要校验时执行：`pwsh tools/verify-baseline.ps1`。
3. 若必须更新基线（例如换用 1.3），先归档旧基线并在 `SHA256SUMS.txt` 与本文档中记录，不得覆盖历史哈希。
