package cn.excalibur.monitor.ui.components

import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.res.stringResource
import cn.excalibur.monitor.R
import cn.excalibur.monitor.data.TempUnit
import cn.excalibur.monitor.data.Units
import cn.excalibur.monitor.ui.ConnUi
import cn.excalibur.monitor.ui.theme.ExcTheme
import java.util.concurrent.TimeUnit

@Composable
fun uptimeText(seconds: Long?): String {
    val uptime = Units.uptimeParts(seconds)
    return when {
        uptime.days > 0 -> stringResource(R.string.uptime_dh, uptime.days.toInt(), uptime.hours.toInt())
        uptime.hours > 0 -> stringResource(R.string.uptime_hm, uptime.hours.toInt(), uptime.minutes.toInt())
        uptime.minutes > 0 -> stringResource(R.string.uptime_m, uptime.minutes.toInt())
        else -> stringResource(R.string.uptime_s, uptime.seconds.toInt())
    }
}

@Composable
fun relativeTime(millis: Long): String {
    if (millis <= 0L) return stringResource(R.string.devices_never_seen)
    val diff = (System.currentTimeMillis() - millis).coerceAtLeast(0L)
    val minutes = TimeUnit.MILLISECONDS.toMinutes(diff)
    val hours = TimeUnit.MILLISECONDS.toHours(diff)
    val days = TimeUnit.MILLISECONDS.toDays(diff)
    return when {
        minutes < 1 -> stringResource(R.string.time_just_now)
        hours < 1 -> stringResource(R.string.time_min_ago, minutes.toInt())
        days < 1 -> stringResource(R.string.time_hour_ago, hours.toInt())
        else -> stringResource(R.string.time_day_ago, days.toInt())
    }
}

@Composable
fun connectionLabel(conn: ConnUi): String = when (conn) {
    is ConnUi.Connected -> stringResource(R.string.status_online)
    is ConnUi.Connecting -> stringResource(R.string.status_connecting)
    is ConnUi.Reconnecting -> stringResource(R.string.status_reconnecting)
    is ConnUi.Paused -> stringResource(R.string.status_paused)
    is ConnUi.Failed -> stringResource(R.string.status_offline)
    is ConnUi.Idle -> stringResource(R.string.status_offline)
}

@Composable
fun connectionColor(conn: ConnUi): Color {
    val colors = ExcTheme.colors
    return when (conn) {
        is ConnUi.Connected -> colors.ok
        is ConnUi.Connecting, is ConnUi.Reconnecting -> colors.warn
        is ConnUi.Paused -> colors.text3
        is ConnUi.Failed -> colors.crit
        is ConnUi.Idle -> colors.text3
    }
}

@Composable
fun tempText(celsius: Float?, unit: TempUnit): String = Units.formatTemp(celsius, unit)

@Composable
fun connectErrorText(reason: String?): String = when (reason) {
    null, "" -> stringResource(R.string.error_connection, "—")
    "host_required" -> stringResource(R.string.error_host_required)
    "pin_required" -> stringResource(R.string.error_pin_required)
    "relay_required" -> stringResource(R.string.error_relay_required)
    "unauthorized" -> stringResource(R.string.error_unauthorized)
    "timeout" -> stringResource(R.string.error_timeout)
    "expired" -> stringResource(R.string.cloud_expired)
    else -> stringResource(R.string.error_connection, reason)
}

@Composable
fun sourceStateLabel(state: String): String = when (state) {
    "live" -> stringResource(R.string.sources_live)
    "degraded" -> stringResource(R.string.sources_degraded)
    "absent" -> stringResource(R.string.sources_absent)
    else -> state
}

@Composable
fun sourceStateColor(state: String): Color {
    val colors = ExcTheme.colors
    return when (state) {
        "live" -> colors.ok
        "degraded" -> colors.warn
        "absent" -> colors.text3
        else -> colors.text3
    }
}
