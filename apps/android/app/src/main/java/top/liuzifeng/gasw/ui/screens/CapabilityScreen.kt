package top.liuzifeng.gasw.ui.screens

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import top.liuzifeng.gasw.AppViewModel
import top.liuzifeng.gasw.R
import top.liuzifeng.gasw.data.UiMode
import top.liuzifeng.gasw.ui.components.BarAction
import top.liuzifeng.gasw.ui.components.GaswIcons
import top.liuzifeng.gasw.ui.components.GaswTopBar
import top.liuzifeng.gasw.ui.theme.GaswTheme
import top.liuzifeng.gasw.ui.winui3.WinUiCommandBar
import top.liuzifeng.gasw.ui.winui3.WinUiIconButton
import top.liuzifeng.gasw.ui.winui3.WinUiPageHeader

/**
 * The phone capability surface. 0.5 puts it on the bottom tab bar between
 * Devices and Settings, while keeping the old full-screen entry available.
 */
@Composable
fun CapabilityScreen(vm: AppViewModel, embedded: Boolean = false) {
    val live by vm.live.collectAsStateWithLifecycle()
    val info by vm.capabilities.collectAsStateWithLifecycle()
    val error by vm.capabilityError.collectAsStateWithLifecycle()
    val listState = rememberLazyListState()
    val winui = GaswTheme.uiMode == UiMode.WINUI3

    LaunchedEffect(Unit) { vm.loadCapabilities() }

    Column(Modifier.fillMaxSize()) {
        if (winui) {
            if (!embedded) {
                WinUiCommandBar(
                    title = stringResource(R.string.section_capabilities),
                    modifier = Modifier.statusBarsPadding(),
                    onBack = vm::back,
                    backDescription = stringResource(R.string.action_back),
                    actions = {
                        WinUiIconButton(GaswIcons.Refresh, stringResource(R.string.cd_refresh)) { vm.loadCapabilities() }
                    },
                )
            } else {
                WinUiPageHeader(
                    title = stringResource(R.string.section_capabilities),
                    modifier = Modifier.padding(horizontal = 16.dp),
                )
            }
        } else {
            GaswTopBar(
                title = stringResource(R.string.section_capabilities),
                collapsed = 0f,
                onBack = if (embedded) null else vm::back,
                backDescription = if (embedded) null else stringResource(R.string.action_back),
                actions = {
                    BarAction(GaswIcons.Refresh, stringResource(R.string.cd_refresh)) { vm.loadCapabilities() }
                },
            )
        }
        LazyColumn(
            state = listState,
            modifier = Modifier.weight(1f).then(if (embedded) Modifier else Modifier.navigationBarsPadding()),
            contentPadding = PaddingValues(bottom = 36.dp),
        ) {
            capabilitiesItems(
                info = info,
                error = error,
                media = live.media,
                onMedia = { op -> vm.mediaCommand(op) },
                onRefresh = vm::loadCapabilities,
                onInvoke = { id, params -> vm.invokeCapability(id, params) },
            )
        }
    }
}
