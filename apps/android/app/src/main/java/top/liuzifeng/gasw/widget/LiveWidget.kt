package top.liuzifeng.gasw.widget

import android.app.PendingIntent
import android.appwidget.AppWidgetManager
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.widget.RemoteViews
import top.liuzifeng.gasw.MainActivity
import top.liuzifeng.gasw.R

/** 桌面小组件的数据快照（存在 SharedPreferences，进程被杀也能读）。 */
object LiveWidget {
    private const val PREFS = "widget_live"

    data class Snapshot(
        val device: String = "",
        val cpu: Int = -1,
        val cpuTemp: Int = -1,
        val gpu: Int = -1,
        val gpuTemp: Int = -1,
        val memPercent: Int = -1,
        val ts: Long = 0L,
        val online: Boolean = false,
    )

    fun write(ctx: Context, s: Snapshot) {
        ctx.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit()
            .putString("device", s.device)
            .putInt("cpu", s.cpu)
            .putInt("cpuTemp", s.cpuTemp)
            .putInt("gpu", s.gpu)
            .putInt("gpuTemp", s.gpuTemp)
            .putInt("mem", s.memPercent)
            .putLong("ts", s.ts)
            .putBoolean("online", s.online)
            .apply()
    }

    fun read(ctx: Context): Snapshot {
        val p = ctx.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
        return Snapshot(
            device = p.getString("device", "") ?: "",
            cpu = p.getInt("cpu", -1),
            cpuTemp = p.getInt("cpuTemp", -1),
            gpu = p.getInt("gpu", -1),
            gpuTemp = p.getInt("gpuTemp", -1),
            memPercent = p.getInt("mem", -1),
            ts = p.getLong("ts", 0L),
            online = p.getBoolean("online", false),
        )
    }

    /** 主动刷新所有已放置的组件。 */
    fun refresh(ctx: Context) {
        val mgr = AppWidgetManager.getInstance(ctx)
        val cls = ComponentName(ctx, LiveWidgetProvider::class.java)
        val ids = mgr.getAppWidgetIds(cls)
        if (ids.isNotEmpty()) LiveWidgetProvider.update(ctx, mgr, ids)
    }

    fun percent(used: Long?, total: Long?): Int {
        if (used == null || total == null || total <= 0) return -1
        return ((used.toDouble() / total) * 100).toInt().coerceIn(0, 100)
    }

    internal fun views(ctx: Context, layoutId: Int, s: Snapshot, wide: Boolean): RemoteViews {
        val v = RemoteViews(ctx.packageName, layoutId)
        v.setTextViewText(R.id.wDevice, if (s.device.isBlank()) ctx.getString(R.string.app_name) else s.device)
        v.setTextViewText(R.id.wCpu, if (s.cpu >= 0) "${s.cpu}%" else "--")
        v.setTextViewText(R.id.wMem, if (s.memPercent >= 0) "${s.memPercent}%" else "--")
        v.setTextViewText(R.id.wCpuTemp, if (s.cpuTemp > 0) "${s.cpuTemp}°" else "--")
        if (wide) {
            v.setTextViewText(R.id.wGpu, if (s.gpu >= 0) "${s.gpu}%" else "--")
            v.setTextViewText(R.id.wGpuTemp, if (s.gpuTemp > 0) "${s.gpuTemp}°" else "--")
            v.setViewVisibility(R.id.wGpuBox, if (s.gpu >= 0 || s.gpuTemp > 0) android.view.View.VISIBLE else android.view.View.GONE)
        }
        val stale = s.ts == 0L || System.currentTimeMillis() - s.ts > 90_000
        v.setTextViewText(
            R.id.wStatus,
            if (!s.online || stale) ctx.getString(R.string.widget_status_reconnect) else ctx.getString(R.string.widget_status_live),
        )
        v.setTextColor(R.id.wStatus, if (!s.online || stale) 0xFF8A8F98.toInt() else 0xFF34D399.toInt())
        v.setInt(R.id.wRoot, "setAlpha", if (!s.online || stale) 140 else 255)

        val intent = Intent(ctx, MainActivity::class.java)
        val pi = PendingIntent.getActivity(ctx, 0, intent,
            PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE)
        v.setOnClickPendingIntent(R.id.wRoot, pi)
        return v
    }
}
