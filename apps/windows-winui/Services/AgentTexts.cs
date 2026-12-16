namespace Gasw.WinUI.Services;

/// <summary>
/// Source-keyed translations for human-readable text served by the Agent API.
///
/// The Agent answers in zh-CN regardless of the configured UI language, so the WinUI client
/// maps the known Agent strings on the read side — the same approach as the Web console's
/// <c>locales.js</c> (translations here are kept aligned with it). Covered:
///
/// * capability registry (GET /api/capabilities): names, groups, targets, descriptions,
///   parameter descriptions (the quick-launch enum options are real app names and stay raw);
/// * relay status (GET /api/relay/status): detail text, plus the dynamic "已登录 …",
///   "设备绑定失败：…" and "中继连接失败：…" forms;
/// * data-source status (GET /api/state snapshot.sources[].detail): AIDA64 / HWiNFO states,
///   plus the dynamic "shared memory · N 项" form;
/// * GASW-native sensor names (GET /api/state snapshot.sensors[].name): the native provider
///   labels and the "C: 已用 / C: 读取 / C: 写入" drive-name family;
/// * generic state tokens used by relay/source status (see <see cref="States"/>).
///
/// Everything else (device name, app names, volume labels, NIC names, Windows edition,
/// media titles, process names, AIDA64/HWiNFO sensor names, user error details, ...) is real
/// data and falls through unchanged.
/// </summary>
internal static class AgentTexts
{
    public static readonly IReadOnlyDictionary<string, LocalizedText> All = new Dictionary<string, LocalizedText>(StringComparer.Ordinal)
    {
        // ── capability registry (GET /api/capabilities) ─────────────────────────────
        ["媒体播放控制"] = new("媒体播放控制", "媒體播放控制", "媒體播放控制", "Media playback", "メディア再生"),
        ["媒体"] = new("媒体", "媒體", "媒體", "Media", "メディア"),
        ["控制 Windows 当前媒体会话：播放 / 暂停、上一首、下一首。场景可调用它切歌或静音前暂停。"] = new("控制 Windows 当前媒体会话：播放 / 暂停、上一首、下一首。场景可调用它切歌或静音前暂停。", "控制 Windows 目前的媒體工作階段：播放 / 暫停、上一首、下一首。場景可呼叫它切歌或靜音前暫停。", "控制 Windows 目前的媒體工作階段：播放 / 暫停、上一首、下一首。場景可呼叫它切歌或靜音前暫停。", "Control the current Windows media session: play / pause, previous, next. Scenarios can use it to skip tracks or pause before muting.", "Windows の現在のメディア セッションを制御します：再生 / 一時停止、前へ、次へ。シーンから呼び出して曲送りやミュート前の一時停止に使えます。"),
        ["风扇手动转速"] = new("风扇手动转速", "風扇手動轉速", "風扇手動轉速", "Manual fan speed", "ファン手動回転数"),
        ["散热"] = new("散热", "散熱", "散熱", "Cooling", "冷却"),
        ["设置 GPU 风扇百分比（30–100）。低于 30% 会被拒绝；无 NVIDIA GPU 或 NVML 不可用时调用失败。"] = new("设置 GPU 风扇百分比（30–100）。低于 30% 会被拒绝；无 NVIDIA GPU 或 NVML 不可用时调用失败。", "設定 GPU 風扇百分比（30–100）。低於 30% 會被拒絕；沒有 NVIDIA GPU 或 NVML 不可用時呼叫失敗。", "設定 GPU 風扇百分比（30–100）。低於 30% 會被拒絕；沒有 NVIDIA GPU 或 NVML 不可用時呼叫失敗。", "Set the GPU fan percentage (30–100). Values below 30% are rejected; calls fail without an NVIDIA GPU or when NVML is unavailable.", "GPU ファンの割合（30–100）を設定します。30% 未満は拒否されます。NVIDIA GPU がない場合や NVML が利用できない場合は失敗します。"),
        ["30–100 的百分比"] = new("30–100 的百分比", "30–100 的百分比", "30–100 的百分比", "Percentage 30–100", "30–100 の割合"),
        ["风扇恢复自动"] = new("风扇恢复自动", "風扇恢復自動", "風扇恢復自動", "Restore auto fan", "ファン自動に戻す"),
        ["结束手动/曲线控制，把风扇交还给驱动或厂商工具。"] = new("结束手动/曲线控制，把风扇交还给驱动或厂商工具。", "結束手動 / 曲線控制，把風扇交還給驅動程式或廠商工具。", "結束手動 / 曲線控制，把風扇交還給驅動程式或廠商工具。", "End manual / curve control and hand the fan back to the driver or vendor tool.", "手動 / カーブ制御を終了し、ファンをドライバーまたはベンダー ツールに戻します。"),
        ["设备重命名"] = new("设备重命名", "裝置重新命名", "裝置重新命名", "Rename device", "デバイス名の変更"),
        ["设备"] = new("设备", "裝置", "裝置", "Device", "デバイス"),
        ["修改当前电脑在手机与中继上的显示名称。"] = new("修改当前电脑在手机与中继上的显示名称。", "修改目前電腦在手機與中繼上的顯示名稱。", "修改目前電腦在手機與中繼上的顯示名稱。", "Change the display name of this PC on the phone and the relay.", "スマホとリレーに表示されるこの PC の名前を変更します。"),
        ["1–64 个字符"] = new("1–64 个字符", "1–64 個字元", "1–64 個字元", "1–64 characters", "1～64 文字"),
        ["主音量"] = new("主音量", "主音量", "主音量", "Master volume", "主音量"),
        ["设置 Windows 主音量（0–100），与任务栏音量滑杆同一套 Core Audio 接口。"] = new("设置 Windows 主音量（0–100），与任务栏音量滑杆同一套 Core Audio 接口。", "設定 Windows 主音量（0–100），與工作列音量滑桿同一套 Core Audio 介面。", "設定 Windows 主音量（0–100），與工作列音量滑桿同一套 Core Audio 介面。", "Set the Windows master volume (0–100), using the same Core Audio interface as the taskbar volume slider.", "Windows の主音量（0–100）を設定します。タスクバーの音量スライダーと同じ Core Audio インターフェイスを使用します。"),
        ["屏幕亮度"] = new("屏幕亮度", "螢幕亮度", "螢幕亮度", "Screen brightness", "画面の明るさ"),
        ["显示"] = new("显示", "顯示", "顯示", "Display", "ディスプレイ"),
        ["后续"] = new("后续", "後續", "後續", "Later", "今後"),
        ["设置屏幕亮度。台式机通常不支持；计划先检测 WMI 亮度接口再暴露。"] = new("设置屏幕亮度。台式机通常不支持；计划先检测 WMI 亮度接口再暴露。", "設定螢幕亮度。桌上型電腦通常不支援；計畫先偵測 WMI 亮度介面再開放。", "設定螢幕亮度。桌上型電腦通常不支援；計畫先偵測 WMI 亮度介面再開放。", "Set screen brightness. Desktops usually do not support it; WMI brightness support will be probed before exposing it.", "画面の明るさを設定します。デスクトップでは通常サポートされません。WMI の明るさインターフェイスを検出してから公開する予定です。"),
        ["免打扰"] = new("免打扰", "勿擾模式", "勿擾模式", "Do not disturb", "集中モード"),
        ["专注"] = new("专注", "專注", "專注", "Focus", "集中"),
        ["开启/关闭 Windows 通知免打扰。计划在 1.0 正式版接入专注助手/通知状态。"] = new("开启/关闭 Windows 通知免打扰。计划在 1.0 正式版接入专注助手/通知状态。", "開啟/關閉 Windows 通知勿擾模式。計畫在 1.0 正式版接入專注輔助/通知狀態。", "開啟/關閉 Windows 通知勿擾模式。計畫在 1.0 正式版接入專注輔助/通知狀態。", "Turn Windows Do Not Disturb on/off. Planned for 1.0, wired to Focus Assist / notification state.", "Windows の通知の集中モードをオン/オフします。1.0 正式版で集中アシスト / 通知状態と連携する予定です。"),
        ["true 开启，false 关闭"] = new("true 开启，false 关闭", "true 開啟，false 關閉", "true 開啟，false 關閉", "true to enable, false to disable", "true で有効、false で無効"),
        ["静默音量"] = new("静默音量", "靜音音量", "靜音音量", "Quiet hours volume", "静音時間の音量"),
        ["音量"] = new("音量", "音量", "音量", "Volume", "音量"),
        ["可选的夜间静默音量：在设定时段把主音量限制在指定百分比。支持内置后台或 Windows 计划任务两种通道。"] = new("可选的夜间静默音量：在设定时段把主音量限制在指定百分比。支持内置后台或 Windows 计划任务两种通道。", "可選的夜間靜音音量：在設定時段把主音量限制在指定百分比。支援內建背景或 Windows 排程工作兩種通道。", "可選的夜間靜音音量：在設定時段把主音量限制在指定百分比。支援內建背景或 Windows 排程工作兩種通道。", "Optional quiet-hours volume: limit the master volume to a set percentage during a chosen time window. Works via the built-in background worker or Windows Task Scheduler.", "任意の夜間静音音量：設定した時間帯に主音量を指定の割合に制限します。内蔵バックグラウンドまたは Windows タスク スケジューラの 2 つの方式に対応します。"),
        ["静默音量上限，默认 50"] = new("静默音量上限，默认 50", "靜音音量上限，預設 50", "靜音音量上限，預設 50", "Quiet-hours volume limit, default 50", "静音時間の音量上限（既定 50）"),
        ["快捷启动"] = new("快捷启动", "快速啟動", "快速啟動", "Quick launch", "クイック起動"),
        ["进程"] = new("进程", "處理程序", "處理程序", "Processes", "プロセス"),
        ["启动已检测到的本地应用（QQ、微信、Steam、Chrome、Edge、资源管理器）。不是任意命令执行，只接受已登记别名。"] = new("启动已检测到的本地应用（QQ、微信、Steam、Chrome、Edge、资源管理器）。不是任意命令执行，只接受已登记别名。", "啟動已偵測到的本機應用程式（QQ、微信、Steam、Chrome、Edge、檔案總管）。不是任意命令執行，只接受已登記別名。", "啟動已偵測到的本機應用程式（QQ、微信、Steam、Chrome、Edge、檔案總管）。不是任意命令執行，只接受已登記別名。", "Launch detected local apps (QQ, WeChat, Steam, Chrome, Edge, File Explorer). This is not arbitrary command execution; only registered aliases are accepted.", "検出済みのローカル アプリ（QQ、WeChat、Steam、Chrome、Edge、エクスプローラー）を起動します。任意のコマンド実行ではなく、登録済みの別名のみを受け付けます。"),
        ["电脑端已配置的快捷启动项 ID 或名称"] = new("电脑端已配置的快捷启动项 ID 或名称", "電腦端已設定的快捷啟動項 ID 或名稱", "電腦端已設定的快捷啟動項 ID 或名稱", "ID or name of a Quick Launch shortcut configured on the PC", "PC 側で設定済みのクイック起動項目の ID または名前"),

        // ── relay detail (GET /api/relay/status .detail) ────────────────────────────
        ["未连接中继"] = new("未连接中继", "未連線中繼", "未連線中繼", "Relay not connected", "リレー未接続"),
        ["已通过中继在线"] = new("已通过中继在线", "已透過中繼上線", "已透過中繼上線", "Online via relay", "リレー経由でオンライン"),
        ["已断开中继"] = new("已断开中继", "已中斷中繼", "已中斷中繼", "Relay disconnected", "リレーから切断しました"),
        ["正在连接中继…"] = new("正在连接中继…", "正在連線中繼…", "正在連線中繼…", "Connecting to relay…", "リレーに接続中…"),
        ["中继断开，正在重连…"] = new("中继断开，正在重连…", "中繼中斷，正在重新連線…", "中繼中斷，正在重新連線…", "Relay disconnected; reconnecting…", "リレーが切断されました。再接続中…"),
        ["等待 Microsoft 账户授权"] = new("等待 Microsoft 账户授权", "等待 Microsoft 帳戶授權", "等待 Microsoft 帳戶授權", "Waiting for Microsoft account authorization", "Microsoft アカウントの認可待ち"),
        ["中继地址已更新，请重新登录"] = new("中继地址已更新，请重新登录", "中繼位址已更新，請重新登入", "中繼位址已更新，請重新登入", "Relay address updated; sign in again", "リレー アドレスを更新しました。再度ログインしてください"),
        ["登录已过期"] = new("登录已过期", "登入已過期", "登入已過期", "Sign-in expired", "ログインの有効期限切れ"),
        ["设备已绑定"] = new("设备已绑定", "裝置已綁定", "裝置已綁定", "Device linked", "デバイス連携済み"),
        ["登录已失效，请重新登录本地账户"] = new("登录已失效，请重新登录本地账户", "登入已失效，請重新登入本機帳戶", "登入已失效，請重新登入本機帳戶", "Sign-in is no longer valid; sign in to the local account again", "ログインの有効期限が切れました。ローカルアカウントに再度ログインしてください"),
        ["设备令牌已失效，请重新登录"] = new("设备令牌已失效，请重新登录", "裝置權杖已失效，請重新登入", "裝置權杖已失效，請重新登入", "Device token expired; sign in again", "デバイス トークンの有効期限が切れました。再度ログインしてください"),

        // ── data-source detail (GET /api/state snapshot.sources[].detail) ───────────
        ["未运行，或未开启 Sensors → Shared Memory Support"] = new("未运行，或未开启 Sensors → Shared Memory Support", "未執行，或未開啟 Sensors → Shared Memory Support", "未執行，或未開啟 Sensors → Shared Memory Support", "Not running, or \"Sensors → Shared Memory Support\" is not enabled", "実行されていないか、Sensors → Shared Memory Support が有効になっていません"),
        ["registry export · AIDA64 未运行"] = new("registry export · AIDA64 未运行", "registry export · AIDA64 未執行", "registry export · AIDA64 未執行", "registry export · AIDA64 not running", "registry export · AIDA64 は実行されていません"),
        ["已安装 · 需开启「外部应用程序 → 启用共享内存」"] = new("已安装 · 需开启「外部应用程序 → 启用共享内存」", "已安裝 · 需開啟「外部應用程式 → 啟用共用記憶體」", "已安裝 · 需開啟「外部應用程式 → 啟用共用記憶體」", "Installed · enable \"External applications → Shared memory\"", "インストール済み · 「外部アプリケーション → 共有メモリを有効にする」をオンにしてください"),
        ["未安装"] = new("未安装", "未安裝", "未安裝", "Not installed", "未インストール"),

        // ── GASW-native sensor names (GET /api/state snapshot.sensors[].name) ───────
        ["CPU 总占用"] = new("CPU 总占用", "CPU 總使用率", "CPU 總使用率", "CPU total usage", "CPU 合計使用率"),
        ["CPU 频率"] = new("CPU 频率", "CPU 頻率", "CPU 頻率", "CPU clock", "CPU 周波数"),
        ["CPU 温度"] = new("CPU 温度", "CPU 溫度", "CPU 溫度", "CPU temp", "CPU 温度"),
        ["内存占用"] = new("内存占用", "記憶體使用", "記憶體使用", "RAM used", "メモリ使用"),
        ["内存使用率"] = new("内存使用率", "記憶體使用率", "記憶體使用率", "RAM usage", "メモリ使用率"),
        ["GPU 占用"] = new("GPU 占用", "GPU 使用率", "GPU 使用率", "GPU usage", "GPU 使用率"),
        ["GPU 温度"] = new("GPU 温度", "GPU 溫度", "GPU 溫度", "GPU temp", "GPU 温度"),
        ["GPU 功耗"] = new("GPU 功耗", "GPU 功耗", "GPU 功耗", "GPU power", "GPU 消費電力"),
        ["GPU 频率"] = new("GPU 频率", "GPU 頻率", "GPU 頻率", "GPU clock", "GPU 周波数"),
        ["显存占用"] = new("显存占用", "VRAM 使用量", "VRAM 使用量", "VRAM usage", "ビデオメモリ使用量"),
        ["GPU 风扇"] = new("GPU 风扇", "GPU 風扇", "GPU 風扇", "GPU fan", "GPU ファン"),
        ["下行"] = new("下行", "下載", "下載", "Down", "受信"),
        ["上行"] = new("上行", "上傳", "上傳", "Up", "送信"),
        ["电池电量"] = new("电池电量", "電池電量", "電池電量", "Battery level", "バッテリー残量"),
        ["游戏帧率"] = new("游戏帧率", "遊戲 FPS", "遊戲 FPS", "Game FPS", "ゲーム FPS"),
        ["整机功耗（估算）"] = new("整机功耗（估算）", "整機功耗（估算）", "整機功耗（估算）", "Total system power (est.)", "合計消費電力（推定）"),

        // ── other Agent-served labels ───────────────────────────────────────────────
        ["磁盘"] = new("磁盘", "磁碟", "磁碟", "Disk", "ディスク"),
    };

    /// <summary>
    /// Agent state tokens (relay state / provider state) mapped to the same labels the Web
    /// console uses for relay state. Keys are lower-case with separators removed.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, LocalizedText> States = new Dictionary<string, LocalizedText>(StringComparer.Ordinal)
    {
        ["live"] = new("在线", "線上", "線上", "Online", "オンライン"),
        ["online"] = new("在线", "線上", "線上", "Online", "オンライン"),
        ["stale"] = new("延迟", "延遲", "延遲", "Stale", "遅延"),
        ["absent"] = new("未检测到", "未偵測到", "未偵測到", "Not detected", "検出されません"),
        ["error"] = new("异常", "異常", "異常", "Error", "エラー"),
        ["connecting"] = new("连接中", "連線中", "連線中", "Connecting", "接続中"),
        ["awaitinglogin"] = new("等待授权", "等待授權", "等待授權", "Waiting for approval", "承認待ち"),
        ["offline"] = new("未连接", "未連線", "未連線", "Offline", "未接続"),
    };

    /// <summary>
    /// Dynamic Agent messages whose tail is data (account name / error detail). The tail is
    /// kept verbatim; only the fixed prefix (or suffix, for Japanese "… でログイン中") is localized.
    /// </summary>
    public static readonly (string Prefix, string En, string Ja, string ZhTw, string ZhHk, bool JaSuffix)[] PrefixRules =
    {
        ("已登录 ", "Signed in as ", " でログイン中", "已登入 ", "已登入 ", true),
        ("设备绑定失败：", "Device link failed: ", "デバイス連携に失敗：", "裝置綁定失敗：", "裝置綁定失敗：", false),
        ("中继连接失败：", "Relay connection failed: ", "リレー接続に失敗：", "中繼連線失敗：", "中繼連線失敗：", false),
    };

    /// <summary>HWiNFO live detail: "shared memory · N 项" (N = sensor count).</summary>
    public const string SharedMemoryPrefix = "shared memory · ";
    public const string SharedMemorySuffix = " 项";

    /// <summary>Drive-name sensor suffixes: "C: 已用", "C: 读取", "C: 写入".</summary>
    public static readonly (string Suffix, string En, string Ja, string ZhTw, string ZhHk)[] DriveSuffixes =
    {
        ("已用", "used", "使用済み", "已用", "已用"),
        ("读取", "read", "読み取り", "讀取", "讀取"),
        ("写入", "write", "書き込み", "寫入", "寫入"),
    };
}
