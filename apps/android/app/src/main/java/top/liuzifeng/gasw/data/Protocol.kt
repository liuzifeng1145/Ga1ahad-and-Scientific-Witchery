package top.liuzifeng.gasw.data

import org.json.JSONArray
import org.json.JSONObject

/**
 * Tolerant JSON reader for GASW Protocol v1 (PROTOCOL.md §2–§4).
 *
 * Rules:
 *  * unknown fields are ignored;
 *  * missing optional objects (`gpu`, `power`, `sensors`, `hist`, …) stay null;
 *  * numbers arriving as strings are still accepted;
 *  * a malformed frame never throws out to the socket callback — [frame] returns
 *    [Frame.Invalid] instead.
 */
object Protocol {

    private const val TAG = "Protocol"

    // ---------------------------------------------------------------- envelopes

    sealed interface Frame {
        data class Hello(val info: HelloInfo) : Frame
        data class Snapshot(val info: SnapshotInfo, val raw: String = "") : Frame
        data class Tick(val info: TickInfo, val raw: String = "") : Frame
        data class History(val info: HistoryInfo) : Frame
        data class Alert(val info: AlertInfo) : Frame
        data class Capabilities(val info: CapabilitiesInfo) : Frame
        data class Invoke(val info: InvokeInfo) : Frame
        data class ProtocolError(val code: String, val message: String = "") : Frame
        data class Ack(val reply: String? = null) : Frame
        data object Pong : Frame
        data object Unknown : Frame
        data object Invalid : Frame
    }

    fun frame(text: String): Frame = try {
        val o = JSONObject(text)
        when (o.optString("type")) {
            "hello" -> Frame.Hello(hello(o))
            "snapshot" -> Frame.Snapshot(snapshot(o), text)
            "tick" -> Frame.Tick(tick(o), text)
            "history" -> Frame.History(history(o))
            "alert" -> Frame.Alert(alert(o))
            "capabilities" -> Frame.Capabilities(capabilities(o))
            "invoke" -> Frame.Invoke(InvokeInfo(
                id = o.str("id").orEmpty(),
                ok = o.bool("ok") ?: false,
                error = o.str("error"),
            ))
            "error" -> Frame.ProtocolError(
                code = o.optString("code", "internal"),
                message = o.optString("message", ""),
            )
            "ack" -> Frame.Ack(o.str("reply"))
            "pong" -> Frame.Pong
            else -> Frame.Unknown
        }
    } catch (t: Throwable) {
        Frame.Invalid
    }

    // -------------------------------------------------------------------- hello

    fun hello(o: JSONObject): HelloInfo {
        val dev = o.obj("device")
        val ret = o.obj("retention")
        return HelloInfo(
            v = o.int("v") ?: 1,
            agentVersion = o.str("agentVersion").orEmpty(),
            platform = o.str("platform").orEmpty(),
            mode = o.str("mode") ?: "direct",
            auth = o.str("auth") ?: "none",
            device = DeviceRef(
                id = dev?.str("id").orEmpty(),
                name = dev?.str("name").orEmpty(),
            ),
            capabilities = o.strings("capabilities"),
            retention = Retention(
                liveSec = ret?.int("liveSec") ?: 300,
                historySec = ret?.int("historySec") ?: 86400,
                historyStepSec = ret?.int("historyStepSec") ?: 5,
            ),
        )
    }

    // ----------------------------------------------------------------- snapshot

    fun snapshot(o: JSONObject): SnapshotInfo = SnapshotInfo(
        device = o.obj("device")?.let(::deviceInfo) ?: DeviceInfo(),
        games = games(o),
        sources = o.obj("sources")?.let(::sources),
        sensors = o.array("sensors")?.objects()?.mapNotNull(::sensorDef).orEmpty(),
        thresholds = o.array("thresholds")?.objects()?.mapNotNull(::threshold).orEmpty(),
    )

    fun deviceInfo(o: JSONObject): DeviceInfo = DeviceInfo(
        id = o.str("id").orEmpty(),
        name = o.str("name").orEmpty(),
        host = o.str("host"),
        platform = o.str("platform"),
        os = o.str("os"),
        osBuild = o.str("osBuild"),
        agentVersion = o.str("agentVersion"),
        bootTime = o.lng("bootTime"),
        uptimeSec = o.lng("uptimeSec"),
        board = o.str("board"),
        bios = o.str("bios"),
        cpuModel = o.str("cpuModel"),
        cpuCores = o.int("cpuCores"),
        cpuThreads = o.int("cpuThreads"),
        gpuModel = o.str("gpuModel"),
        memTotal = o.lng("memTotal"),
        isLaptop = o.bool("isLaptop"),
        tags = o.strings("tags"),
    )

    private fun sources(o: JSONObject): Sources = Sources(
        primary = o.str("primary"),
        confidence = o.dbl("confidence"),
        items = o.array("items")?.objects()?.mapNotNull { item ->
            val id = item.str("id") ?: return@mapNotNull null
            SourceItem(
                id = id,
                label = item.str("label") ?: id,
                state = item.str("state").orEmpty(),
                detail = item.str("detail"),
                sensors = item.int("sensors"),
            )
        }.orEmpty(),
    )

    private fun sensorDef(o: JSONObject): SensorDef? {
        val id = o.str("id") ?: return null
        return SensorDef(
            id = id,
            name = o.str("name") ?: id,
            sensor = o.str("sensor").orEmpty(),
            type = o.str("type")?.lowercase() ?: "other",
            unit = o.str("unit").orEmpty(),
            source = o.str("source").orEmpty(),
            key = o.str("key"),
        )
    }

    private fun threshold(o: JSONObject): Threshold? {
        val key = o.str("key") ?: return null
        return Threshold(key = key, warn = o.dbl("warn") ?: 0.0, crit = o.dbl("crit") ?: 0.0)
    }

    // --------------------------------------------------------------------- tick

    fun tick(o: JSONObject): TickInfo {
        val metrics = o.obj("metrics")
        return TickInfo(
            seq = o.lng("seq") ?: 0L,
            ts = o.dbl("ts") ?: 0.0,
            uptimeSec = o.lng("uptimeSec"),
            metrics = Metrics(
                cpu = metrics?.obj("cpu")?.let(::cpu),
                gpu = metrics?.obj("gpu")?.let(::gpu),
                memory = metrics?.obj("memory")?.let(::memory),
            media = metrics?.obj("media")?.let(::media),
                storage = metrics?.array("storage")?.objects()?.mapNotNull(::storage).orEmpty(),
                storageEvents = metrics?.array("storageEvents")?.objects()?.mapNotNull(::storageEvent).orEmpty(),
                deviceEvents = metrics?.array("deviceEvents")?.objects()?.mapNotNull(::deviceEvent).orEmpty(),
                network = metrics?.obj("network")?.let(::network),
                power = metrics?.obj("power")?.let(::power),
            ),
            sensors = o.obj("sensors")?.floatMap().orEmpty(),
            processes = o.array("processes")?.objects()?.mapNotNull(::process).orEmpty(),
            hist = o.obj("hist")?.let(::hist),
        )
    }

    private fun games(o: JSONObject?): List<GameSession> = o?.array("games")?.objects()?.mapNotNull { g ->
        GameSession(
            name = g.str("name").orEmpty(),
            start = g.dbl("start") ?: 0.0,
            end = g.dbl("end") ?: 0.0,
            fpsAvg = g.flt("fpsAvg") ?: 0f,
            fpsMin = g.flt("fpsMin") ?: 0f,
            fpsMax = g.flt("fpsMax") ?: 0f,
            live = g.bool("live") ?: false,
        )
    }.orEmpty()

    private fun cpu(o: JSONObject): CpuMetrics = CpuMetrics(
        load = o.flt("load"),
        temp = o.flt("temp"),
        clock = o.flt("clock"),
        power = o.flt("power"),
        voltage = o.flt("voltage"),
        cores = o.array("cores")?.objects()?.mapNotNull { core ->
            CoreMetrics(
                index = core.int("i") ?: 0,
                load = core.flt("load"),
                clock = core.flt("clock"),
                temp = core.flt("temp"),
            )
        }.orEmpty(),
    )

    private fun gpu(o: JSONObject): GpuMetrics = GpuMetrics(
        load = o.flt("load"),
        temp = o.flt("temp"),
        hotspot = o.flt("hotspot"),
        memUsed = o.lng("memUsed"),
        memTotal = o.lng("memTotal"),
        power = o.flt("power"),
        clock = o.flt("clock"),
        fanRpm = o.flt("fanRpm"),
        fanPercent = o.flt("fanPercent"),
    )

    private fun memory(o: JSONObject): MemoryMetrics = MemoryMetrics(
        used = o.lng("used"),
        total = o.lng("total"),
        cached = o.lng("cached"),
    )

    private fun media(o: JSONObject): MediaMetrics = MediaMetrics(
        title = o.str("title") ?: "",
        artist = o.str("artist") ?: "",
        album = o.str("album") ?: "",
        app = o.str("app") ?: "",
        status = o.str("status") ?: "",
    )

    private fun storage(o: JSONObject): StorageMetrics? {
        val id = o.str("id") ?: return null
        return StorageMetrics(
            id = id,
            label = o.str("label") ?: id,
            used = o.lng("used"),
            free = o.lng("free"),
            total = o.lng("total"),
            fs = o.str("fs"),
            type = o.str("type"),
            removable = o.bool("removable") ?: false,
            temp = o.flt("temp"),
            readBps = o.lng("readBps"),
            writeBps = o.lng("writeBps"),
            busy = o.flt("busy"),
        )
    }

    private fun storageEvent(o: JSONObject): StorageEvent? {
        val id = o.str("id") ?: return null
        return StorageEvent(
            at = o.dbl("at") ?: 0.0,
            action = o.str("action").orEmpty(),
            id = id,
            label = o.str("label") ?: id,
            type = o.str("type") ?: "volume",
            removable = o.bool("removable") ?: false,
        )
    }

    private fun deviceEvent(o: JSONObject): DeviceEvent? {
        val id = o.str("id") ?: return null
        return DeviceEvent(
            at = o.dbl("at") ?: 0.0,
            kind = o.str("kind").orEmpty(),
            action = o.str("action").orEmpty(),
            id = id,
            label = o.str("label") ?: id,
            removable = o.bool("removable") ?: false,
        )
    }

    private fun network(o: JSONObject): NetworkMetrics = NetworkMetrics(
        downBps = o.lng("downBps"),
        upBps = o.lng("upBps"),
        totalDown = o.lng("totalDown"),
        totalUp = o.lng("totalUp"),
        ifaceName = o.str("ifaceName"),
        ifaceType = o.str("ifaceType"),
        ifaceIp = o.str("ifaceIp"),
        ifaceReason = o.str("ifaceReason"),
        ifaceHotplug = o.bool("ifaceHotplug") ?: false,
        ifaces = o.array("ifaces")?.objects()?.mapNotNull { i ->
            IfaceMetrics(
                name = i.str("name") ?: return@mapNotNull null,
                ip = i.str("ip"),
                ssid = i.str("ssid"),
                rssi = i.flt("rssi"),
                linkMbps = i.dbl("linkMbps"),
                downBps = i.lng("downBps"),
                upBps = i.lng("upBps"),
            )
        }.orEmpty(),
    )

    private fun power(o: JSONObject): PowerMetrics = PowerMetrics(
        batteryPercent = o.flt("batteryPercent"),
        plugged = o.bool("plugged"),
        watts = o.flt("watts"),
    )

    private fun process(o: JSONObject): ProcInfo? {
        val name = o.str("name") ?: return null
        return ProcInfo(
            pid = o.int("pid") ?: 0,
            name = name,
            cpu = o.flt("cpu") ?: 0f,
            mem = o.lng("mem") ?: 0L,
        )
    }

    fun hist(o: JSONObject): Hist = Hist(
        step = o.int("step") ?: 1,
        cpu = o.array("cpu")?.floatList().orEmpty(),
        gpu = o.array("gpu")?.floatList().orEmpty(),
        mem = o.array("mem")?.longList().orEmpty(),
        netDown = o.array("netDown")?.longList().orEmpty(),
        netUp = o.array("netUp")?.longList().orEmpty(),
        temp = o.array("temp")?.floatList().orEmpty(),
    )

    // ------------------------------------------------------------------ history

    fun history(o: JSONObject): HistoryInfo {
        val s = o.obj("series")
        return HistoryInfo(
            step = o.int("step") ?: 5,
            from = o.lng("from") ?: 0L,
            to = o.lng("to") ?: 0L,
            series = HistorySeries(
                cpu = s?.array("cpu")?.floatList().orEmpty(),
                gpu = s?.array("gpu")?.floatList().orEmpty(),
                mem = s?.array("mem")?.longList().orEmpty(),
                temp = s?.array("temp")?.floatList().orEmpty(),
                netDown = s?.array("netDown")?.longList().orEmpty(),
                netUp = s?.array("netUp")?.longList().orEmpty(),
            ),
        )
    }

    fun alert(o: JSONObject): AlertInfo = AlertInfo(
        level = o.str("level") ?: "warn",
        key = o.str("key"),
        title = o.str("title").orEmpty(),
        body = o.str("body"),
        ts = o.dbl("ts") ?: 0.0,
    )

    // -------------------------------------------------------------- capabilities

    fun capabilities(o: JSONObject): CapabilitiesInfo = CapabilitiesInfo(
        capabilities = o.array("capabilities")?.objects()?.mapNotNull(::capability).orEmpty(),
        audit = o.array("audit")?.objects()?.map { a ->
            CapabilityAudit(
                at = a.dbl("at") ?: 0.0,
                id = a.str("id").orEmpty(),
                ok = a.bool("ok") ?: false,
                error = a.str("error"),
            )
        }.orEmpty(),
    )

    private fun capability(o: JSONObject): CapabilityInfo? {
        val id = o.str("id") ?: return null
        return CapabilityInfo(
            id = id,
            name = o.str("name") ?: id,
            group = o.str("group").orEmpty(),
            description = o.str("description").orEmpty(),
            state = o.str("state") ?: "planned",
            risk = o.str("risk") ?: "low",
            target = o.str("target") ?: "0.2",
            params = o.array("params")?.objects()?.map { p ->
                CapabilityParam(
                    name = p.str("name").orEmpty(),
                    type = p.str("type").orEmpty(),
                    required = p.bool("required") ?: false,
                    description = p.str("description").orEmpty(),
                    min = p.dbl("min"),
                    max = p.dbl("max"),
                    options = p.strings("options"),
                )
            }.orEmpty(),
        )
    }

    // ------------------------------------------------------------------ helpers

    private fun JSONObject.str(key: String): String? {
        if (!has(key) || isNull(key)) return null
        val v = optString(key, "")
        return v.takeIf { it.isNotEmpty() && it != "null" }
    }

    private fun JSONObject.int(key: String): Int? = if (!has(key) || isNull(key)) null else optInt(key)

    private fun JSONObject.lng(key: String): Long? = if (!has(key) || isNull(key)) null else optLong(key)

    private fun JSONObject.dbl(key: String): Double? {
        if (!has(key) || isNull(key)) return null
        val v = optDouble(key, Double.NaN)
        return if (v.isNaN()) optString(key, "").toDoubleOrNull() else v
    }

    private fun JSONObject.flt(key: String): Float? = dbl(key)?.toFloat()

    private fun JSONObject.bool(key: String): Boolean? = if (!has(key) || isNull(key)) null else optBoolean(key)

    private fun JSONObject.obj(key: String): JSONObject? = optJSONObject(key)

    private fun JSONObject.array(key: String): JSONArray? = optJSONArray(key)

    private fun JSONObject.strings(key: String): List<String> {
        val a = optJSONArray(key) ?: return emptyList()
        return (0 until a.length()).mapNotNull { a.optString(it).takeIf { s -> s.isNotEmpty() } }
    }

    private fun JSONArray.objects(): List<JSONObject> =
        (0 until length()).mapNotNull { optJSONObject(it) }

    private fun JSONArray.floatList(): List<Float> = (0 until length()).mapNotNull { i ->
        val o = opt(i)
        val d = when (o) {
            is Number -> o.toFloat()
            is String -> o.toFloatOrNull()
            else -> null
        }
        d?.takeIf { it.isFinite() }
    }

    private fun JSONArray.longList(): List<Long> = (0 until length()).mapNotNull { i ->
        when (val o = opt(i)) {
            is Number -> o.toLong()
            is String -> o.toDoubleOrNull()?.toLong()
            else -> null
        }
    }

    /** `sensors` is an id→value map; values may be numbers or numeric strings. */
    private fun JSONObject.floatMap(): Map<String, Float> {
        val out = LinkedHashMap<String, Float>(length())
        val it = keys()
        while (it.hasNext()) {
            val key = it.next()
            if (isNull(key)) continue
            val v = when (val o = opt(key)) {
                is Number -> o.toFloat()
                is String -> o.toFloatOrNull()
                else -> null
            }
            if (v != null && v.isFinite()) out[key] = v
        }
        return out
    }
}
