package top.liuzifeng.gasw.ui.screens

import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.ui.draw.clip
import top.liuzifeng.gasw.data.DeviceEvent
import top.liuzifeng.gasw.data.StorageEvent
import top.liuzifeng.gasw.data.StorageMetrics
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.LazyListState
import androidx.compose.foundation.lazy.*
import androidx.compose.material3.Icon
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Slider
import androidx.compose.foundation.layout.RowScope
import androidx.compose.material3.TextButton
import androidx.compose.material3.Text
import androidx.compose.foundation.Canvas
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import top.liuzifeng.gasw.AppViewModel
import top.liuzifeng.gasw.R
import top.liuzifeng.gasw.data.GameSession
import top.liuzifeng.gasw.data.ProcInfo
import top.liuzifeng.gasw.data.SensorDef
import top.liuzifeng.gasw.data.SensorGroup
import top.liuzifeng.gasw.data.Severity
import top.liuzifeng.gasw.data.SnapshotInfo
import top.liuzifeng.gasw.data.TempUnit
import top.liuzifeng.gasw.data.UiMode
import top.liuzifeng.gasw.data.Units
import top.liuzifeng.gasw.ui.ConnUi
import top.liuzifeng.gasw.ui.DetailTab
import top.liuzifeng.gasw.ui.HistoryUi
import top.liuzifeng.gasw.ui.Live
import top.liuzifeng.gasw.ui.RingKind
import top.liuzifeng.gasw.ui.SensorState
import top.liuzifeng.gasw.ui.components.AreaChart
import top.liuzifeng.gasw.ui.components.BarAction
import top.liuzifeng.gasw.ui.components.CardHeader
import top.liuzifeng.gasw.ui.components.ChevronTrailing
import top.liuzifeng.gasw.ui.components.EmptyState
import top.liuzifeng.gasw.ui.components.GaswCard
import top.liuzifeng.gasw.ui.components.GaswIcons
import top.liuzifeng.gasw.ui.components.GaswSearchField
import top.liuzifeng.gasw.ui.components.GaswTopBar
import top.liuzifeng.gasw.ui.components.IconTile
import top.liuzifeng.gasw.ui.components.InsetGroup
import top.liuzifeng.gasw.ui.components.InsetRow
import top.liuzifeng.gasw.ui.components.InsetTextRow
import top.liuzifeng.gasw.ui.components.LargeTitle
import top.liuzifeng.gasw.ui.components.RingGauge
import top.liuzifeng.gasw.ui.components.Segmented
import top.liuzifeng.gasw.ui.components.SourceChip
import top.liuzifeng.gasw.ui.components.StackedAreaChart
import top.liuzifeng.gasw.ui.components.Stat
import top.liuzifeng.gasw.ui.components.StatsCard
import top.liuzifeng.gasw.ui.components.StatusPill
import top.liuzifeng.gasw.ui.components.ThinBar
import top.liuzifeng.gasw.ui.components.connectionColor
import top.liuzifeng.gasw.ui.components.connectionLabel
import top.liuzifeng.gasw.ui.components.rememberCollapse
import top.liuzifeng.gasw.ui.components.sourceStateColor
import top.liuzifeng.gasw.ui.components.sourceStateLabel
import top.liuzifeng.gasw.ui.components.tempText
import top.liuzifeng.gasw.ui.components.uptimeText
import top.liuzifeng.gasw.ui.theme.GaswColors
import top.liuzifeng.gasw.ui.theme.GaswTheme
import top.liuzifeng.gasw.ui.winui3.WinUiCommandBar
import top.liuzifeng.gasw.ui.winui3.WinUiIconButton
import top.liuzifeng.gasw.ui.winui3.WinUiNavItem
import top.liuzifeng.gasw.ui.winui3.WinUiNavRail
import top.liuzifeng.gasw.ui.winui3.WinUiPageHeader
import kotlinx.coroutines.launch
import kotlin.math.roundToInt

@OptIn(ExperimentalFoundationApi::class)
@Composable
fun DeviceDetailScreen(vm: AppViewModel, serverId: String) {
    val live by vm.live.collectAsStateWithLifecycle()
    val snapshot by vm.snapshot.collectAsStateWithLifecycle()
    val conn by vm.conn.collectAsStateWithLifecycle()
    val sensors by vm.sensors.collectAsStateWithLifecycle()
    val processes by vm.processes.collectAsStateWithLifecycle()
    val history by vm.history.collectAsStateWithLifecycle()
    val tempUnit by vm.tempUnit.collectAsStateWithLifecycle()
    val pinExpired by vm.pinExpired.collectAsStateWithLifecycle()
    val server by vm.activeServer.collectAsStateWithLifecycle()
    val colors = GaswTheme.colors

    var tabIndex by rememberSaveable { mutableIntStateOf(0) }
    var query by rememberSaveable { mutableStateOf("") }
    var historyRange by rememberSaveable { mutableIntStateOf(0) }
    var ringSheet by remember { mutableStateOf<RingKind?>(null) }
    var sensorSheetId by remember { mutableStateOf<String?>(null) }

    val listStates = remember { DetailTab.values().map { LazyListState() } }
    val listState = listStates[tabIndex]
    val collapse by rememberCollapse(listState, header = 104.dp)
    val scope = rememberCoroutineScope()

    val name = server?.name?.takeIf { it.isNotBlank() }
        ?: snapshot?.device?.name?.takeIf { it.isNotBlank() }
        ?: serverId
    val sensorDefs = snapshot?.sensors.orEmpty()
    val filteredSensors = remember(sensorDefs, query) {
        if (query.isBlank()) {
            sensorDefs
        } else {
            sensorDefs.filter {
                it.name.contains(query, ignoreCase = true) ||
                    it.sensor.contains(query, ignoreCase = true) ||
                    it.type.contains(query, ignoreCase = true)
            }
        }
    }
    val groupedSensors = remember(filteredSensors) { filteredSensors.groupBy { Units.sensorGroup(it.type) } }

    val tabs = listOf(
        stringResource(R.string.section_overview),
        stringResource(R.string.section_sensors),
        stringResource(R.string.section_processes),
        stringResource(R.string.section_history),
    )

    LaunchedEffect(tabIndex, historyRange) {
        if (DetailTab.values()[tabIndex] == DetailTab.HISTORY) {
            // Same ranges and boot-aware windows as the PC/WinUI history page:
            // 30 min (default) / 1 h / 6 h / 24 h / since boot, always capped by machine uptime.
            vm.requestHistory(historyRequestSeconds(historyRange, live.uptimeSec))
        }
    }

    val winui = GaswTheme.uiMode == UiMode.WINUI3
    if (winui) {
        // WinUI 3: left section rail + top command bar (no bottom tabs, no sticky
        // segmented header). Sections reuse the same feature item builders below.
        Row(Modifier.fillMaxSize()) {
            WinUiNavRail(
                items = listOf(
                    WinUiNavItem(GaswIcons.Speed, stringResource(R.string.section_overview)),
                    WinUiNavItem(GaswIcons.Sensors, stringResource(R.string.section_sensors)),
                    WinUiNavItem(GaswIcons.Processes, stringResource(R.string.section_processes)),
                    WinUiNavItem(GaswIcons.History, stringResource(R.string.section_history)),
                ),
                selectedIndex = tabIndex,
                onSelect = { index ->
                    tabIndex = index
                    scope.launch { listStates[index].scrollToItem(0) }
                },
                modifier = Modifier.fillMaxHeight().statusBarsPadding().navigationBarsPadding(),
                leading = {
                    Box(
                        Modifier
                            .size(34.dp)
                            .clip(RoundedCornerShape(6.dp))
                            .background(colors.accentA.copy(alpha = 0.18f)),
                        contentAlignment = Alignment.Center,
                    ) {
                        Icon(
                            GaswIcons.Computer,
                            contentDescription = null,
                            tint = colors.accentA,
                            modifier = Modifier.size(18.dp),
                        )
                    }
                },
            )
            Column(Modifier.weight(1f).fillMaxHeight()) {
                WinUiCommandBar(
                    title = name,
                    modifier = Modifier.statusBarsPadding(),
                    onBack = vm::back,
                    backDescription = stringResource(R.string.action_back),
                    actions = {
                        WinUiIconButton(GaswIcons.Refresh, stringResource(R.string.cd_refresh)) { vm.reconnect() }
                    },
                )
                LazyColumn(
                    state = listState,
                    modifier = Modifier.weight(1f).navigationBarsPadding(),
                    contentPadding = PaddingValues(bottom = 36.dp),
                ) {
                    item(key = "header") {
                        WinUiDetailHeader(name = name, snapshot = snapshot, conn = conn, live = live)
                    }
                    when (DetailTab.values()[tabIndex]) {
                        DetailTab.OVERVIEW -> overviewItems(live, sensors, snapshot, tempUnit, { ringSheet = it }, { op -> vm.mediaCommand(op) }, { n -> vm.fanPercent(n) }, { on -> vm.fanCurve(on) }, { vm.fanAuto() }, { pts -> vm.fanPoints(listOf(35,45,55,65), pts) })
                        DetailTab.SENSORS -> sensorsItems(
                            groups = groupedSensors,
                            values = sensors.values,
                            query = query,
                            onQueryChange = { query = it },
                            onSensor = { sensorSheetId = it.id },
                        )
                        DetailTab.PROCESSES -> processesItems(processes)
                        DetailTab.HISTORY -> historyItems(
                            history = history,
                            rangeIndex = historyRange,
                            tempUnit = tempUnit,
                            onRange = { historyRange = it },
                            onRetry = vm::retryHistory,
                        )
                    }
                }
            }
        }
    } else {
        Column(Modifier.fillMaxSize()) {
            GaswTopBar(
                title = name,
                collapsed = collapse,
                onBack = vm::back,
                backDescription = stringResource(R.string.action_back),
                actions = {
                    BarAction(GaswIcons.Refresh, stringResource(R.string.cd_refresh)) { vm.reconnect() }
                },
            )
            LazyColumn(
                state = listState,
                modifier = Modifier.weight(1f).navigationBarsPadding(),
                contentPadding = PaddingValues(bottom = 36.dp),
            ) {
                item(key = "header") {
                    DetailHeader(name = name, snapshot = snapshot, conn = conn, live = live)
                }
                stickyHeader(key = "segmented") {
                    Column(
                        Modifier
                            .fillMaxWidth()
                            .background(colors.bg),
                    ) {
                        Box(Modifier.padding(horizontal = 16.dp, vertical = 8.dp)) {
                            Segmented(
                                options = tabs,
                                selected = tabIndex,
                                onSelect = { index ->
                                    tabIndex = index
                                    scope.launch { listStates[index].scrollToItem(0) }
                                },
                            )
                        }
                    }
                }
                when (DetailTab.values()[tabIndex]) {
                    DetailTab.OVERVIEW -> overviewItems(live, sensors, snapshot, tempUnit, { ringSheet = it }, { op -> vm.mediaCommand(op) }, { n -> vm.fanPercent(n) }, { on -> vm.fanCurve(on) }, { vm.fanAuto() }, { pts -> vm.fanPoints(listOf(35,45,55,65), pts) })
                    DetailTab.SENSORS -> sensorsItems(
                        groups = groupedSensors,
                        values = sensors.values,
                        query = query,
                        onQueryChange = { query = it },
                        onSensor = { sensorSheetId = it.id },
                    )
                    DetailTab.PROCESSES -> processesItems(processes)
                    DetailTab.HISTORY -> historyItems(
                        history = history,
                        rangeIndex = historyRange,
                        tempUnit = tempUnit,
                        onRange = { historyRange = it },
                        onRetry = vm::retryHistory,
                    )
                }
            }
        }
    }

    ringSheet?.let { kind ->
        RingSheet(
            kind = kind,
            live = live,
            snapshot = snapshot,
            tempUnit = tempUnit,
            onDismiss = { ringSheet = null },
        )
    }

    sensorSheetId?.let { id ->
        val def = sensorDefs.firstOrNull { it.id == id }
        if (def != null) {
            SensorSheet(
                def = def,
                value = sensors.values[def.id],
                stats = sensors.stats[def.id],
                samples = vm.sensorSamples(def.id),
                sourceLabel = snapshot?.sources?.label(def.source),
                tempUnit = tempUnit,
                onDismiss = { sensorSheetId = null },
            )
        }
    }

    if (pinExpired) {
        PinSheet(
            onSubmit = { pin -> vm.updatePin(pin) },
            onDismiss = vm::dismissPinExpired,
        )
    }
}

@Composable
private fun DetailHeader(
    name: String,
    snapshot: SnapshotInfo?,
    conn: ConnUi,
    live: Live,
) {
    val colors = GaswTheme.colors
    val device = snapshot?.device
    val subtitle = listOfNotNull(
        device?.cpuModel?.takeIf { it.isNotBlank() },
        device?.gpuModel?.takeIf { it.isNotBlank() },
    ).joinToString(" · ")
    Column(Modifier.fillMaxWidth().padding(horizontal = 16.dp)) {
        LargeTitle(title = name, subtitle = subtitle.takeIf { it.isNotBlank() })
        Row(verticalAlignment = Alignment.CenterVertically) {
            StatusPill(text = connectionLabel(conn), color = connectionColor(conn))
            Spacer(Modifier.width(8.dp))
            val uptime = live.uptimeSec ?: device?.uptimeSec
            Text(
                text = stringResource(R.string.detail_uptime, uptimeText(uptime)),
                style = GaswTheme.type.footnote,
                color = colors.text3,
                maxLines = 1,
            )
        }
        if (conn !is ConnUi.Connected && live.hasData) {
            Spacer(Modifier.height(6.dp))
            Text(
                text = stringResource(R.string.detail_offline_hint),
                style = GaswTheme.type.caption,
                color = colors.text3,
            )
        }
        Spacer(Modifier.height(10.dp))
    }
}

/** WinUI 3 detail header: page-style title + inline status/uptime (no 34sp large title). */
@Composable
private fun WinUiDetailHeader(
    name: String,
    snapshot: SnapshotInfo?,
    conn: ConnUi,
    live: Live,
) {
    val colors = GaswTheme.colors
    val device = snapshot?.device
    val subtitle = listOfNotNull(
        device?.cpuModel?.takeIf { it.isNotBlank() },
        device?.gpuModel?.takeIf { it.isNotBlank() },
    ).joinToString(" · ")
    Column(Modifier.fillMaxWidth().padding(horizontal = 16.dp)) {
        WinUiPageHeader(title = name, subtitle = subtitle.takeIf { it.isNotBlank() })
        Row(verticalAlignment = Alignment.CenterVertically) {
            StatusPill(text = connectionLabel(conn), color = connectionColor(conn))
            Spacer(Modifier.width(8.dp))
            val uptime = live.uptimeSec ?: device?.uptimeSec
            Text(
                text = stringResource(R.string.detail_uptime, uptimeText(uptime)),
                style = GaswTheme.type.footnote,
                color = colors.text3,
                maxLines = 1,
            )
        }
        if (conn !is ConnUi.Connected && live.hasData) {
            Spacer(Modifier.height(6.dp))
            Text(
                text = stringResource(R.string.detail_offline_hint),
                style = GaswTheme.type.caption,
                color = colors.text3,
            )
        }
        Spacer(Modifier.height(8.dp))
    }
}

// ---------------------------------------------------------------------------- overview

private fun LazyListScope.overviewItems(
    live: Live,
    sensors: SensorState,
    snapshot: SnapshotInfo?,
    tempUnit: TempUnit,
    onRing: (RingKind) -> Unit,
    onMedia: (String) -> Unit,
    onFan: (Int) -> Unit,
    onFanCurve: (Boolean) -> Unit,
    onFanAuto: () -> Unit,
    onCurvePoints: (List<Int>) -> Unit,
) {
    item(key = "rings") {
        Box(Modifier.padding(horizontal = 16.dp)) {
            HeroRingsCard(live, snapshot, tempUnit, onRing)
        }
    }
    item(key = "cpu-card") {
        Box(Modifier.padding(horizontal = 16.dp).padding(top = 12.dp)) {
            CpuCard(live, snapshot, tempUnit) { onRing(RingKind.CPU) }
        }
    }
    item(key = "gpu-card") {
        Box(Modifier.padding(horizontal = 16.dp).padding(top = 12.dp)) {
            GpuCard(live, snapshot, tempUnit) { onRing(RingKind.GPU) }
        }
    }
    item(key = "power-card") {
        val total = sensors.values["gasw:power.total"]
        Box(Modifier.padding(horizontal = 16.dp).padding(top = 12.dp)) {
            PowerCard(total, live)
        }
    }
    item(key = "net-card") {
        Box(Modifier.padding(horizontal = 16.dp).padding(top = 12.dp)) {
            NetworkCard(live)
        }
    }
    item(key = "disk-activity") {
        Box(Modifier.padding(horizontal = 16.dp).padding(top = 20.dp)) {
            DiskActivityCard(live.disks)
        }
    }
    item(key = "disk-space") {
        Box(Modifier.padding(horizontal = 16.dp).padding(top = 20.dp)) {
            StorageSpaceCard(live.disks)
        }
    }
    item(key = "storage-hotplug") {
        val events = live.deviceEvents.ifEmpty {
            live.storageEvents.map {
                DeviceEvent(
                    at = it.at, kind = "storage", action = it.action,
                    id = it.id, label = it.label, removable = it.removable,
                )
            }
        }
        if (events.isNotEmpty()) {
            Box(Modifier.padding(horizontal = 16.dp).padding(top = 20.dp)) {
                DeviceHotplugCard(events)
            }
        }
    }
    item(key = "fans") {
        Box(Modifier.padding(horizontal = 16.dp).padding(top = 20.dp)) {
            FansGroup(live)
        }
    }
    item(key = "fan-profile") {
        Box(Modifier.padding(horizontal = 16.dp).padding(top = 20.dp)) {
            FanSliderCard(live, onFan = onFan, onCurve = onFanCurve, onAuto = onFanAuto, onCurvePoints = onCurvePoints)
        }
    }
    item(key = "sources") {
        Box(Modifier.padding(horizontal = 16.dp).padding(top = 20.dp)) {
            SourcesCard(snapshot)
        }
    }
}

@Composable
private fun HeroRingsCard(
    live: Live,
    snapshot: SnapshotInfo?,
    tempUnit: TempUnit,
    onRing: (RingKind) -> Unit,
) {
    val colors = GaswTheme.colors
    val cpuThreshold = snapshot?.thresholds?.firstOrNull { it.key == "cpu.temp" }
    val gpuThreshold = snapshot?.thresholds?.firstOrNull { it.key == "gpu.temp" }
    GaswCard(padding = 12.dp) {
        BoxWithConstraints(Modifier.fillMaxWidth()) {
            val ringSize = ((maxWidth - 8.dp) / 2).coerceAtMost(140.dp)
            Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    RingCell(
                        modifier = Modifier.weight(1f),
                        size = ringSize,
                        progress = Units.percent(live.cpuLoad),
                        color = colors.cpu,
                        label = stringResource(R.string.ring_cpu),
                        caption = if (live.cpuTemp != null) tempText(live.cpuTemp, tempUnit) else null,
                        captionColor = severityColor(
                            Units.severity(live.cpuTemp, cpuThreshold?.warn, cpuThreshold?.crit),
                            colors,
                        ),
                        onClick = { onRing(RingKind.CPU) },
                    )
                    RingCell(
                        modifier = Modifier.weight(1f),
                        size = ringSize,
                        progress = if (live.gpuPresent) Units.percent(live.gpuLoad) else null,
                        color = colors.gpu,
                        label = stringResource(R.string.ring_gpu),
                        caption = if (!live.gpuPresent) {
                            stringResource(R.string.gpu_absent)
                        } else {
                            tempText(live.gpuTemp, tempUnit)
                        },
                        captionColor = severityColor(
                            Units.severity(live.gpuTemp, gpuThreshold?.warn, gpuThreshold?.crit),
                            colors,
                        ),
                        onClick = { if (live.gpuPresent) onRing(RingKind.GPU) },
                    )
                }
                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    RingCell(
                        modifier = Modifier.weight(1f),
                        size = ringSize,
                        progress = Units.ratio(live.memUsed, live.memTotal),
                        color = colors.mem,
                        label = stringResource(R.string.ring_memory),
                        caption = "${Units.formatBytes(live.memUsed)} / ${Units.formatBytes(live.memTotal)}",
                        captionColor = colors.text3,
                        onClick = { onRing(RingKind.MEMORY) },
                    )
                    RingCell(
                        modifier = Modifier.weight(1f),
                        size = ringSize,
                        progress = Units.ratio(live.storageUsed, live.storageTotal),
                        color = colors.storage,
                        label = stringResource(R.string.ring_storage),
                        caption = "${Units.formatBytes(live.storageUsed)} / ${Units.formatBytes(live.storageTotal)}",
                        captionColor = colors.text3,
                        onClick = { onRing(RingKind.STORAGE) },
                    )
                }
            }
        }
    }
}

@Composable
private fun RingCell(
    modifier: Modifier,
    size: Dp,
    progress: Float?,
    color: Color,
    label: String,
    caption: String?,
    captionColor: Color?,
    onClick: () -> Unit,
) {
    val colors = GaswTheme.colors
    Column(modifier, horizontalAlignment = Alignment.CenterHorizontally) {
        RingGauge(
            progress = progress,
            color = color,
            label = label,
            size = size,
            stroke = 10.dp,
            gradientEnd = colors.accentB,
            glow = false,
            onClick = onClick,
        )
        if (caption != null) {
            Text(
                text = caption,
                style = GaswTheme.type.caption,
                color = captionColor ?: colors.text3,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
                modifier = Modifier.padding(bottom = 6.dp),
            )
        }
    }
}

@Composable
private fun CpuCard(live: Live, snapshot: SnapshotInfo?, tempUnit: TempUnit, onClick: () -> Unit) {
    val colors = GaswTheme.colors
    val threshold = snapshot?.thresholds?.firstOrNull { it.key == "cpu.temp" }
    val device = snapshot?.device
    val cores = device?.cpuCores
    val threads = device?.cpuThreads
    val coreText = if (cores != null && threads != null) {
        stringResource(R.string.cpu_cores, cores, threads)
    } else {
        null
    }
    val footer = listOfNotNull(
        device?.cpuModel?.takeIf { it.isNotBlank() },
        coreText,
    ).joinToString(" · ").takeIf { it.isNotBlank() }

    StatsCard(
        title = stringResource(R.string.card_cpu),
        icon = GaswIcons.Cpu,
        tint = colors.cpu,
        stats = listOf(
            Stat(
                label = stringResource(R.string.label_temp),
                value = Units.formatTemp(live.cpuTemp, tempUnit),
                tint = severityColor(
                    Units.severity(live.cpuTemp, threshold?.warn, threshold?.crit),
                    colors,
                ),
            ),
            Stat(
                label = stringResource(R.string.label_clock),
                value = Units.formatClock(live.cpuClock),
            ),
            Stat(
                label = stringResource(R.string.label_power),
                value = Units.formatWatts(live.cpuPower),
            ),
        ),
        series = live.cpuSeries,
        footer = footer,
        onClick = onClick,
    )
}

@Composable
private fun GpuCard(live: Live, snapshot: SnapshotInfo?, tempUnit: TempUnit, onClick: () -> Unit) {
    val colors = GaswTheme.colors
    if (!live.gpuPresent) {
        GaswCard {
            CardHeader(stringResource(R.string.card_gpu), GaswIcons.Gpu, colors.gpu)
            Spacer(Modifier.height(8.dp))
            Text(stringResource(R.string.gpu_absent), style = GaswTheme.type.footnote, color = colors.text3)
        }
        return
    }
    val threshold = snapshot?.thresholds?.firstOrNull { it.key == "gpu.temp" }
    StatsCard(
        title = stringResource(R.string.card_gpu),
        icon = GaswIcons.Gpu,
        tint = colors.gpu,
        stats = listOf(
            Stat(
                label = stringResource(R.string.label_temp),
                value = Units.formatTemp(live.gpuTemp, tempUnit),
                tint = severityColor(
                    Units.severity(live.gpuTemp, threshold?.warn, threshold?.crit),
                    colors,
                ),
            ),
            Stat(
                label = stringResource(R.string.label_hotspot),
                value = Units.formatTemp(live.gpuHotspot, tempUnit),
            ),
            Stat(
                label = stringResource(R.string.label_power),
                value = Units.formatWatts(live.gpuPower),
            ),
        ),
        series = live.gpuSeries,
        footer = snapshot?.device?.gpuModel,
        onClick = onClick,
    )
}

@Composable
private fun NetworkCard(live: Live) {
    val colors = GaswTheme.colors
    GaswCard {
        CardHeader(stringResource(R.string.card_network), GaswIcons.Network, colors.netDown)
        if (!live.netIfaceName.isNullOrBlank()) {
            Spacer(Modifier.height(4.dp))
            Text(
                text = if (live.netIfaceHotplug) {
                    stringResource(R.string.net_hotplug_interface, live.netIfaceName)
                } else {
                    stringResource(R.string.net_auto_interface, live.netIfaceName)
                },
                style = GaswTheme.type.caption,
                color = colors.text3,
                maxLines = 1,
            )
        }
        Spacer(Modifier.height(12.dp))
        Row(Modifier.fillMaxWidth()) {
            Column(Modifier.weight(1f)) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Icon(GaswIcons.Down, null, tint = colors.netDown, modifier = Modifier.size(12.dp))
                    Spacer(Modifier.width(4.dp))
                    Text(stringResource(R.string.net_down), style = GaswTheme.type.caption, color = colors.text3)
                }
                Text(
                    text = Units.formatRate(live.downBps),
                    style = GaswTheme.type.metric.copy(fontSize = 22.sp),
                    color = colors.netDown,
                    maxLines = 1,
                )
            }
            Column(Modifier.weight(1f)) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Icon(GaswIcons.Up, null, tint = colors.netUp, modifier = Modifier.size(12.dp))
                    Spacer(Modifier.width(4.dp))
                    Text(stringResource(R.string.net_up), style = GaswTheme.type.caption, color = colors.text3)
                }
                Text(
                    text = Units.formatRate(live.upBps),
                    style = GaswTheme.type.metric.copy(fontSize = 22.sp),
                    color = colors.netUp,
                    maxLines = 1,
                )
            }
        }
        Spacer(Modifier.height(12.dp))
        StackedAreaChart(
            down = live.downSeries,
            up = live.upSeries,
            downColor = colors.netDown,
            upColor = colors.netUp,
            modifier = Modifier.fillMaxWidth().height(64.dp),
        )
        Spacer(Modifier.height(8.dp))
        Text(
            text = stringResource(
                R.string.net_total,
                Units.formatBytes(live.totalDown),
                Units.formatBytes(live.totalUp),
            ),
            style = GaswTheme.type.footnote,
            color = colors.text3,
        )
    }
}

@Composable
private fun FansGroup(live: Live) {
    val colors = GaswTheme.colors
    InsetGroup(header = stringResource(R.string.fans_title)) {
        if (live.fans.isEmpty()) {
            InsetTextRow(
                title = stringResource(R.string.fans_empty),
                leading = { IconTile(GaswIcons.Fan, colors.fan) },
                showSeparator = false,
            )
        } else {
            live.fans.forEachIndexed { index, fan ->
                InsetTextRow(
                    title = fan.name,
                    value = Units.formatRpm(fan.value),
                    leading = { IconTile(GaswIcons.Fan, colors.fan) },
                    showSeparator = index < live.fans.lastIndex,
                )
            }
        }
    }
}

@Composable
private fun SourcesCard(snapshot: SnapshotInfo?) {
    val colors = GaswTheme.colors
    val sources = snapshot?.sources
    GaswCard {
        CardHeader(stringResource(R.string.sources_title), GaswIcons.Layers, colors.accentA)
        Spacer(Modifier.height(12.dp))
        if (sources == null || sources.items.isEmpty()) {
            Text(stringResource(R.string.sources_none), style = GaswTheme.type.footnote, color = colors.text3)
        } else {
            Row(horizontalArrangement = Arrangement.spacedBy(20.dp)) {
                sources.items.forEach { item ->
                    Column {
                        SourceChip(item.id, tint = colors.text2)
                        Spacer(Modifier.height(5.dp))
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            Box(
                                Modifier
                                    .size(5.dp)
                                    .background(sourceStateColor(item.state), shape = androidx.compose.foundation.shape.CircleShape),
                            )
                            Spacer(Modifier.width(4.dp))
                            Text(
                                text = sourceStateLabel(item.state),
                                style = GaswTheme.type.caption.copy(fontSize = 11.sp),
                                color = sourceStateColor(item.state),
                            )
                        }
                    }
                }
            }
            Spacer(Modifier.height(12.dp))
            Text(
                text = sources.liveLabel()?.let { stringResource(R.string.sources_primary, it) }
                    ?: stringResource(R.string.sources_none),
                style = GaswTheme.type.footnote,
                color = colors.text2,
            )
        }
    }
}

private fun severityColor(severity: Severity, colors: GaswColors): Color = when (severity) {
    Severity.CRIT -> colors.crit
    Severity.WARN -> colors.warn
    Severity.OK -> colors.text3
}

// ----------------------------------------------------------------------------- sensors

private fun LazyListScope.sensorsItems(
    groups: Map<SensorGroup, List<SensorDef>>,
    values: Map<String, Float>,
    query: String,
    onQueryChange: (String) -> Unit,
    onSensor: (SensorDef) -> Unit,
) {
    item(key = "sensor-search") {
        Box(Modifier.padding(horizontal = 16.dp, vertical = 8.dp)) {
            GaswSearchField(
                value = query,
                onValueChange = onQueryChange,
                placeholder = stringResource(R.string.sensors_search),
                clearDescription = stringResource(R.string.action_clear_search),
                onClear = { onQueryChange("") },
            )
        }
    }
    if (groups.isEmpty()) {
        item(key = "sensor-empty") {
            EmptyState(
                icon = GaswIcons.Sensors,
                title = stringResource(R.string.sensors_empty),
                body = stringResource(R.string.sensors_none),
            )
        }
        return
    }
    SensorGroup.values().forEach { group ->
        val defs = groups[group] ?: return@forEach
        item(key = "sensor-group-${group.name}") {
            Box(Modifier.padding(horizontal = 16.dp).padding(top = 12.dp)) {
                InsetGroup(header = groupLabel(group)) {
                    defs.forEachIndexed { index, def ->
                        SensorRow(
                            def = def,
                            value = values[def.id],
                            showSeparator = index < defs.lastIndex,
                            onClick = { onSensor(def) },
                        )
                    }
                }
            }
        }
    }
}

@Composable
private fun SensorRow(def: SensorDef, value: Float?, showSeparator: Boolean, onClick: () -> Unit) {
    val colors = GaswTheme.colors
    InsetRow(showSeparator = showSeparator, onClick = onClick) {
        Column(Modifier.weight(1f)) {
            Text(
                text = def.name,
                style = GaswTheme.type.body,
                color = colors.text,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
            )
            Spacer(Modifier.height(2.dp))
            Row(verticalAlignment = Alignment.CenterVertically) {
                SourceChip(def.source)
                if (def.sensor.isNotBlank()) {
                    Spacer(Modifier.width(6.dp))
                    Text(
                        text = def.sensor,
                        style = GaswTheme.type.caption,
                        color = colors.text3,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis,
                    )
                }
            }
        }
        Spacer(Modifier.width(10.dp))
        Text(
            text = Units.formatSensorValue(value, def.unit),
            style = GaswTheme.type.numeric,
            color = if (value == null) colors.text3 else colors.text2,
            maxLines = 1,
        )
        Spacer(Modifier.width(2.dp))
        ChevronTrailing()
    }
}

@Composable
private fun groupLabel(group: SensorGroup): String = when (group) {
    SensorGroup.TEMPERATURE -> stringResource(R.string.sensors_group_temperature)
    SensorGroup.FAN -> stringResource(R.string.sensors_group_fan)
    SensorGroup.VOLTAGE -> stringResource(R.string.sensors_group_voltage)
    SensorGroup.POWER -> stringResource(R.string.sensors_group_power)
    SensorGroup.CLOCK -> stringResource(R.string.sensors_group_clock)
    SensorGroup.USAGE -> stringResource(R.string.sensors_group_usage)
    SensorGroup.OTHER -> stringResource(R.string.sensors_group_other)
}

// --------------------------------------------------------------------------- processes

private fun LazyListScope.processesItems(processes: List<ProcInfo>) {
    if (processes.isEmpty()) {
        item(key = "process-empty") {
            EmptyState(
                icon = GaswIcons.Processes,
                title = stringResource(R.string.processes_empty),
                body = stringResource(R.string.no_data),
            )
        }
        return
    }
    val sorted = processes.sortedByDescending { it.cpu }
    val totalCpu = sorted.sumOf { it.cpu.toDouble() }
    item(key = "process-header") {
        Row(
            Modifier
                .fillMaxWidth()
                .padding(horizontal = 20.dp, vertical = 10.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Text(
                text = stringResource(
                    R.string.processes_header,
                    sorted.size,
                    String.format(java.util.Locale.US, "%.1f", totalCpu),
                ),
                style = GaswTheme.type.footnote,
                color = GaswTheme.colors.text3,
                modifier = Modifier.weight(1f),
            )
            Text(
                text = stringResource(R.string.processes_cpu) + " · " + stringResource(R.string.processes_mem),
                style = GaswTheme.type.caption,
                color = GaswTheme.colors.text3,
            )
        }
    }
    item(key = "process-list") {
        Box(Modifier.padding(horizontal = 16.dp)) {
            GaswCard(padding = 0.dp) {
                sorted.forEachIndexed { index, process ->
                    ProcessRow(process, showSeparator = index < sorted.lastIndex)
                }
            }
        }
    }
}

@Composable
private fun ProcessRow(process: ProcInfo, showSeparator: Boolean) {
    val colors = GaswTheme.colors
    val fraction = (process.cpu / 100f).coerceIn(0f, 1f)
    val tint = when {
        process.cpu >= 50f -> colors.crit
        process.cpu >= 25f -> colors.warn
        else -> colors.cpu
    }
    Column(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 10.dp)) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                Text(
                    text = process.name,
                    style = GaswTheme.type.callout,
                    color = colors.text,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
                Text(
                    text = stringResource(R.string.processes_pid, process.pid),
                    style = GaswTheme.type.caption,
                    color = colors.text3,
                    maxLines = 1,
                )
            }
            Text(
                text = String.format(java.util.Locale.US, "%.1f%%", process.cpu),
                style = GaswTheme.type.numeric.copy(fontWeight = FontWeight.SemiBold),
                color = tint,
                maxLines = 1,
            )
            Spacer(Modifier.width(12.dp))
            Text(
                text = Units.formatBytes(process.mem),
                style = GaswTheme.type.footnote,
                color = colors.text2,
                maxLines = 1,
            )
        }
        Spacer(Modifier.height(7.dp))
        ThinBar(fraction = fraction, color = tint)
        if (showSeparator) {
            Spacer(Modifier.height(10.dp))
            Box(
                Modifier
                    .fillMaxWidth()
                    .padding(start = 0.dp)
                    .height(0.5.dp)
                    .background(colors.sep),
            )
        }
    }
}

// ----------------------------------------------------------------------------- history

/** Range chips: 0=30m, 1=1h, 2=6h, 3=24h, 4=since boot (24h max, capped by uptime). */
private fun historyRequestSeconds(index: Int, uptimeSec: Long?): Int {
    val selected: Long = when (index) {
        0 -> 1800L
        1 -> 3600L
        2 -> 21600L
        3 -> 86400L
        else -> 86400L
    }
    val up = uptimeSec?.takeIf { it > 5L } ?: selected
    return maxOf(5L, minOf(selected, up)).toInt()
}

private fun LazyListScope.historyItems(
    history: HistoryUi,
    rangeIndex: Int,
    tempUnit: TempUnit,
    onRange: (Int) -> Unit,
    onRetry: () -> Unit,
) {
    item(key = "history-range") {
        Row(
            Modifier
                .fillMaxWidth()
                .padding(horizontal = 16.dp, vertical = 8.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Box(Modifier.weight(1f).horizontalScroll(rememberScrollState())) {
                top.liuzifeng.gasw.ui.components.RangeChips(
                    options = listOf(
                        stringResource(R.string.history_30m),
                        stringResource(R.string.history_1h),
                        stringResource(R.string.history_6h),
                        stringResource(R.string.history_24h),
                        stringResource(R.string.history_boot),
                    ),
                    selected = rangeIndex,
                    onSelect = onRange,
                )
            }
            if (history is HistoryUi.Ready) {
                Spacer(Modifier.width(8.dp))
                Text(
                    text = stringResource(R.string.history_step, history.info.step),
                    style = GaswTheme.type.caption,
                    color = GaswTheme.colors.text3,
                )
            }
        }
    }
    when (history) {
        is HistoryUi.Loading -> item(key = "history-loading") {
            Row(
                Modifier.fillMaxWidth().padding(32.dp),
                horizontalArrangement = Arrangement.Center,
                verticalAlignment = Alignment.CenterVertically,
            ) {
                androidx.compose.material3.CircularProgressIndicator(
                    modifier = Modifier.size(15.dp),
                    strokeWidth = 1.8.dp,
                    color = GaswTheme.colors.accentB,
                )
                Spacer(Modifier.width(10.dp))
                Text(
                    stringResource(R.string.history_loading),
                    style = GaswTheme.type.footnote,
                    color = GaswTheme.colors.text2,
                )
            }
        }

        is HistoryUi.Failed -> item(key = "history-failed") {
            Column(Modifier.fillMaxWidth().padding(24.dp), horizontalAlignment = Alignment.CenterHorizontally) {
                Text(
                    stringResource(R.string.no_data),
                    style = GaswTheme.type.subhead,
                    color = GaswTheme.colors.text2,
                )
                Spacer(Modifier.height(12.dp))
                Box(Modifier.width(160.dp)) {
                    top.liuzifeng.gasw.ui.components.SecondaryButton(
                        text = stringResource(R.string.action_retry),
                        onClick = onRetry,
                    )
                }
            }
        }

        is HistoryUi.Ready -> {
            val series = history.info.series
            item(key = "history-cpu") {
                Box(Modifier.padding(horizontal = 16.dp).padding(top = 8.dp)) {
                    HistoryChartCard(
                        title = stringResource(R.string.history_cpu),
                        icon = GaswIcons.Cpu,
                        tint = GaswTheme.colors.cpu,
                        values = series.cpu.toFloatArray(),
                        current = Units.percentText(Units.percent(series.cpu.lastOrNull())) + "%",
                        unitLabel = "%",
                    )
                }
            }
            item(key = "history-gpu") {
                Box(Modifier.padding(horizontal = 16.dp).padding(top = 12.dp)) {
                    HistoryChartCard(
                        title = stringResource(R.string.history_gpu),
                        icon = GaswIcons.Gpu,
                        tint = GaswTheme.colors.gpu,
                        values = series.gpu.toFloatArray(),
                        current = Units.percentText(Units.percent(series.gpu.lastOrNull())) + "%",
                        unitLabel = "%",
                    )
                }
            }
            item(key = "history-temp") {
                Box(Modifier.padding(horizontal = 16.dp).padding(top = 12.dp)) {
                    val converted = series.temp.map { Units.toDisplay(it, tempUnit) ?: it }.toFloatArray()
                    HistoryChartCard(
                        title = stringResource(R.string.history_temp),
                        icon = GaswIcons.Thermostat,
                        tint = GaswTheme.colors.temp,
                        values = converted,
                        current = Units.formatTemp(series.temp.lastOrNull(), tempUnit),
                        unitLabel = if (tempUnit == TempUnit.C) "°C" else "°F",
                    )
                }
            }
            item(key = "history-net") {
                NetworkHistoryCard(
                    down = series.netDown,
                    up = series.netUp,
                )
            }
        }

        HistoryUi.Idle -> item(key = "history-idle") {
            EmptyState(
                icon = GaswIcons.History,
                title = stringResource(R.string.history_empty),
                body = stringResource(R.string.history_loading),
            )
        }
    }
}

@Composable
private fun HistoryChartCard(
    title: String,
    icon: ImageVector,
    tint: Color,
    values: FloatArray,
    current: String,
    unitLabel: String,
) {
    val colors = GaswTheme.colors
    GaswCard {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Icon(icon, null, tint = tint, modifier = Modifier.size(15.dp))
            Spacer(Modifier.width(7.dp))
            Text(title, style = GaswTheme.type.subhead, color = colors.text2, modifier = Modifier.weight(1f))
            Text(current, style = GaswTheme.type.headline, color = colors.text)
        }
        Spacer(Modifier.height(10.dp))
        if (values.size < 2) {
            Text(stringResource(R.string.no_data), style = GaswTheme.type.footnote, color = colors.text3)
        } else {
            AreaChart(
                values = values,
                color = tint,
                modifier = Modifier.fillMaxWidth().height(112.dp),
            )
            Spacer(Modifier.height(6.dp))
            val min = values.minOrNull() ?: 0f
            val max = values.maxOrNull() ?: 0f
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Text(
                    text = String.format(java.util.Locale.US, "%.1f%s", min, unitLabel),
                    style = GaswTheme.type.caption,
                    color = colors.text3,
                )
                Spacer(Modifier.weight(1f))
                Text(
                    text = String.format(java.util.Locale.US, "%.1f%s", max, unitLabel),
                    style = GaswTheme.type.caption,
                    color = colors.text3,
                )
            }
        }
    }
}

@Composable
private fun NetworkHistoryCard(down: List<Long>, up: List<Long>) {
    val colors = GaswTheme.colors
    val downF = remember(down) { down.map { it.toFloat() }.toFloatArray() }
    val upF = remember(up) { up.map { it.toFloat() }.toFloatArray() }
    Box(Modifier.padding(horizontal = 16.dp).padding(top = 12.dp)) {
        GaswCard {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Icon(GaswIcons.Network, null, tint = colors.netDown, modifier = Modifier.size(15.dp))
                Spacer(Modifier.width(7.dp))
                Text(
                    stringResource(R.string.history_net),
                    style = GaswTheme.type.subhead,
                    color = colors.text2,
                    modifier = Modifier.weight(1f),
                )
                Text(Units.formatRate(down.lastOrNull()), style = GaswTheme.type.footnote, color = colors.netDown)
                Spacer(Modifier.width(8.dp))
                Text(Units.formatRate(up.lastOrNull()), style = GaswTheme.type.footnote, color = colors.netUp)
            }
            Spacer(Modifier.height(10.dp))
            if (downF.size < 2 && upF.size < 2) {
                Text(stringResource(R.string.no_data), style = GaswTheme.type.footnote, color = colors.text3)
            } else {
                StackedAreaChart(
                    down = downF,
                    up = upF,
                    downColor = colors.netDown,
                    upColor = colors.netUp,
                    modifier = Modifier.fillMaxWidth().height(112.dp),
                )
            }
        }
    }
}

@Composable
private fun PowerCard(totalPower: Float?, live: Live) {
    val colors = GaswTheme.colors
    GaswCard {
        Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                Text(stringResource(R.string.label_power), style = GaswTheme.type.caption, color = colors.text3)
                Spacer(Modifier.height(4.dp))
                Text(
                    text = totalPower?.let { "${it.toInt()} W" } ?: "—",
                    fontSize = 30.sp,
                    fontWeight = FontWeight.SemiBold,
                    color = colors.text,
                )
            }
            Column(horizontalAlignment = Alignment.End) {
                Text("CPU ${live.cpuPower?.toInt() ?: 0}W", style = GaswTheme.type.footnote, color = colors.text3)
                Text("GPU ${live.gpuPower?.toInt() ?: 0}W", style = GaswTheme.type.footnote, color = colors.text3)
            }
        }
    }
}

@Composable
private fun GamePowerCard(fps: Float?, totalPower: Float?, live: Live, unusedHistory: List<Float>) {
    val colors = GaswTheme.colors
    val playing = fps != null && fps >= 5f
    val history = remember { mutableStateListOf<Float>() }
    LaunchedEffect(fps) {
        if (fps != null) {
            history.add(fps)
            while (history.size > 180) history.removeAt(0)
        }
    }
    GaswCard {
        Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                Text(stringResource(R.string.detail_game_fps), style = GaswTheme.type.caption, color = colors.text3)
                Row(verticalAlignment = Alignment.Bottom) {
                    Text(
                        text = fps?.toInt()?.toString() ?: "—",
                        fontSize = 40.sp,
                        fontWeight = FontWeight.SemiBold,
                        color = if (playing) colors.accentB else colors.text2,
                    )
                    Spacer(Modifier.width(4.dp))
                    Text(
                        text = if (playing) "FPS" else stringResource(R.string.detail_game_idle),
                        style = GaswTheme.type.footnote,
                        color = colors.text3,
                        modifier = Modifier.padding(bottom = 8.dp),
                    )
                }
                Spacer(Modifier.height(6.dp))
                FpsSparkline(history.toList(), colors.accentB, Modifier.fillMaxWidth().height(44.dp))
            }
            Spacer(Modifier.width(14.dp))
            Column(horizontalAlignment = Alignment.End) {
                Text(stringResource(R.string.label_power), style = GaswTheme.type.caption, color = colors.text3)
                Spacer(Modifier.height(4.dp))
                Text(
                    text = totalPower?.let { "${it.toInt()} W" } ?: "—",
                    fontSize = 22.sp,
                    fontWeight = FontWeight.SemiBold,
                    color = colors.text,
                )
                Text("CPU ${live.cpuPower?.toInt() ?: 0}W", style = GaswTheme.type.footnote, color = colors.text3)
                Text("GPU ${live.gpuPower?.toInt() ?: 0}W", style = GaswTheme.type.footnote, color = colors.text3)
            }
        }
    }
}

@Composable
private fun FpsSparkline(values: List<Float>, color: Color, modifier: Modifier = Modifier) {
    val line = color.copy(alpha = 0.9f)
    Canvas(modifier = modifier) {
        if (values.size < 2) return@Canvas
        val maxValue = (values.maxOrNull() ?: 0f).coerceAtLeast(60f)
        val stepX = size.width / (values.size - 1)
        val path = Path()
        values.forEachIndexed { index, value ->
            val x = stepX * index
            val y = size.height - (value / maxValue) * size.height
            if (index == 0) path.moveTo(x, y) else path.lineTo(x, y)
        }
        drawPath(path, line, style = Stroke(width = 2.dp.toPx(), cap = StrokeCap.Round, join = StrokeJoin.Round))
    }
}

@Composable
private fun GamesCard(games: List<GameSession>) {
    val colors = GaswTheme.colors
    GaswCard {
        Text(stringResource(R.string.detail_recent_games), style = GaswTheme.type.caption, color = colors.text3)
        Spacer(Modifier.height(8.dp))
        games.take(8).forEachIndexed { index, game ->
            if (index > 0) {
                Spacer(Modifier.height(10.dp))
                Box(Modifier.fillMaxWidth().height(1.dp).background(colors.stroke))
                Spacer(Modifier.height(10.dp))
            }
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Column(Modifier.weight(1f)) {
                    val gameName = game.name.ifBlank { stringResource(R.string.detail_game_fallback) }
                    Text(
                        text = if (game.live) stringResource(R.string.detail_game_running, gameName) else gameName,
                        style = GaswTheme.type.body,
                        color = colors.text,
                    )
                    val minutes = ((game.end - game.start) / 60.0).toInt().coerceAtLeast(1)
                    Text(
                        text = stringResource(
                            R.string.detail_game_stats,
                            minutes,
                            game.fpsMin.toInt(),
                            game.fpsMax.toInt(),
                        ),
                        style = GaswTheme.type.footnote,
                        color = colors.text3,
                    )
                }
                Text(
                    text = "${game.fpsAvg.toInt()} FPS",
                    style = GaswTheme.type.body,
                    color = colors.accentB,
                )
            }
        }
    }
}

@Composable
private fun DiskActivityCard(disks: List<StorageMetrics>) {
    val colors = GaswTheme.colors
    GaswCard {
        Column {
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Text(stringResource(R.string.disk_activity_title), style = GaswTheme.type.caption, color = colors.text3)
                Spacer(Modifier.weight(1f))
                val peak = disks.mapNotNull { it.busy }.maxOrNull() ?: 0f
                Text("${stringResource(R.string.disk_peak)} ${peak.toInt()}%", style = GaswTheme.type.footnote, color = colors.text3)
            }
            Spacer(Modifier.height(10.dp))
            disks.forEach { d ->
                val busy = (d.busy ?: 0f).coerceIn(0f, 100f)
                val hot = busy >= 90f
                Row(Modifier.fillMaxWidth().padding(vertical = 6.dp), verticalAlignment = Alignment.CenterVertically) {
                    Column(Modifier.weight(1f)) {
                        Text(d.label.ifBlank { d.id }, style = GaswTheme.type.footnote, color = colors.text)
                        Spacer(Modifier.height(4.dp))
                        Text(
                            stringResource(R.string.detail_disk_rw, fmtSpeed(d.readBps), fmtSpeed(d.writeBps)),
                            style = GaswTheme.type.caption, color = colors.text3,
                        )
                        Spacer(Modifier.height(4.dp))
                        Box(Modifier.fillMaxWidth().height(4.dp).clip(RoundedCornerShape(2.dp)).background(colors.fill)) {
                            Box(Modifier.fillMaxWidth(busy / 100f).height(4.dp).background(if (hot) colors.crit else colors.accentA))
                        }
                    }
                    Spacer(Modifier.width(12.dp))
                    Text(
                        "${busy.toInt()}%",
                        fontSize = 16.sp,
                        fontWeight = FontWeight.SemiBold,
                        color = if (hot) colors.crit else colors.text,
                    )
                }
            }
        }
    }
}

@Composable
private fun StorageSpaceCard(disks: List<StorageMetrics>) {
    val colors = GaswTheme.colors
    GaswCard {
        Column {
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Text(stringResource(R.string.disk_space_title), style = GaswTheme.type.caption, color = colors.text3)
                Spacer(Modifier.weight(1f))
                val used = disks.sumOf { it.used ?: 0L }
                val total = disks.sumOf { it.total ?: 0L }
                Text("${Units.formatBytes(used)} / ${Units.formatBytes(total)}", style = GaswTheme.type.footnote, color = colors.text3)
            }
            Spacer(Modifier.height(10.dp))
            disks.forEach { d ->
                val pct = Units.ratio(d.used, d.total) ?: 0f
                Row(Modifier.fillMaxWidth().padding(vertical = 6.dp), verticalAlignment = Alignment.CenterVertically) {
                    Column(Modifier.weight(1f)) {
                        Text(
                            buildString {
                                append(d.label.ifBlank { d.id })
                                d.temp?.let { append(" · ${it.toInt()} °C") }
                            },
                            style = GaswTheme.type.footnote, color = colors.text,
                        )
                        Spacer(Modifier.height(4.dp))
                        Box(Modifier.fillMaxWidth().height(4.dp).clip(RoundedCornerShape(2.dp)).background(colors.fill)) {
                            Box(Modifier.fillMaxWidth(pct).height(4.dp).background(colors.storage))
                        }
                    }
                    Spacer(Modifier.width(12.dp))
                    Text(
                        "${stringResource(R.string.disk_free)} ${Units.formatBytes((d.total ?: 0L) - (d.used ?: 0L))}",
                        style = GaswTheme.type.caption, color = colors.text3,
                    )
                }
            }
        }
    }
}

private fun fmtSpeed(v: Long?): String =
    if (v == null || v <= 0L) "0 B/s" else Units.formatBytes(v) + "/s"

@Composable
private fun DeviceHotplugCard(events: List<DeviceEvent>) {
    val colors = GaswTheme.colors
    GaswCard {
        CardHeader(stringResource(R.string.device_hotplug), GaswIcons.Devices, colors.warn)
        Spacer(Modifier.height(10.dp))
        events.take(4).forEachIndexed { index, e ->
            if (index > 0) {
                Spacer(Modifier.height(8.dp))
                HorizontalDivider(color = colors.stroke.copy(alpha = 0.5f))
                Spacer(Modifier.height(8.dp))
            }
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Text(
                    if (e.action == "added") stringResource(R.string.device_added) else stringResource(R.string.device_removed),
                    style = GaswTheme.type.caption,
                    color = if (e.action == "added") colors.ok else colors.warn,
                )
                Spacer(Modifier.width(8.dp))
                Text(
                    e.label,
                    style = GaswTheme.type.body,
                    color = colors.text,
                    maxLines = 1,
                    modifier = Modifier.weight(1f),
                )
                Text(
                    when (e.kind) {
                        "network" -> stringResource(R.string.device_kind_network)
                        "usb" -> "USB"
                        else -> stringResource(R.string.device_kind_storage)
                    },
                    style = GaswTheme.type.caption,
                    color = colors.text3,
                )
            }
        }
    }
}

@Composable
internal fun MediaCard(media: top.liuzifeng.gasw.data.MediaMetrics, onCommand: (String) -> Unit) {
    val colors = GaswTheme.colors
    GaswCard {
        Column {
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Text(stringResource(R.string.detail_now_playing), style = GaswTheme.type.caption, color = colors.text3)
                Spacer(Modifier.weight(1f))
                Text(
                    when (media.status) {
                        "Playing" -> stringResource(R.string.status_playing)
                        "Paused" -> stringResource(R.string.status_paused)
                        else -> media.status
                    },
                    style = GaswTheme.type.caption,
                    color = if (media.status == "Playing") colors.ok else colors.text3,
                )
            }
            Spacer(Modifier.height(8.dp))
            Text(media.title, fontSize = 18.sp, fontWeight = FontWeight.SemiBold, color = colors.text, maxLines = 1)
            Spacer(Modifier.height(4.dp))
            Text(
                listOf(media.artist, media.app.substringBeforeLast(".").ifBlank { media.app })
                    .filter { it.isNotBlank() }.joinToString(" · "),
                style = GaswTheme.type.footnote, color = colors.text3, maxLines = 1,
            )
            Spacer(Modifier.height(10.dp))
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
                MediaButton("⏮") { onCommand("prev") }
                MediaButton(if (media.status == "Playing") "⏸" else "▶") { onCommand("playpause") }
                MediaButton("⏭") { onCommand("next") }
            }
        }
    }
}

@Composable
private fun MediaButton(label: String, onClick: () -> Unit) {
    val colors = GaswTheme.colors
    Box(
        modifier = Modifier
            .size(40.dp)
            .clip(RoundedCornerShape(20.dp))
            .background(colors.fill)
            .clickable { onClick() },
        contentAlignment = Alignment.Center,
    ) {
        Text(label, fontSize = 16.sp, color = colors.text)
    }
}

@Composable
private fun FanSliderCard(live: Live, onFan: (Int) -> Unit, onCurve: (Boolean) -> Unit, onAuto: () -> Unit, onCurvePoints: (List<Int>) -> Unit) {
    val colors = GaswTheme.colors
    var pct by remember { mutableStateOf(50f) }
    GaswCard {
        Column {
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Text(stringResource(R.string.detail_fan_speed), style = GaswTheme.type.caption, color = colors.text3)
                Spacer(Modifier.weight(1f))
                Text(
                    buildString {
                        live.gpuFanRpm?.let { append("${it.toInt()} RPM") }
                        live.gpuTemp?.let { if (isNotEmpty()) append(" · "); append("${it.toInt()} °C") }
                    },
                    style = GaswTheme.type.caption, color = colors.text3,
                )
            }
            Spacer(Modifier.height(8.dp))
            Row(verticalAlignment = Alignment.CenterVertically) {
                Slider(
                    value = pct,
                    onValueChange = { pct = it },
                    valueRange = 30f..100f,
                    steps = 13,
                    modifier = Modifier.weight(1f),
                )
                Text("${pct.toInt()}%", style = GaswTheme.type.footnote, color = colors.text)
            }
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                FanBtn(stringResource(R.string.detail_fan_apply_pct, pct.toInt())) { onFan(pct.toInt()) }
                FanBtn(stringResource(R.string.detail_fan_curve)) { onCurve(true) }
                FanBtn(stringResource(R.string.detail_fan_auto)) { onAuto() }
            }
            Spacer(Modifier.height(10.dp))
            CurveEditorRow(onSave = onCurvePoints)
        }
    }
}

@Composable
private fun RowScope.FanBtn(label: String, onClick: () -> Unit) {
    val colors = GaswTheme.colors
    Box(
        modifier = Modifier
            .weight(1f)
            .clip(RoundedCornerShape(10.dp))
            .background(colors.fill)
            .clickable { onClick() }
            .padding(vertical = 10.dp),
        contentAlignment = Alignment.Center,
    ) {
        Text(label, style = GaswTheme.type.footnote, color = colors.text)
    }
}

@Composable
private fun CurveEditorRow(onSave: (List<Int>) -> Unit) {
    val colors = GaswTheme.colors
    val temps = listOf(35, 45, 55, 65)
    val pcts = remember { mutableStateListOf(40, 55, 75, 100) }
    Column {
        Text(stringResource(R.string.detail_fan_curve_title), style = GaswTheme.type.caption, color = colors.text3)
        Text(
            stringResource(R.string.detail_fan_curve_hint),
            style = GaswTheme.type.caption, color = colors.text3,
        )
        Spacer(Modifier.height(6.dp))
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            temps.forEachIndexed { i, t ->
                Column(Modifier.weight(1f), horizontalAlignment = Alignment.CenterHorizontally) {
                    Text("${t}°C", style = GaswTheme.type.caption, color = colors.text3)
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        TextButton(onClick = { if (pcts[i] > 30) pcts[i] -= 5 }) { Text("−") }
                        Text("${pcts[i]}%", style = GaswTheme.type.footnote, color = colors.text)
                        TextButton(onClick = { if (pcts[i] < 100) pcts[i] += 5 }) { Text("+") }
                    }
                }
            }
        }
        Row { FanBtn(stringResource(R.string.detail_fan_curve_save)) { onSave(pcts.toList()) } }
    }
}
