package top.liuzifeng.gasw.ui.components

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.combinedClickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxScope
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.ArrowBack
import androidx.compose.material.icons.rounded.Add
import androidx.compose.material.icons.rounded.Air
import androidx.compose.material.icons.rounded.Apps
import androidx.compose.material.icons.rounded.ArrowDownward
import androidx.compose.material.icons.rounded.ArrowUpward
import androidx.compose.material.icons.rounded.Bolt
import androidx.compose.material.icons.rounded.Check
import androidx.compose.material.icons.rounded.ChevronRight
import androidx.compose.material.icons.rounded.Close
import androidx.compose.material.icons.rounded.Cloud
import androidx.compose.material.icons.rounded.Computer
import androidx.compose.material.icons.rounded.DeleteOutline
import androidx.compose.material.icons.rounded.DeveloperBoard
import androidx.compose.material.icons.rounded.Devices
import androidx.compose.material.icons.rounded.ErrorOutline
import androidx.compose.material.icons.rounded.FormatListBulleted
import androidx.compose.material.icons.rounded.Info
import androidx.compose.material.icons.rounded.Layers
import androidx.compose.material.icons.rounded.Lock
import androidx.compose.material.icons.rounded.Logout
import androidx.compose.material.icons.rounded.Memory
import androidx.compose.material.icons.rounded.MoreVert
import androidx.compose.material.icons.rounded.Pause
import androidx.compose.material.icons.rounded.PlayArrow
import androidx.compose.material.icons.rounded.SkipNext
import androidx.compose.material.icons.rounded.SkipPrevious
import androidx.compose.material.icons.rounded.Person
import androidx.compose.material.icons.rounded.Refresh
import androidx.compose.material.icons.rounded.Schedule
import androidx.compose.material.icons.rounded.Search
import androidx.compose.material.icons.rounded.Sensors
import androidx.compose.material.icons.rounded.Settings
import androidx.compose.material.icons.rounded.ShowChart
import androidx.compose.material.icons.rounded.Speed
import androidx.compose.material.icons.rounded.Storage
import androidx.compose.material.icons.rounded.Thermostat
import androidx.compose.material.icons.rounded.Timer
import androidx.compose.material.icons.rounded.WarningAmber
import androidx.compose.material.icons.rounded.Wifi
import androidx.compose.material3.Icon
import androidx.compose.material3.LocalContentColor
import androidx.compose.material3.Text
import androidx.compose.material3.ripple
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.shadow
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import top.liuzifeng.gasw.data.UiMode
import top.liuzifeng.gasw.ui.theme.GaswMotion
import top.liuzifeng.gasw.ui.theme.GaswRadius
import top.liuzifeng.gasw.ui.theme.GaswSpace
import top.liuzifeng.gasw.ui.theme.GaswTheme
import top.liuzifeng.gasw.ui.theme.accentContentColor
import top.liuzifeng.gasw.ui.theme.hairline

/** Central icon registry so the visual language stays consistent (and easy to audit). */
object GaswIcons {
    val Add: ImageVector = Icons.Rounded.Add
    val Back: ImageVector = Icons.AutoMirrored.Rounded.ArrowBack
    val Check: ImageVector = Icons.Rounded.Check
    val Chevron: ImageVector = Icons.Rounded.ChevronRight
    val Close: ImageVector = Icons.Rounded.Close
    val Cloud: ImageVector = Icons.Rounded.Cloud
    val Computer: ImageVector = Icons.Rounded.Computer
    val Cpu: ImageVector = Icons.Rounded.Memory
    val Delete: ImageVector = Icons.Rounded.DeleteOutline
    val Devices: ImageVector = Icons.Rounded.Devices
    val Error: ImageVector = Icons.Rounded.ErrorOutline
    val Fan: ImageVector = Icons.Rounded.Air
    val Gpu: ImageVector = Icons.Rounded.DeveloperBoard
    val History: ImageVector = Icons.Rounded.ShowChart
    val Info: ImageVector = Icons.Rounded.Info
    val Layers: ImageVector = Icons.Rounded.Layers
    val Lock: ImageVector = Icons.Rounded.Lock
    val Logout: ImageVector = Icons.Rounded.Logout
    val More: ImageVector = Icons.Rounded.MoreVert
    val Network: ImageVector = Icons.Rounded.Wifi
    val Pause: ImageVector = Icons.Rounded.Pause
    val Play: ImageVector = Icons.Rounded.PlayArrow
    val Next: ImageVector = Icons.Rounded.SkipNext
    val Previous: ImageVector = Icons.Rounded.SkipPrevious
    val Person: ImageVector = Icons.Rounded.Person
    val Processes: ImageVector = Icons.Rounded.FormatListBulleted
    val Refresh: ImageVector = Icons.Rounded.Refresh
    val Search: ImageVector = Icons.Rounded.Search
    val Sensors: ImageVector = Icons.Rounded.Sensors
    val Settings: ImageVector = Icons.Rounded.Settings
    val Speed: ImageVector = Icons.Rounded.Speed
    val Storage: ImageVector = Icons.Rounded.Storage
    val Thermostat: ImageVector = Icons.Rounded.Thermostat
    val Timer: ImageVector = Icons.Rounded.Timer
    val Apps: ImageVector = Icons.Rounded.Apps
    val Bolt: ImageVector = Icons.Rounded.Bolt
    val Down: ImageVector = Icons.Rounded.ArrowDownward
    val Up: ImageVector = Icons.Rounded.ArrowUpward
    val Warn: ImageVector = Icons.Rounded.WarningAmber
}

@Composable
fun aetherBrush(horizontal: Boolean = false): Brush {
    val colors = GaswTheme.colors
    return if (horizontal) {
        Brush.horizontalGradient(listOf(colors.accentA, colors.accentB))
    } else {
        Brush.linearGradient(listOf(colors.accentA, colors.accentB))
    }
}

/** Inset card: 20 radius, 16 padding, hairline edge, soft elevation (DESIGN.md §3). */
@OptIn(androidx.compose.foundation.ExperimentalFoundationApi::class)
@Composable
fun GaswCard(
    modifier: Modifier = Modifier,
    padding: Dp = GaswSpace.cardPadding,
    onClick: (() -> Unit)? = null,
    onLongClick: (() -> Unit)? = null,
    content: @Composable ColumnScope.() -> Unit,
) {
    val colors = GaswTheme.colors
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    val shape = RoundedCornerShape(if (winui) 8.dp else GaswRadius.lg)
    val base = modifier
        .fillMaxWidth()
        // WinUI 3: flat 8px Fluent card with a 1px stroke (Mica surface shows through
        // the translucent card colour); standard keeps the soft elevated 20px card.
        .then(
            if (winui) Modifier
            else Modifier.shadow(
                elevation = if (colors.dark) 18.dp else 10.dp,
                shape = shape,
                ambientColor = Color.Black.copy(alpha = 0.5f),
                spotColor = Color.Black.copy(alpha = 0.5f),
            )
        )
        .clip(shape)
        .background(colors.card)
        .border(if (winui) 1.dp else hairline(), colors.stroke, shape)
    val clickModifier = if (onClick != null || onLongClick != null) {
        base.combinedClickable(
            interactionSource = remember { MutableInteractionSource() },
            indication = ripple(color = colors.text2),
            onClick = { onClick?.invoke() },
            onLongClick = onLongClick,
        )
    } else {
        base
    }
    Column(modifier = clickModifier) {
        Column(Modifier.padding(padding), content = content)
    }
}

@Composable
fun IconTile(
    icon: ImageVector,
    tint: Color,
    modifier: Modifier = Modifier,
    size: Dp = 28.dp,
) {
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    Box(
        modifier
            .size(size)
            .clip(RoundedCornerShape(if (winui) 4.dp else 7.dp))
            .background(tint.copy(alpha = if (winui) 0.16f else 0.18f)),
        contentAlignment = Alignment.Center,
    ) {
        Icon(icon, contentDescription = null, tint = tint, modifier = Modifier.size(size * 0.6f))
    }
}

@Composable
fun CircleIconButton(
    icon: ImageVector,
    contentDescription: String?,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    size: Dp = 36.dp,
    tint: Color = GaswTheme.colors.text,
) {
    val colors = GaswTheme.colors
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    val shape = if (winui) RoundedCornerShape(4.dp) else CircleShape
    Box(
        modifier
            .size(size)
            .clip(shape)
            .background(if (winui) Color.Transparent else colors.fill)
            .clickable(
                interactionSource = remember { MutableInteractionSource() },
                indication = ripple(bounded = false, radius = (size / 2)),
                onClick = onClick,
            ),
        contentAlignment = Alignment.Center,
    ) {
        Icon(icon, contentDescription = contentDescription, tint = tint, modifier = Modifier.size(size * 0.5f))
    }
}

/** STATUS pill: 6 pt dot + uppercase caption (DESIGN.md §5). */
@Composable
fun StatusPill(
    text: String,
    color: Color,
    modifier: Modifier = Modifier,
    uppercase: Boolean = false,
    dot: Boolean = true,
) {
    val colors = GaswTheme.colors
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    Row(
        modifier
            .clip(if (winui) RoundedCornerShape(4.dp) else CircleShape)
            .background(color.copy(alpha = if (colors.dark) 0.14f else 0.10f))
            .padding(horizontal = if (winui) 7.dp else 8.dp, vertical = if (winui) 2.dp else 3.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        if (dot) {
            Box(Modifier.size(6.dp).clip(CircleShape).background(color))
            Spacer(Modifier.width(5.dp))
        }
        Text(
            text = if (uppercase) text.uppercase() else text,
            style = GaswTheme.type.caption.copy(
                fontWeight = FontWeight.SemiBold,
                letterSpacing = if (uppercase) 0.96.sp else 0.sp,
            ),
            color = color,
            maxLines = 1,
        )
    }
}

/** Latin-only provider chip: AIDA64 / HWiNFO / NATIVE (DESIGN.md §6). */
@Composable
fun SourceChip(source: String, modifier: Modifier = Modifier, tint: Color? = null) {
    val colors = GaswTheme.colors
    val label = sourceShort(source)
    Box(
        modifier
            .clip(RoundedCornerShape(4.dp))
            .background(colors.fill)
            .padding(horizontal = 5.dp, vertical = 1.dp),
    ) {
        Text(
            text = label,
            style = GaswTheme.type.caption.copy(fontSize = 10.sp, fontWeight = FontWeight.SemiBold, letterSpacing = 0.4.sp),
            color = tint ?: colors.text3,
            maxLines = 1,
        )
    }
}

fun sourceShort(id: String): String = when (id.lowercase()) {
    "aida64" -> "AIDA64"
    "hwinfo" -> "HWiNFO"
    "native" -> "NATIVE"
    "" -> "—"
    else -> id.uppercase()
}

@Composable
fun PrimaryButton(
    text: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    enabled: Boolean = true,
    loading: Boolean = false,
) {
    val colors = GaswTheme.colors
    if (GaswTheme.uiMode == UiMode.WINUI3) {
        // Fluent accent button: solid WinUI accent, 4px corners, 40dp high.
        val shape = RoundedCornerShape(4.dp)
        val onAccent = accentContentColor()
        Box(
            modifier
                .fillMaxWidth()
                .height(40.dp)
                .clip(shape)
                .background(if (enabled) colors.accentA else colors.fill)
                .clickable(
                    enabled = enabled && !loading,
                    interactionSource = remember { MutableInteractionSource() },
                    indication = ripple(color = onAccent.copy(alpha = 0.35f)),
                    onClick = onClick,
                ),
            contentAlignment = Alignment.Center,
        ) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.Center) {
                if (loading) {
                    androidx.compose.material3.CircularProgressIndicator(
                        modifier = Modifier.size(15.dp),
                        strokeWidth = 2.dp,
                        color = if (enabled) onAccent else colors.text3,
                    )
                    Spacer(Modifier.width(8.dp))
                }
                Text(
                    text = text,
                    style = GaswTheme.type.callout.copy(fontWeight = FontWeight.SemiBold),
                    color = if (enabled) onAccent else colors.text3,
                )
            }
        }
        return
    }
    val shape = RoundedCornerShape(999.dp)
    Box(
        modifier
            .fillMaxWidth()
            .height(48.dp)
            .clip(shape)
            .then(
                if (enabled) Modifier.background(aetherBrush(horizontal = true))
                else Modifier.background(colors.fill),
            )
            .clickable(
                enabled = enabled && !loading,
                interactionSource = remember { MutableInteractionSource() },
                indication = ripple(color = Color.White),
                onClick = onClick,
            ),
        contentAlignment = Alignment.Center,
    ) {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.Center) {
            if (loading) {
                androidx.compose.material3.CircularProgressIndicator(
                    modifier = Modifier.size(16.dp),
                    strokeWidth = 2.dp,
                    color = if (enabled) Color.White else colors.text3,
                )
                Spacer(Modifier.width(8.dp))
            }
            Text(
                text = text,
                style = GaswTheme.type.headline,
                color = if (enabled) Color.White else colors.text3,
            )
        }
    }
}

@Composable
fun SecondaryButton(
    text: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    icon: ImageVector? = null,
) {
    val colors = GaswTheme.colors
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    val shape = RoundedCornerShape(if (winui) 4.dp else 999.dp)
    Row(
        modifier
            .fillMaxWidth()
            .height(if (winui) 40.dp else 46.dp)
            .clip(shape)
            .background(colors.fill)
            .then(
                if (winui) Modifier.border(1.dp, colors.stroke, shape) else Modifier,
            )
            .clickable(
                interactionSource = remember { MutableInteractionSource() },
                indication = ripple(color = colors.text2),
                onClick = onClick,
            ),
        horizontalArrangement = Arrangement.Center,
        verticalAlignment = Alignment.CenterVertically,
    ) {
        if (icon != null) {
            Icon(icon, null, tint = colors.text, modifier = Modifier.size(17.dp))
            Spacer(Modifier.width(8.dp))
        }
        Text(text, style = GaswTheme.type.callout.copy(fontWeight = FontWeight.Medium), color = colors.text)
    }
}

@Composable
fun SectionHeader(text: String, modifier: Modifier = Modifier) {
    Text(
        text = text.uppercase(),
        style = GaswTheme.type.caption.copy(fontWeight = FontWeight.Medium, letterSpacing = 0.8.sp),
        color = GaswTheme.colors.text3,
        modifier = modifier.padding(start = 4.dp, bottom = 6.dp),
    )
}

@Composable
fun EmptyState(
    icon: ImageVector,
    title: String,
    body: String,
    actionLabel: String? = null,
    onAction: (() -> Unit)? = null,
    modifier: Modifier = Modifier,
) {
    val colors = GaswTheme.colors
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    Column(
        modifier.fillMaxWidth().padding(horizontal = 32.dp, vertical = if (winui) 28.dp else 40.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        Box(
            Modifier.size(if (winui) 56.dp else 64.dp).clip(if (winui) RoundedCornerShape(8.dp) else CircleShape).background(colors.fill),
            contentAlignment = Alignment.Center,
        ) {
            Icon(icon, null, tint = colors.text3, modifier = Modifier.size(28.dp))
        }
        Spacer(Modifier.height(16.dp))
        Text(title, style = GaswTheme.type.title2, color = colors.text, textAlign = TextAlign.Center)
        Spacer(Modifier.height(6.dp))
        Text(
            body,
            style = GaswTheme.type.subhead,
            color = colors.text2,
            textAlign = TextAlign.Center,
            modifier = Modifier.fillMaxWidth(),
        )
        if (actionLabel != null && onAction != null) {
            Spacer(Modifier.height(22.dp))
            Box(Modifier.width(220.dp)) {
                PrimaryButton(text = actionLabel, onClick = onAction)
            }
        }
    }
}

@Composable
fun KeyValueRow(
    label: String,
    value: String,
    modifier: Modifier = Modifier,
    valueColor: Color = GaswTheme.colors.text2,
) {
    Row(
        modifier.fillMaxWidth().padding(vertical = 7.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(label, style = GaswTheme.type.callout, color = GaswTheme.colors.text2, modifier = Modifier.weight(1f))
        Text(
            value,
            style = GaswTheme.type.callout,
            color = valueColor,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
        )
    }
}

/** Thin track + fill, used under process rows. */
@Composable
fun ThinBar(fraction: Float, color: Color, modifier: Modifier = Modifier, height: Dp = 3.dp) {
    val colors = GaswTheme.colors
    Box(modifier.fillMaxWidth().height(height).clip(CircleShape).background(colors.fill)) {
        Box(
            Modifier
                .fillMaxWidth(fraction.coerceIn(0f, 1f))
                .height(height)
                .clip(CircleShape)
                .background(color),
        )
    }
}

@Composable
fun Divider(modifier: Modifier = Modifier, startInset: Dp = 0.dp) {
    Box(
        modifier
            .fillMaxWidth()
            .padding(start = startInset)
            .height(hairline())
            .background(GaswTheme.colors.sep),
    )
}

@Composable
fun TabularText(
    text: String,
    style: androidx.compose.ui.text.TextStyle,
    color: Color = LocalContentColor.current,
    modifier: Modifier = Modifier,
) {
    Text(text = text, style = style.copy(fontFeatureSettings = "tnum"), color = color, modifier = modifier)
}

@Composable
fun ScreenColumn(modifier: Modifier = Modifier, content: @Composable ColumnScope.() -> Unit) {
    Column(modifier.fillMaxWidth(), content = content)
}

@Composable
fun BoxScope.BottomFade() {
    val colors = GaswTheme.colors
    Box(
        Modifier
            .align(Alignment.BottomCenter)
            .fillMaxWidth()
            .height(24.dp)
            .background(Brush.verticalGradient(listOf(Color.Transparent, colors.bg))),
    )
}

/** Shared spring spec accessor to keep interactive animations identical. */
val interactionSpring get() = GaswMotion.spring

/** Destructive action row for confirmation sheets. */
@Composable
fun DestructiveButton(text: String, onClick: () -> Unit, modifier: Modifier = Modifier) {
    val colors = GaswTheme.colors
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    val shape = RoundedCornerShape(if (winui) 4.dp else 999.dp)
    Box(
        modifier
            .fillMaxWidth()
            .height(if (winui) 40.dp else 48.dp)
            .clip(shape)
            .background(colors.crit.copy(alpha = 0.14f))
            .then(
                if (winui) Modifier.border(1.dp, colors.crit.copy(alpha = 0.35f), shape) else Modifier,
            )
            .clickable(
                interactionSource = remember { MutableInteractionSource() },
                indication = ripple(color = colors.crit),
                onClick = onClick,
            ),
        contentAlignment = Alignment.Center,
    ) {
        Text(
            text = text,
            style = if (winui) GaswTheme.type.callout.copy(fontWeight = FontWeight.SemiBold) else GaswTheme.type.headline,
            color = colors.crit,
        )
    }
}

/**
 * Collapse fraction (0 = large title, 1 = fully collapsed) for a lazy list whose
 * first item is the large-title header. Read in [derivedStateOf] so scrolling only
 * invalidates the top bar, not the whole screen.
 */
@Composable
fun rememberCollapse(
    state: androidx.compose.foundation.lazy.LazyListState,
    header: Dp = 56.dp,
): androidx.compose.runtime.State<Float> {
    val headerPx = with(androidx.compose.ui.platform.LocalDensity.current) { header.toPx() }
    return remember(state, headerPx) {
        androidx.compose.runtime.derivedStateOf {
            if (state.firstVisibleItemIndex > 0) {
                1f
            } else {
                (state.firstVisibleItemScrollOffset / headerPx).coerceIn(0f, 1f)
            }
        }
    }
}

/** Compact metric tile used in sheets. */
@Composable
fun MetricTile(label: String, value: String, modifier: Modifier = Modifier, tint: Color? = null) {
    val colors = GaswTheme.colors
    Column(modifier) {
        Text(label, style = GaswTheme.type.caption, color = colors.text3, maxLines = 1)
        Spacer(Modifier.height(2.dp))
        Text(
            value,
            style = GaswTheme.type.headline,
            color = tint ?: colors.text,
            maxLines = 1,
        )
    }
}
