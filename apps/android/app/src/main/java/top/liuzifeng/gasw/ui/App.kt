package top.liuzifeng.gasw.ui

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import top.liuzifeng.gasw.AppViewModel
import top.liuzifeng.gasw.BandNotify
import top.liuzifeng.gasw.ui.components.BannersColumn
import top.liuzifeng.gasw.ui.screens.AddDeviceScreen
import top.liuzifeng.gasw.ui.screens.CapabilityScreen
import top.liuzifeng.gasw.ui.screens.DeviceDetailScreen
import top.liuzifeng.gasw.ui.screens.RootScreen
import top.liuzifeng.gasw.ui.theme.GaswTheme

@Composable
fun GaswApp(vm: AppViewModel) {
    val screen by vm.screen.collectAsStateWithLifecycle()
    val conn by vm.conn.collectAsStateWithLifecycle()
    val alerts by vm.alerts.collectAsStateWithLifecycle()
    // 手环：把新告警推成系统通知（小米运动健康会同步到手表）
    val ctx = androidx.compose.ui.platform.LocalContext.current
    androidx.compose.runtime.LaunchedEffect(alerts.size) {
        alerts.lastOrNull()?.let { a -> BandNotify.notifyAlert(ctx, a) }
    }
    val colors = GaswTheme.colors

    BackHandler(enabled = screen !is Screen.Root) { vm.back() }

    val bgVer by vm.backgroundVersion.collectAsStateWithLifecycle()
    val bgBitmap = androidx.compose.runtime.remember(bgVer) {
        val p = vm.backgroundPath
        if (p.isNullOrBlank()) null
        else try { android.graphics.BitmapFactory.decodeFile(p) } catch (_: Throwable) { null }
    }
    Box(Modifier.fillMaxSize().background(colors.bg)) {
        if (bgBitmap != null) {
            androidx.compose.foundation.Image(
                bitmap = bgBitmap.asImageBitmap(),
                contentDescription = null,
                modifier = Modifier.fillMaxSize(),
                contentScale = androidx.compose.ui.layout.ContentScale.Crop,
            )
            Box(
                Modifier
                    .fillMaxSize()
                    .background(colors.bg.copy(alpha = 0.82f))
            )
        }
        when (val current = screen) {
            is Screen.Root -> RootScreen(vm)
            is Screen.AddDevice -> AddDeviceScreen(vm)
            is Screen.Detail -> DeviceDetailScreen(vm, current.serverId)
            is Screen.Capabilities -> CapabilityScreen(vm)
        }

        Column(
            Modifier
                .align(Alignment.TopCenter)
                .fillMaxWidth()
                .statusBarsPadding()
                .padding(top = 50.dp),
        ) {
            BannersColumn(
                conn = conn,
                alerts = alerts,
                onRetry = vm::reconnect,
                onDismissAlert = vm::dismissAlert,
            )
        }
    }
}
