package top.liuzifeng.gasw.ui.screens

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import top.liuzifeng.gasw.AppViewModel
import top.liuzifeng.gasw.R
import top.liuzifeng.gasw.data.ServerKind
import top.liuzifeng.gasw.ui.ConnUi
import top.liuzifeng.gasw.ui.DeviceCard
import top.liuzifeng.gasw.ui.RootTab
import top.liuzifeng.gasw.ui.components.BarAction
import top.liuzifeng.gasw.ui.components.BottomTabBar
import top.liuzifeng.gasw.ui.components.CircleIconButton
import top.liuzifeng.gasw.ui.components.DestructiveButton
import top.liuzifeng.gasw.ui.components.GaswCard
import top.liuzifeng.gasw.ui.components.GaswIcons
import top.liuzifeng.gasw.ui.components.GaswSheet
import top.liuzifeng.gasw.ui.components.GaswTopBar
import top.liuzifeng.gasw.ui.components.EmptyState
import top.liuzifeng.gasw.ui.components.IconTile
import top.liuzifeng.gasw.ui.components.LargeTitle
import top.liuzifeng.gasw.ui.components.MiniRing
import top.liuzifeng.gasw.ui.components.SecondaryButton
import top.liuzifeng.gasw.ui.components.StatusPill
import top.liuzifeng.gasw.ui.components.connectionColor
import top.liuzifeng.gasw.ui.components.connectionLabel
import top.liuzifeng.gasw.ui.components.relativeTime
import top.liuzifeng.gasw.ui.components.rememberCollapse
import top.liuzifeng.gasw.ui.theme.GaswSpace
import top.liuzifeng.gasw.ui.theme.GaswTheme
import kotlin.math.roundToInt

@Composable
fun RootScreen(vm: AppViewModel) {
    val tab by vm.rootTab.collectAsStateWithLifecycle()
    Column(Modifier.fillMaxSize()) {
        Box(Modifier.weight(1f)) {
            when (tab) {
                RootTab.DEVICES -> DevicesPane(vm)
                RootTab.CAPABILITIES -> CapabilityScreen(vm, embedded = true)
                RootTab.SETTINGS -> SettingsPane(vm)
            }
        }
        BottomTabBar(selected = tab, onSelect = vm::setRootTab)
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun DevicesPane(vm: AppViewModel) {
    val cards by vm.deviceCards.collectAsStateWithLifecycle()
    val conn by vm.conn.collectAsStateWithLifecycle()
    val refreshing by vm.refreshing.collectAsStateWithLifecycle()
    val listState = rememberLazyListState()
    val collapse by rememberCollapse(listState, header = 56.dp)
    var pendingRemove by remember { mutableStateOf<top.liuzifeng.gasw.data.ServerConfig?>(null) }

    Column(Modifier.fillMaxSize()) {
        GaswTopBar(
            title = stringResource(R.string.app_name),
            collapsed = collapse,
            actions = {
                BarAction(GaswIcons.Layers, stringResource(R.string.section_capabilities)) { vm.openCapabilities() }
                BarAction(GaswIcons.Add, stringResource(R.string.cd_add_device)) { vm.openAddDevice() }
                BarAction(GaswIcons.Refresh, stringResource(R.string.cd_refresh)) { vm.refresh() }
            },
        )
        PullToRefreshBox(
            isRefreshing = refreshing,
            onRefresh = { vm.refresh() },
            modifier = Modifier.weight(1f),
        ) {
            LazyColumn(
                state = listState,
                modifier = Modifier.fillMaxSize(),
                contentPadding = PaddingValues(start = GaswSpace.gutter, end = GaswSpace.gutter, bottom = 28.dp),
                verticalArrangement = Arrangement.spacedBy(12.dp),
            ) {
                item(key = "title") {
                    LargeTitle(
                        title = stringResource(R.string.app_name),
                        subtitle = stringResource(R.string.devices_subtitle),
                    )
                }
                if (cards.isEmpty()) {
                    item(key = "empty") {
                        EmptyState(
                            icon = GaswIcons.Devices,
                            title = stringResource(R.string.devices_empty_title),
                            body = stringResource(R.string.devices_empty_body),
                            actionLabel = stringResource(R.string.action_add),
                            onAction = vm::openAddDevice,
                        )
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
                                color = if (online > 0) GaswTheme.colors.ok else GaswTheme.colors.text3,
                            )
                            if (conn is ConnUi.Reconnecting || conn is ConnUi.Connecting) {
                                StatusPill(
                                    text = stringResource(R.string.status_reconnecting),
                                    color = GaswTheme.colors.warn,
                                )
                            }
                        }
                    }
                    items(cards, key = { it.server.id }) { card ->
                        DeviceCardView(
                            card = card,
                            conn = conn,
                            onOpen = { vm.openDevice(card.server) },
                            onRemove = { pendingRemove = card.server },
                        )
                    }
                }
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

@Composable
private fun DeviceCardView(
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

    GaswCard(onClick = onOpen, onLongClick = onRemove) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            IconTile(
                icon = if (isCloud) GaswIcons.Cloud else GaswIcons.Computer,
                tint = if (isCloud) colors.accentB else colors.accentA,
            )
            Spacer(Modifier.width(12.dp))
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
                    style = GaswTheme.type.footnote,
                    color = colors.text3,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
            }
            Spacer(Modifier.width(8.dp))
            StatusPill(text = statusText, color = statusColor)
            Box {
                CircleIconButton(
                    icon = GaswIcons.More,
                    contentDescription = stringResource(R.string.cd_more),
                    onClick = { menu = true },
                    size = 30.dp,
                    tint = colors.text3,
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
        Spacer(Modifier.height(14.dp))
        Row(
            Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.spacedBy(16.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            MiniStat(
                label = "CPU",
                ratio = card.cpu?.div(100f),
                color = colors.cpu,
                modifier = Modifier.weight(1f),
            )
            MiniStat(
                label = "GPU",
                ratio = if (card.gpuPresent) card.gpu?.div(100f) else null,
                color = colors.gpu,
                modifier = Modifier.weight(1f),
            )
            MiniStat(
                label = stringResource(R.string.ring_memory),
                ratio = card.mem,
                color = colors.mem,
                modifier = Modifier.weight(1f),
            )
        }
        Spacer(Modifier.height(10.dp))
        ParamLine(stringResource(R.string.threshold_cpu_temp), card.cpuTemp?.let { "${it.toInt()}°C" }, stringResource(R.string.root_cpu_clock), card.cpuClock?.let { "${it.toInt()} MHz" })
        ParamLine(stringResource(R.string.threshold_gpu_temp), card.gpuTemp?.let { "${it.toInt()}°C" }, stringResource(R.string.root_gpu_clock), card.gpuClock?.let { "${it.toInt()} MHz" })
        ParamLine(stringResource(R.string.root_gpu_fan), card.gpuFanRpm?.let { "${it.toInt()} RPM" }, stringResource(R.string.vram), if (card.gpuMemUsed != null && card.gpuMemTotal != null) "${card.gpuMemUsed / 1073741824} / ${card.gpuMemTotal / 1073741824} GB" else null)
        ParamLine(stringResource(R.string.root_disk_temp), card.storageTemp?.let { "${it.toInt()}°C" }, stringResource(R.string.device_kind_network), card.downBps?.let { "${it / 1024} KB/s" })
        ParamLine(stringResource(R.string.label_power), card.watts?.let { "${it.toInt()} W" }, stringResource(R.string.ring_memory), card.memUsed?.let { "${it / 1073741824} GB" })
    }
}

@Composable
private fun ParamLine(a: String, av: String?, b: String, bv: String?) {
    val colors = GaswTheme.colors
    Row(Modifier.fillMaxWidth().padding(top = 4.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        Column(Modifier.weight(1f)) { Text(a, fontSize = 10.sp, color = colors.text3); Text(av ?: "—", fontSize = 12.sp, color = colors.text2) }
        Column(Modifier.weight(1f)) { Text(b, fontSize = 10.sp, color = colors.text3); Text(bv ?: "—", fontSize = 12.sp, color = colors.text2) }
    }
}

@Composable
private fun MiniStat(
    label: String,
    ratio: Float?,
    color: androidx.compose.ui.graphics.Color,
    modifier: Modifier = Modifier,
) {
    val colors = GaswTheme.colors
    Row(modifier, verticalAlignment = Alignment.CenterVertically) {
        MiniRing(progress = ratio, color = color, size = 30.dp, stroke = 4.dp)
        Spacer(Modifier.width(7.dp))
        Column {
            Text(
                text = label,
                style = GaswTheme.type.caption.copy(fontSize = 10.sp),
                color = colors.text3,
                maxLines = 1,
            )
            Text(
                text = ratio?.let { "${(it.coerceIn(0f, 1f) * 100f).roundToInt()}%" } ?: "—",
                style = GaswTheme.type.footnote.copy(fontWeight = FontWeight.SemiBold),
                color = if (ratio == null) colors.text3 else colors.text,
                maxLines = 1,
            )
        }
    }
}
