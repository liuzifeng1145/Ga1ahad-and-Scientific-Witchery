package top.liuzifeng.gasw.ui

import top.liuzifeng.gasw.data.DeviceEvent
import top.liuzifeng.gasw.data.MediaMetrics
import top.liuzifeng.gasw.data.StorageEvent
import top.liuzifeng.gasw.data.StorageMetrics

import androidx.compose.runtime.Immutable
import top.liuzifeng.gasw.data.Account
import top.liuzifeng.gasw.data.CloudDevice
import top.liuzifeng.gasw.data.DeviceCode
import top.liuzifeng.gasw.data.HistoryInfo
import top.liuzifeng.gasw.data.ServerConfig
import top.liuzifeng.gasw.data.SeriesStats

sealed interface Screen {
    data object Root : Screen
    data object AddDevice : Screen
    data class Detail(val serverId: String) : Screen
    data class Capabilities(val serverId: String) : Screen
}

enum class RootTab { DEVICES, CAPABILITIES, SETTINGS }

enum class DetailTab { OVERVIEW, SENSORS, PROCESSES, HISTORY }

enum class RingKind { CPU, GPU, MEMORY, STORAGE }

sealed interface ConnUi {
    data object Idle : ConnUi
    data object Connecting : ConnUi
    data class Connected(val name: String) : ConnUi
    data class Reconnecting(val attempt: Int) : ConnUi
    data class Failed(val reason: String) : ConnUi
    data object Paused : ConnUi
}

sealed interface OnboardUi {
    data object Idle : OnboardUi
    data object Connecting : OnboardUi
    data class Connected(val name: String) : OnboardUi
    data class Failed(val reason: String) : OnboardUi
}

sealed interface CloudUi {
    data object Idle : CloudUi
    data object Requesting : CloudUi
    data class Waiting(val code: DeviceCode) : CloudUi
    /** Browser-based sign-in (QQ / WeChat) is in flight; `url` can be reopened. */
    data class WaitingExternal(val provider: String, val label: String, val url: String) : CloudUi
    data class Devices(val token: String, val account: Account, val devices: List<CloudDevice>) : CloudUi
    data class Error(val reason: String? = null) : CloudUi
}

sealed interface HistoryUi {
    data object Idle : HistoryUi
    data class Loading(val seconds: Int) : HistoryUi
    data class Ready(val seconds: Int, val info: HistoryInfo) : HistoryUi
    data class Failed(val seconds: Int) : HistoryUi
}

@Immutable
data class FanReading(val name: String, val source: String, val value: Float)

@Immutable
data class SensorState(
    val seq: Long = 0L,
    val values: Map<String, Float> = emptyMap(),
    val stats: Map<String, SeriesStats> = emptyMap(),
)

@Immutable
data class CachedLive(
    val cpu: Float? = null,
    val gpu: Float? = null,
    val gpuPresent: Boolean = false,
    val memUsed: Long? = null,
    val memTotal: Long? = null,
    val ts: Long = 0L,
)

/**
 * Everything the rings/cards need for the active device. Immutable snapshot so the
 * UI reads one value per tick instead of a dozen independent states.
 */
@Immutable
data class Live(
    val seq: Long = 0L,
    val ts: Double = 0.0,
    val fresh: Boolean = false,
    val uptimeSec: Long? = null,
    val cpuLoad: Float? = null,
    val cpuTemp: Float? = null,
    val cpuClock: Float? = null,
    val cpuPower: Float? = null,
    val cpuVoltage: Float? = null,
    val gpuPresent: Boolean = false,
    val gpuLoad: Float? = null,
    val gpuTemp: Float? = null,
    val gpuHotspot: Float? = null,
    val gpuPower: Float? = null,
    val gpuClock: Float? = null,
    val gpuFanRpm: Float? = null,
    val gpuMemUsed: Long? = null,
    val gpuMemTotal: Long? = null,
    val memUsed: Long? = null,
    val memTotal: Long? = null,
    val memCached: Long? = null,
    val storageLabel: String? = null,
    val storageUsed: Long? = null,
    val storageTotal: Long? = null,
    val storageTemp: Float? = null,
    val disks: List<StorageMetrics> = emptyList(),
    val storageEvents: List<StorageEvent> = emptyList(),
    val deviceEvents: List<DeviceEvent> = emptyList(),
    val media: MediaMetrics? = null,
    val downBps: Long? = null,
    val upBps: Long? = null,
    val totalDown: Long? = null,
    val totalUp: Long? = null,
    val netIfaceName: String? = null,
    val netIfaceType: String? = null,
    val netIfaceIp: String? = null,
    val netIfaceHotplug: Boolean = false,
    val batteryPercent: Float? = null,
    val plugged: Boolean? = null,
    val watts: Float? = null,
    val fans: List<FanReading> = emptyList(),
    val cpuSeries: FloatArray = FloatArray(0),
    val gpuSeries: FloatArray = FloatArray(0),
    val memSeries: FloatArray = FloatArray(0),
    val tempSeries: FloatArray = FloatArray(0),
    val downSeries: FloatArray = FloatArray(0),
    val upSeries: FloatArray = FloatArray(0),
) {
    val hasData: Boolean get() = seq > 0L || memTotal != null || cpuLoad != null
}

@Immutable
data class DeviceCard(
    val server: ServerConfig,
    val online: Boolean,
    val active: Boolean,
    val cpu: Float? = null,
    val gpu: Float? = null,
    val gpuPresent: Boolean = false,
    val mem: Float? = null,
    val memUsed: Long? = null,
    val memTotal: Long? = null,
    val cpuTemp: Float? = null,
    val cpuClock: Float? = null,
    val gpuTemp: Float? = null,
    val gpuClock: Float? = null,
    val gpuFanRpm: Float? = null,
    val gpuMemUsed: Long? = null,
    val gpuMemTotal: Long? = null,
    val storageUsed: Long? = null,
    val storageTemp: Float? = null,
    val downBps: Long? = null,
    val upBps: Long? = null,
    val watts: Float? = null,
    val lastSeen: Long = 0L,
)
