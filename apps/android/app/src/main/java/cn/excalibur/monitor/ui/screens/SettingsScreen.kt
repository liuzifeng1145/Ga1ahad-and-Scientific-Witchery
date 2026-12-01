package cn.excalibur.monitor.ui.screens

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
import cn.excalibur.monitor.AppViewModel
import cn.excalibur.monitor.R
import cn.excalibur.monitor.data.Account
import cn.excalibur.monitor.data.TempUnit
import cn.excalibur.monitor.data.ThemeMode
import cn.excalibur.monitor.data.Threshold
import cn.excalibur.monitor.data.Units
import cn.excalibur.monitor.ui.components.BarAction
import cn.excalibur.monitor.ui.components.ChevronTrailing
import cn.excalibur.monitor.ui.components.ExcCard
import cn.excalibur.monitor.ui.components.ExcIcons
import cn.excalibur.monitor.ui.components.ExcSheet
import cn.excalibur.monitor.ui.components.ExcTextField
import cn.excalibur.monitor.ui.components.ExcTopBar
import cn.excalibur.monitor.ui.components.IconTile
import cn.excalibur.monitor.ui.components.InsetGroup
import cn.excalibur.monitor.ui.components.InsetIconRow
import cn.excalibur.monitor.ui.components.InsetTextRow
import cn.excalibur.monitor.ui.components.KeyValueRow
import cn.excalibur.monitor.ui.components.LargeTitle
import cn.excalibur.monitor.ui.components.PrimaryButton
import cn.excalibur.monitor.ui.components.SecondaryButton
import cn.excalibur.monitor.ui.components.Segmented
import cn.excalibur.monitor.ui.components.rememberCollapse
import cn.excalibur.monitor.ui.theme.ExcSpace
import cn.excalibur.monitor.ui.theme.ExcTheme

@Composable
fun SettingsPane(vm: AppViewModel) {
    val theme by vm.theme.collectAsStateWithLifecycle()
    val unit by vm.tempUnit.collectAsStateWithLifecycle()
    val relay by vm.relayUrl.collectAsStateWithLifecycle()
    val account by vm.account.collectAsStateWithLifecycle()
    val signedIn by vm.signedIn.collectAsStateWithLifecycle()
    val cards by vm.deviceCards.collectAsStateWithLifecycle()
    val snapshot by vm.snapshot.collectAsStateWithLifecycle()
    val listState = rememberLazyListState()
    val collapse by rememberCollapse(listState, header = 56.dp)
    var editingRelay by remember { mutableStateOf(false) }

    Column(Modifier.fillMaxSize()) {
        ExcTopBar(
            title = stringResource(R.string.settings_title),
            collapsed = collapse,
            actions = {
                BarAction(ExcIcons.Add, stringResource(R.string.cd_add_device)) { vm.openAddDevice() }
            },
        )
        LazyColumn(
            state = listState,
            modifier = Modifier.fillMaxSize(),
            contentPadding = PaddingValues(start = ExcSpace.gutter, end = ExcSpace.gutter, bottom = 28.dp),
            verticalArrangement = Arrangement.spacedBy(22.dp),
        ) {
            item(key = "title") { LargeTitle(stringResource(R.string.settings_title)) }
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
                        leading = { IconTile(ExcIcons.Cloud, ExcTheme.colors.accentB) },
                        onClick = { editingRelay = true },
                    )
                    InsetTextRow(
                        title = stringResource(R.string.settings_devices),
                        subtitle = stringResource(R.string.settings_devices_count, cards.size),
                        leading = { IconTile(ExcIcons.Devices, ExcTheme.colors.accentA) },
                        trailing = { ChevronTrailing() },
                        showSeparator = false,
                        onClick = vm::openAddDevice,
                    )
                }
            }
            item(key = "appearance") {
                AppearanceSection(theme = theme, onTheme = vm::setTheme)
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
        ExcSheet(
            title = stringResource(R.string.settings_relay),
            subtitle = stringResource(R.string.settings_relay_hint),
            onDismiss = { editingRelay = false },
        ) {
            ExcTextField(
                value = draft,
                onValueChange = { draft = it },
                placeholder = "https://relay.example.com",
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
    val colors = ExcTheme.colors
    ExcCard {
        Row(verticalAlignment = Alignment.CenterVertically) {
            IconTile(ExcIcons.Person, colors.accentA, size = 36.dp)
            Spacer(Modifier.width(12.dp))
            Column(Modifier.weight(1f)) {
                Text(
                    text = account?.name?.takeIf { it.isNotBlank() }
                        ?: stringResource(R.string.settings_signed_out),
                    style = ExcTheme.type.headline,
                    color = colors.text,
                )
                Text(
                    text = account?.email?.takeIf { it.isNotBlank() }
                        ?: stringResource(R.string.settings_account),
                    style = ExcTheme.type.footnote,
                    color = colors.text3,
                )
            }
        }
        Spacer(Modifier.height(14.dp))
        if (signedIn) {
            SecondaryButton(
                text = stringResource(R.string.action_sign_out),
                onClick = onSignOut,
                icon = ExcIcons.Logout,
            )
        } else {
            SecondaryButton(
                text = stringResource(R.string.action_sign_in),
                onClick = onSignIn,
                icon = ExcIcons.Cloud,
            )
        }
    }
}

@Composable
private fun AppearanceSection(theme: ThemeMode, onTheme: (ThemeMode) -> Unit) {
    val colors = ExcTheme.colors
    val options = listOf(
        stringResource(R.string.theme_system),
        stringResource(R.string.theme_dark),
        stringResource(R.string.theme_light),
    )
    val selected = when (theme) {
        ThemeMode.SYSTEM -> 0
        ThemeMode.DARK -> 1
        ThemeMode.LIGHT -> 2
    }
    ExcCard {
        Row(verticalAlignment = Alignment.CenterVertically) {
            IconTile(ExcIcons.Apps, colors.accentA)
            Spacer(Modifier.width(12.dp))
            Text(stringResource(R.string.settings_appearance), style = ExcTheme.type.headline, color = colors.text)
        }
        Spacer(Modifier.height(14.dp))
        Segmented(
            options = options,
            selected = selected,
            onSelect = { index ->
                onTheme(
                    when (index) {
                        0 -> ThemeMode.SYSTEM
                        1 -> ThemeMode.DARK
                        else -> ThemeMode.LIGHT
                    },
                )
            },
        )
    }
}

@Composable
private fun UnitSection(unit: TempUnit, onUnit: (TempUnit) -> Unit) {
    val colors = ExcTheme.colors
    val options = listOf(stringResource(R.string.unit_celsius), stringResource(R.string.unit_fahrenheit))
    ExcCard {
        Row(verticalAlignment = Alignment.CenterVertically) {
            IconTile(ExcIcons.Thermostat, colors.temp)
            Spacer(Modifier.width(12.dp))
            Text(stringResource(R.string.settings_temperature), style = ExcTheme.type.headline, color = colors.text)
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
    val colors = ExcTheme.colors
    InsetGroup(
        header = stringResource(R.string.settings_alerts),
        footer = if (thresholds.isEmpty()) stringResource(R.string.settings_alerts_empty) else null,
    ) {
        if (thresholds.isEmpty()) {
            InsetTextRow(
                title = stringResource(R.string.settings_alerts_empty),
                leading = { IconTile(ExcIcons.Warn, colors.warn) },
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
                    leading = { IconTile(ExcIcons.Warn, colors.warn) },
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
    val colors = ExcTheme.colors
    val currentContext = androidx.compose.ui.platform.LocalContext.current
    val current = currentContext.getSharedPreferences("excalibur", android.content.Context.MODE_PRIVATE)
        .getString("lang", "zh-CN") ?: "zh-CN"
    val options = listOf(
        "zh-CN" to "简体中文",
        "zh-TW" to "繁體中文（台灣）",
        "zh-HK" to "繁體中文（香港）",
        "en" to "English",
        "ja" to "日本語",
    )
    ExcCard {
        Text("语言 / Language", style = ExcTheme.type.caption, color = colors.text3)
        Spacer(Modifier.height(10.dp))
        options.forEachIndexed { index, (tag, label) ->
            val selected = current.replace("_", "-").contains(tag, ignoreCase = true)
            Row(
                Modifier
                    .fillMaxWidth()
                    .clickable {
                        val ctx = currentContext
                        ctx.getSharedPreferences("excalibur", android.content.Context.MODE_PRIVATE)
                            .edit().putString("lang", tag).apply()
                        (ctx as? android.app.Activity)?.recreate()
                    }
                    .padding(vertical = 10.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Text(label, style = ExcTheme.type.body, color = if (selected) colors.accentA else colors.text)
                Spacer(Modifier.weight(1f))
                if (selected) {
                    Text("✓", style = ExcTheme.type.body, color = colors.accentA)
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
    val colors = ExcTheme.colors
    InsetGroup(header = stringResource(R.string.settings_about)) {
        KeyValueRowContent(stringResource(R.string.about_version), "1.2")
        KeyValueRowContent(stringResource(R.string.about_protocol), stringResource(R.string.about_protocol_value))
        KeyValueRowContent(stringResource(R.string.about_alpha_label), stringResource(R.string.about_alpha_value))
    }
    Spacer(Modifier.height(16.dp))
    InsetGroup(header = stringResource(R.string.privacy_title)) {
        Column(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 12.dp)) {
            Text(
                text = stringResource(R.string.privacy_body),
                style = ExcTheme.type.footnote,
                color = ExcTheme.colors.text2,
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
            style = ExcTheme.type.footnote,
            color = colors.text2,
            textAlign = TextAlign.Center,
        )
        Spacer(Modifier.height(3.dp))
        Text(
            text = stringResource(R.string.about_tagline),
            style = ExcTheme.type.caption,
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
    val colors = ExcTheme.colors
    var show by remember { mutableStateOf(false) }
    Row(
        Modifier.fillMaxWidth().clickable { show = true }.padding(horizontal = 16.dp, vertical = 12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text("更新日志", style = ExcTheme.type.body, color = colors.text)
        Spacer(Modifier.weight(1f))
        Text("›", style = ExcTheme.type.body, color = colors.text3)
    }
    if (show) {
        AlertDialog(
            onDismissRequest = { show = false },
            confirmButton = {
                TextButton(onClick = { show = false }) { Text("好") }
            },
            title = { Text("更新日志") },
            text = {
                Column {
                    Text("1.1.0", fontWeight = FontWeight.SemiBold)
                    Spacer(Modifier.height(6.dp))
                    Text("· 磁盘活动时间卡（占用率 / 读写速率）")
                    Text("· 存储空间卡（IEC 单位）")
                    Text("· 正在播放：曲目 / 艺人 / 播放状态")
                    Text("· 媒体控制：上一首 / 播放暂停 / 下一首")
                    Text("· 全局使用鸿蒙黑体")
                    Spacer(Modifier.height(12.dp))
                    Text("1.0.0", fontWeight = FontWeight.SemiBold)
                    Spacer(Modifier.height(6.dp))
                    Text("· 首个正式版：局域网 / 配对码 / 设备 ID 三种连接")
                    Text("· 五语言、深色与浅色主题")
                }
            },
        )
    }
}

@Composable
private fun UpdateCheckRow() {
    val colors = ExcTheme.colors
    val scope = rememberCoroutineScope()
    var busy by remember { mutableStateOf(false) }
    var result by remember { mutableStateOf<String?>(null) }
    Row(
        Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text("检查更新", style = ExcTheme.type.body, color = colors.text)
            Text(
                result ?: "数据源：GitHub Releases",
                style = ExcTheme.type.caption,
                color = if (result?.startsWith("发现") == true) colors.ok else colors.text3,
            )
        }
        if (busy) {
            Text("检查中…", style = ExcTheme.type.caption, color = colors.text3)
        } else {
            TextButton(onClick = {
                busy = true
                result = null
                scope.launch {
                    result = try {
                        UpdateChecker.check()
                    } catch (e: Exception) {
                        "检查失败：${e.message ?: "网络错误"}"
                    } finally {
                        busy = false
                    }
                }
            }) { Text("检查") }
        }
    }
}

/** 从 GitHub Releases 读取最新版本并与当前版本比较。 */
object UpdateChecker {
    private const val GITEE_TAGS = "https://gitee.com/api/v5/repos/liuzifeng114514/Excalibur/tags"
    private const val LANZOU = "https://wwbuh.lanzoul.com/b00q1tkuoh"
    private val client = okhttp3.OkHttpClient()

    suspend fun check(): String = kotlinx.coroutines.withContext(kotlinx.coroutines.Dispatchers.IO) {
        val current = cn.excalibur.monitor.BuildConfig.VERSION_NAME
        val client = okhttp3.OkHttpClient()

        // 1) Gitee tags（公开仓库，无需 token）
        try {
            val req = okhttp3.Request.Builder().url(GITEE_TAGS).build()
            val body = client.newCall(req).execute().use { r -> if (r.isSuccessful) r.body?.string() else null }
            if (body != null) {
                val arr = org.json.JSONArray(body)
                var latest = ""
                for (k in 0 until arr.length()) {
                    val name = arr.optJSONObject(k)?.optString("name").orEmpty().removePrefix("v")
                    if (name.isNotBlank() && (latest.isBlank() || compare(name, latest) > 0)) latest = name
                }
                if (latest.isNotBlank()) {
                    return@withContext if (compare(latest, current) > 0)
                        "发现新版本 $latest（当前 $current）· 下载：$LANZOU"
                    else "已是最新版本 $current"
                }
            }
        } catch (_: Exception) { }

        // 2) 回退 GitHub（若恢复）
        try {
            val req = okhttp3.Request.Builder()
                .url("https://api.github.com/repos/dasabi114514/Excalibur/releases/latest")
                .header("Accept", "application/vnd.github+json")
                .build()
            val body = client.newCall(req).execute().use { r -> if (r.isSuccessful) r.body?.string() else null }
            if (body != null) {
                val latest = org.json.JSONObject(body).optString("tag_name").removePrefix("v")
                if (latest.isNotBlank()) {
                    return@withContext if (compare(latest, current) > 0)
                        "发现新版本 $latest（当前 $current）"
                    else "已是最新版本 $current"
                }
            }
        } catch (_: Exception) { }

        "暂时无法检查更新，可到蓝奏云查看最新版：$LANZOU"
    }

    private fun compare(a: String, b: String): Int {
        val pa = a.split('.', '-'); val pb = b.split('.', '-')
        for (i in 0 until maxOf(pa.size, pb.size)) {
            val na = pa.getOrNull(i)?.takeWhile { it.isDigit() }?.toIntOrNull() ?: 0
            val nb = pb.getOrNull(i)?.takeWhile { it.isDigit() }?.toIntOrNull() ?: 0
            if (na != nb) return na - nb
        }
        return 0
    }
}

@Composable
private fun BackgroundSection(vm: cn.excalibur.monitor.AppViewModel) {
    val ctx = androidx.compose.ui.platform.LocalContext.current
    val version by vm.backgroundVersion.collectAsStateWithLifecycle()
    val hasBg = androidx.compose.runtime.remember(version) { vm.backgroundPath != null }
    val colors = ExcTheme.colors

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

    InsetGroup(header = "外观") {
        InsetTextRow(
            title = "背景图",
            subtitle = if (hasBg) "已设置 · 主界面铺满显示" else "未设置 · 默认纯色",
            value = if (hasBg) "更换" else "选择",
            leading = { IconTile(ExcIcons.Layers, colors.accentA) },
            showSeparator = hasBg,
            onClick = { picker.launch("image/*") },
        )
        if (hasBg) {
            InsetTextRow(
                title = "清除背景",
                subtitle = "恢复默认纯色背景",
                leading = { IconTile(ExcIcons.Delete, colors.crit) },
                showSeparator = false,
                onClick = { vm.updateBackground(null) },
            )
        }
    }
}
