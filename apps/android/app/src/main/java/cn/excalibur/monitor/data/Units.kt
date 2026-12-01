package cn.excalibur.monitor.data

import java.util.Locale
import kotlin.math.abs
import kotlin.math.roundToInt

enum class Severity { OK, WARN, CRIT }

data class Uptime(val days: Long, val hours: Long, val minutes: Long, val seconds: Long)

/**
 * Pure numeric helpers shared by the rings, charts and rows. Everything here is
 * JVM-testable (no Android types) and returns Latin-only strings so the copy stays
 * localisable: the UI adds Chinese/English labels from resources.
 */
object Units {

    const val EMPTY = "—"

    fun clamp01(v: Float): Float = if (v.isNaN()) 0f else v.coerceIn(0f, 1f)

    fun ratio(used: Long?, total: Long?): Float? {
        if (used == null || total == null || total <= 0L) return null
        return clamp01(used.toFloat() / total.toFloat())
    }

    fun ratio(used: Float?, total: Float?): Float? {
        if (used == null || total == null || total <= 0f) return null
        return clamp01(used / total)
    }

    /** A 0…100 percentage as 0…1, or null when absent. */
    fun percent(value: Float?): Float? = value?.takeIf { it.isFinite() }?.let { clamp01(it / 100f) }

    fun percentText(ratio: Float?): String =
        if (ratio == null) EMPTY else (clamp01(ratio) * 100f).roundToInt().toString()

    fun severity(value: Float?, warn: Double?, crit: Double?): Severity = when {
        value == null || !value.isFinite() -> Severity.OK
        crit != null && crit > 0 && value >= crit -> Severity.CRIT
        warn != null && warn > 0 && value >= warn -> Severity.WARN
        else -> Severity.OK
    }

    fun toDisplay(celsius: Float?, unit: TempUnit): Float? = when {
        celsius == null -> null
        unit == TempUnit.F -> celsius * 9f / 5f + 32f
        else -> celsius
    }

    /** `57` °C → `57°C` (or `135°F`). Display only: the model always stays Celsius. */
    fun formatTemp(celsius: Float?, unit: TempUnit, decimals: Int = 0): String {
        val v = toDisplay(celsius, unit) ?: return EMPTY
        return String.format(Locale.US, "%.${decimals}f", v) + unit.symbol
    }

    /** Compact temperature without the unit, for ring centres. */
    fun tempValue(celsius: Float?, unit: TempUnit): String {
        val v = toDisplay(celsius, unit) ?: return EMPTY
        return v.roundToInt().toString()
    }

    fun formatNumber(value: Float?, decimals: Int = 1): String {
        if (value == null || !value.isFinite()) return EMPTY
        return String.format(Locale.US, "%.${decimals}f", value)
    }

    fun formatBytes(bytes: Long?, decimals: Int = 1): String = scaled(bytes, decimals, "/s" to false)

    fun formatRate(bytesPerSecond: Long?): String = scaled(bytesPerSecond, 1, "/s" to true)

    private fun scaled(value: Long?, decimals: Int, suffix: Pair<String, Boolean>): String {
        if (value == null) return EMPTY
        val v = abs(value.toDouble())
        val units = arrayOf("B", "KiB", "MiB", "GiB", "TiB", "PiB")
        var scaled = v
        var i = 0
        while (scaled >= 1024.0 && i < units.lastIndex) {
            scaled /= 1024.0
            i++
        }
        val dec = when {
            i == 0 -> 0
            scaled >= 100 -> 0
            else -> decimals
        }
        val num = String.format(Locale.US, "%.${dec}f", scaled)
        val unit = units[i]
        val rate = if (suffix.second) "/s" else ""
        val sign = if (value < 0) "-" else ""
        return "$sign$num $unit$rate".trim()
    }

    /** 3086 MHz → `3.09 GHz`; 800 MHz → `800 MHz`. */
    fun formatClock(mhz: Float?): String {
        if (mhz == null || !mhz.isFinite() || mhz <= 0f) return EMPTY
        return if (mhz >= 1000f) {
            String.format(Locale.US, "%.2f GHz", mhz / 1000f)
        } else {
            String.format(Locale.US, "%.0f MHz", mhz)
        }
    }

    fun formatWatts(watts: Float?): String =
        if (watts == null || !watts.isFinite()) EMPTY else "${watts.roundToInt()} W"

    fun formatVolts(volts: Float?): String =
        if (volts == null || !volts.isFinite()) EMPTY else String.format(Locale.US, "%.3f V", volts)

    fun formatRpm(rpm: Float?): String =
        if (rpm == null || !rpm.isFinite()) EMPTY else "${rpm.roundToInt()} RPM"

    fun uptimeParts(seconds: Long?): Uptime {
        val s = (seconds ?: 0L).coerceAtLeast(0L)
        return Uptime(
            days = s / 86_400,
            hours = (s % 86_400) / 3_600,
            minutes = (s % 3_600) / 60,
            seconds = s % 60,
        )
    }

    fun cpuLoad(metrics: CpuMetrics?): Float? = metrics?.load
    fun gpuLoad(metrics: GpuMetrics?): Float? = metrics?.load

    fun memRatio(metrics: MemoryMetrics?): Float? = ratio(metrics?.used, metrics?.total)

    fun primaryStorage(metrics: Metrics?): StorageMetrics? =
        metrics?.storage?.firstOrNull { it.label.equals("C:", true) } ?: metrics?.storage?.firstOrNull()

    fun storageRatio(storage: StorageMetrics?): Float? = ratio(storage?.used, storage?.total)

    fun sensorGroup(type: String): SensorGroup = when (type.lowercase(Locale.US)) {
        "temperature" -> SensorGroup.TEMPERATURE
        "fan" -> SensorGroup.FAN
        "voltage" -> SensorGroup.VOLTAGE
        "power", "current" -> SensorGroup.POWER
        "clock" -> SensorGroup.CLOCK
        "usage" -> SensorGroup.USAGE
        else -> SensorGroup.OTHER
    }

    fun formatSensorValue(value: Float?, unit: String): String {
        if (value == null || !value.isFinite()) return EMPTY
        val decimals = when {
            unit == "V" -> 3
            unit == "RPM" -> 0
            unit == "%" -> 0
            unit == "W" -> 0
            unit == "MHz" -> 0
            abs(value) < 10f -> 1
            else -> 0
        }
        val text = String.format(Locale.US, "%.${decimals}f", value)
        return "$text $unit".trim()
    }
}

enum class SensorGroup { TEMPERATURE, FAN, VOLTAGE, POWER, CLOCK, USAGE, OTHER }
