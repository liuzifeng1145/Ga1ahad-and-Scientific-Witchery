package top.liuzifeng.gasw.ui.winui3

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.material3.ripple
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import top.liuzifeng.gasw.ui.components.GaswIcons
import top.liuzifeng.gasw.ui.theme.GaswTheme
import top.liuzifeng.gasw.ui.theme.accentContentColor
import top.liuzifeng.gasw.ui.theme.hairline

/**
 * WinUI 3 / Fluent building blocks for the second UI mode. These are only used by
 * the WinUI 3 shell and screens; the standard UI keeps its own components.
 */

data class WinUiNavItem(
    val icon: ImageVector,
    val label: String,
)

/** Compact NavigationView rail: 68dp wide, fluent selection pill + 3dp accent bar. */
@Composable
fun WinUiNavRail(
    items: List<WinUiNavItem>,
    selectedIndex: Int,
    onSelect: (Int) -> Unit,
    modifier: Modifier = Modifier,
    leading: (@Composable () -> Unit)? = null,
) {
    val colors = GaswTheme.colors
    Row(modifier.width(68.dp).fillMaxHeight()) {
        Column(
            Modifier
                .weight(1f)
                .fillMaxHeight()
                .background(colors.card.copy(alpha = 0.55f))
                .padding(top = 12.dp, bottom = 10.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            if (leading != null) {
                leading()
                Spacer(Modifier.height(10.dp))
            }
            items.forEachIndexed { index, item ->
                val selected = index == selectedIndex
                Box(
                    Modifier
                        .fillMaxWidth()
                        .padding(horizontal = 6.dp, vertical = 3.dp)
                        .height(56.dp)
                        .clip(RoundedCornerShape(4.dp))
                        .background(if (selected) colors.accentA.copy(alpha = 0.16f) else Color.Transparent)
                        .clickable(
                            interactionSource = remember { MutableInteractionSource() },
                            indication = ripple(color = colors.text2, bounded = false),
                            onClick = { onSelect(index) },
                        ),
                ) {
                    if (selected) {
                        Box(
                            Modifier
                                .align(Alignment.CenterStart)
                                .width(3.dp)
                                .height(22.dp)
                                .clip(RoundedCornerShape(2.dp))
                                .background(colors.accentA),
                        )
                    }
                    Column(
                        Modifier.align(Alignment.Center),
                        horizontalAlignment = Alignment.CenterHorizontally,
                    ) {
                        Icon(
                            item.icon,
                            contentDescription = null,
                            tint = if (selected) colors.accentA else colors.text2,
                            modifier = Modifier.size(21.dp),
                        )
                        Spacer(Modifier.height(3.dp))
                        Text(
                            text = item.label,
                            style = GaswTheme.type.caption.copy(
                                fontSize = 10.sp,
                                fontWeight = if (selected) FontWeight.SemiBold else FontWeight.Normal,
                            ),
                            color = if (selected) colors.accentA else colors.text2,
                            maxLines = 1,
                            overflow = TextOverflow.Ellipsis,
                        )
                    }
                }
            }
        }
        Box(Modifier.width(hairline()).fillMaxHeight().background(colors.stroke))
    }
}

/** The α brand mark used at the top of the WinUI 3 navigation rail. */
@Composable
fun WinUiBrandMark(modifier: Modifier = Modifier) {
    val colors = GaswTheme.colors
    Box(
        modifier.size(34.dp).clip(RoundedCornerShape(6.dp)).background(colors.accentA),
        contentAlignment = Alignment.Center,
    ) {
        Text("α", color = accentContentColor(), fontSize = 20.sp, fontWeight = FontWeight.Bold)
    }
}

/** Fluent command bar (top of every WinUI 3 page): back + title + icon commands. */
@Composable
fun WinUiCommandBar(
    title: String,
    modifier: Modifier = Modifier,
    onBack: (() -> Unit)? = null,
    backDescription: String? = null,
    actions: @Composable RowScope.() -> Unit = {},
) {
    val colors = GaswTheme.colors
    Column(modifier.fillMaxWidth().background(colors.card.copy(alpha = 0.55f))) {
        Row(
            Modifier.fillMaxWidth().height(52.dp).padding(horizontal = 8.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            if (onBack != null) {
                WinUiIconButton(GaswIcons.Back, backDescription, onClick = onBack)
                Spacer(Modifier.width(4.dp))
            }
            Text(
                text = title,
                style = GaswTheme.type.subhead.copy(fontWeight = FontWeight.SemiBold),
                color = colors.text,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
                modifier = Modifier.weight(1f).padding(horizontal = 6.dp),
            )
            Row(
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(2.dp),
                content = actions,
            )
        }
        Box(Modifier.fillMaxWidth().height(hairline()).background(colors.stroke))
    }
}

/** Square 4dp Fluent icon button. */
@Composable
fun WinUiIconButton(
    icon: ImageVector,
    contentDescription: String?,
    modifier: Modifier = Modifier,
    tint: Color = GaswTheme.colors.text,
    size: Dp = 34.dp,
    onClick: () -> Unit,
) {
    val colors = GaswTheme.colors
    Box(
        modifier
            .size(size)
            .clip(RoundedCornerShape(4.dp))
            .clickable(
                interactionSource = remember { MutableInteractionSource() },
                indication = ripple(color = colors.text2),
                onClick = onClick,
            ),
        contentAlignment = Alignment.Center,
    ) {
        Icon(icon, contentDescription = contentDescription, tint = tint, modifier = Modifier.size(18.dp))
    }
}

/** WinUI page header: 26sp semi-bold title + optional muted subtitle. */
@Composable
fun WinUiPageHeader(
    title: String,
    modifier: Modifier = Modifier,
    subtitle: String? = null,
) {
    val colors = GaswTheme.colors
    Column(modifier.fillMaxWidth().padding(top = 12.dp, bottom = 8.dp)) {
        Text(
            text = title,
            style = GaswTheme.type.title1,
            color = colors.text,
            maxLines = 2,
            overflow = TextOverflow.Ellipsis,
        )
        if (!subtitle.isNullOrBlank()) {
            Spacer(Modifier.height(3.dp))
            Text(
                text = subtitle,
                style = GaswTheme.type.footnote,
                color = colors.text2,
                maxLines = 2,
                overflow = TextOverflow.Ellipsis,
            )
        }
    }
}

/** Fluent ToggleSwitch: 40×20 track, 14dp thumb, accent when on. */
@Composable
fun WinUiToggleSwitch(
    checked: Boolean,
    onCheckedChange: (Boolean) -> Unit,
    modifier: Modifier = Modifier,
    enabled: Boolean = true,
) {
    val colors = GaswTheme.colors
    val shape = RoundedCornerShape(10.dp)
    Row(
        modifier
            .size(width = 40.dp, height = 20.dp)
            .clip(shape)
            .background(if (checked) colors.accentA else colors.fill)
            .border(1.dp, if (checked) colors.accentA else colors.text3.copy(alpha = 0.7f), shape)
            .clickable(
                enabled = enabled,
                interactionSource = remember { MutableInteractionSource() },
                indication = ripple(color = colors.text2),
                onClick = { onCheckedChange(!checked) },
            )
            .padding(3.dp),
        horizontalArrangement = if (checked) Arrangement.End else Arrangement.Start,
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Box(
            Modifier
                .size(14.dp)
                .clip(CircleShape)
                .background(if (checked) accentContentColor() else colors.text2),
        )
    }
}

/** Fluent radio row used by WinUI 3 settings instead of the standard pill segmented. */
@Composable
fun WinUiRadioRow(
    selected: Boolean,
    title: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    subtitle: String? = null,
) {
    val colors = GaswTheme.colors
    Row(
        modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(4.dp))
            .clickable(
                interactionSource = remember { MutableInteractionSource() },
                indication = ripple(color = colors.text2),
                onClick = onClick,
            )
            .padding(horizontal = 2.dp, vertical = 8.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Box(
            Modifier
                .size(18.dp)
                .clip(CircleShape)
                .border(1.5.dp, if (selected) colors.accentA else colors.text3, CircleShape),
            contentAlignment = Alignment.Center,
        ) {
            if (selected) {
                Box(Modifier.size(8.dp).clip(CircleShape).background(colors.accentA))
            }
        }
        Spacer(Modifier.width(10.dp))
        Column(Modifier.weight(1f)) {
            Text(
                text = title,
                style = GaswTheme.type.body,
                color = colors.text,
                maxLines = 2,
                overflow = TextOverflow.Ellipsis,
            )
            if (!subtitle.isNullOrBlank()) {
                Text(subtitle, style = GaswTheme.type.caption, color = colors.text3)
            }
        }
    }
}
