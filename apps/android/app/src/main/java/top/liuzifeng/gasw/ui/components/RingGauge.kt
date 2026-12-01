package top.liuzifeng.gasw.ui.components

import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.Text
import androidx.compose.material3.ripple
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.animation.core.animateIntAsState
import top.liuzifeng.gasw.data.Units
import top.liuzifeng.gasw.ui.theme.GaswMotion
import top.liuzifeng.gasw.ui.theme.GaswTheme

private const val START_ANGLE = 135f
private const val SWEEP_ANGLE = 270f

/**
 * Hero ring (DESIGN.md §5): 10 pt round-capped arc on a 12 % track, gradient only
 * for the hero element. The arc animates 450 ms; the numeral snaps to the new
 * integer instead of re-laying-out every frame.
 */
@Composable
fun RingGauge(
    progress: Float?,
    color: Color,
    label: String,
    modifier: Modifier = Modifier,
    size: Dp = 132.dp,
    stroke: Dp = 10.dp,
    gradientEnd: Color? = null,
    centerValue: String? = null,
    centerUnit: String? = null,
    showCenter: Boolean = true,
    glow: Boolean = false,
    onClick: (() -> Unit)? = null,
) {
    val colors = GaswTheme.colors
    val target = progress?.let { Units.clamp01(it) } ?: 0f
    val animated by animateFloatAsState(
        targetValue = target,
        animationSpec = tween(GaswMotion.ringMs, easing = GaswMotion.standard),
        label = "ring",
    )
    val shownPercent by animateIntAsState(
        targetValue = ((progress ?: 0f) * 100f).toInt(),
        animationSpec = tween(GaswMotion.ringMs, easing = GaswMotion.standard),
        label = "ringValue",
    )
    val track = if (colors.dark) Color.White.copy(alpha = 0.12f) else Color.Black.copy(alpha = 0.08f)
    val brush = remember(color, gradientEnd) {
        if (gradientEnd != null) Brush.linearGradient(listOf(color, gradientEnd)) else SolidColor(color)
    }
    val interaction = remember { MutableInteractionSource() }
    val clickModifier = if (onClick != null) {
        Modifier
            .clip(CircleShape)
            .clickable(interactionSource = interaction, indication = ripple(bounded = false), onClick = onClick)
    } else {
        Modifier
    }

    Box(
        modifier = modifier
            .size(size)
            .then(clickModifier),
        contentAlignment = Alignment.Center,
    ) {
        Canvas(Modifier.fillMaxSize()) {
            val sw = stroke.toPx()
            val inset = sw / 2f
            val arcSize = Size(this.size.width - sw, this.size.height - sw)
            if (glow) {
                drawArc(
                    color = color.copy(alpha = 0.20f),
                    startAngle = START_ANGLE,
                    sweepAngle = SWEEP_ANGLE * animated,
                    useCenter = false,
                    topLeft = Offset(inset, inset),
                    size = arcSize,
                    style = Stroke(sw * 2.2f, cap = StrokeCap.Round),
                )
            }
            drawArc(
                color = track,
                startAngle = START_ANGLE,
                sweepAngle = SWEEP_ANGLE,
                useCenter = false,
                topLeft = Offset(inset, inset),
                size = arcSize,
                style = Stroke(sw, cap = StrokeCap.Round),
            )
            if (progress != null && animated > 0.001f) {
                drawArc(
                    brush = brush,
                    startAngle = START_ANGLE,
                    sweepAngle = SWEEP_ANGLE * animated,
                    useCenter = false,
                    topLeft = Offset(inset, inset),
                    size = arcSize,
                    style = Stroke(sw, cap = StrokeCap.Round),
                )
            }
        }
        if (showCenter) {
            Column(horizontalAlignment = Alignment.CenterHorizontally) {
                Row(verticalAlignment = Alignment.Bottom) {
                    Text(
                        text = centerValue ?: if (progress == null) Units.EMPTY else shownPercent.toString(),
                        style = GaswTheme.type.metric,
                        color = if (progress == null) colors.text3 else colors.text,
                    )
                    if (centerUnit != null) {
                        Spacer(Modifier.width(2.dp))
                        Text(
                            text = centerUnit,
                            style = GaswTheme.type.caption,
                            color = colors.text3,
                            modifier = Modifier.padding(bottom = 4.dp),
                        )
                    }
                }
                if (label.isNotEmpty()) {
                    Text(label, style = GaswTheme.type.caption, color = colors.text3)
                }
            }
        }
    }
}

/** Compact 3-arc cluster used on device cards. */
@Composable
fun MiniRing(
    progress: Float?,
    color: Color,
    modifier: Modifier = Modifier,
    size: Dp = 32.dp,
    stroke: Dp = 4.dp,
) {
    val colors = GaswTheme.colors
    val target = progress?.let { Units.clamp01(it) } ?: 0f
    val animated by animateFloatAsState(
        targetValue = target,
        animationSpec = tween(GaswMotion.ringMs, easing = GaswMotion.standard),
        label = "miniRing",
    )
    val track = if (colors.dark) Color.White.copy(alpha = 0.12f) else Color.Black.copy(alpha = 0.08f)
    Canvas(modifier.size(size)) {
        val sw = stroke.toPx()
        val inset = sw / 2f
        val arcSize = Size(this.size.width - sw, this.size.height - sw)
        drawArc(
            color = track,
            startAngle = START_ANGLE,
            sweepAngle = SWEEP_ANGLE,
            useCenter = false,
            topLeft = Offset(inset, inset),
            size = arcSize,
            style = Stroke(sw, cap = StrokeCap.Round),
        )
        if (progress != null && animated > 0.001f) {
            drawArc(
                color = color,
                startAngle = START_ANGLE,
                sweepAngle = SWEEP_ANGLE * animated,
                useCenter = false,
                topLeft = Offset(inset, inset),
                size = arcSize,
                style = Stroke(sw, cap = StrokeCap.Round),
            )
        }
    }
}
