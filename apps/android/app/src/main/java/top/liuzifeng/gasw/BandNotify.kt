package top.liuzifeng.gasw

import android.app.NotificationChannel
import android.app.NotificationManager
import android.content.Context
import android.os.Build
import androidx.core.app.NotificationCompat
import top.liuzifeng.gasw.data.AlertInfo

/**
 * 手环适配（以小米手环 9 Pro 为基准）。
 *
 * 手环本体跑不了第三方 App，只能通过「手机通知 → 小米运动健康同步到手表」这条路。
 * 所以这里的重点是：把告警压缩成手环能用一行显示的长度。
 */
object BandNotify {
    private const val CHANNEL_ID = "gasw_alerts"
    private var seq = 0

    fun ensureChannel(ctx: Context) {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.O) return
        val mgr = ctx.getSystemService(NotificationManager::class.java) ?: return
        if (mgr.getNotificationChannel(CHANNEL_ID) != null) return
        val ch = NotificationChannel(CHANNEL_ID, ctx.getString(R.string.band_channel_name), NotificationManager.IMPORTANCE_HIGH)
        ch.description = ctx.getString(R.string.band_channel_desc)
        ch.enableVibration(true)
        ch.setShowBadge(true)
        mgr.createNotificationChannel(ch)
    }

    /** 手环单行显示：标题 ≤ 10 字，正文 ≤ 22 字。 */
    fun notifyAlert(ctx: Context, alert: AlertInfo) {
        ensureChannel(ctx)
        val mgr = ctx.getSystemService(NotificationManager::class.java) ?: return
        val title = shortTitle(ctx, alert)
        val body = shortBody(alert)
        val n = NotificationCompat.Builder(ctx, CHANNEL_ID)
            .setSmallIcon(android.R.drawable.stat_notify_error)
            .setContentTitle(title)
            .setContentText(body)
            .setPriority(NotificationCompat.PRIORITY_HIGH)
            .setAutoCancel(true)
            .setOnlyAlertOnce(false)
            .build()
        try { mgr.notify(1000 + (seq++ % 20), n) } catch (_: Exception) { }
    }

    private fun shortTitle(ctx: Context, a: AlertInfo): String {
        val t = a.title.ifBlank { ctx.getString(R.string.band_channel_name) }
        return t.replace("\n", " ").take(10)
    }

    private fun shortBody(a: AlertInfo): String {
        // 服务端已经给了 title/body，直接压缩成手环一行
        val raw = a.body?.takeIf { it.isNotBlank() } ?: a.title
        return raw.replace("\n", " ").take(22)
    }
}
