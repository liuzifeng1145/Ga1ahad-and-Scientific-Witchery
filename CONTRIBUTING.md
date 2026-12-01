# 参与贡献

## 提 Issue

- 描述现象、期望、实际结果
- 附上：系统版本、Excαlibur 版本、数据源（AIDA64 / HWiNFO / 内置）
- 涉及中继的问题，附上 `https://<你的中继>/api/v1/health` 的返回（不要贴 token）

## 提 Pull Request

1. Fork → 建分支（`feat/xxx` 或 `fix/xxx`）
2. 本地验证：
   ```bash
   # 中继
   cd apps/relay && node --test test/
   # Android（需 JDK 21 + Android SDK）
   cd apps/android && ./gradlew :app:assembleRelease
   # Windows agent（需 .NET Framework 4.8 的 csc）
   powershell -File apps/windows-agent/build.ps1
   ```
3. PR 描述里写清改了什么、为什么、怎么验证的

## 做 mod 版

MIT 许可允许自由 fork 与再分发，只需保留 `LICENSE` 中的版权声明。

如果你做出了更好的版本，非常欢迎把改进提回来——做得比上游好，那就会成为上游。
