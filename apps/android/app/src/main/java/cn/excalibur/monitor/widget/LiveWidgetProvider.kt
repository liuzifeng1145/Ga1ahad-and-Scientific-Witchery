package cn.excalibur.monitor.widget

import android.appwidget.AppWidgetManager
import android.appwidget.AppWidgetProvider
import android.content.Context
import android.os.Bundle
import cn.excalibur.monitor.R

class LiveWidgetProvider : AppWidgetProvider() {

    override fun onUpdate(ctx: Context, mgr: AppWidgetManager, ids: IntArray) {
        update(ctx, mgr, ids)
    }

    override fun onAppWidgetOptionsChanged(ctx: Context, mgr: AppWidgetManager, id: Int, opts: Bundle) {
        update(ctx, mgr, intArrayOf(id))
    }

    companion object {
        fun update(ctx: Context, mgr: AppWidgetManager, ids: IntArray) {
            val snap = LiveWidget.read(ctx)
            for (id in ids) {
                val opts = mgr.getAppWidgetOptions(id)
                val minW = opts.getInt(AppWidgetManager.OPTION_APPWIDGET_MIN_WIDTH, 110)
                val wide = minW >= 220
                val layout = if (wide) R.layout.widget_live_wide else R.layout.widget_live_small
                mgr.updateAppWidget(id, LiveWidget.views(ctx, layout, snap, wide))
            }
        }
    }
}
