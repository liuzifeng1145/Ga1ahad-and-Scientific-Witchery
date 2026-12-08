# GASW 中继部署（稳定点）

## 当前生产中继

- 公网：`https://relay.liuzifeng.top`
- 本机端口：`127.0.0.1:8790`
- 隧道：Cloudflare **named tunnel** `12b45e8a-8632-44f7-a7e3-f7947090e5f0`
- 配置：`%LOCALAPPDATA%\Programs\GASW\runtime\cloudflared-config.yml`
- 数据：`%LOCALAPPDATA%\Programs\GASW\runtime\relay-data`
- 登录账号与设备绑定保存在 `state.json`，JWT 签名密钥在 `secret.txt`

## 自愈

`GASW Relay Watchdog`（HKCU Run）常驻，每 60 秒检查：

1. 本地 `http://127.0.0.1:8790/api/v1/health`
2. 公网 `https://relay.liuzifeng.top/api/v1/health`

任一下线会分别重启 Node relay 或命名隧道。启动脚本：

`%LOCALAPPDATA%\Programs\GASW\runtime\start-relay-8790.ps1`

## 稳定接入点

优先级：

1. 公网命名隧道：`https://relay.liuzifeng.top`
2. 同一局域网直连 Agent：`ws://<PC-LAN-IP>:8901/ws`（不经公网，最稳）
3. 本地调试：`http://127.0.0.1:8790`

## 注意

- 不再使用随机 `trycloudflare.com` 临时隧道作为长期入口。
- 中继 `secret.txt` 必须固定并备份；更换会让已签发的账号 token 失效。
- 旧的 `Excalibur Relay` 自启动项已移除，避免和 GASW relay 抢 8790/隧道。
