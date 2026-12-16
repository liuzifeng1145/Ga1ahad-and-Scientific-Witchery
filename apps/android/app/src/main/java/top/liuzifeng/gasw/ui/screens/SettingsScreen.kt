package top.liuzifeng.gasw.ui.screens

import androidx.compose.foundation.clickable
import androidx.compose.foundation.background
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.TextButton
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
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.rememberCoroutineScope
import kotlinx.coroutines.launch
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import top.liuzifeng.gasw.AppViewModel
import top.liuzifeng.gasw.R
import top.liuzifeng.gasw.data.Account
import top.liuzifeng.gasw.data.TempUnit
import top.liuzifeng.gasw.data.ThemeMode
import top.liuzifeng.gasw.data.Threshold
import top.liuzifeng.gasw.data.UiMode
import top.liuzifeng.gasw.data.Units
import top.liuzifeng.gasw.ui.components.BarAction
import top.liuzifeng.gasw.ui.components.ChevronTrailing
import top.liuzifeng.gasw.ui.components.GaswCard
import top.liuzifeng.gasw.ui.components.GaswIcons
import top.liuzifeng.gasw.ui.components.GaswSheet
import top.liuzifeng.gasw.ui.components.GaswTextField
import top.liuzifeng.gasw.ui.components.GaswTopBar
import top.liuzifeng.gasw.ui.components.IconTile
import top.liuzifeng.gasw.ui.components.InsetGroup
import top.liuzifeng.gasw.ui.components.InsetIconRow
import top.liuzifeng.gasw.ui.components.InsetTextRow
import top.liuzifeng.gasw.ui.components.KeyValueRow
import top.liuzifeng.gasw.ui.components.LargeTitle
import top.liuzifeng.gasw.ui.components.PrimaryButton
import top.liuzifeng.gasw.ui.components.SecondaryButton
import top.liuzifeng.gasw.ui.components.Segmented
import top.liuzifeng.gasw.ui.components.rememberCollapse
import top.liuzifeng.gasw.ui.theme.GaswSpace
import top.liuzifeng.gasw.ui.theme.GaswTheme
import top.liuzifeng.gasw.ui.winui3.WinUiPageHeader
import top.liuzifeng.gasw.ui.winui3.WinUiRadioRow
import top.liuzifeng.gasw.ui.winui3.WinUiToggleSwitch

@Composable
fun SettingsPane(vm: AppViewModel) {
    val theme by vm.theme.collectAsStateWithLifecycle()
    val uiMode by vm.uiMode.collectAsStateWithLifecycle()
    val unit by vm.tempUnit.collectAsStateWithLifecycle()
    val relay by vm.relayUrl.collectAsStateWithLifecycle()
    val account by vm.account.collectAsStateWithLifecycle()
    val signedIn by vm.signedIn.collectAsStateWithLifecycle()
    val cards by vm.deviceCards.collectAsStateWithLifecycle()
    val snapshot by vm.snapshot.collectAsStateWithLifecycle()
    val listState = rememberLazyListState()
    val collapse by rememberCollapse(listState, header = 56.dp)
    var editingRelay by remember { mutableStateOf(false) }
    val winui = GaswTheme.uiMode == UiMode.WINUI3

    Column(Modifier.fillMaxSize()) {
        if (!winui) {
            GaswTopBar(
                title = stringResource(R.string.settings_title),
                collapsed = collapse,
                actions = {
                    BarAction(GaswIcons.Add, stringResource(R.string.cd_add_device)) { vm.openAddDevice() }
                },
            )
        }
        LazyColumn(
            state = listState,
            modifier = Modifier.fillMaxSize(),
            contentPadding = PaddingValues(start = GaswSpace.gutter, end = GaswSpace.gutter, bottom = 28.dp),
            verticalArrangement = Arrangement.spacedBy(if (winui) 14.dp else 22.dp),
        ) {
            item(key = "title") {
                if (winui) {
                    WinUiPageHeader(
                        title = stringResource(R.string.settings_title),
                        subtitle = stringResource(R.string.app_name),
                    )
                } else {
                    LargeTitle(stringResource(R.string.settings_title))
                }
            }
            item(key = "account") {
                AccountSection(
                    account = account,
                    signedIn = signedIn,
                    onSignOut = vm::signOut,
                    onSignIn = vm::openAddDevice,
                )
            }
            item(key = "connection") {
                InsetGroup(header = stringResource(R.string.settings_connection)) {
                    InsetTextRow(
                        title = stringResource(R.string.settings_relay),
                        subtitle = relay,
                        value = stringResource(R.string.action_edit),
                        leading = { IconTile(GaswIcons.Cloud, GaswTheme.colors.accentB) },
                        onClick = { editingRelay = true },
                    )
                    InsetTextRow(
                        title = stringResource(R.string.settings_devices),
                        subtitle = stringResource(R.string.settings_devices_count, cards.size),
                        leading = { IconTile(GaswIcons.Devices, GaswTheme.colors.accentA) },
                        trailing = { ChevronTrailing() },
                        showSeparator = false,
                        onClick = vm::openAddDevice,
                    )
                }
            }
            item(key = "appearance") {
                AppearanceSection(
                    theme = theme,
                    uiMode = uiMode,
                    onTheme = vm::setTheme,
                    onUiMode = vm::setUiMode,
                )
            }
            item(key = "background") { BackgroundSection(vm) }
            item(key = "unit") {
                UnitSection(unit = unit, onUnit = vm::setTempUnit)
            }
            item(key = "alerts") {
                AlertsSection(thresholds = snapshot?.thresholds.orEmpty(), unit = unit)
            }
            item(key = "language") { LanguageSection() }
            item(key = "about") { AboutSection() }
        }
    }

    if (editingRelay) {
        var draft by remember(relay) { mutableStateOf(relay) }
        GaswSheet(
            title = stringResource(R.string.settings_relay),
            subtitle = stringResource(R.string.settings_relay_hint),
            onDismiss = { editingRelay = false },
        ) {
            GaswTextField(
                value = draft,
                onValueChange = { draft = it },
                placeholder = "https://relay.liuzifeng.top",
                keyboardType = androidx.compose.ui.text.input.KeyboardType.Uri,
            )
            Spacer(Modifier.height(16.dp))
            PrimaryButton(
                text = stringResource(R.string.action_save),
                onClick = {
                    vm.setRelayUrl(draft)
                    editingRelay = false
                },
            )
        }
    }
}

@Composable
private fun AccountSection(
    account: Account?,
    signedIn: Boolean,
    onSignOut: () -> Unit,
    onSignIn: () -> Unit,
) {
    val colors = GaswTheme.colors
    GaswCard {
        Row(verticalAlignment = Alignment.CenterVertically) {
            IconTile(GaswIcons.Person, colors.accentA, size = 36.dp)
            Spacer(Modifier.width(12.dp))
            Column(Modifier.weight(1f)) {
                Text(
                    text = account?.name?.takeIf { it.isNotBlank() }
                        ?: stringResource(R.string.settings_signed_out),
                    style = GaswTheme.type.headline,
                    color = colors.text,
                )
                Text(
                    text = account?.email?.takeIf { it.isNotBlank() }
                        ?: stringResource(R.string.settings_account),
                    style = GaswTheme.type.footnote,
                    color = colors.text3,
                )
            }
        }
        Spacer(Modifier.height(14.dp))
        if (signedIn) {
            SecondaryButton(
                text = stringResource(R.string.action_sign_out),
                onClick = onSignOut,
                icon = GaswIcons.Logout,
            )
        } else {
            SecondaryButton(
                text = stringResource(R.string.action_sign_in),
                onClick = onSignIn,
                icon = GaswIcons.Cloud,
            )
        }
    }
}

@Composable
private fun AppearanceSection(
    theme: ThemeMode,
    uiMode: UiMode,
    onTheme: (ThemeMode) -> Unit,
    onUiMode: (UiMode) -> Unit,
) {
    val colors = GaswTheme.colors
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    val themeOptions = listOf(
        stringResource(R.string.theme_gasw),
        stringResource(R.string.theme_oled),
        stringResource(R.string.theme_light),
        stringResource(R.string.theme_system),
    )
    val selectedTheme = when (theme) {
        ThemeMode.GASW, ThemeMode.DARK -> 0
        ThemeMode.OLED -> 1
        ThemeMode.LIGHT -> 2
        ThemeMode.SYSTEM -> 3
    }
    fun themeAt(index: Int): ThemeMode = when (index) {
        0 -> ThemeMode.GASW
        1 -> ThemeMode.OLED
        2 -> ThemeMode.LIGHT
        else -> ThemeMode.SYSTEM
    }
    GaswCard {
        Row(verticalAlignment = Alignment.CenterVertically) {
            IconTile(GaswIcons.Apps, colors.accentA)
            Spacer(Modifier.width(12.dp))
            Text(stringResource(R.string.settings_appearance), style = GaswTheme.type.headline, color = colors.text)
        }
        Spacer(Modifier.height(if (winui) 12.dp else 14.dp))
        if (winui) {
            // Fluent controls: ToggleSwitch for the UI shell, radio rows for colour theme.
            Text(
                stringResource(R.string.settings_ui_mode),
                style = GaswTheme.type.subhead.copy(fontWeight = FontWeight.SemiBold),
                color = colors.text,
            )
            Spacer(Modifier.height(8.dp))
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Text(
                    stringResource(R.string.ui_mode_standard),
                    style = GaswTheme.type.body,
                    color = if (uiMode == UiMode.STANDARD) colors.accentA else colors.text2,
                    fontWeight = if (uiMode == UiMode.STANDARD) FontWeight.SemiBold else FontWeight.Normal,
                )
                Spacer(Modifier.weight(1f))
                WinUiToggleSwitch(
                    checked = uiMode == UiMode.WINUI3,
                    onCheckedChange = { onUiMode(if (it) UiMode.WINUI3 else UiMode.STANDARD) },
                )
                Spacer(Modifier.weight(1f))
                Text(
                    stringResource(R.string.ui_mode_winui),
                    style = GaswTheme.type.body,
                    color = if (uiMode == UiMode.WINUI3) colors.accentA else colors.text2,
                    fontWeight = if (uiMode == UiMode.WINUI3) FontWeight.SemiBold else FontWeight.Normal,
                )
            }
            Spacer(Modifier.height(4.dp))
            Text(stringResource(R.string.ui_mode_hint), style = GaswTheme.type.caption, color = colors.text3)
            Spacer(Modifier.height(12.dp))
            Text(stringResource(R.string.settings_color_theme), style = GaswTheme.type.caption, color = colors.text3)
            Spacer(Modifier.height(2.dp))
            themeOptions.forEachIndexed { index, label ->
                WinUiRadioRow(
                    selected = selectedTheme == index,
                    title = label,
                    onClick = { onTheme(themeAt(index)) },
                )
            }
        } else {
            Text(stringResource(R.string.settings_ui_mode), style = GaswTheme.type.caption, color = colors.text3)
            Spacer(Modifier.height(6.dp))
            Segmented(
                options = listOf(
                    stringResource(R.string.ui_mode_standard),
                    stringResource(R.string.ui_mode_winui),
                ),
                selected = if (uiMode == UiMode.WINUI3) 1 else 0,
                onSelect = { index -> onUiMode(if (index == 1) UiMode.WINUI3 else UiMode.STANDARD) },
            )
            Spacer(Modifier.height(4.dp))
            Text(stringResource(R.string.ui_mode_hint), style = GaswTheme.type.caption, color = colors.text3)
            Spacer(Modifier.height(14.dp))
            Text(stringResource(R.string.settings_color_theme), style = GaswTheme.type.caption, color = colors.text3)
            Spacer(Modifier.height(6.dp))
            Segmented(
                options = themeOptions,
                selected = selectedTheme,
                onSelect = { index -> onTheme(themeAt(index)) },
            )
        }
    }
}

@Composable
private fun UnitSection(unit: TempUnit, onUnit: (TempUnit) -> Unit) {
    val colors = GaswTheme.colors
    val options = listOf(stringResource(R.string.unit_celsius), stringResource(R.string.unit_fahrenheit))
    GaswCard {
        Row(verticalAlignment = Alignment.CenterVertically) {
            IconTile(GaswIcons.Thermostat, colors.temp)
            Spacer(Modifier.width(12.dp))
            Text(stringResource(R.string.settings_temperature), style = GaswTheme.type.headline, color = colors.text)
        }
        Spacer(Modifier.height(14.dp))
        Segmented(
            options = options,
            selected = if (unit == TempUnit.C) 0 else 1,
            onSelect = { index -> onUnit(if (index == 0) TempUnit.C else TempUnit.F) },
        )
    }
}

@Composable
private fun AlertsSection(thresholds: List<Threshold>, unit: TempUnit) {
    val colors = GaswTheme.colors
    InsetGroup(
        header = stringResource(R.string.settings_alerts),
        footer = if (thresholds.isEmpty()) stringResource(R.string.settings_alerts_empty) else null,
    ) {
        if (thresholds.isEmpty()) {
            InsetTextRow(
                title = stringResource(R.string.settings_alerts_empty),
                leading = { IconTile(GaswIcons.Warn, colors.warn) },
                showSeparator = false,
            )
        } else {
            thresholds.forEachIndexed { index, threshold ->
                InsetTextRow(
                    title = thresholdLabel(threshold.key),
                    subtitle = stringResource(
                        R.string.settings_alert_row,
                        "${Units.formatTemp(threshold.warn.toFloat(), unit)}",
                        "${Units.formatTemp(threshold.crit.toFloat(), unit)}",
                    ),
                    leading = { IconTile(GaswIcons.Warn, colors.warn) },
                    showSeparator = index < thresholds.lastIndex,
                )
            }
        }
    }
}

@Composable
private fun thresholdLabel(key: String): String = when (key) {
    "cpu.temp" -> stringResource(R.string.threshold_cpu_temp)
    "gpu.temp" -> stringResource(R.string.threshold_gpu_temp)
    else -> key
}

@Composable
private fun LanguageSection() {
    val colors = GaswTheme.colors
    val currentContext = androidx.compose.ui.platform.LocalContext.current
    val current = currentContext.getSharedPreferences("gasw", android.content.Context.MODE_PRIVATE)
        .getString("lang", "zh-CN") ?: "zh-CN"
    val options = listOf(
        "zh-CN" to stringResource(R.string.lang_name_zh_cn),
        "zh-TW" to stringResource(R.string.lang_name_zh_tw),
        "zh-HK" to stringResource(R.string.lang_name_zh_hk),
        "en" to stringResource(R.string.lang_name_en),
        "ja" to stringResource(R.string.lang_name_ja),
    )
    GaswCard {
        Text(stringResource(R.string.settings_language), style = GaswTheme.type.caption, color = colors.text3)
        Spacer(Modifier.height(10.dp))
        options.forEachIndexed { index, (tag, label) ->
            val selected = current.replace("_", "-").contains(tag, ignoreCase = true)
            Row(
                Modifier
                    .fillMaxWidth()
                    .clickable {
                        val ctx = currentContext
                        ctx.getSharedPreferences("gasw", android.content.Context.MODE_PRIVATE)
                            .edit().putString("lang", tag).apply()
                        (ctx as? android.app.Activity)?.recreate()
                    }
                    .padding(vertical = 10.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Text(label, style = GaswTheme.type.body, color = if (selected) colors.accentA else colors.text)
                Spacer(Modifier.weight(1f))
                if (selected) {
                    Text("✓", style = GaswTheme.type.body, color = colors.accentA)
                }
            }
            if (index < options.lastIndex) {
                Box(Modifier.fillMaxWidth().height(1.dp).background(colors.stroke))
            }
        }
    }
}

@Composable
private fun AboutSection() {
    val colors = GaswTheme.colors
    InsetGroup(header = stringResource(R.string.settings_about)) {
        KeyValueRowContent(stringResource(R.string.about_version), top.liuzifeng.gasw.BuildConfig.VERSION_NAME)
        KeyValueRowContent(stringResource(R.string.about_protocol), stringResource(R.string.about_protocol_value))
        KeyValueRowContent(stringResource(R.string.about_alpha_label), stringResource(R.string.about_alpha_value))
    }
    Spacer(Modifier.height(16.dp))
    InsetGroup(header = stringResource(R.string.privacy_title)) {
        Column(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 12.dp)) {
            Text(
                text = stringResource(R.string.privacy_body),
                style = GaswTheme.type.footnote,
                color = GaswTheme.colors.text2,
            )
        }
    }
    Spacer(Modifier.height(16.dp))
    Column(
        Modifier.fillMaxWidth(),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        Text(
            text = stringResource(R.string.about_credit),
            style = GaswTheme.type.footnote,
            color = colors.text2,
            textAlign = TextAlign.Center,
        )
        Spacer(Modifier.height(3.dp))
        Text(
            text = stringResource(R.string.about_tagline),
            style = GaswTheme.type.caption,
            color = colors.text3,
            textAlign = TextAlign.Center,
        )
    }
}

@Composable
private fun KeyValueRowContent(label: String, value: String) {
    Column(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 12.dp)) {
        KeyValueRow(label = label, value = value)
    }
}

@Composable
private fun ChangelogRow() {
    val colors = GaswTheme.colors
    var show by remember { mutableStateOf(false) }
    Row(
        Modifier.fillMaxWidth().clickable { show = true }.padding(horizontal = 16.dp, vertical = 12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(stringResource(R.string.settings_changelog), style = GaswTheme.type.body, color = colors.text)
        Spacer(Modifier.weight(1f))
        Text("›", style = GaswTheme.type.body, color = colors.text3)
    }
    if (show) {
        AlertDialog(
            onDismissRequest = { show = false },
            confirmButton = {
                TextButton(onClick = { show = false }) { Text(stringResource(R.string.action_ok)) }
            },
            title = { Text(stringResource(R.string.settings_changelog)) },
            text = {
                Column {
                    Text("1.1.0", fontWeight = FontWeight.SemiBold)
                    Spacer(Modifier.height(6.dp))
                    Text(stringResource(R.string.changelog_110_disk))
                    Text(stringResource(R.string.changelog_110_storage))
                    Text(stringResource(R.string.changelog_110_now_playing))
                    Text(stringResource(R.string.changelog_110_media))
                    Text(stringResource(R.string.changelog_110_font))
                    Spacer(Modifier.height(12.dp))
                    Text("1.0.0", fontWeight = FontWeight.SemiBold)
                    Spacer(Modifier.height(6.dp))
                    Text(stringResource(R.string.changelog_100_connect))
                    Text(stringResource(R.string.changelog_100_theme))
                }
            },
        )
    }
}

@Composable
private fun UpdateCheckRow() {
    val colors = GaswTheme.colors
    val scope = rememberCoroutineScope()
    val context = androidx.compose.ui.platform.LocalContext.current
    var busy by remember { mutableStateOf(false) }
    var result by remember { mutableStateOf<String?>(null) }
    var downloadUrl by remember { mutableStateOf<String?>(null) }
    Row(
        Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(stringResource(R.string.settings_check_update), style = GaswTheme.type.body, color = colors.text)
            Text(
                result ?: stringResource(R.string.settings_update_idle),
                style = GaswTheme.type.caption,
                color = if (downloadUrl != null) colors.ok else colors.text3,
            )
        }
        if (busy) {
            Text(stringResource(R.string.settings_update_checking), style = GaswTheme.type.caption, color = colors.text3)
        } else {
            TextButton(onClick = {
                busy = true
                result = null
                downloadUrl = null
                scope.launch {
                    val checked = try {
                        UpdateChecker.check(context)
                    } catch (e: Exception) {
                        UpdateChecker.Result(
                            context.getString(
                                R.string.settings_update_failed,
                                e.message ?: context.getString(R.string.error_network_error),
                            ),
                            null,
                        )
                    }
                    result = checked.message
                    downloadUrl = checked.downloadUrl
                    busy = false
                }
            }) { Text(stringResource(R.string.settings_update_check)) }
        }
        if (!downloadUrl.isNullOrBlank()) {
            TextButton(onClick = {
                runCatching {
                    context.startActivity(
                        android.content.Intent(
                            android.content.Intent.ACTION_VIEW,
                            android.net.Uri.parse(downloadUrl),
                        )
                    )
                }
            }) { Text(stringResource(R.string.action_download)) }
        }
    }
}

/** Gitee Release 更新源；当前版本与最新 Release 的 tag 比较。 */
object UpdateChecker {
    data class Result(val message: String, val downloadUrl: String?)

    private const val API =
        "https://gitee.com/api/v5/repos/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases?per_page=20"

    suspend fun check(context: android.content.Context): Result = kotlinx.coroutines.withContext(kotlinx.coroutines.Dispatchers.IO) {
        val current = top.liuzifeng.gasw.BuildConfig.VERSION_NAME
        val conn = (java.net.URL(API).openConnection() as java.net.HttpURLConnection).apply {
            connectTimeout = 12_000
            readTimeout = 15_000
            setRequestProperty("User-Agent", "GASW-Android/$current")
            setRequestProperty("Accept", "application/json")
        }
        try {
            val code = conn.responseCode
            if (code !in 200..299) return@withContext Result(context.getString(R.string.settings_update_http_error, code), null)
            val text = conn.inputStream.bufferedReader().use { it.readText() }
            val releases = org.json.JSONArray(text)
            for (i in 0 until releases.length()) {
                val rel = releases.optJSONObject(i) ?: continue
                val assets = rel.optJSONArray("assets") ?: continue
                for (j in 0 until assets.length()) {
                    val asset = assets.optJSONObject(j) ?: continue
                    val name = asset.optString("name")
                    if (!name.startsWith("GASW-android-") || !name.endsWith(".apk")) continue
                    val latest = rel.optString("tag_name").trim().removePrefix("v").removePrefix("V")
                    val url = asset.optString("browser_download_url")
                    if (latest.isBlank() || url.isBlank()) continue
                    return@withContext if (isNewer(latest, current)) {
                        Result(context.getString(R.string.settings_update_found, latest), url)
                    } else {
                        Result(context.getString(R.string.settings_update_latest, current), null)
                    }
                }
            }
            Result(context.getString(R.string.settings_update_no_apk, current), null)
        } finally {
            conn.disconnect()
        }
    }

    private fun isNewer(latest: String, current: String): Boolean {
        val a = Regex("\\d+").findAll(latest).map { it.value.toInt() }.toList()
        val b = Regex("\\d+").findAll(current).map { it.value.toInt() }.toList()
        for (i in 0 until maxOf(a.size, b.size)) {
            val av = a.getOrElse(i) { 0 }
            val bv = b.getOrElse(i) { 0 }
            if (av != bv) return av > bv
        }
        val aDev = latest.contains("dev", ignoreCase = true)
        val bDev = current.contains("dev", ignoreCase = true)
        if (aDev != bDev) return !aDev
        return latest.compareTo(current, ignoreCase = true) > 0
    }
}

@Composable
private fun BackgroundSection(vm: top.liuzifeng.gasw.AppViewModel) {
    val ctx = androidx.compose.ui.platform.LocalContext.current
    val version by vm.backgroundVersion.collectAsStateWithLifecycle()
    val hasBg = androidx.compose.runtime.remember(version) { vm.backgroundPath != null }
    val colors = GaswTheme.colors

    val picker = androidx.activity.compose.rememberLauncherForActivityResult(
        androidx.activity.result.contract.ActivityResultContracts.GetContent()
    ) { uri ->
        if (uri != null) {
            try {
                val dir = java.io.File(ctx.filesDir, "background")
                if (!dir.exists()) dir.mkdirs()
                val out = java.io.File(dir, "bg.img")
                ctx.contentResolver.openInputStream(uri)?.use { input ->
                    out.outputStream().use { output -> input.copyTo(output) }
                }
                vm.updateBackground(out.absolutePath)
            } catch (_: Throwable) { }
        }
    }

    InsetGroup(header = stringResource(R.string.settings_appearance)) {
        InsetTextRow(
            title = stringResource(R.string.settings_background),
            subtitle = if (hasBg) stringResource(R.string.settings_background_set) else stringResource(R.string.settings_background_unset),
            value = if (hasBg) stringResource(R.string.action_change) else stringResource(R.string.action_choose),
            leading = { IconTile(GaswIcons.Layers, colors.accentA) },
            showSeparator = hasBg,
            onClick = { picker.launch("image/*") },
        )
        if (hasBg) {
            InsetTextRow(
                title = stringResource(R.string.settings_background_clear),
                subtitle = stringResource(R.string.settings_background_clear_desc),
                leading = { IconTile(GaswIcons.Delete, colors.crit) },
                showSeparator = false,
                onClick = { vm.updateBackground(null) },
            )
        }
    }
}
