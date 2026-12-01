package cn.excalibur.monitor.ui.screens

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
import cn.excalibur.monitor.AppViewModel
import cn.excalibur.monitor.R
import cn.excalibur.monitor.data.ServerKind
import cn.excalibur.monitor.ui.ConnUi
import cn.excalibur.monitor.ui.DeviceCard
import cn.excalibur.monitor.ui.RootTab
import cn.excalibur.monitor.ui.components.BarAction
import cn.excalibur.monitor.ui.components.BottomTabBar
import cn.excalibur.monitor.ui.components.CircleIconButton
import cn.excalibur.monitor.ui.components.DestructiveButton
import cn.excalibur.monitor.ui.components.ExcCard
import cn.excalibur.monitor.ui.components.ExcIcons
import cn.excalibur.monitor.ui.components.ExcSheet
import cn.excalibur.monitor.ui.components.ExcTopBar
import cn.excalibur.monitor.ui.components.EmptyState
import cn.excalibur.monitor.ui.components.IconTile
import cn.excalibur.monitor.ui.components.LargeTitle
import cn.excalibur.monitor.ui.components.MiniRing
import cn.excalibur.monitor.ui.components.SecondaryButton
import cn.excalibur.monitor.ui.components.StatusPill
import cn.excalibur.monitor.ui.components.connectionColor
import cn.excalibur.monitor.ui.components.connectionLabel
import cn.excalibur.monitor.ui.components.relativeTime
import cn.excalibur.monitor.ui.components.rememberCollapse
import cn.excalibur.monitor.ui.theme.ExcSpace
import cn.excalibur.monitor.ui.theme.ExcTheme
import kotlin.math.roundToInt

@Composable
fun RootScreen(vm: AppViewModel) {
    val tab by vm.rootTab.collectAsStateWithLifecycle()
    Column(Modifier.fillMaxSize()) {
        Box(Modifier.weight(1f)) {
            when (tab) {
                RootTab.DEVICES -> DevicesPane(vm)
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
    var pendingRemove by remember { mutableStateOf<cn.excalibur.monitor.data.ServerConfig?>(null) }

    Column(Modifier.fillMaxSize()) {
        ExcTopBar(
            title = stringResource(R.string.app_name),
            collapsed = collapse,
            actions = {
                BarAction(ExcIcons.Add, stringResource(R.string.cd_add_device)) { vm.openAddDevice() }
                BarAction(ExcIcons.Refresh, stringResource(R.string.cd_refresh)) { vm.refresh() }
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
                contentPadding = PaddingValues(start = ExcSpace.gutter, end = ExcSpace.gutter, bottom = 28.dp),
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
                            icon = ExcIcons.Devices,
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
                                color = if (online > 0) ExcTheme.colors.ok else ExcTheme.colors.text3,
                            )
                            if (conn is ConnUi.Reconnecting || conn is ConnUi.Connecting) {
                                StatusPill(
                                    text = stringResource(R.string.status_reconnecting),
                                    color = ExcTheme.colors.warn,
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
        ExcSheet(
            title = stringResource(R.string.devices_remove_title),
            onDismiss = { pendingRemove = null },
        ) {
            Text(
                text = stringResource(R.string.devices_remove_body, server.name),
                style = ExcTheme.type.footnote,
                color = ExcTheme.colors.text2,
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
    val colors = ExcTheme.colors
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

    ExcCard(onClick = onOpen, onLongClick = onRemove) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            IconTile(
                icon = if (isCloud) ExcIcons.Cloud else ExcIcons.Computer,
                tint = if (isCloud) colors.accentB else colors.accentA,
            )
            Spacer(Modifier.width(12.dp))
            Column(Modifier.weight(1f)) {
                Text(
                    text = card.server.name.ifBlank { card.server.host },
                    style = ExcTheme.type.headline,
                    color = colors.text,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
                Spacer(Modifier.height(2.dp))
                Text(
                    text = "$kindLabel · $seen",
                    style = ExcTheme.type.footnote,
                    color = colors.text3,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
            }
            Spacer(Modifier.width(8.dp))
            StatusPill(text = statusText, color = statusColor)
            Box {
                CircleIconButton(
                    icon = ExcIcons.More,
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
                        leadingIcon = { Icon(ExcIcons.Delete, null, tint = colors.crit) },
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
    }
}

@Composable
private fun MiniStat(
    label: String,
    ratio: Float?,
    color: androidx.compose.ui.graphics.Color,
    modifier: Modifier = Modifier,
) {
    val colors = ExcTheme.colors
    Row(modifier, verticalAlignment = Alignment.CenterVertically) {
        MiniRing(progress = ratio, color = color, size = 30.dp, stroke = 4.dp)
        Spacer(Modifier.width(7.dp))
        Column {
            Text(
                text = label,
                style = ExcTheme.type.caption.copy(fontSize = 10.sp),
                color = colors.text3,
                maxLines = 1,
            )
            Text(
                text = ratio?.let { "${(it.coerceIn(0f, 1f) * 100f).roundToInt()}%" } ?: "—",
                style = ExcTheme.type.footnote.copy(fontWeight = FontWeight.SemiBold),
                color = if (ratio == null) colors.text3 else colors.text,
                maxLines = 1,
            )
        }
    }
}
