package top.liuzifeng.gasw.ui.components

import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.drawscope.clipRect
import androidx.compose.ui.layout.onSizeChanged
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.IntSize
import androidx.compose.ui.unit.dp
import top.liuzifeng.gasw.ui.theme.GaswMotion
import top.liuzifeng.gasw.ui.theme.GaswTheme
import kotlin.math.sqrt

/**
 * Charts are hand-drawn on Compose Canvas (no chart library). Path maths is
 * memoised on (data, canvas size) and never recomputed during animation frames.
 */
object Curves {

    fun sparkPoints(values: FloatArray, width: Float, height: Float, pad: Float = 2f): List<Offset>? {
        val clean = values.filter { it.isFinite() }
        if (clean.size < 2) return null
        var min = Float.MAX_VALUE
        var max = -Float.MAX_VALUE
        for (v in clean) {
            if (v < min) min = v
            if (v > max) max = v
        }
        val span = (max - min).takeIf { it > 1e-6f } ?: 1f
        val usableH = (height - pad * 2f).coerceAtLeast(1f)
        val usableW = (width - pad * 2f).coerceAtLeast(1f)
        val step = usableW / (clean.size - 1)
        return List(clean.size) { i ->
            val x = pad + step * i
            val normalized = (clean[i] - min) / span
            Offset(x, pad + usableH * (1f - normalized))
        }
    }

    /** Monotone cubic Hermite interpolation (Fritsch–Carlson) — no overshoot. */
    fun monotonePath(points: List<Offset>): Path {
        val path = Path()
        if (points.isEmpty()) return path
        path.moveTo(points[0].x, points[0].y)
        if (points.size == 1) return path
        val n = points.size
        val dx = FloatArray(n - 1) { points[it + 1].x - points[it].x }
        val slope = FloatArray(n - 1) { i ->
            if (dx[i] == 0f) 0f else (points[i + 1].y - points[i].y) / dx[i]
        }
        val m = FloatArray(n)
        m[0] = slope[0]
        m[n - 1] = slope[n - 2]
        for (i in 1 until n - 1) {
            m[i] = if (slope[i - 1] * slope[i] <= 0f) 0f else (slope[i - 1] + slope[i]) / 2f
        }
        for (i in 0 until n - 1) {
            if (slope[i] == 0f) {
                m[i] = 0f
                m[i + 1] = 0f
                continue
            }
            val a = m[i] / slope[i]
            val b = m[i + 1] / slope[i]
            val s = a * a + b * b
            if (s > 9f) {
                val tau = 3f / sqrt(s)
                m[i] = tau * a * slope[i]
                m[i + 1] = tau * b * slope[i]
            }
        }
        for (i in 0 until n - 1) {
            val x0 = points[i].x
            val y0 = points[i].y
            val x1 = points[i + 1].x
            val y1 = points[i + 1].y
            val h = dx[i] / 3f
            path.cubicTo(x0 + h, y0 + m[i] * h, x1 - h, y1 - m[i + 1] * h, x1, y1)
        }
        return path
    }

    fun areaPath(line: Path, width: Float, height: Float): Path = Path().apply {
        addPath(line)
        lineTo(width, height)
        lineTo(0f, height)
        close()
    }
}

private data class SparkGeometry(val points: List<Offset>, val line: Path, val area: Path)

/**
 * Sparkline: monotone cubic, 2 pt line, 18 % → 0 vertical fill, draws left→right
 * once in 600 ms, optional pulsing end dot while live.
 */
@Composable
fun Sparkline(
    values: FloatArray,
    color: Color,
    modifier: Modifier = Modifier,
    strokeWidth: Dp = 2.dp,
    gradientFill: Boolean = true,
    animateIn: Boolean = true,
    liveDot: Boolean = false,
    fillAlpha: Float = 0.18f,
) {
    var canvasSize by remember { mutableStateOf(IntSize.Zero) }
    val geometry = remember(values, canvasSize) {
        val pts = Curves.sparkPoints(values, canvasSize.width.toFloat(), canvasSize.height.toFloat())
        if (pts == null) {
            null
        } else {
            val line = Curves.monotonePath(pts)
            SparkGeometry(pts, line, Curves.areaPath(line, canvasSize.width.toFloat(), canvasSize.height.toFloat()))
        }
    }
    val progress = remember { Animatable(if (animateIn) 0f else 1f) }
    LaunchedEffect(Unit) {
        if (animateIn) progress.animateTo(1f, tween(GaswMotion.sparkMs, easing = GaswMotion.standard))
    }
    val colors = GaswTheme.colors
    val fallback = if (colors.dark) Color.White.copy(alpha = 0.06f) else Color.Black.copy(alpha = 0.05f)

    Canvas(modifier.onSizeChanged { canvasSize = it }) {
        val geo = geometry
        if (geo == null) {
            drawLine(
                color = fallback,
                start = Offset(0f, size.height - 1f),
                end = Offset(size.width, size.height - 1f),
                strokeWidth = 1f,
            )
            return@Canvas
        }
        clipRect(right = size.width * progress.value) {
            if (gradientFill) {
                drawPath(
                    path = geo.area,
                    brush = Brush.verticalGradient(
                        colors = listOf(color.copy(alpha = fillAlpha), color.copy(alpha = 0f)),
                        startY = 0f,
                        endY = size.height,
                    ),
                )
            }
            drawPath(
                path = geo.line,
                color = color,
                style = Stroke(width = strokeWidth.toPx(), cap = StrokeCap.Round, join = StrokeJoin.Round),
            )
        }
        if (liveDot && progress.value > 0.99f) {
            drawCircle(color = color.copy(alpha = 0.25f), radius = 5.dp.toPx(), center = geo.points.last())
            drawCircle(color = color, radius = 2.4.dp.toPx(), center = geo.points.last())
        }
    }
}

/** History area chart with hairline grid and optional line only. */
@Composable
fun AreaChart(
    values: FloatArray,
    color: Color,
    modifier: Modifier = Modifier,
    strokeWidth: Dp = 2.dp,
    grid: Boolean = true,
    gradientFill: Boolean = true,
    animateIn: Boolean = true,
) {
    var canvasSize by remember { mutableStateOf(IntSize.Zero) }
    val geometry = remember(values, canvasSize) {
        val pts = Curves.sparkPoints(values, canvasSize.width.toFloat(), canvasSize.height.toFloat(), pad = 3f)
        if (pts == null) {
            null
        } else {
            val line = Curves.monotonePath(pts)
            SparkGeometry(pts, line, Curves.areaPath(line, canvasSize.width.toFloat(), canvasSize.height.toFloat()))
        }
    }
    val progress = remember { Animatable(if (animateIn) 0f else 1f) }
    LaunchedEffect(Unit) {
        if (animateIn) progress.animateTo(1f, tween(GaswMotion.sparkMs, easing = GaswMotion.standard))
    }
    val colors = GaswTheme.colors
    Canvas(modifier.onSizeChanged { canvasSize = it }) {
        if (grid) {
            val gridColor = colors.sep
            for (i in 1..3) {
                val y = size.height * i / 4f
                drawLine(gridColor, Offset(0f, y), Offset(size.width, y), strokeWidth = 1f)
            }
        }
        val geo = geometry ?: return@Canvas
        clipRect(right = size.width * progress.value) {
            if (gradientFill) {
                drawPath(
                    geo.area,
                    Brush.verticalGradient(
                        listOf(color.copy(alpha = 0.30f), color.copy(alpha = 0.02f)),
                        startY = 0f,
                        endY = size.height,
                    ),
                )
            }
            drawPath(
                geo.line,
                color,
                style = Stroke(width = strokeWidth.toPx(), cap = StrokeCap.Round, join = StrokeJoin.Round),
            )
        }
        drawCircle(color, radius = 2.6.dp.toPx(), center = geo.points.last())
    }
}

/** Two overlapping series (network ↓ + ↑), normalised together. */
@Composable
fun StackedAreaChart(
    down: FloatArray,
    up: FloatArray,
    downColor: Color,
    upColor: Color,
    modifier: Modifier = Modifier,
    animateIn: Boolean = true,
) {
    var canvasSize by remember { mutableStateOf(IntSize.Zero) }
    val geometry = remember(down, up, canvasSize) {
        val maxDown = down.filter { it.isFinite() }.maxOrNull() ?: 0f
        val maxUp = up.filter { it.isFinite() }.maxOrNull() ?: 0f
        val max = maxOf(maxDown, maxUp, 1f)
        val downPts = Curves.sparkPoints(down, canvasSize.width.toFloat(), canvasSize.height.toFloat(), pad = 3f)
            ?.let { scaleToMax(it, max, down.maxOrNull() ?: 0f, canvasSize.height.toFloat()) }
        val upPts = Curves.sparkPoints(up, canvasSize.width.toFloat(), canvasSize.height.toFloat(), pad = 3f)
            ?.let { scaleToMax(it, max, up.maxOrNull() ?: 0f, canvasSize.height.toFloat()) }
        Pair(downPts, upPts)
    }
    val progress = remember { Animatable(if (animateIn) 0f else 1f) }
    LaunchedEffect(Unit) {
        if (animateIn) progress.animateTo(1f, tween(GaswMotion.sparkMs, easing = GaswMotion.standard))
    }
    val colors = GaswTheme.colors

    Canvas(modifier.onSizeChanged { canvasSize = it }) {
        for (i in 1..3) {
            val y = size.height * i / 4f
            drawLine(colors.sep, Offset(0f, y), Offset(size.width, y), strokeWidth = 1f)
        }
        clipRect(right = size.width * progress.value) {
            drawSeries(geometry.first, downColor)
            drawSeries(geometry.second, upColor)
        }
    }
}

private fun scaleToMax(points: List<Offset>, globalMax: Float, localMax: Float, height: Float): List<Offset> {
    if (localMax <= 0f) return points
    val factor = localMax / globalMax
    return points.map { Offset(it.x, height - (height - it.y) * factor) }
}

private fun DrawScope.drawSeries(points: List<Offset>?, color: Color) {
    if (points == null || points.size < 2) return
    val line = Curves.monotonePath(points)
    drawPath(
        Curves.areaPath(line, size.width, size.height),
        Brush.verticalGradient(
            listOf(color.copy(alpha = 0.26f), color.copy(alpha = 0.01f)),
            startY = 0f,
            endY = size.height,
        ),
    )
    drawPath(line, color, style = Stroke(2.dp.toPx(), cap = StrokeCap.Round, join = StrokeJoin.Round))
}
