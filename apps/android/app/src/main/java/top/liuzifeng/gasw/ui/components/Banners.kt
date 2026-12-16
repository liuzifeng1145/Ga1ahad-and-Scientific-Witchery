package top.liuzifeng.gasw.ui.components

import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.slideInVertically
import androidx.compose.animation.slideOutVertically
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import top.liuzifeng.gasw.R
import top.liuzifeng.gasw.data.AlertInfo
import top.liuzifeng.gasw.ui.ConnUi
import top.liuzifeng.gasw.data.UiMode
import top.liuzifeng.gasw.ui.theme.GaswTheme
import top.liuzifeng.gasw.ui.theme.hairline

/** Reconnecting pill shown while the socket is down or paused (spec 5). */
@Composable
fun ConnectionBanner(
    conn: ConnUi,
    onRetry: () -> Unit,
    modifier: Modifier = Modifier,
) {
    val colors = GaswTheme.colors
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    val shape = RoundedCornerShape(if (winui) 4.dp else 999.dp)
    val visible = conn is ConnUi.Reconnecting || conn is ConnUi.Paused || conn is ConnUi.Failed
    val label = when (conn) {
        is ConnUi.Reconnecting -> stringResource(R.string.status_reconnecting)
        is ConnUi.Paused -> stringResource(R.string.status_paused)
        is ConnUi.Failed -> stringResource(R.string.status_disconnected)
        else -> stringResource(R.string.status_disconnected)
    }
    AnimatedVisibility(
        visible = visible,
        modifier = modifier,
        enter = slideInVertically { -it } + fadeIn(),
        exit = slideOutVertically { -it } + fadeOut(),
    ) {
        Row(
            Modifier
                .fillMaxWidth()
                .clip(shape)
                .background(colors.bg2)
                .border(if (winui) 1.dp else hairline(), colors.stroke, shape)
                .clickable(onClick = onRetry)
                .padding(horizontal = 14.dp, vertical = 9.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            CircularProgressIndicator(
                modifier = Modifier.size(13.dp),
                strokeWidth = 1.6.dp,
                color = colors.warn,
            )
            Spacer(Modifier.width(9.dp))
            Text(label, style = GaswTheme.type.footnote, color = colors.text2, modifier = Modifier.weight(1f))
            Text(stringResource(R.string.action_reconnect), style = GaswTheme.type.footnote, color = colors.accentB)
        }
    }
}

/** In-app banner for `alert` frames (PROTOCOL.md §3.5). */
@Composable
fun AlertBanner(
    alert: AlertInfo,
    onDismiss: () -> Unit,
    modifier: Modifier = Modifier,
) {
    val colors = GaswTheme.colors
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    val tint = when (alert.level) {
        "crit", "critical" -> colors.crit
        "warn", "warning" -> colors.warn
        else -> colors.accentA
    }
    AnimatedVisibility(
        visible = true,
        modifier = modifier,
        enter = slideInVertically { -it } + fadeIn(),
        exit = slideOutVertically { -it } + fadeOut(),
    ) {
        Row(
            Modifier
                .fillMaxWidth()
                .clip(RoundedCornerShape(if (winui) 8.dp else 18.dp))
                .background(colors.card)
                .border(if (winui) 1.dp else hairline(), tint.copy(alpha = 0.45f), RoundedCornerShape(if (winui) 8.dp else 18.dp))
                .padding(horizontal = 14.dp, vertical = 12.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Box(
                Modifier
                    .size(28.dp)
                    .clip(RoundedCornerShape(9.dp))
                    .background(tint.copy(alpha = 0.18f)),
                contentAlignment = Alignment.Center,
            ) {
                Icon(GaswIcons.Warn, contentDescription = null, tint = tint, modifier = Modifier.size(15.dp))
            }
            Spacer(Modifier.width(10.dp))
            Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(1.dp)) {
                Text(
                    text = alert.title.ifBlank { stringResource(R.string.alert_warn) },
                    style = GaswTheme.type.subhead.copy(fontWeight = androidx.compose.ui.text.font.FontWeight.SemiBold),
                    color = colors.text,
                    maxLines = 2,
                )
                if (!alert.body.isNullOrBlank()) {
                    Text(alert.body, style = GaswTheme.type.footnote, color = colors.text2, maxLines = 2)
                }
            }
            Spacer(Modifier.width(8.dp))
            CircleIconButton(
                icon = GaswIcons.Close,
                contentDescription = stringResource(R.string.action_dismiss),
                onClick = onDismiss,
                size = 26.dp,
                tint = colors.text3,
            )
        }
    }
}

@Composable
fun BannersColumn(
    conn: ConnUi,
    alerts: List<AlertInfo>,
    onRetry: () -> Unit,
    onDismissAlert: (AlertInfo) -> Unit,
    modifier: Modifier = Modifier,
) {
    Column(
        modifier
            .fillMaxWidth()
            .padding(horizontal = 16.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        ConnectionBanner(conn = conn, onRetry = onRetry, modifier = Modifier.fillMaxWidth())
        alerts.take(2).forEach { alert ->
            AlertBanner(alert = alert, onDismiss = { onDismissAlert(alert) })
        }
    }
}

@Composable
fun AlertLevelDot(level: String) {
    val colors = GaswTheme.colors
    val tint: Color = when (level) {
        "crit", "critical" -> colors.crit
        "warn", "warning" -> colors.warn
        else -> colors.accentA
    }
    Box(Modifier.size(6.dp).clip(RoundedCornerShape(999.dp)).background(tint))
}
