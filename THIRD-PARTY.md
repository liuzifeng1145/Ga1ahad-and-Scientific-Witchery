# 第三方组件与素材

GASW 本体以 MIT 许可发布。安装包内随附或运行时依赖的第三方组件遵循各自许可。

## 随安装包分发

| 组件 | 用途 | 许可 | 说明 |
| --- | --- | --- | --- |
| [Node.js](https://nodejs.org/) 20 LTS | 运行内置中继 | MIT | 单文件 `node.exe` 随包分发，保留版权声明 |
| [cloudflared](https://github.com/cloudflare/cloudflared) | Cloudflare 隧道 | Apache-2.0 | 随包分发；使用即表示接受 Cloudflare 服务条款 |
| [HarmonyOS Sans SC](https://developer.harmonyos.com/) | 控制台与 Android 中文字体 | 华为 HarmonyOS Sans 字体许可 | 随包分发；保留原许可声明 |

## 运行时可选（不随包分发）

| 组件 | 用途 | 说明 |
| --- | --- | --- |
| [AIDA64 Extreme](https://www.aida64.com/) | 传感器共享内存 | 商业软件，不随包分发；安装器只提供官方下载入口 |
| [HWiNFO64](https://www.hwinfo.com/) | 传感器共享内存 | 免费软件，不随包分发；只提供官方下载入口 |
| [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) | 承载控制台窗口 | 微软产品，Win11 自带，Win10 需自行安装 |

## 开发依赖

| 组件 | 许可 |
| --- | --- |
| [Jetpack Compose](https://developer.android.com/jetpack/compose) / AndroidX | Apache-2.0 |
| [OkHttp](https://square.github.io/okhttp/) | Apache-2.0 |
| [Kotlin](https://kotlinlang.org/) / kotlinx.coroutines | Apache-2.0 |
| Roslyn（C# 编译器，仅构建期） | MIT |
| Gradle 8.9 / Android SDK 34 | Apache-2.0 |

## 名称、音乐与封面

| 素材 | 权利 | 用途 |
| --- | --- | --- |
| 曲名《Ga1ahad and Scientific Witchery》 | Mili / 原权利人 | 产品命名灵感；与 Mili 无隶属关系 |
| 歌曲音频 | Mili / 原权利人 | **仅官网试听**，不随安装包分发，不纳入 git |
| 专辑封面（640×640） | 绘制：藤森倉（Ao Fujimori） | 官网展示与文档；版权归原权利人 |

官网的 NCM → FLAC → OGG/MP3 转换只在本机进行；生成物位于 `site/assets/audio/`
且被 `.gitignore` 排除。

## 致谢

- 命名与灵感：[Mili](https://projectmili.com/)《Ga1ahad and Scientific Witchery》（*Miracle Milk*, 2016）
- 前作与代码基线：[Excαlibur](https://github.com/dasabi114514/Excalibur)（MIT）
- 传感器生态：AIDA64（FinalWire Ltd.）、HWiNFO64（Martin Malík）
- 隧道：Cloudflare Tunnel

> 若你是上述组件的权利人并认为本项目的分发方式不妥，请通过仓库 Issue 联系，会立即调整。
