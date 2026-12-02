package top.liuzifeng.gasw.data

/**
 * Protocol v1 models. Every field that the agent may omit is nullable and every
 * unknown JSON field is ignored by the parser (see [Protocol]).
 */

data class DeviceRef(
    val id: String = "",
    val name: String = "",
)

data class Retention(
    val liveSec: Int = 300,
    val historySec: Int = 86400,
    val historyStepSec: Int = 5,
)

data class HelloInfo(
    val v: Int = 1,
    val agentVersion: String = "",
    val platform: String = "",
    val mode: String = "direct",
    val auth: String = "none",
    val device: DeviceRef = DeviceRef(),
    val capabilities: List<String> = emptyList(),
    val retention: Retention = Retention(),
)

data class CapabilityParam(
    val name: String = "",
    val type: String = "",
    val required: Boolean = false,
    val description: String = "",
    val min: Double? = null,
    val max: Double? = null,
    val options: List<String> = emptyList(),
)

data class CapabilityInfo(
    val id: String = "",
    val name: String = "",
    val group: String = "",
    val description: String = "",
    val state: String = "planned",
    val risk: String = "low",
    val target: String = "0.2",
    val params: List<CapabilityParam> = emptyList(),
) {
    val ready: Boolean get() = state == "ready"
}

data class CapabilityAudit(
    val at: Double = 0.0,
    val id: String = "",
    val ok: Boolean = false,
    val error: String? = null,
)

data class CapabilitiesInfo(
    val capabilities: List<CapabilityInfo> = emptyList(),
    val audit: List<CapabilityAudit> = emptyList(),
)

data class InvokeInfo(
    val id: String = "",
    val ok: Boolean = false,
    val error: String? = null,
)

data class DeviceInfo(
    val id: String = "",
    val name: String = "",
    val host: String? = null,
    val platform: String? = null,
    val os: String? = null,
    val osBuild: String? = null,
    val agentVersion: String? = null,
    val bootTime: Long? = null,
    val uptimeSec: Long? = null,
    val board: String? = null,
    val bios: String? = null,
    val cpuModel: String? = null,
    val cpuCores: Int? = null,
    val cpuThreads: Int? = null,
    val gpuModel: String? = null,
    val memTotal: Long? = null,
    val isLaptop: Boolean? = null,
    val tags: List<String> = emptyList(),
)

data class SensorDef(
    val id: String,
    val name: String,
    val sensor: String = "",
    val type: String = "other",
    val unit: String = "",
    val source: String = "",
    val key: String? = null,
)

data class SourceItem(
    val id: String,
    val label: String,
    val state: String = "",
    val detail: String? = null,
    val sensors: Int? = null,
)

data class Sources(
    val primary: String? = null,
    val confidence: Double? = null,
    val items: List<SourceItem> = emptyList(),
) {
    fun label(id: String?): String? = id?.let { key -> items.firstOrNull { it.id == key }?.label }

    fun liveLabel(): String? = label(primary) ?: items.firstOrNull { it.state == "live" }?.label

    val hasLive: Boolean get() = items.any { it.state == "live" }
}

data class Threshold(
    val key: String,
    val warn: Double,
    val crit: Double,
)

data class SnapshotInfo(
    val device: DeviceInfo = DeviceInfo(),
    val games: List<GameSession> = emptyList(),
    val sources: Sources? = null,
    val sensors: List<SensorDef> = emptyList(),
    val thresholds: List<Threshold> = emptyList(),
)

data class CoreMetrics(
    val index: Int,
    val load: Float? = null,
    val clock: Float? = null,
    val temp: Float? = null,
)

data class CpuMetrics(
    val load: Float? = null,
    val temp: Float? = null,
    val clock: Float? = null,
    val power: Float? = null,
    val voltage: Float? = null,
    val cores: List<CoreMetrics> = emptyList(),
)

data class GpuMetrics(
    val load: Float? = null,
    val temp: Float? = null,
    val hotspot: Float? = null,
    val memUsed: Long? = null,
    val memTotal: Long? = null,
    val power: Float? = null,
    val clock: Float? = null,
    val fanRpm: Float? = null,
    val fanPercent: Float? = null,
)

data class MemoryMetrics(
    val used: Long? = null,
    val total: Long? = null,
    val cached: Long? = null,
)

data class MediaMetrics(
    val title: String = "",
    val artist: String = "",
    val album: String = "",
    val app: String = "",
    val status: String = "",
)

data class StorageMetrics(
    val id: String,
    val label: String = "",
    val used: Long? = null,
    val free: Long? = null,
    val total: Long? = null,
    val fs: String? = null,
    val type: String? = null,
    val removable: Boolean = false,
    val temp: Float? = null,
    val readBps: Long? = null,
    val writeBps: Long? = null,
    val busy: Float? = null,
)

data class StorageEvent(
    val at: Double = 0.0,
    val action: String = "",
    val id: String = "",
    val label: String = "",
    val type: String = "volume",
    val removable: Boolean = false,
)

data class DeviceEvent(
    val at: Double = 0.0,
    val kind: String = "",
    val action: String = "",
    val id: String = "",
    val label: String = "",
    val removable: Boolean = false,
)

data class IfaceMetrics(
    val name: String,
    val ip: String? = null,
    val ssid: String? = null,
    val rssi: Float? = null,
    val linkMbps: Double? = null,
    val downBps: Long? = null,
    val upBps: Long? = null,
)

data class NetworkMetrics(
    val downBps: Long? = null,
    val upBps: Long? = null,
    val totalDown: Long? = null,
    val totalUp: Long? = null,
    val ifaceName: String? = null,
    val ifaceType: String? = null,
    val ifaceIp: String? = null,
    val ifaceReason: String? = null,
    val ifaceHotplug: Boolean = false,
    val ifaces: List<IfaceMetrics> = emptyList(),
)

data class PowerMetrics(
    val batteryPercent: Float? = null,
    val plugged: Boolean? = null,
    val watts: Float? = null,
)

data class GameSession(
    val name: String = "",
    val start: Double = 0.0,
    val end: Double = 0.0,
    val fpsAvg: Float = 0f,
    val fpsMin: Float = 0f,
    val fpsMax: Float = 0f,
    val live: Boolean = false,
)

data class Metrics(
    val cpu: CpuMetrics? = null,
    val gpu: GpuMetrics? = null,
    val memory: MemoryMetrics? = null,
    val storage: List<StorageMetrics> = emptyList(),
    val storageEvents: List<StorageEvent> = emptyList(),
    val deviceEvents: List<DeviceEvent> = emptyList(),
    val network: NetworkMetrics? = null,
    val power: PowerMetrics? = null,
    val media: MediaMetrics? = null,
)

data class ProcInfo(
    val pid: Int,
    val name: String,
    val cpu: Float = 0f,
    val mem: Long = 0L,
)

data class Hist(
    val step: Int = 1,
    val cpu: List<Float> = emptyList(),
    val gpu: List<Float> = emptyList(),
    val mem: List<Long> = emptyList(),
    val netDown: List<Long> = emptyList(),
    val netUp: List<Long> = emptyList(),
    val temp: List<Float> = emptyList(),
)

data class TickInfo(
    val seq: Long = 0,
    val ts: Double = 0.0,
    val uptimeSec: Long? = null,
    val metrics: Metrics = Metrics(),
    val sensors: Map<String, Float> = emptyMap(),
    val processes: List<ProcInfo> = emptyList(),
    val hist: Hist? = null,
)

data class AlertInfo(
    val level: String = "warn",
    val key: String? = null,
    val title: String = "",
    val body: String? = null,
    val ts: Double = 0.0,
)

data class HistorySeries(
    val cpu: List<Float> = emptyList(),
    val gpu: List<Float> = emptyList(),
    val mem: List<Long> = emptyList(),
    val temp: List<Float> = emptyList(),
    val netDown: List<Long> = emptyList(),
    val netUp: List<Long> = emptyList(),
)

data class HistoryInfo(
    val step: Int = 5,
    val from: Long = 0,
    val to: Long = 0,
    val series: HistorySeries = HistorySeries(),
)
