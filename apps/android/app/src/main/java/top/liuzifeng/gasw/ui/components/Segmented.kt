package top.liuzifeng.gasw.ui.components

import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.material3.ripple
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.layout.onSizeChanged
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import top.liuzifeng.gasw.data.UiMode
import top.liuzifeng.gasw.ui.theme.GaswMotion
import top.liuzifeng.gasw.ui.theme.GaswTheme
import top.liuzifeng.gasw.ui.theme.accentContentColor
import top.liuzifeng.gasw.ui.theme.hairline

/**
 * Segmented control with a spring-driven thumb (DESIGN.md §4): 34 pt tall,
 * translucent track, selected segment raised with a hairline.
 */
@Composable
fun Segmented(
    options: List<String>,
    selected: Int,
    onSelect: (Int) -> Unit,
    modifier: Modifier = Modifier,
) {
    val colors = GaswTheme.colors
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    val onAccent = accentContentColor()
    var widthPx by remember { mutableIntStateOf(0) }
    val density = LocalDensity.current
    val target = if (widthPx == 0) 0f else widthPx.toFloat() * selected / options.size
    val offset by animateFloatAsState(targetValue = target, animationSpec = GaswMotion.spring, label = "segment")
    val itemWidth = with(density) { (widthPx / options.size.coerceAtLeast(1)).toDp() }
    val trackShape = RoundedCornerShape(if (winui) 4.dp else 9.dp)

    Box(
        modifier
            .fillMaxWidth()
            .height(34.dp)
            .clip(trackShape)
            .background(colors.fill)
            .then(if (winui) Modifier.border(1.dp, colors.stroke, trackShape) else Modifier)
            .onSizeChanged { widthPx = it.width },
    ) {
        if (widthPx > 0) {
            Box(
                Modifier
                    .padding(2.dp)
                    .width(itemWidth - 4.dp)
                    .fillMaxHeight()
                    .graphicsLayer { translationX = offset }
                    .clip(RoundedCornerShape(if (winui) 3.dp else 7.dp))
                    .background(if (winui) colors.accentA else colors.card),
            )
        }
        Row(Modifier.fillMaxSize()) {
            options.forEachIndexed { index, label ->
                val selectedItem = index == selected
                Box(
                    Modifier
                        .weight(1f)
                        .fillMaxHeight()
                        .clickable(
                            interactionSource = remember { MutableInteractionSource() },
                            indication = ripple(color = colors.text2, bounded = false),
                        ) { onSelect(index) },
                    contentAlignment = Alignment.Center,
                ) {
                    Text(
                        text = label,
                        style = GaswTheme.type.subhead.copy(
                            fontWeight = if (selectedItem) FontWeight.SemiBold else FontWeight.Normal,
                        ),
                        color = when {
                            winui && selectedItem -> onAccent
                            selectedItem -> colors.text
                            else -> colors.text2
                        },
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis,
                    )
                }
            }
        }
    }
}

/** Range chips used by the history tab (1 hour / 24 hours). */
@Composable
fun RangeChips(
    options: List<String>,
    selected: Int,
    onSelect: (Int) -> Unit,
    modifier: Modifier = Modifier,
) {
    val colors = GaswTheme.colors
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    val onAccent = accentContentColor()
    Row(modifier, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        options.forEachIndexed { index, label ->
            val active = index == selected
            val shape = RoundedCornerShape(if (winui) 4.dp else 999.dp)
            Box(
                Modifier
                    .height(if (winui) 30.dp else 32.dp)
                    .clip(shape)
                    .then(
                        if (active) {
                            Modifier.background(if (winui) colors.accentA else colors.accentA.copy(alpha = 0.95f))
                        } else {
                            Modifier
                                .background(colors.fill)
                                .then(if (winui) Modifier.border(1.dp, colors.stroke, shape) else Modifier)
                        },
                    )
                    .clickable(
                        interactionSource = remember { MutableInteractionSource() },
                        indication = ripple(color = colors.text),
                    ) { onSelect(index) }
                    .padding(horizontal = if (winui) 12.dp else 14.dp),
                contentAlignment = Alignment.Center,
            ) {
                Text(
                    text = label,
                    style = GaswTheme.type.footnote.copy(
                        fontWeight = if (active) FontWeight.SemiBold else FontWeight.Medium,
                    ),
                    color = when {
                        active && winui -> onAccent
                        active -> androidx.compose.ui.graphics.Color.White
                        else -> colors.text2
                    },
                    maxLines = 1,
                )
            }
        }
    }
}

/** Small hairline divider that lives at a sticky edge. */
@Composable
fun StickyHairline(modifier: Modifier = Modifier) {
    Box(modifier.fillMaxWidth().height(hairline()).background(GaswTheme.colors.sep))
}
