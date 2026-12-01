package cn.excalibur.monitor.ui.components

import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.foundation.background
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
import androidx.compose.ui.unit.dp
import cn.excalibur.monitor.ui.theme.ExcMotion
import cn.excalibur.monitor.ui.theme.ExcTheme
import cn.excalibur.monitor.ui.theme.hairline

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
    val colors = ExcTheme.colors
    var widthPx by remember { mutableIntStateOf(0) }
    val density = LocalDensity.current
    val target = if (widthPx == 0) 0f else widthPx.toFloat() * selected / options.size
    val offset by animateFloatAsState(targetValue = target, animationSpec = ExcMotion.spring, label = "segment")
    val itemWidth = with(density) { (widthPx / options.size.coerceAtLeast(1)).toDp() }
    val trackShape = RoundedCornerShape(9.dp)

    Box(
        modifier
            .fillMaxWidth()
            .height(34.dp)
            .clip(trackShape)
            .background(colors.fill)
            .onSizeChanged { widthPx = it.width },
    ) {
        if (widthPx > 0) {
            Box(
                Modifier
                    .padding(2.dp)
                    .width(itemWidth - 4.dp)
                    .fillMaxHeight()
                    .graphicsLayer { translationX = offset }
                    .clip(RoundedCornerShape(7.dp))
                    .background(colors.card),
            )
        }
        Row(Modifier.fillMaxSize()) {
            options.forEachIndexed { index, label ->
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
                        style = ExcTheme.type.subhead.copy(
                            fontWeight = if (index == selected) FontWeight.SemiBold else FontWeight.Normal,
                        ),
                        color = if (index == selected) colors.text else colors.text2,
                        maxLines = 1,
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
    val colors = ExcTheme.colors
    Row(modifier, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        options.forEachIndexed { index, label ->
            val active = index == selected
            Box(
                Modifier
                    .height(32.dp)
                    .clip(RoundedCornerShape(999.dp))
                    .then(
                        if (active) {
                            Modifier.background(colors.accentA.copy(alpha = 0.95f))
                        } else {
                            Modifier
                                .background(colors.fill)
                                .then(Modifier)
                        },
                    )
                    .clickable(
                        interactionSource = remember { MutableInteractionSource() },
                        indication = ripple(color = colors.text),
                    ) { onSelect(index) }
                    .padding(horizontal = 14.dp),
                contentAlignment = Alignment.Center,
            ) {
                Text(
                    text = label,
                    style = ExcTheme.type.footnote.copy(
                        fontWeight = if (active) FontWeight.SemiBold else FontWeight.Medium,
                    ),
                    color = if (active) androidx.compose.ui.graphics.Color.White else colors.text2,
                    maxLines = 1,
                )
            }
        }
    }
}

/** Small hairline divider that lives at a sticky edge. */
@Composable
fun StickyHairline(modifier: Modifier = Modifier) {
    Box(modifier.fillMaxWidth().height(hairline()).background(ExcTheme.colors.sep))
}
