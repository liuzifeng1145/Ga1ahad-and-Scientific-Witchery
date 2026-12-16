package top.liuzifeng.gasw.ui.screens

import android.content.Context
import android.content.Intent
import android.net.Uri
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.background
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.activity.compose.rememberLauncherForActivityResult
import com.journeyapps.barcodescanner.ScanContract
import com.journeyapps.barcodescanner.ScanOptions
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import top.liuzifeng.gasw.AppViewModel
import top.liuzifeng.gasw.R
import top.liuzifeng.gasw.data.AuthProvider
import top.liuzifeng.gasw.data.CloudDevice
import top.liuzifeng.gasw.data.Endpoints
import top.liuzifeng.gasw.data.UiMode
import top.liuzifeng.gasw.ui.CloudUi
import top.liuzifeng.gasw.ui.OnboardUi
import top.liuzifeng.gasw.ui.components.GaswCard
import top.liuzifeng.gasw.ui.components.GaswIcons
import top.liuzifeng.gasw.ui.components.GaswTextField
import top.liuzifeng.gasw.ui.components.GaswTopBar
import top.liuzifeng.gasw.ui.components.FieldLabel
import top.liuzifeng.gasw.ui.components.IconTile
import top.liuzifeng.gasw.ui.components.LargeTitle
import top.liuzifeng.gasw.ui.components.PrimaryButton
import top.liuzifeng.gasw.ui.components.SecondaryButton
import top.liuzifeng.gasw.ui.components.StatusPill
import top.liuzifeng.gasw.ui.components.relativeTime
import top.liuzifeng.gasw.ui.theme.GaswSpace
import top.liuzifeng.gasw.ui.theme.GaswTheme
import top.liuzifeng.gasw.ui.theme.hairline
import top.liuzifeng.gasw.ui.winui3.WinUiCommandBar
import top.liuzifeng.gasw.ui.winui3.WinUiPageHeader

@Composable
fun AddDeviceScreen(vm: AppViewModel) {
    val onboard by vm.onboard.collectAsStateWithLifecycle()
    val cloud by vm.cloud.collectAsStateWithLifecycle()
    val relay by vm.relayUrl.collectAsStateWithLifecycle()
    val providers by vm.providers.collectAsStateWithLifecycle()
    val localAuth by vm.localAuth.collectAsStateWithLifecycle()
    val context = LocalContext.current
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    val listState = rememberLazyListState()

    var host by rememberSaveable { mutableStateOf("") }
    var port by rememberSaveable { mutableStateOf("8899") }
    var pin by rememberSaveable { mutableStateOf("") }
    var relayDraft by rememberSaveable { mutableStateOf(relay) }
    var remoteIdDraft by rememberSaveable { mutableStateOf("") }
    var remotePinDraft by rememberSaveable { mutableStateOf("") }

    // 扫码配对：内容形如 gasw://pair?u=http://192.168.1.5:8900&p=0208
    val scanLauncher = rememberLauncherForActivityResult(ScanContract()) { result ->
        val raw = result.contents
        if (!raw.isNullOrBlank()) {
            try {
                val uri = android.net.Uri.parse(raw)
                val u = uri.getQueryParameter("u")
                val p = uri.getQueryParameter("p")
                if (!u.isNullOrBlank()) {
                    val hp = u.removePrefix("http://").removePrefix("https://").trimEnd('/')
                    host = hp.substringBefore(':')
                    port = hp.substringAfter(':', "8900")
                }
                if (!p.isNullOrBlank()) pin = p.filter(Char::isDigit).take(4)
                val r = uri.getQueryParameter("r")
                val dev = uri.getQueryParameter("d")
                val k = uri.getQueryParameter("k")
                if (!r.isNullOrBlank()) relayDraft = r
                if (!dev.isNullOrBlank()) remoteIdDraft = dev
                if (!k.isNullOrBlank()) remotePinDraft = k
            } catch (e: Exception) { }
        }
    }

    fun startScan() {
        scanLauncher.launch(ScanOptions().apply {
            setDesiredBarcodeFormats(ScanOptions.QR_CODE)
            setPrompt(context.getString(R.string.add_scan_prompt))
            setBeepEnabled(false)
            setOrientationLocked(false)
        })
    }
    var demoName by rememberSaveable { mutableStateOf("") }
    var pairDraft by rememberSaveable { mutableStateOf("") }
    var localName by rememberSaveable { mutableStateOf("") }
    var localPass by rememberSaveable { mutableStateOf("") }

    LaunchedEffect(Unit) { vm.refreshProviders() }
    LaunchedEffect(Unit) {
        vm.openExternal.collect { url -> openUrl(context, url) }
    }

    Column(Modifier.fillMaxSize().imePadding()) {
        if (winui) {
            WinUiCommandBar(
                title = stringResource(R.string.add_title),
                modifier = Modifier.statusBarsPadding(),
                onBack = vm::back,
                backDescription = stringResource(R.string.action_back),
            )
        } else {
            GaswTopBar(
                title = stringResource(R.string.add_title),
                collapsed = 1f,
                onBack = vm::back,
                backDescription = stringResource(R.string.action_back),
            )
        }
        LazyColumn(
            state = listState,
            modifier = Modifier.fillMaxSize().navigationBarsPadding(),
            contentPadding = PaddingValues(start = GaswSpace.gutter, end = GaswSpace.gutter, bottom = 32.dp),
            verticalArrangement = Arrangement.spacedBy(if (winui) 12.dp else 16.dp),
        ) {
            item(key = "title") {
                if (winui) {
                    WinUiPageHeader(title = stringResource(R.string.add_title))
                } else {
                    LargeTitle(stringResource(R.string.add_title))
                }
            }

            item(key = "scan") {
                if (winui) {
                    SecondaryButton(
                        text = stringResource(R.string.add_scan_button),
                        onClick = { startScan() },
                        modifier = Modifier.fillMaxWidth(),
                    )
                } else {
                    OutlinedButton(onClick = { startScan() }, modifier = Modifier.fillMaxWidth()) {
                        Text(stringResource(R.string.add_scan_button))
                    }
                }
            }

            item(key = "lan") {
                GaswCard {
                    CardIntro(
                        icon = GaswIcons.Computer,
                        tint = GaswTheme.colors.accentA,
                        title = stringResource(R.string.add_lan_title),
                        body = stringResource(R.string.add_lan_body),
                    )
                    Spacer(Modifier.height(16.dp))
                    Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        Column(Modifier.weight(1f)) {
                            FieldLabel(stringResource(R.string.field_host))
                            GaswTextField(
                                value = host,
                                onValueChange = { host = it },
                                placeholder = "192.168.1.5",
                                keyboardType = KeyboardType.Uri,
                            )
                        }
                        Column(Modifier.width(104.dp)) {
                            FieldLabel(stringResource(R.string.field_port))
                            GaswTextField(
                                value = port,
                                onValueChange = { port = it.filter(Char::isDigit).take(5) },
                                placeholder = "8899",
                                keyboardType = KeyboardType.Number,
                            )
                        }
                    }
                    Spacer(Modifier.height(12.dp))
    FieldLabel(stringResource(R.string.field_pin))
                    GaswTextField(
                        value = pin,
                        onValueChange = { pin = it.filter(Char::isDigit).take(4) },
                        placeholder = "0000",
                        keyboardType = KeyboardType.Number,
                    )
                    val error = (onboard as? OnboardUi.Failed)?.reason
                    if (error != null) {
                        Spacer(Modifier.height(10.dp))
                        Text(
                            text = errorText(error),
                            style = GaswTheme.type.footnote,
                            color = GaswTheme.colors.crit,
                        )
                    }
                    Spacer(Modifier.height(16.dp))
                    PrimaryButton(
                        text = if (onboard is OnboardUi.Connecting) {
                            stringResource(R.string.action_connecting)
                        } else {
                            stringResource(R.string.action_connect)
                        },
                        onClick = { vm.connectLan(host, port, pin) },
                        loading = onboard is OnboardUi.Connecting,
                        enabled = onboard !is OnboardUi.Connecting,
                    )
                }
            }

            item(key = "cloud") {
                GaswCard {
                    CardIntro(
                        icon = GaswIcons.Cloud,
                        tint = GaswTheme.colors.accentB,
                        title = stringResource(R.string.add_cloud_title),
                        body = stringResource(R.string.add_cloud_body_pair),
                    )
                    Spacer(Modifier.height(16.dp))
                    FieldLabel(stringResource(R.string.field_relay))
                    GaswTextField(
                        value = relayDraft,
                        onValueChange = { relayDraft = it },
                        placeholder = "https://relay.liuzifeng.top",
                        keyboardType = KeyboardType.Uri,
                    )
                    if (true) {  // 远程访问固定展示，不依赖中继探测
                        Spacer(Modifier.height(16.dp))
                        FieldLabel(stringResource(R.string.field_pair_code))
                        GaswTextField(
                            value = pairDraft,
                            onValueChange = { pairDraft = it.filter(Char::isDigit).take(6) },
                            placeholder = "000000",
                            keyboardType = KeyboardType.Number,
                        )
                        Spacer(Modifier.height(10.dp))
                        PrimaryButton(
                            text = stringResource(R.string.action_pair_sign_in),
                            onClick = {
                                vm.setRelayUrl(relayDraft)
                                vm.signInWithPairCode(pairDraft)
                            },
                            enabled = pairDraft.length == 6,
                        )
                        Spacer(Modifier.height(6.dp))
                        Text(
                            text = stringResource(R.string.pair_code_hint),
                            style = GaswTheme.type.caption,
                            color = GaswTheme.colors.text3,
                        )
                        Spacer(Modifier.height(14.dp))
                        FieldLabel(stringResource(R.string.add_remote_id_pass_label))
                        GaswTextField(
                            value = remoteIdDraft,
                            onValueChange = { remoteIdDraft = it.filter(Char::isDigit).take(9) },
                            placeholder = stringResource(R.string.add_remote_id_hint),
                            keyboardType = KeyboardType.Number,
                        )
                        Spacer(Modifier.height(8.dp))
                        GaswTextField(
                            value = remotePinDraft,
                            onValueChange = { remotePinDraft = it.take(16) },
                            placeholder = stringResource(R.string.add_remote_pass_hint),
                            keyboardType = KeyboardType.Password,
                        )
                        Spacer(Modifier.height(10.dp))
                        SecondaryButton(
                            text = stringResource(R.string.add_remote_connect),
                            onClick = {
                                vm.setRelayUrl(relayDraft)
                                vm.signInRemote(remoteIdDraft, remotePinDraft)
                            },
                        )
                        Spacer(Modifier.height(14.dp))
                        FieldLabel(stringResource(R.string.field_local_account))
                        GaswTextField(
                            value = localName,
                            onValueChange = { localName = it },
                            placeholder = localAuth.name.ifBlank { context.getString(R.string.add_local_account_hint) },
                        )
                        Spacer(Modifier.height(8.dp))
                        GaswTextField(
                            value = localPass,
                            onValueChange = { localPass = it },
                            placeholder = stringResource(R.string.field_passphrase),
                            keyboardType = KeyboardType.Password,
                        )
                        Spacer(Modifier.height(10.dp))
                        SecondaryButton(
                            text = stringResource(R.string.action_local_login),
                            onClick = {
                                vm.setRelayUrl(relayDraft)
                                vm.signInLocal(localName.ifBlank { localAuth.name }, localPass)
                            },
                        )
                        Spacer(Modifier.height(18.dp))
                        Text(
                            text = stringResource(R.string.cloud_or_third_party),
                            style = GaswTheme.type.caption,
                            color = GaswTheme.colors.text3,
                        )
                    }
                    Spacer(Modifier.height(16.dp))
                    CloudContent(
                        cloud = cloud,
                        providers = providers,
                        onSignIn = {
                            vm.setRelayUrl(relayDraft)
                            vm.startCloudSignIn()
                        },
                        onProviderSignIn = { provider ->
                            vm.setRelayUrl(relayDraft)
                            vm.refreshProviders()
                            vm.signInProvider(provider)
                        },
                        onOpenUrl = { url -> openUrl(context, url) },
                        onCancel = vm::cancelCloud,
                        onChoose = { token, device -> vm.chooseCloudDevice(token, device) },
                        onOpenLink = { uri, code -> openUrl(context, Endpoints.verificationUrl(uri, code)) },
                    )
                }
            }

            item(key = "demo") {
                GaswCard {
                    CardIntro(
                        icon = GaswIcons.Speed,
                        tint = GaswTheme.colors.warn,
                        title = stringResource(R.string.add_demo_title),
                        body = stringResource(R.string.add_demo_body),
                    )
                    Spacer(Modifier.height(14.dp))
                    GaswTextField(
                        value = demoName,
                        onValueChange = { demoName = it },
                        placeholder = stringResource(R.string.field_name),
                    )
                    Spacer(Modifier.height(12.dp))
                    SecondaryButton(
                        text = stringResource(R.string.action_demo),
                        onClick = {
                            vm.setRelayUrl(relayDraft)
                            vm.signInDemo(demoName)
                        },
                        icon = GaswIcons.Apps,
                    )
                }
            }
        }
    }
}

@Composable
private fun CardIntro(
    icon: androidx.compose.ui.graphics.vector.ImageVector,
    tint: androidx.compose.ui.graphics.Color,
    title: String,
    body: String,
) {
    Row {
        IconTile(icon, tint, size = 32.dp)
        Spacer(Modifier.width(12.dp))
        Column(Modifier.weight(1f)) {
            Text(
                text = title,
                style = GaswTheme.type.headline,
                color = GaswTheme.colors.text,
            )
            Spacer(Modifier.height(3.dp))
            Text(
                text = body,
                style = GaswTheme.type.footnote,
                color = GaswTheme.colors.text2,
            )
        }
    }
}

@Composable
private fun CloudContent(
    cloud: CloudUi,
    providers: List<AuthProvider>,
    onSignIn: () -> Unit,
    onProviderSignIn: (String) -> Unit,
    onOpenUrl: (String) -> Unit,
    onCancel: () -> Unit,
    onChoose: (String, CloudDevice) -> Unit,
    onOpenLink: (String, String) -> Unit,
) {
    val colors = GaswTheme.colors
    when (cloud) {
        is CloudUi.Idle -> {
            val ready = providers.filter { it.ready && it.kind != "demo" && it.id != "ms" }
            if (ready.isEmpty()) {
                PrimaryButton(text = stringResource(R.string.action_sign_in), onClick = onSignIn)
            } else {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    ready.forEachIndexed { index, provider ->
                        val label = providerLabel(provider)
                        if (index == 0) {
                            PrimaryButton(text = label, onClick = { onProviderSignIn(provider.id) })
                        } else {
                            SecondaryButton(text = label, onClick = { onProviderSignIn(provider.id) })
                        }
                    }
                }
            }
        }

        is CloudUi.WaitingExternal -> {
            Column {
                Text(
                    text = stringResource(R.string.external_waiting, cloud.label),
                    style = GaswTheme.type.footnote,
                    color = colors.text2,
                )
                Spacer(Modifier.height(12.dp))
                Row(verticalAlignment = Alignment.CenterVertically) {
                    CircularProgressIndicator(
                        modifier = Modifier.size(13.dp),
                        strokeWidth = 1.6.dp,
                        color = colors.warn,
                    )
                    Spacer(Modifier.width(9.dp))
                    Text(stringResource(R.string.cloud_waiting), style = GaswTheme.type.footnote, color = colors.text2)
                }
                Spacer(Modifier.height(12.dp))
                SecondaryButton(text = stringResource(R.string.action_reopen), onClick = { onOpenUrl(cloud.url) })
                Spacer(Modifier.height(10.dp))
                SecondaryButton(text = stringResource(R.string.action_cancel), onClick = onCancel)
            }
        }

        is CloudUi.Requesting -> {
            Row(verticalAlignment = Alignment.CenterVertically) {
                CircularProgressIndicator(
                    modifier = Modifier.size(15.dp),
                    strokeWidth = 1.8.dp,
                    color = colors.accentB,
                )
                Spacer(Modifier.width(10.dp))
                Text(stringResource(R.string.cloud_waiting), style = GaswTheme.type.footnote, color = colors.text2)
            }
        }

        is CloudUi.Waiting -> {
            Column {
                Text(
                    text = stringResource(R.string.cloud_sign_in_title),
                    style = GaswTheme.type.footnote,
                    color = colors.text2,
                )
                Spacer(Modifier.height(10.dp))
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Text(
                        text = cloud.code.userCode,
                        style = GaswTheme.type.heroNumber.copy(
                            fontSize = 40.sp,
                            letterSpacing = 6.sp,
                            fontWeight = FontWeight.SemiBold,
                        ),
                        color = colors.accentB,
                    )
                }
                Spacer(Modifier.height(6.dp))
                Text(
                    text = stringResource(R.string.cloud_code_label),
                    style = GaswTheme.type.caption,
                    color = colors.text3,
                )
                Spacer(Modifier.height(14.dp))
                Row(
                    Modifier
                        .fillMaxWidth()
                        .clip(RoundedCornerShape(12.dp))
                        .background(colors.fill)
                        .clickable { onOpenLink(cloud.code.verificationUri, cloud.code.userCode) }
                        .padding(horizontal = 12.dp, vertical = 10.dp),
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    Text(
                        text = Endpoints.verificationUrl(cloud.code.verificationUri, cloud.code.userCode),
                        style = GaswTheme.type.footnote,
                        color = colors.accentB,
                        textDecoration = TextDecoration.Underline,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis,
                        modifier = Modifier.weight(1f),
                    )
                    Spacer(Modifier.width(8.dp))
                    Text(
                        text = stringResource(R.string.action_open_browser),
                        style = GaswTheme.type.caption,
                        color = colors.text2,
                    )
                }
                Spacer(Modifier.height(14.dp))
                Row(verticalAlignment = Alignment.CenterVertically) {
                    CircularProgressIndicator(
                        modifier = Modifier.size(13.dp),
                        strokeWidth = 1.6.dp,
                        color = colors.warn,
                    )
                    Spacer(Modifier.width(9.dp))
                    Text(stringResource(R.string.cloud_waiting), style = GaswTheme.type.footnote, color = colors.text2)
                }
                Spacer(Modifier.height(12.dp))
                SecondaryButton(text = stringResource(R.string.action_cancel), onClick = onCancel)
            }
        }

        is CloudUi.Devices -> {
            Column {
                val account = cloud.account
                if (account.name.isNotBlank() || account.email.isNotBlank()) {
                    Text(
                        text = stringResource(
                            R.string.cloud_signed_in_as,
                            account.name.ifBlank { account.email },
                        ),
                        style = GaswTheme.type.footnote,
                        color = colors.text2,
                    )
                    Spacer(Modifier.height(12.dp))
                }
                if (cloud.devices.isEmpty()) {
                    Text(
                        text = stringResource(R.string.cloud_no_devices),
                        style = GaswTheme.type.footnote,
                        color = colors.text3,
                    )
                } else {
                    Text(
                        text = stringResource(R.string.cloud_devices_title),
                        style = GaswTheme.type.caption,
                        color = colors.text3,
                    )
                    Spacer(Modifier.height(6.dp))
                    cloud.devices.forEachIndexed { index, device ->
                        CloudDeviceRow(
                            device = device,
                            showSeparator = index < cloud.devices.lastIndex,
                            onClick = { onChoose(cloud.token, device) },
                        )
                    }
                }
            }
        }

        is CloudUi.Error -> {
            Column {
                Text(
                    text = errorText(cloud.reason),
                    style = GaswTheme.type.footnote,
                    color = colors.crit,
                )
                Spacer(Modifier.height(12.dp))
                PrimaryButton(text = stringResource(R.string.action_sign_in), onClick = onSignIn)
            }
        }
    }
}

@Composable
private fun CloudDeviceRow(device: CloudDevice, showSeparator: Boolean, onClick: () -> Unit) {
    val colors = GaswTheme.colors
    Column(Modifier.fillMaxWidth().clickable(onClick = onClick)) {
        Row(
            Modifier.fillMaxWidth().padding(vertical = 10.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Box(
                Modifier.size(7.dp).clip(CircleShape).background(
                    if (device.online) colors.ok else colors.text3,
                ),
            )
            Spacer(Modifier.width(10.dp))
            Column(Modifier.weight(1f)) {
                Text(
                    text = device.name,
                    style = GaswTheme.type.callout,
                    color = colors.text,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
                Text(
                    text = if (device.online) {
                        stringResource(R.string.status_online)
                    } else {
                        stringResource(R.string.devices_last_seen, relativeTime(lastSeenMillis(device.lastSeen)))
                    },
                    style = GaswTheme.type.caption,
                    color = colors.text3,
                )
            }
            StatusPill(
                text = if (device.online) stringResource(R.string.status_online) else stringResource(R.string.status_offline),
                color = if (device.online) colors.ok else colors.text3,
            )
            Spacer(Modifier.width(6.dp))
            androidx.compose.material3.Icon(
                GaswIcons.Chevron,
                contentDescription = null,
                tint = colors.text3,
                modifier = Modifier.size(14.dp),
            )
        }
        if (showSeparator) {
            Box(Modifier.fillMaxWidth().height(hairline()).background(colors.sep))
        }
    }
}

@Composable
private fun providerLabel(provider: AuthProvider): String = when (provider.id) {
    "ms" -> stringResource(R.string.provider_ms)
    "qq" -> stringResource(R.string.provider_qq)
    "wechat" -> stringResource(R.string.provider_wechat)
    else -> provider.label
}

@Composable
private fun errorText(reason: String?): String = top.liuzifeng.gasw.ui.components.connectErrorText(reason)

private fun openUrl(context: Context, url: String) {
    if (url.isBlank()) return
    runCatching {
        context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(url)).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
    }
}

/** Relay `lastSeen` is unix seconds in PROTOCOL.md but some relays send millis. */
internal fun lastSeenMillis(value: Long): Long = if (value in 1..99_999_999_999L) value * 1000 else value
