package top.liuzifeng.gasw.ui.components

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import top.liuzifeng.gasw.ui.theme.GaswTheme

data class Stat(
    val label: String,
    val value: String,
    val unit: String? = null,
    val tint: Color? = null,
)

/**
 * Metric card (DESIGN.md §5): title row with icon, big number, sub-line and a
 * 56 pt sparkline with an 18 % fill. Tapping opens the related sheet.
 */
@Composable
fun MetricCard(
    title: String,
    icon: ImageVector,
    tint: Color,
    value: String,
    modifier: Modifier = Modifier,
    unit: String? = null,
    subtitle: String? = null,
    series: FloatArray = FloatArray(0),
    onClick: (() -> Unit)? = null,
    showChevron: Boolean = true,
    chart: Boolean = true,
    content: (@Composable ColumnScope.() -> Unit)? = null,
) {
    val colors = GaswTheme.colors
    GaswCard(modifier = modifier, onClick = onClick) {
        CardHeader(title, icon, tint, showChevron)
        Spacer(Modifier.height(8.dp))
        Row(verticalAlignment = Alignment.Bottom) {
            Text(
                text = value,
                style = GaswTheme.type.metric,
                color = colors.text,
                maxLines = 1,
            )
            if (unit != null) {
                Spacer(Modifier.width(3.dp))
                Text(
                    text = unit,
                    style = GaswTheme.type.caption,
                    color = colors.text3,
                    modifier = Modifier.padding(bottom = 4.dp),
                )
            }
        }
        if (subtitle != null) {
            Spacer(Modifier.height(2.dp))
            Text(subtitle, style = GaswTheme.type.footnote, color = colors.text2, maxLines = 2)
        }
        if (content != null) {
            content()
        }
        if (chart) {
            Spacer(Modifier.height(12.dp))
            Sparkline(
                values = series,
                color = tint,
                modifier = Modifier
                    .fillMaxWidth()
                    .height(56.dp),
                liveDot = series.isNotEmpty(),
            )
        }
    }
}

/** Card with three inline stats plus a sparkline (CPU/GPU detail cards). */
@Composable
fun StatsCard(
    title: String,
    icon: ImageVector,
    tint: Color,
    stats: List<Stat>,
    modifier: Modifier = Modifier,
    series: FloatArray = FloatArray(0),
    footer: String? = null,
    onClick: (() -> Unit)? = null,
    chart: Boolean = true,
    content: (@Composable ColumnScope.() -> Unit)? = null,
) {
    val colors = GaswTheme.colors
    GaswCard(modifier = modifier, onClick = onClick) {
        CardHeader(title, icon, tint, showChevron = onClick != null)
        Spacer(Modifier.height(12.dp))
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            stats.forEach { stat ->
                Column(Modifier.weight(1f)) {
                    Text(stat.label, style = GaswTheme.type.caption, color = colors.text3, maxLines = 1)
                    Spacer(Modifier.height(2.dp))
                    Row(verticalAlignment = Alignment.Bottom) {
                        Text(
                            text = stat.value,
                            style = GaswTheme.type.headline.copy(fontSize = 19.sp),
                            color = stat.tint ?: colors.text,
                            maxLines = 1,
                        )
                        if (stat.unit != null) {
                            Spacer(Modifier.width(2.dp))
                            Text(
                                text = stat.unit,
                                style = GaswTheme.type.caption.copy(fontSize = 11.sp),
                                color = colors.text3,
                                modifier = Modifier.padding(bottom = 2.dp),
                            )
                        }
                    }
                }
            }
        }
        if (content != null) {
            content()
        }
        if (chart) {
            Spacer(Modifier.height(12.dp))
            Sparkline(
                values = series,
                color = tint,
                modifier = Modifier
                    .fillMaxWidth()
                    .height(56.dp),
                liveDot = series.isNotEmpty(),
            )
        }
        if (footer != null) {
            Spacer(Modifier.height(8.dp))
            Text(footer, style = GaswTheme.type.footnote, color = colors.text3, maxLines = 2)
        }
    }
}

@Composable
fun CardHeader(
    title: String,
    icon: ImageVector,
    tint: Color,
    showChevron: Boolean = false,
    trailingText: String? = null,
) {
    val colors = GaswTheme.colors
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        Icon(icon, contentDescription = null, tint = tint, modifier = Modifier.size(15.dp))
        Spacer(Modifier.width(7.dp))
        Text(
            text = title,
            style = GaswTheme.type.subhead.copy(fontSize = 15.sp),
            color = colors.text2,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
            modifier = Modifier.weight(1f),
        )
        if (trailingText != null) {
            Text(trailingText, style = GaswTheme.type.footnote, color = colors.text3, maxLines = 1)
        }
        if (showChevron) {
            Spacer(Modifier.width(4.dp))
            Icon(GaswIcons.Chevron, contentDescription = null, tint = colors.text3, modifier = Modifier.size(15.dp))
        }
    }
}
