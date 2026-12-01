package cn.excalibur.monitor.ui.screens

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.width
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import cn.excalibur.monitor.R
import cn.excalibur.monitor.data.SensorDef
import cn.excalibur.monitor.data.SeriesStats
import cn.excalibur.monitor.data.SnapshotInfo
import cn.excalibur.monitor.data.TempUnit
import cn.excalibur.monitor.data.Units
import cn.excalibur.monitor.data.symbol
import cn.excalibur.monitor.ui.Live
import cn.excalibur.monitor.ui.RingKind
import cn.excalibur.monitor.ui.components.AreaChart
import cn.excalibur.monitor.ui.components.ExcSheet
import cn.excalibur.monitor.ui.components.ExcTextField
import cn.excalibur.monitor.ui.components.MetricTile
import cn.excalibur.monitor.ui.components.PrimaryButton
import cn.excalibur.monitor.ui.components.sourceShort
import cn.excalibur.monitor.ui.components.tempText
import cn.excalibur.monitor.ui.theme.ExcTheme
import java.util.Locale

@Composable
fun RingSheet(
    kind: RingKind,
    live: Live,
    snapshot: SnapshotInfo?,
    tempUnit: TempUnit,
    onDismiss: () -> Unit,
) {
    val colors = ExcTheme.colors
    val title = when (kind) {
        RingKind.CPU -> stringResource(R.string.ring_cpu)
        RingKind.GPU -> stringResource(R.string.ring_gpu)
        RingKind.MEMORY -> stringResource(R.string.ring_memory)
        RingKind.STORAGE -> stringResource(R.string.ring_storage)
    }
    val tint = when (kind) {
        RingKind.CPU -> colors.cpu
        RingKind.GPU -> colors.gpu
        RingKind.MEMORY -> colors.mem
        RingKind.STORAGE -> colors.storage
    }
    val series = when (kind) {
        RingKind.CPU -> live.cpuSeries
        RingKind.GPU -> live.gpuSeries
        RingKind.MEMORY -> live.memSeries
        RingKind.STORAGE -> FloatArray(0)
    }

    val tiles: List<Pair<String, String>> = when (kind) {
        RingKind.CPU -> listOf(
            stringResource(R.string.label_load) to "${Units.percentText(Units.percent(live.cpuLoad))}%",
            stringResource(R.string.label_temp) to tempText(live.cpuTemp, tempUnit),
            stringResource(R.string.label_clock) to Units.formatClock(live.cpuClock),
            stringResource(R.string.label_power) to Units.formatWatts(live.cpuPower),
            stringResource(R.string.label_voltage) to Units.formatVolts(live.cpuVoltage),
        )
        RingKind.GPU -> listOf(
            stringResource(R.string.label_load) to "${Units.percentText(Units.percent(live.gpuLoad))}%",
            stringResource(R.string.label_temp) to tempText(live.gpuTemp, tempUnit),
            stringResource(R.string.label_hotspot) to tempText(live.gpuHotspot, tempUnit),
            stringResource(R.string.label_power) to Units.formatWatts(live.gpuPower),
            stringResource(R.string.label_clock) to Units.formatClock(live.gpuClock),
        )
        RingKind.MEMORY -> listOf(
            stringResource(R.string.label_used) to Units.formatBytes(live.memUsed),
            stringResource(R.string.label_total) to Units.formatBytes(live.memTotal),
            stringResource(R.string.label_cached) to Units.formatBytes(live.memCached),
        )
        RingKind.STORAGE -> listOf(
            stringResource(R.string.label_used) to Units.formatBytes(live.storageUsed),
            stringResource(R.string.label_total) to Units.formatBytes(live.storageTotal),
            stringResource(R.string.label_temp) to tempText(live.storageTemp, tempUnit),
        )
    }

    ExcSheet(
        title = title,
        subtitle = snapshot?.device?.name,
        onDismiss = onDismiss,
    ) {
        tiles.chunked(3).forEachIndexed { index, row ->
            if (index > 0) Spacer(Modifier.height(12.dp))
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                row.forEach { (label, value) ->
                    MetricTile(label = label, value = value, modifier = Modifier.weight(1f))
                }
                repeat(3 - row.size) {
                    Spacer(Modifier.weight(1f))
                }
            }
        }
        Spacer(Modifier.height(16.dp))
        if (series.size > 1) {
            AreaChart(
                values = series,
                color = tint,
                modifier = Modifier.fillMaxWidth().height(120.dp),
                grid = false,
            )
        } else {
            Text(
                text = stringResource(R.string.sensor_sheet_empty),
                style = ExcTheme.type.footnote,
                color = colors.text3,
            )
        }
    }
}

@Composable
fun SensorSheet(
    def: SensorDef,
    value: Float?,
    stats: SeriesStats?,
    samples: FloatArray,
    sourceLabel: String?,
    tempUnit: TempUnit,
    onDismiss: () -> Unit,
) {
    val colors = ExcTheme.colors
    val isTemperature = def.unit == "°C"
    val displayUnit = if (isTemperature) tempUnit.symbol else def.unit
    val convert: (Float) -> Float = { raw ->
        if (isTemperature) Units.toDisplay(raw, tempUnit) ?: raw else raw
    }
    val displaySamples = remember(samples, tempUnit) {
        FloatArray(samples.size) { convert(samples[it]) }
    }
    val tint = when (Units.sensorGroup(def.type)) {
        cn.excalibur.monitor.data.SensorGroup.TEMPERATURE -> colors.temp
        cn.excalibur.monitor.data.SensorGroup.FAN -> colors.fan
        cn.excalibur.monitor.data.SensorGroup.VOLTAGE -> colors.accentB
        cn.excalibur.monitor.data.SensorGroup.POWER -> colors.warn
        cn.excalibur.monitor.data.SensorGroup.CLOCK -> colors.cpu
        cn.excalibur.monitor.data.SensorGroup.USAGE -> colors.gpu
        cn.excalibur.monitor.data.SensorGroup.OTHER -> colors.accentA
    }
    val subtitle = listOfNotNull(
        def.sensor.takeIf { it.isNotBlank() },
        sourceLabel ?: sourceShort(def.source),
    ).joinToString(" · ")

    ExcSheet(
        title = def.name,
        subtitle = subtitle.takeIf { it.isNotBlank() },
        onDismiss = onDismiss,
    ) {
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
            MetricTile(
                label = stringResource(R.string.sensor_sheet_now),
                value = formatSensor(value?.let(convert), displayUnit),
                tint = tint,
                modifier = Modifier.weight(1f),
            )
            MetricTile(
                label = stringResource(R.string.sensor_sheet_min),
                value = formatSensor(stats?.min?.let(convert), displayUnit),
                modifier = Modifier.weight(1f),
            )
            MetricTile(
                label = stringResource(R.string.sensor_sheet_avg),
                value = formatSensor(stats?.avg?.let(convert), displayUnit),
                modifier = Modifier.weight(1f),
            )
            MetricTile(
                label = stringResource(R.string.sensor_sheet_max),
                value = formatSensor(stats?.max?.let(convert), displayUnit),
                modifier = Modifier.weight(1f),
            )
        }
        Spacer(Modifier.height(16.dp))
        if (displaySamples.size > 1) {
            AreaChart(
                values = displaySamples,
                color = tint,
                modifier = Modifier.fillMaxWidth().height(150.dp),
                grid = false,
            )
            Spacer(Modifier.height(8.dp))
            Text(
                text = stringResource(R.string.sensor_sheet_samples, displaySamples.size),
                style = ExcTheme.type.caption,
                color = colors.text3,
            )
        } else {
            Text(
                text = stringResource(R.string.sensor_sheet_empty),
                style = ExcTheme.type.footnote,
                color = colors.text3,
            )
        }
    }
}

@Composable
fun PinSheet(onSubmit: (String) -> Unit, onDismiss: () -> Unit) {
    var pin by remember { mutableStateOf("") }
    ExcSheet(
        title = stringResource(R.string.pin_expired_title),
        subtitle = stringResource(R.string.pin_expired_body),
        onDismiss = onDismiss,
    ) {
        ExcTextField(
            value = pin,
            onValueChange = { pin = it.filter(Char::isDigit).take(4) },
            placeholder = "0000",
            keyboardType = KeyboardType.Number,
        )
        Spacer(Modifier.height(16.dp))
        PrimaryButton(
            text = stringResource(R.string.action_connect),
            onClick = { onSubmit(pin) },
            enabled = pin.length == 4,
        )
    }
}

private fun formatSensor(value: Float?, unit: String): String {
    if (value == null || !value.isFinite()) return Units.EMPTY
    val decimals = when {
        unit == "V" -> 3
        unit == "RPM" || unit == "%" || unit == "W" || unit == "MHz" -> 0
        kotlin.math.abs(value) < 10f -> 1
        else -> 0
    }
    val text = String.format(Locale.US, "%.${decimals}f", value)
    return if (unit.isBlank()) text else "$text $unit"
}
