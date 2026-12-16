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
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import top.liuzifeng.gasw.AppViewModel
import top.liuzifeng.gasw.BandNotify
import top.liuzifeng.gasw.data.UiMode
import top.liuzifeng.gasw.ui.components.BannersColumn
import top.liuzifeng.gasw.ui.screens.AddDeviceScreen
import top.liuzifeng.gasw.ui.screens.CapabilityScreen
import top.liuzifeng.gasw.ui.screens.DeviceDetailScreen
import top.liuzifeng.gasw.ui.screens.RootScreen
import top.liuzifeng.gasw.ui.theme.GaswTheme
import top.liuzifeng.gasw.ui.winui3.WinUi3RootScreen

@Composable
fun GaswApp(vm: AppViewModel) {
    val screen by vm.screen.collectAsStateWithLifecycle()
    val conn by vm.conn.collectAsStateWithLifecycle()
    val alerts by vm.alerts.collectAsStateWithLifecycle()
    val uiMode by vm.uiMode.collectAsStateWithLifecycle()
    val winui = uiMode == UiMode.WINUI3
    // 手环：把新告警推成系统通知（小米运动健康会同步到手表）
    val ctx = androidx.compose.ui.platform.LocalContext.current
    androidx.compose.runtime.LaunchedEffect(alerts.size) {
        alerts.lastOrNull()?.let { a -> BandNotify.notifyAlert(ctx, a) }
    }
    val colors = GaswTheme.colors

    BackHandler(enabled = screen !is Screen.Root) { vm.back() }

    // WinUI 3 mode paints a Mica-like gradient backdrop behind translucent 8px cards;
    // the standard mode keeps its flat brand background.
    val backdrop: Brush = if (winui) {
        when {
            colors.bg == Color(0xFF000000) -> SolidColor(Color.Black)
            colors.dark -> Brush.linearGradient(
                listOf(Color(0xFF14171B), Color(0xFF1B2832), Color(0xFF15181C)),
            )
            else -> Brush.linearGradient(
                listOf(Color(0xFFF5F6F8), Color(0xFFE6EDF5), Color(0xFFF7F7F7)),
            )
        }
    } else {
        SolidColor(colors.bg)
    }

    val bgVer by vm.backgroundVersion.collectAsStateWithLifecycle()
    val bgBitmap = androidx.compose.runtime.remember(bgVer) {
        val p = vm.backgroundPath
        if (p.isNullOrBlank()) null
        else try { android.graphics.BitmapFactory.decodeFile(p) } catch (_: Throwable) { null }
    }
    Box(Modifier.fillMaxSize().background(backdrop)) {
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
                    .background(colors.bg.copy(alpha = if (winui) 0.78f else 0.82f))
            )
        }
        when (val current = screen) {
            is Screen.Root -> if (winui) WinUi3RootScreen(vm) else RootScreen(vm)
            is Screen.AddDevice -> AddDeviceScreen(vm)
            is Screen.Detail -> DeviceDetailScreen(vm, current.serverId)
            is Screen.Capabilities -> CapabilityScreen(vm)
        }

        Column(
            Modifier
                .align(Alignment.TopCenter)
                .fillMaxWidth()
                .statusBarsPadding()
                .padding(top = if (winui) 58.dp else 50.dp),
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
