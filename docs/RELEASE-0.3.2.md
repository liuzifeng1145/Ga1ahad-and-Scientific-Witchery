# GASW 0.3.2

修复快捷启动配置在 Agent 重启后丢失的问题。

## 修复

- `Config.Save()` 现在会写入 `quickLaunch`、`quiet.*`、`customFont`、`backgroundImage`
- 实测流程：添加 6 个快捷项 → Agent 重启 → 6 项仍然存在
- `config.json` 持久化包含 `quickLaunch`

## 版本

- Windows Agent / 安装器：0.3.2
- Android：0.3.2，versionCode 7

0.3.2 未放官网更新日志。
