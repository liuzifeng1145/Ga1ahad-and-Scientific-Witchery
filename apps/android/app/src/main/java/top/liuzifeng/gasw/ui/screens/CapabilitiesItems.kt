package top.liuzifeng.gasw.ui.screens

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.Slider
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.foundation.background
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.Icon
import androidx.compose.ui.Alignment
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.vector.ImageVector
import top.liuzifeng.gasw.ui.components.GaswIcons
import top.liuzifeng.gasw.R
import top.liuzifeng.gasw.data.CapabilitiesInfo
import top.liuzifeng.gasw.data.CapabilityAudit
import top.liuzifeng.gasw.data.CapabilityInfo
import top.liuzifeng.gasw.data.MediaMetrics
import top.liuzifeng.gasw.ui.components.GaswCard
import top.liuzifeng.gasw.ui.components.StatusPill
import top.liuzifeng.gasw.ui.theme.GaswTheme
import kotlin.math.roundToInt

/**
 * Capability list for the phone. The list and copy come from the agent registry;
 * mobile never hardcodes which capabilities exist.
 */
fun LazyListScope.capabilitiesItems(
    info: CapabilitiesInfo?,
    error: String?,
    media: MediaMetrics?,
    onMedia: (String) -> Unit,
    onRefresh: () -> Unit,
    onInvoke: (String, Map<String, Any>) -> Unit,
) {
    item(key = "cap-intro") {
        val colors = GaswTheme.colors
        GaswCard(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 8.dp)) {
            Text(stringResource(R.string.cap_title), fontSize = 18.sp, fontWeight = FontWeight.SemiBold, color = colors.text)
            Spacer(Modifier.height(4.dp))
            Text(
                stringResource(R.string.cap_intro),
                fontSize = 12.sp,
                lineHeight = 18.sp,
                color = colors.text2,
            )
        }
    }

    if (error != null) {
        item(key = "cap-error") {
            val colors = GaswTheme.colors
            GaswCard(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 6.dp)) {
                Text(error, fontSize = 12.sp, color = colors.crit)
                TextButton(onClick = onRefresh) { Text(stringResource(R.string.cap_retry)) }
            }
        }
    }

    val caps = info?.capabilities.orEmpty()
    if (caps.isEmpty() && error == null) {
        item(key = "cap-loading") {
            val colors = GaswTheme.colors
            GaswCard(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 6.dp)) {
                Text(stringResource(R.string.cap_loading), fontSize = 12.sp, color = colors.text3)
            }
        }
    }

    items(caps, key = { it.id }) { cap ->
        CapabilityCard(cap, media, onInvoke)
    }

    val audit = info?.audit.orEmpty()
    if (audit.isNotEmpty()) {
        item(key = "cap-audit-title") {
            val colors = GaswTheme.colors
            Text(
                stringResource(R.string.cap_recent),
                modifier = Modifier.padding(start = 20.dp, top = 18.dp, bottom = 2.dp),
                fontSize = 12.sp,
                color = colors.text3,
            )
        }
        items(audit.take(8), key = { "a-${it.at}-${it.id}" }) { entry ->
            AuditRow(entry)
        }
    }
}

@androidx.compose.runtime.Composable
private fun CapabilityCard(cap: CapabilityInfo, media: MediaMetrics?, onInvoke: (String, Map<String, Any>) -> Unit) {
    val colors = GaswTheme.colors
    GaswCard(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 6.dp)) {
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
            Column(Modifier.weight(1f)) {
                Text(cap.name.ifBlank { cap.id }, fontSize = 15.sp, fontWeight = FontWeight.SemiBold, color = colors.text)
                Text(
                    cap.id,
                    fontSize = 10.sp,
                    fontFamily = FontFamily.Monospace,
                    color = colors.text3,
                )
            }
            StatusPill(
                text = if (cap.ready) "READY" else "PLANNED",
                color = if (cap.ready) colors.ok else colors.text3,
                uppercase = true,
            )
        }
        Spacer(Modifier.height(6.dp))
        Text(cap.description, fontSize = 12.sp, lineHeight = 18.sp, color = colors.text2)
        Spacer(Modifier.height(4.dp))
        val params = cap.params.joinToString(", ") { it.name + if (it.required) "*" else "" }.ifBlank { stringResource(R.string.cap_no_params) }
        Text(
            stringResource(R.string.cap_meta, params, cap.risk, cap.target),
            fontSize = 10.5.sp,
            color = colors.text3,
        )

        if (!cap.ready) return@GaswCard

        when (cap.id) {
            "quiet.hours" -> {
                Row(Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    TextButton(onClick = { onInvoke(cap.id, mapOf("enabled" to true, "channel" to "agent")) }) { Text(stringResource(R.string.cap_quiet_on_agent)) }
                    TextButton(onClick = { onInvoke(cap.id, mapOf("enabled" to true, "channel" to "task")) }) { Text(stringResource(R.string.cap_quiet_on_task)) }
                    TextButton(onClick = { onInvoke(cap.id, mapOf("enabled" to false)) }) { Text(stringResource(R.string.cap_quiet_off)) }
                }
            }
            "process.launch" -> {
                QuickLaunchControls(cap, onInvoke)
            }
            "media.transport" -> {
                MediaTransportControls(media) { action ->
                    onInvoke(cap.id, mapOf("action" to action))
                }
            }
            "fan.manual" -> {
                var pct by remember(cap.id) { mutableIntStateOf(55) }
                Row(Modifier.fillMaxWidth(), verticalAlignment = androidx.compose.ui.Alignment.CenterVertically) {
                    Slider(
                        value = pct.toFloat(),
                        onValueChange = { pct = it.roundToInt() },
                        valueRange = 30f..100f,
                        modifier = Modifier.weight(1f),
                    )
                    Text(" $pct%", fontSize = 12.sp, color = colors.text2)
                }
                TextButton(onClick = { onInvoke(cap.id, mapOf("percent" to pct)) }) {
                    Text(stringResource(R.string.cap_fan_apply))
                }
            }
            "fan.auto" -> TextButton(onClick = { onInvoke(cap.id, emptyMap()) }) { Text(stringResource(R.string.cap_fan_auto)) }
            "volume.set" -> {
                var pct by remember(cap.id) { mutableIntStateOf(50) }
                Row(Modifier.fillMaxWidth(), verticalAlignment = androidx.compose.ui.Alignment.CenterVertically) {
                    Slider(
                        value = pct.toFloat(),
                        onValueChange = { pct = it.roundToInt() },
                        valueRange = 0f..100f,
                        modifier = Modifier.weight(1f),
                    )
                    Text(" $pct%", fontSize = 12.sp, color = colors.text2)
                }
                TextButton(onClick = { onInvoke(cap.id, mapOf("percent" to pct)) }) {
                    Text(stringResource(R.string.cap_volume_apply))
                }
            }
        }
    }
}

@androidx.compose.runtime.Composable
private fun QuickLaunchControls(cap: CapabilityInfo, onInvoke: (String, Map<String, Any>) -> Unit) {
    val colors = GaswTheme.colors
    val options = cap.params.firstOrNull { it.name == "target" }?.options.orEmpty()
    val labels = mapOf(
        "qq" to "QQ", "wechat" to stringResource(R.string.app_wechat), "steam" to "Steam",
        "chrome" to "Chrome", "edge" to "Edge", "explorer" to stringResource(R.string.app_files),
    )
    Column {
        Text(stringResource(R.string.cap_quick_hint), fontSize = 11.sp, color = colors.text3)
        Spacer(Modifier.height(6.dp))
        Row(Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            if (options.isEmpty()) Text(stringResource(R.string.cap_quick_empty), fontSize = 11.sp, color = colors.text3)
            options.forEach { target ->
                TextButton(onClick = { onInvoke(cap.id, mapOf("target" to target)) }) {
                    Text(labels[target] ?: target)
                }
            }
        }
    }
}

@androidx.compose.runtime.Composable
private fun MediaTransportControls(media: MediaMetrics?, onAction: (String) -> Unit) {
    val colors = GaswTheme.colors
    Column {
        if (media != null && media.title.isNotBlank()) {
            Text(media.title, fontSize = 14.sp, fontWeight = FontWeight.Medium, color = colors.text, maxLines = 1)
            Text(
                listOf(media.artist, media.status).filter { it.isNotBlank() }.joinToString(" · "),
                fontSize = 11.sp,
                color = colors.text3,
                maxLines = 1,
            )
        } else {
            Text(stringResource(R.string.cap_media_no_session), fontSize = 11.sp, color = colors.text3)
        }
        Spacer(Modifier.height(10.dp))
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalAlignment = Alignment.CenterVertically) {
            MediaRoundButton(GaswIcons.Previous, stringResource(R.string.cap_media_prev)) { onAction("prev") }
            MediaRoundButton(
                if (media?.status == "Playing") GaswIcons.Pause else GaswIcons.Play,
                stringResource(R.string.cap_media_playpause),
            ) { onAction("playpause") }
            MediaRoundButton(GaswIcons.Next, stringResource(R.string.cap_media_next)) { onAction("next") }
        }
    }
}

@androidx.compose.runtime.Composable
private fun MediaRoundButton(icon: ImageVector, label: String, onClick: () -> Unit) {
    val colors = GaswTheme.colors
    Box(
        modifier = Modifier
            .size(44.dp)
            .clip(CircleShape)
            .background(colors.fill)
            .clickable { onClick() },
        contentAlignment = Alignment.Center,
    ) {
        Icon(icon, contentDescription = label, tint = colors.text, modifier = Modifier.size(22.dp))
    }
}

@androidx.compose.runtime.Composable
private fun AuditRow(entry: CapabilityAudit) {
    val colors = GaswTheme.colors
    Row(Modifier.fillMaxWidth().padding(horizontal = 20.dp, vertical = 4.dp)) {
        Column(Modifier.weight(1f)) {
            Text(entry.id, fontSize = 11.5.sp, color = colors.text2)
            Text(
                if (entry.ok) stringResource(R.string.cap_ok) else stringResource(R.string.cap_fail, entry.error ?: stringResource(R.string.cap_unknown_error)),
                fontSize = 10.5.sp,
                color = if (entry.ok) colors.text3 else colors.crit,
            )
        }
    }
}
