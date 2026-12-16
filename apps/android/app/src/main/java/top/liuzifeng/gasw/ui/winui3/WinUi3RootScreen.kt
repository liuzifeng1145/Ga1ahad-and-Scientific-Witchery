package top.liuzifeng.gasw.ui.winui3

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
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
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import top.liuzifeng.gasw.AppViewModel
import top.liuzifeng.gasw.R
import top.liuzifeng.gasw.data.ServerConfig
import top.liuzifeng.gasw.data.ServerKind
import top.liuzifeng.gasw.ui.ConnUi
import top.liuzifeng.gasw.ui.DeviceCard
import top.liuzifeng.gasw.ui.RootTab
import top.liuzifeng.gasw.ui.components.DestructiveButton
import top.liuzifeng.gasw.ui.components.EmptyState
import top.liuzifeng.gasw.ui.components.GaswCard
import top.liuzifeng.gasw.ui.components.GaswIcons
import top.liuzifeng.gasw.ui.components.GaswSheet
import top.liuzifeng.gasw.ui.components.IconTile
import top.liuzifeng.gasw.ui.components.SecondaryButton
import top.liuzifeng.gasw.ui.components.StatusPill
import top.liuzifeng.gasw.ui.components.ThinBar
import top.liuzifeng.gasw.ui.components.connectionColor
import top.liuzifeng.gasw.ui.components.connectionLabel
import top.liuzifeng.gasw.ui.components.relativeTime
import top.liuzifeng.gasw.ui.screens.CapabilityScreen
import top.liuzifeng.gasw.ui.screens.SettingsPane
import top.liuzifeng.gasw.ui.theme.GaswTheme
import kotlin.math.roundToInt

/**
 * WinUI 3 shell: a left NavigationView rail + top command bar replaces the standard
 * bottom tab bar. Devices / Capabilities / Settings reuse the same ViewModel state and
 * feature content, rendered through the WinUI 3 theme, typography and Fluent controls.
 */
@Composable
fun WinUi3RootScreen(vm: AppViewModel) {
    val tab by vm.rootTab.collectAsStateWithLifecycle()
    val railItems = listOf(
        WinUiNavItem(GaswIcons.Devices, stringResource(R.string.tab_devices)),
        WinUiNavItem(GaswIcons.Layers, stringResource(R.string.section_capabilities)),
        WinUiNavItem(GaswIcons.Settings, stringResource(R.string.tab_settings)),
    )
    Row(Modifier.fillMaxSize()) {
        WinUiNavRail(
            items = railItems,
            selectedIndex = tab.ordinal,
            onSelect = { vm.setRootTab(RootTab.values()[it]) },
            modifier = Modifier.fillMaxHeight().statusBarsPadding().navigationBarsPadding(),
            leading = { WinUiBrandMark() },
        )
        Column(Modifier.weight(1f).fillMaxHeight()) {
            WinUiCommandBar(
                title = when (tab) {
                    RootTab.DEVICES -> stringResource(R.string.tab_devices)
                    RootTab.CAPABILITIES -> stringResource(R.string.section_capabilities)
                    RootTab.SETTINGS -> stringResource(R.string.settings_title)
                },
                modifier = Modifier.statusBarsPadding(),
                actions = {
                    when (tab) {
                        RootTab.DEVICES -> {
                            WinUiIconButton(GaswIcons.Add, stringResource(R.string.cd_add_device)) { vm.openAddDevice() }
                            WinUiIconButton(GaswIcons.Refresh, stringResource(R.string.cd_refresh)) { vm.refresh() }
                        }
                        RootTab.CAPABILITIES -> {
                            WinUiIconButton(GaswIcons.Refresh, stringResource(R.string.cd_refresh)) { vm.loadCapabilities() }
                        }
                        RootTab.SETTINGS -> {
                            WinUiIconButton(GaswIcons.Add, stringResource(R.string.cd_add_device)) { vm.openAddDevice() }
                        }
                    }
                },
            )
            Box(Modifier.weight(1f).fillMaxWidth().navigationBarsPadding()) {
                when (tab) {
                    RootTab.DEVICES -> WinUiDevicesPage(vm)
                    RootTab.CAPABILITIES -> CapabilityScreen(vm, embedded = true)
                    RootTab.SETTINGS -> SettingsPane(vm)
                }
            }
        }
    }
}

@Composable
private fun WinUiDevicesPage(vm: AppViewModel) {
    val cards by vm.deviceCards.collectAsStateWithLifecycle()
    val conn by vm.conn.collectAsStateWithLifecycle()
    val colors = GaswTheme.colors
    val listState = rememberLazyListState()
    var pendingRemove by remember { mutableStateOf<ServerConfig?>(null) }

    LazyColumn(
        state = listState,
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(start = 16.dp, end = 16.dp, bottom = 28.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp),
    ) {
        item(key = "header") {
            WinUiPageHeader(
                title = stringResource(R.string.app_name),
                subtitle = stringResource(R.string.devices_subtitle),
            )
        }
        if (cards.isEmpty()) {
            item(key = "empty") {
                GaswCard(padding = 0.dp) {
                    EmptyState(
                        icon = GaswIcons.Devices,
                        title = stringResource(R.string.devices_empty_title),
                        body = stringResource(R.string.devices_empty_body),
                        actionLabel = stringResource(R.string.action_add),
                        onAction = vm::openAddDevice,
                    )
                }
            }
        } else {
            val online = cards.count { it.online }
            item(key = "summary") {
                Row(
                    Modifier.fillMaxWidth().padding(bottom = 2.dp),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(8.dp),
                ) {
                    StatusPill(
                        text = stringResource(R.string.devices_count_online, online, cards.size),
                        color = if (online > 0) colors.ok else colors.text3,
                    )
                    if (conn is ConnUi.Reconnecting || conn is ConnUi.Connecting) {
                        StatusPill(
                            text = stringResource(R.string.status_reconnecting),
                            color = colors.warn,
                        )
                    }
                }
            }
            items(cards, key = { it.server.id }) { card ->
                WinUiDeviceCard(
                    card = card,
                    conn = conn,
                    onOpen = { vm.openDevice(card.server) },
                    onRemove = { pendingRemove = card.server },
                )
            }
        }
    }

    pendingRemove?.let { server ->
        GaswSheet(
            title = stringResource(R.string.devices_remove_title),
            onDismiss = { pendingRemove = null },
        ) {
            Text(
                text = stringResource(R.string.devices_remove_body, server.name),
                style = GaswTheme.type.footnote,
                color = GaswTheme.colors.text2,
            )
            Spacer(Modifier.height(18.dp))
            DestructiveButton(
                text = stringResource(R.string.action_remove),
                onClick = {
                    vm.removeServer(server)
                    pendingRemove = null
                },
            )
            Spacer(Modifier.height(10.dp))
            SecondaryButton(text = stringResource(R.string.action_cancel), onClick = { pendingRemove = null })
        }
    }
}

/** WinUI 3 device card: 8px Fluent card with progress-bar metrics instead of rings. */
@Composable
private fun WinUiDeviceCard(
    card: DeviceCard,
    conn: ConnUi,
    onOpen: () -> Unit,
    onRemove: () -> Unit,
) {
    val colors = GaswTheme.colors
    var menu by remember { mutableStateOf(false) }
    val isCloud = card.server.kind == ServerKind.CLOUD
    val statusText = if (card.active) connectionLabel(conn) else stringResource(R.string.status_offline)
    val statusColor = if (card.active) connectionColor(conn) else colors.text3
    val kindLabel = if (isCloud) stringResource(R.string.kind_cloud) else stringResource(R.string.kind_lan)
    val seen = if (card.lastSeen > 0) {
        stringResource(R.string.devices_last_seen, relativeTime(card.lastSeen))
    } else {
        stringResource(R.string.devices_never_seen)
    }

    GaswCard(onClick = onOpen, onLongClick = onRemove, padding = 14.dp) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            IconTile(
                icon = if (isCloud) GaswIcons.Cloud else GaswIcons.Computer,
                tint = if (isCloud) colors.accentB else colors.accentA,
                size = 34.dp,
            )
            Spacer(Modifier.width(10.dp))
            Column(Modifier.weight(1f)) {
                Text(
                    text = card.server.name.ifBlank { card.server.host },
                    style = GaswTheme.type.headline,
                    color = colors.text,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
                Spacer(Modifier.height(2.dp))
                Text(
                    text = "$kindLabel · $seen",
                    style = GaswTheme.type.caption,
                    color = colors.text3,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
            }
            Spacer(Modifier.width(8.dp))
            StatusPill(text = statusText, color = statusColor)
            Box {
                WinUiIconButton(
                    icon = GaswIcons.More,
                    contentDescription = stringResource(R.string.cd_more),
                    onClick = { menu = true },
                    tint = colors.text3,
                    size = 30.dp,
                )
                DropdownMenu(
                    expanded = menu,
                    onDismissRequest = { menu = false },
                    containerColor = colors.card2,
                ) {
                    DropdownMenuItem(
                        text = { Text(stringResource(R.string.action_remove), color = colors.crit) },
                        leadingIcon = { Icon(GaswIcons.Delete, null, tint = colors.crit) },
                        onClick = {
                            menu = false
                            onRemove()
                        },
                    )
                }
            }
        }
        Spacer(Modifier.height(12.dp))
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
            WinUiMetric(
                label = "CPU",
                ratio = card.cpu?.div(100f),
                color = colors.cpu,
                modifier = Modifier.weight(1f),
            )
            WinUiMetric(
                label = "GPU",
                ratio = if (card.gpuPresent) card.gpu?.div(100f) else null,
                color = colors.gpu,
                modifier = Modifier.weight(1f),
            )
            WinUiMetric(
                label = stringResource(R.string.ring_memory),
                ratio = card.mem,
                color = colors.mem,
                modifier = Modifier.weight(1f),
            )
        }
        Spacer(Modifier.height(10.dp))
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            WinUiParam(stringResource(R.string.threshold_cpu_temp), card.cpuTemp?.let { "${it.toInt()}°C" }, Modifier.weight(1f))
            WinUiParam(stringResource(R.string.root_cpu_clock), card.cpuClock?.let { "${it.toInt()} MHz" }, Modifier.weight(1f))
        }
        Row(Modifier.fillMaxWidth().padding(top = 4.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            WinUiParam(stringResource(R.string.threshold_gpu_temp), card.gpuTemp?.let { "${it.toInt()}°C" }, Modifier.weight(1f))
            WinUiParam(stringResource(R.string.root_gpu_clock), card.gpuClock?.let { "${it.toInt()} MHz" }, Modifier.weight(1f))
        }
        Row(Modifier.fillMaxWidth().padding(top = 4.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            WinUiParam(stringResource(R.string.root_gpu_fan), card.gpuFanRpm?.let { "${it.toInt()} RPM" }, Modifier.weight(1f))
            WinUiParam(
                stringResource(R.string.vram),
                if (card.gpuMemUsed != null && card.gpuMemTotal != null) "${card.gpuMemUsed / 1073741824} / ${card.gpuMemTotal / 1073741824} GB" else null,
                Modifier.weight(1f),
            )
        }
        Row(Modifier.fillMaxWidth().padding(top = 4.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            WinUiParam(stringResource(R.string.root_disk_temp), card.storageTemp?.let { "${it.toInt()}°C" }, Modifier.weight(1f))
            WinUiParam(stringResource(R.string.device_kind_network), card.downBps?.let { "${it / 1024} KB/s" }, Modifier.weight(1f))
        }
        Row(Modifier.fillMaxWidth().padding(top = 4.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            WinUiParam(stringResource(R.string.label_power), card.watts?.let { "${it.toInt()} W" }, Modifier.weight(1f))
            WinUiParam(stringResource(R.string.ring_memory), card.memUsed?.let { "${it / 1073741824} GB" }, Modifier.weight(1f))
        }
    }
}

@Composable
private fun WinUiMetric(
    label: String,
    ratio: Float?,
    color: Color,
    modifier: Modifier = Modifier,
) {
    val colors = GaswTheme.colors
    Column(modifier) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text(
                text = label,
                style = GaswTheme.type.caption,
                color = colors.text3,
                maxLines = 1,
                modifier = Modifier.weight(1f),
            )
            Text(
                text = ratio?.let { "${(it.coerceIn(0f, 1f) * 100f).roundToInt()}%" } ?: "—",
                style = GaswTheme.type.caption.copy(fontWeight = FontWeight.SemiBold),
                color = if (ratio == null) colors.text3 else colors.text,
                maxLines = 1,
            )
        }
        Spacer(Modifier.height(4.dp))
        ThinBar(fraction = ratio ?: 0f, color = color, height = 4.dp)
    }
}

@Composable
private fun WinUiParam(label: String, value: String?, modifier: Modifier = Modifier) {
    val colors = GaswTheme.colors
    Column(modifier) {
        Text(
            text = label,
            style = GaswTheme.type.caption.copy(fontSize = 10.sp),
            color = colors.text3,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
        )
        Text(
            text = value ?: "—",
            style = GaswTheme.type.footnote.copy(fontWeight = FontWeight.Medium),
            color = colors.text2,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
        )
    }
}
