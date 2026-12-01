package top.liuzifeng.gasw.data

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class RingMathTest {

    @Test
    fun `ratio clamps and rejects degenerate totals`() {
        assertEquals(0.5f, Units.ratio(50L, 100L))
        assertEquals(1f, Units.ratio(150L, 100L))
        assertEquals(0f, Units.ratio(0L, 100L))
        assertNull(Units.ratio(null, 100L))
        assertNull(Units.ratio(50L, null))
        assertNull(Units.ratio(50L, 0L))
        assertNull(Units.ratio(50L, -10L))
    }

    @Test
    fun `percent maps 0-100 to 0-1`() {
        assertEquals(0.5f, Units.percent(50f))
        assertEquals(1f, Units.percent(150f))
        assertEquals(0f, Units.percent(-5f))
        assertNull(Units.percent(null))
        assertEquals("50", Units.percentText(0.5f))
        assertEquals("—", Units.percentText(null))
    }

    @Test
    fun `severity follows warn and crit thresholds`() {
        assertEquals(Severity.OK, Units.severity(60f, 85.0, 95.0))
        assertEquals(Severity.OK, Units.severity(84.9f, 85.0, 95.0))
        assertEquals(Severity.WARN, Units.severity(85f, 85.0, 95.0))
        assertEquals(Severity.WARN, Units.severity(94.9f, 85.0, 95.0))
        assertEquals(Severity.CRIT, Units.severity(95f, 85.0, 95.0))
        assertEquals(Severity.OK, Units.severity(null, 85.0, 95.0))
        assertEquals(Severity.OK, Units.severity(99f, null, null))
    }

    @Test
    fun `fahrenheit conversion is display only`() {
        assertEquals(0f, Units.toDisplay(0f, TempUnit.C))
        assertEquals(32f, Units.toDisplay(0f, TempUnit.F))
        assertEquals(212f, Units.toDisplay(100f, TempUnit.F))
        assertNull(Units.toDisplay(null, TempUnit.F))
        assertEquals("57°C", Units.formatTemp(57f, TempUnit.C))
        assertEquals("135°F", Units.formatTemp(57f, TempUnit.F))
        assertEquals("—", Units.formatTemp(null, TempUnit.C))
    }

    @Test
    fun `byte formatting uses 1024 steps`() {
        assertEquals("512 B", Units.formatBytes(512L))
        assertEquals("1.5 KiB", Units.formatBytes(1536L))
        assertEquals("31.9 GiB", Units.formatBytes(34_282_795_008L))
        assertEquals("—", Units.formatBytes(null))
    }

    @Test
    fun `rate formatting appends per second`() {
        assertEquals("229 KiB/s", Units.formatRate(234_000L))
        assertEquals("11.7 KiB/s", Units.formatRate(12_000L))
        assertEquals("—", Units.formatRate(null))
    }

    @Test
    fun `clock formatting switches at one gigahertz`() {
        assertEquals("3.09 GHz", Units.formatClock(3086f))
        assertEquals("800 MHz", Units.formatClock(800f))
        assertEquals("—", Units.formatClock(null))
        assertEquals("—", Units.formatClock(0f))
    }

    @Test
    fun `uptime parts split days hours minutes seconds`() {
        val uptime = Units.uptimeParts(27349L)
        assertEquals(0L, uptime.days)
        assertEquals(7L, uptime.hours)
        assertEquals(35L, uptime.minutes)
        assertEquals(49L, uptime.seconds)

        val long = Units.uptimeParts(2 * 86_400L + 3 * 3_600L + 4 * 60L + 5L)
        assertEquals(2L, long.days)
        assertEquals(3L, long.hours)
        assertEquals(4L, long.minutes)
        assertEquals(5L, long.seconds)
        assertEquals(0L, Units.uptimeParts(null).days)
    }

    @Test
    fun `sensor grouping and value formatting`() {
        assertEquals(SensorGroup.TEMPERATURE, Units.sensorGroup("temperature"))
        assertEquals(SensorGroup.FAN, Units.sensorGroup("FAN"))
        assertEquals(SensorGroup.POWER, Units.sensorGroup("current"))
        assertEquals(SensorGroup.OTHER, Units.sensorGroup("mystery"))

        assertEquals("57 °C", Units.formatSensorValue(57f, "°C"))
        assertEquals("1.048 V", Units.formatSensorValue(1.048f, "V"))
        assertEquals("1520 RPM", Units.formatSensorValue(1520f, "RPM"))
        assertEquals("—", Units.formatSensorValue(null, "°C"))
    }

    @Test
    fun `series buffer keeps the trailing window and computes stats`() {
        val buffer = SeriesBuffer(4)
        listOf(1f, 2f, 3f).forEach(buffer::add)
        assertEquals(listOf(1f, 2f, 3f), buffer.toArray().toList())
        val stats = buffer.stats()!!
        assertEquals(1f, stats.min)
        assertEquals(2f, stats.avg)
        assertEquals(3f, stats.max)
        assertEquals(3f, stats.last)
        assertEquals(3, stats.count)

        listOf(4f, 5f, 6f).forEach(buffer::add)
        assertEquals(listOf(3f, 4f, 5f, 6f), buffer.toArray().toList())
        assertEquals(3f, buffer.stats()!!.min)
        assertEquals(6f, buffer.stats()!!.max)

        buffer.replace(listOf(10f, 20f))
        assertEquals(listOf(10f, 20f), buffer.toArray().toList())
        assertNull(SeriesBuffer(2).stats())
    }
}
