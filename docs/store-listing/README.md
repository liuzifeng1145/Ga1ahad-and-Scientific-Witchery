# Microsoft Store 文案包 · Ga1ahad and Scientific Witchery 0.5

三语（简体中文 / English / 日本語）商店文案 + PC 徽标。对应 Partner Center：产品管理 → 产品一览（Store 一览）。

## 语言文件

| Partner Center 语言 | 文件 |
| --- | --- |
| 中文（中国） | `zh-CN.md` |
| English | `en.md` |
| 日本語 | `ja.md` |

> Store 介绍只上 **简体中文 / English / 日本語** 三语；繁体中文界面仍保留在 App 内，但不放进商店介绍（减少维护）。

每个文件都按页面字段分好；粘贴区为**纯文本**（无 Markdown 星号），可直接整段粘贴：

- `产品名称` → 产品名称
- `简短描述` → 若页面有简短描述字段（当前截图没有，可忽略）
- `说明` → **说明 \***（必填）
- `此版本的新增功能` → 此版本的新增功能（首次提交也可留空，已备好）
- `产品功能` → 产品功能（官方限制：**每个功能 ≤200 字符、最多 20 条**；文件开头给的是 1 条 ≤200 字总述版，适合只显示一个输入框；若页面允许逐条添加，可用下方每条都 <200 字符的短列表）
- 隐私政策 URL / 支持 URL / 系统要求 / 年龄分级 / 类别 / 搜索词

## 通用字段（所有语言相同）

- **隐私政策 URL**：`https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/blob/master/docs/PRIVACY.md`
- **支持 URL**：`https://site.liuzifeng.top/Ga1ahad-and-Scientific-Witchery/`（英文页 `/en/`）
- **系统要求**：Windows 10 1809（17763）x64 及以上；推荐 Windows 11；包内自带 .NET 8；需本机运行 Agent
- **年龄分级**：所有人 / 3+；无广告、无内购、无公共社交
- **类别**：开发人员工具（Developer tools）→ 子类别：实用工具（Utilities）；辅助类别可选 实用程序 + 工具（Utilities + tools）
- **搜索词**：每条 ≤30 字符、最多 7 条、合计 ≤21 个不同单词

## PC 商店徽标（PNG，已按截图尺寸生成）

目录：`C:\Users\liuzi\Downloads\GASW-0.5-store\badges\`

| 文件 | 尺寸 | 用途 |
| --- | --- | --- |
| `store-badge-300x300.png` | 300×300 | 面向 Windows 10/11 客户的 300×300 徽标 |
| `store-badge-150x150.png` | 150×150 | 150×150 徽标 |
| `store-badge-71x71.png` | 71×71 | 71×71 徽标 |

- 严格正方形、**无圆角**、尺寸刚好（300×300 / 150×150 / 71×71），PNG；四角已用原图标底色 #0B1512 填实，角落不透明
- 直接对应「Microsoft Store 徽标」页中「面向 Windows 10/11 客户 显示在 Microsoft Store 中」的三个加号（300×300 / 150×150 / 71×71）
- 9:16 短海报（720×1080 / 1440×2160）与 1:1 大徽章（1080×1080 / 2160×2160）是 Xbox 区，PC 不需要；需要的话可再生成
- 其余图标在 `C:\Users\liuzi\Downloads\GASW-0.5-store\icons\`

## 提交提醒

- 新版完整包（待重新上传/校验）：`GASW.WinUI-0.5.0.0-x64-store-unsigned.msix`（114.55 MB，SHA-256 `57A0572B636371A07C8F32FB5BBC0E3933A521CDA764609F650D6843E5076959`；真实身份；内置 Agent 运行组件，首次启动自动释放并启动；未签名由 Store 重签）
- 截图：PC 至少 1 张、建议 ≥4 张；4:3（如 1920×1440 / 1600×1200）或 16:9（1366×768 或更大），PNG，<50MB
- `runFullTrust` 说明（提交说明/备注可直接用）：
  > 本应用是 Windows 桌面硬件监控与本地自动化工具：读取本机 CPU/GPU/内存/温度/网络/外部设备读数并在界面显示；启动用户在应用内配置的本地应用快捷项；通过本机回环地址（127.0.0.1）连接用户自行运行的 Agent。不收集、不上传任何数据；不含遥测、广告或崩溃上报。
- 首次上架：先别改已验证的包；先在当前提交里完成 Store 一览与提交。
