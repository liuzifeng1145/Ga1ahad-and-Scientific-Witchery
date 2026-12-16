package top.liuzifeng.gasw.ui.components

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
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
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import top.liuzifeng.gasw.data.UiMode
import top.liuzifeng.gasw.ui.theme.GaswRadius
import top.liuzifeng.gasw.ui.theme.GaswTheme
import top.liuzifeng.gasw.ui.theme.hairline

/**
 * Inset grouped list (DESIGN.md §5): 20 radius card, 52 pt minimum rows, 28 pt
 * leading tile, separators inset 60 from the left (16 in without a tile).
 */
@Composable
fun InsetGroup(
    modifier: Modifier = Modifier,
    header: String? = null,
    footer: String? = null,
    content: @Composable ColumnScope.() -> Unit,
) {
    val colors = GaswTheme.colors
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    Column(modifier.fillMaxWidth()) {
        if (header != null) {
            Text(
                text = if (winui) header else header.uppercase(),
                style = if (winui) {
                    GaswTheme.type.subhead.copy(fontWeight = androidx.compose.ui.text.font.FontWeight.SemiBold)
                } else {
                    GaswTheme.type.caption.copy(fontWeight = androidx.compose.ui.text.font.FontWeight.Medium)
                },
                color = if (winui) colors.text else colors.text3,
                modifier = Modifier.padding(start = if (winui) 2.dp else 32.dp, bottom = 6.dp, top = 2.dp),
            )
        }
        val shape = RoundedCornerShape(if (winui) 8.dp else GaswRadius.lg)
        Column(
            Modifier
                .fillMaxWidth()
                .clip(shape)
                .background(colors.card)
                .then(if (winui) Modifier.border(1.dp, colors.stroke, shape) else Modifier),
            content = content,
        )
        if (footer != null) {
            Text(
                text = footer,
                style = GaswTheme.type.footnote,
                color = colors.text3,
                modifier = Modifier.padding(start = if (winui) 2.dp else 32.dp, end = if (winui) 2.dp else 32.dp, top = 6.dp),
            )
        }
    }
}

@Composable
fun InsetRow(
    modifier: Modifier = Modifier,
    leading: (@Composable () -> Unit)? = null,
    showSeparator: Boolean = true,
    separatorInset: Dp? = null,
    onClick: (() -> Unit)? = null,
    content: @Composable RowScope.() -> Unit,
) {
    val colors = GaswTheme.colors
    val base = modifier.fillMaxWidth()
    val clickable = if (onClick != null) {
        base.clickable(
            interactionSource = remember { MutableInteractionSource() },
            indication = ripple(color = colors.text2),
            onClick = onClick,
        )
    } else {
        base
    }
    Column(clickable) {
        Row(
            Modifier
                .fillMaxWidth()
                .heightIn(min = 52.dp)
                .padding(horizontal = 16.dp, vertical = 10.dp),
            verticalAlignment = Alignment.CenterVertically,
            content = content,
        ).also { }
        if (showSeparator) {
            Box(
                Modifier
                    .fillMaxWidth()
                    .padding(start = separatorInset ?: if (leading != null) 60.dp else 16.dp)
                    .height(hairline())
                    .background(colors.sep),
            )
        }
    }
}

/** Standard title/value row used by Settings and the data-source list. */
@Composable
fun InsetTextRow(
    title: String,
    modifier: Modifier = Modifier,
    subtitle: String? = null,
    value: String? = null,
    valueColor: Color = GaswTheme.colors.text2,
    leading: (@Composable () -> Unit)? = null,
    trailing: (@Composable RowScope.() -> Unit)? = null,
    showSeparator: Boolean = true,
    onClick: (() -> Unit)? = null,
) {
    val colors = GaswTheme.colors
    InsetRow(
        modifier = modifier,
        leading = leading,
        showSeparator = showSeparator,
        onClick = onClick,
    ) {
        if (leading != null) {
            leading()
            Spacer(Modifier.width(12.dp))
        }
        Column(Modifier.weight(1f)) {
            Text(title, style = GaswTheme.type.body, color = colors.text, maxLines = 1, overflow = TextOverflow.Ellipsis)
            if (subtitle != null) {
                Text(
                    subtitle,
                    style = GaswTheme.type.footnote,
                    color = colors.text3,
                    maxLines = 2,
                )
            }
        }
        if (value != null) {
            Spacer(Modifier.width(12.dp))
            Text(
                value,
                style = GaswTheme.type.numeric,
                color = valueColor,
                maxLines = 1,
            )
        }
        if (trailing != null) {
            Spacer(Modifier.width(8.dp))
            trailing()
        }
    }
}

@Composable
fun InsetIconRow(
    title: String,
    icon: ImageVector,
    tint: Color,
    modifier: Modifier = Modifier,
    subtitle: String? = null,
    value: String? = null,
    showSeparator: Boolean = true,
    onClick: (() -> Unit)? = null,
) {
    InsetTextRow(
        title = title,
        modifier = modifier,
        subtitle = subtitle,
        value = value,
        leading = { IconTile(icon, tint) },
        showSeparator = showSeparator,
        onClick = onClick,
    )
}

@Composable
fun SettingsGroupTitle(text: String, modifier: Modifier = Modifier) {
    Text(
        text = text.uppercase(),
        style = GaswTheme.type.caption.copy(fontWeight = androidx.compose.ui.text.font.FontWeight.Medium),
        color = GaswTheme.colors.text3,
        modifier = modifier.padding(start = 32.dp, bottom = 6.dp),
    )
}

@Composable
fun ChevronTrailing(tint: Color = GaswTheme.colors.text3) {
    Icon(
        GaswIcons.Chevron,
        contentDescription = null,
        tint = tint,
        modifier = Modifier.width(16.dp),
    )
}
