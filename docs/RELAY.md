# GASW 中继部署（Cloudflare 通道）

## 当前生产中继

- 公网：`https://relay.liuzifeng.top`
- 本机端口：`127.0.0.1:8790`
- 隧道：Cloudflare **named tunnel** `12b45e8a-8632-44f7-a7e3-f7947090e5f0`
- 配置：`%LOCALAPPDATA%\Programs\GASW\runtime\cloudflared-config.yml`
- 数据：`%LOCALAPPDATA%\Programs\GASW\runtime\relay-data`
- 登录账号与设备绑定保存在 `state.json`，JWT 签名密钥在 `secret.txt`

从 0.3 起不再使用本地 quick tunnel / `trycloudflare.com` 临时地址，也不再把局域网中继作为正式接入方案；所有远端接入统一走 Cloudflare。

## 自愈

`GASW Relay Watchdog`（HKCU Run）常驻，每 60 秒检查：

1. 本地 `http://127.0.0.1:8790/api/v1/health`
2. 公网 `https://relay.liuzifeng.top/api/v1/health`

任一下线会分别重启 Node relay 或命名隧道。启动脚本：

`%LOCALAPPDATA%\Programs\GASW\runtime\start-relay-8790.ps1`

## 注意

- 不再使用随机 `trycloudflare.com` 临时隧道。
- 中继 `secret.txt` 必须固定并备份；更换会让已签发的账号 token 失效。
- 旧的 `Excalibur Relay` 自启动项已移除，避免和 GASW relay 抢 8790/隧道。
