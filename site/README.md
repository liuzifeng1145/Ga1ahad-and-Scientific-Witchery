# GASW 官网（静态版）

`site/` 是 GASW 的官方主页，零依赖静态 HTML/CSS/JS，中文为默认语言，`en/` 为英文版。两个页面结构完全一致，只替换文案，便于后续同步。

## 本地预览

```powershell
node tools/serve-site.mjs 8901
# http://127.0.0.1:8901/      中文
# http://127.0.0.1:8901/en/   英文
```

## 目录

```
site/
├─ index.html                中文首页
├─ en/index.html             英文首页（同一框架，仅文案不同）
├─ assets/css/site.css       设计系统与响应式
├─ assets/js/site.js         导航、滚动揭示、BGM 播放器
├─ assets/img/mark.svg       GASW 标志
├─ assets/img/ga1ahad-cover.jpg  从 NCM 内嵌封面提取（640×640）
├─ assets/lyrics/ga1ahad.lrc    原始 LRC（74 行，含 3 段间奏空行）
├─ assets/audio/             ga1ahad.ogg / .mp3（构建生成，不入库）
└─ downloads/                安装包（构建生成，不入库）
```

歌词列表由 LRC 生成到两个页面的 `<!-- LYRICS:START -->` 标记之间：

```powershell
node tools/build-lyrics.mjs "D:\CloudMusic\VipSongsDownload\Mili - Ga1ahad and Scientific Witchery.lrc"
```

播放时当前行高亮、自动滚动，点击任意一行可 seek；BGM 胶囊的副标题同步显示当前句。

## 背景音乐

源文件：`D:\CloudMusic\VipSongsDownload\Mili - Ga1ahad and Scientific Witchery.ncm`

`.ncm` 不能直接被浏览器播放。仓库内提供了两段式工具：

1. `tools/ncm/NcmDecrypt.cs`：把 NCM 容器解成原始无损流（本项目为 192 kHz / 24-bit FLAC）。
2. `tools/convert-bgm.ps1`：调用 ffmpeg 转成网页格式。

```powershell
# 默认 OGG Vorbis（4.5 MB，页面优先加载）
pwsh tools/convert-bgm.ps1 -InputNcm "D:\CloudMusic\VipSongsDownload\Mili - Ga1ahad and Scientific Witchery.ncm"

# MP3 兜底（5.1 MB）
pwsh tools/convert-bgm.ps1 -InputNcm "...ncm" -Format mp3

# 需要无压缩母带时（约 37 MB，不建议直接用于网页）
pwsh tools/convert-bgm.ps1 -InputNcm "...ncm" -Format wav
```

页面使用 `<audio>` + `<source>`（OGG → MP3），点击右下角胶囊才播放，不做自动播放。封面在解密时从 NCM 的图片段直接提取（明文 JPEG），已保存为 `assets/img/ga1ahad-cover.jpg`。

> 版权：音乐与封面版权归 Mili 及原权利人所有。站点仅作个人作品展示与试听，音频文件不随安装包分发；`site/assets/audio/` 与 `site/downloads/` 已加入 `.gitignore`。

## 双语

- 中文：`/`（`lang="zh-CN"`）
- 英文：`/en/`（`lang="en"`）
- 已设置 `hreflang`、`canonical`、Open Graph 与 `prefers-reduced-motion`。
- 后续发布路径按 `https://www.liuzifeng.top/gasw/` 规划；若换域名，只需同步 `<link rel="canonical">`、`hreflang` 与分享图路径。

## 部署

站点是纯静态文件，可放到任意静态托管（Cloudflare Pages / Netlify / Nginx）。部署前先构建安装包并复制到 `site/downloads/`：

```powershell
pwsh tools/package.ps1
Copy-Item dist\GASW-Setup-0.1.0-alpha.exe site\downloads\
Copy-Item apps\android\build-output\GASW-debug.apk site\downloads\GASW-android-0.1.0-alpha.apk
```

## 检查清单

- [x] 中文 / 英文两份 HTML，结构与类名一致
- [x] 390 / 1280 / 1440 宽度无横向溢出
- [x] BGM 手动播放 / 暂停、音量淡入淡出、`prefers-reduced-motion`
- [x] 键盘可达：跳过链接、按钮原生焦点、BGM `aria-pressed`
- [x] 无外部字体/CDN 依赖，离线可预览
