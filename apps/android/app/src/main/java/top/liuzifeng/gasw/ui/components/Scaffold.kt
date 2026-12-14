package top.liuzifeng.gasw.ui.components

import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.material3.ripple
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.res.stringResource
import top.liuzifeng.gasw.R
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import top.liuzifeng.gasw.ui.RootTab
import top.liuzifeng.gasw.ui.theme.GaswTheme
import top.liuzifeng.gasw.ui.theme.hairline

/**
 * Fixed 44 pt navigation bar that mirrors the large title while scrolling
 * (DESIGN.md §5). The title fades in from the scroll collapse fraction.
 */
@Composable
fun GaswTopBar(
    title: String,
    collapsed: Float,
    modifier: Modifier = Modifier,
    onBack: (() -> Unit)? = null,
    backDescription: String? = null,
    actions: @Composable RowScope.() -> Unit = {},
) {
    val colors = GaswTheme.colors
    val alpha by animateFloatAsState(collapsed.coerceIn(0f, 1f), label = "barTitle")
    Box(
        modifier
            .fillMaxWidth()
            .statusBarsPadding()
            .height(44.dp)
            .padding(horizontal = 12.dp),
    ) {
        if (onBack != null) {
            Box(Modifier.align(Alignment.CenterStart)) {
                CircleIconButton(GaswIcons.Back, backDescription, onClick = onBack, size = 32.dp)
            }
        }
        Text(
            text = title,
            style = GaswTheme.type.headline,
            color = colors.text,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
            modifier = Modifier
                .align(Alignment.Center)
                .padding(horizontal = 88.dp)
                .graphicsLayer { this.alpha = alpha },
        )
        Row(
            Modifier.align(Alignment.CenterEnd),
            horizontalArrangement = Arrangement.spacedBy(8.dp),
            verticalAlignment = Alignment.CenterVertically,
            content = actions,
        )
    }
}

/** 34 pt large title with an optional subtitle (DESIGN.md §2). */
@Composable
fun LargeTitle(
    title: String,
    modifier: Modifier = Modifier,
    subtitle: String? = null,
) {
    val colors = GaswTheme.colors
    Column(modifier.fillMaxWidth().padding(top = 6.dp, bottom = 14.dp)) {
        Text(
            text = title,
            style = GaswTheme.type.largeTitle,
            color = colors.text,
            maxLines = 2,
            overflow = TextOverflow.Ellipsis,
        )
        if (subtitle != null) {
            Spacer(Modifier.height(2.dp))
            Text(subtitle, style = GaswTheme.type.subhead, color = colors.text2, maxLines = 2)
        }
    }
}

/** Opaque bar that appears above content once scrolled (blur is approximated by fill). */
@Composable
fun CollapsedBarBackdrop(collapsed: Float, modifier: Modifier = Modifier) {
    val colors = GaswTheme.colors
    val alpha by animateFloatAsState(collapsed.coerceIn(0f, 1f), label = "barBg")
    Box(modifier.fillMaxWidth().height(hairline()).background(colors.sep.copy(alpha = alpha)))
}

/**
 * Bottom tab bar (DESIGN.md §5): 49 pt + safe area, translucent fill, 10 pt labels,
 * selected tint = accent-a. Content scrolls underneath it.
 */
@Composable
fun BottomTabBar(
    selected: RootTab,
    onSelect: (RootTab) -> Unit,
    modifier: Modifier = Modifier,
) {
    val colors = GaswTheme.colors
    Column(
        modifier
            .fillMaxWidth()
            .background(colors.bg2.copy(alpha = if (colors.dark) 0.92f else 0.96f)),
    ) {
        Box(Modifier.fillMaxWidth().height(hairline()).background(colors.sep))
        Row(
            Modifier
                .fillMaxWidth()
                .height(49.dp)
                .navigationBarsPadding(),
        ) {
            TabItem(
                label = stringResource(R.string.tab_devices),
                icon = GaswIcons.Devices,
                selected = selected == RootTab.DEVICES,
                modifier = Modifier.weight(1f),
                onClick = { onSelect(RootTab.DEVICES) },
            )
            TabItem(
                label = stringResource(R.string.section_capabilities),
                icon = GaswIcons.Layers,
                selected = selected == RootTab.CAPABILITIES,
                modifier = Modifier.weight(1f),
                onClick = { onSelect(RootTab.CAPABILITIES) },
            )
            TabItem(
                label = stringResource(R.string.tab_settings),
                icon = GaswIcons.Settings,
                selected = selected == RootTab.SETTINGS,
                modifier = Modifier.weight(1f),
                onClick = { onSelect(RootTab.SETTINGS) },
            )
        }
    }
}

@Composable
private fun TabItem(
    label: String,
    icon: androidx.compose.ui.graphics.vector.ImageVector,
    selected: Boolean,
    modifier: Modifier = Modifier,
    onClick: () -> Unit,
) {
    val colors = GaswTheme.colors
    val tint = if (selected) colors.accentA else colors.text3
    Column(
        modifier
            .fillMaxHeight()
            .clickable(
                interactionSource = remember { MutableInteractionSource() },
                indication = ripple(color = colors.text2, bounded = false),
                onClick = onClick,
            ),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.Center,
    ) {
        Icon(icon, contentDescription = null, tint = tint, modifier = Modifier.size(22.dp))
        Spacer(Modifier.height(2.dp))
        Text(
            text = label,
            style = GaswTheme.type.caption.copy(fontSize = 10.sp, letterSpacing = 0.1.sp),
            color = tint,
            maxLines = 1,
        )
    }
}

/** Circular trailing action used in the bar. */
@Composable
fun BarAction(
    icon: androidx.compose.ui.graphics.vector.ImageVector,
    description: String,
    onClick: () -> Unit,
) {
    CircleIconButton(icon, description, onClick = onClick, size = 32.dp)
}

@Composable
fun SpacerWidth(width: androidx.compose.ui.unit.Dp) {
    Spacer(Modifier.width(width))
}

@Composable
fun Dimmed(enabled: Boolean) {
    Box(Modifier.alpha(if (enabled) 1f else 0.4f))
}
