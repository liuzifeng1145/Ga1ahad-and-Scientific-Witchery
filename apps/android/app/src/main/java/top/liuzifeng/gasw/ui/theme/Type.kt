package top.liuzifeng.gasw.ui.theme

import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Shapes
import androidx.compose.runtime.Immutable
import top.liuzifeng.gasw.R
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

/**
 * Type scale from DESIGN.md §2. All numeric styles carry `tnum` so digits stay
 * column-stable while a value animates.
 */
@Immutable


data class GaswType(
    val largeTitle: TextStyle,
    val title1: TextStyle,
    val title2: TextStyle,
    val headline: TextStyle,
    val body: TextStyle,
    val callout: TextStyle,
    val subhead: TextStyle,
    val footnote: TextStyle,
    val caption: TextStyle,
    val mono: TextStyle,
    val heroNumber: TextStyle,
    val metric: TextStyle,
    val numeric: TextStyle,
)

private const val TNUM = "tnum"

val GaswDefaultType = GaswType(
    largeTitle = TextStyle(
        fontSize = 34.sp,
        lineHeight = 41.sp,
        fontWeight = FontWeight.Bold,
        letterSpacing = (-0.4).sp,
        fontFeatureSettings = TNUM,
    ),
    title1 = TextStyle(
        fontSize = 28.sp,
        lineHeight = 34.sp,
        fontWeight = FontWeight.Bold,
        letterSpacing = (-0.3).sp,
    ),
    title2 = TextStyle(
        fontSize = 22.sp,
        lineHeight = 28.sp,
        fontWeight = FontWeight.SemiBold,
        letterSpacing = (-0.2).sp,
    ),
    headline = TextStyle(
        fontSize = 17.sp,
        lineHeight = 22.sp,
        fontWeight = FontWeight.SemiBold,
        letterSpacing = (-0.1).sp,
    ),
    body = TextStyle(fontSize = 17.sp, lineHeight = 22.sp, fontWeight = FontWeight.Normal),
    callout = TextStyle(fontSize = 16.sp, lineHeight = 21.sp),
    subhead = TextStyle(fontSize = 15.sp, lineHeight = 20.sp),
    footnote = TextStyle(fontSize = 13.sp, lineHeight = 18.sp, fontFeatureSettings = TNUM),
    caption = TextStyle(
        fontSize = 12.sp,
        lineHeight = 16.sp,
        letterSpacing = 0.1.sp,
        fontFeatureSettings = TNUM,
    ),
    mono = TextStyle(
        fontSize = 13.sp,
        lineHeight = 18.sp,
        fontWeight = FontWeight.Medium,
        fontFamily = FontFamily.Monospace,
    ),
    heroNumber = TextStyle(
        fontSize = 44.sp,
        lineHeight = 48.sp,
        fontWeight = FontWeight.SemiBold,
        letterSpacing = (-1.2).sp,
        fontFeatureSettings = TNUM,
    ),
    metric = TextStyle(
        fontSize = 28.sp,
        lineHeight = 32.sp,
        fontWeight = FontWeight.SemiBold,
        letterSpacing = (-0.6).sp,
        fontFeatureSettings = TNUM,
    ),
    numeric = TextStyle(fontSize = 17.sp, lineHeight = 22.sp, fontFeatureSettings = TNUM),
)

val LocalGaswType = staticCompositionLocalOf { GaswDefaultType }

// ------------------------------------------------------------------ WinUI 3 type
// Segoe UI-like: the platform sans-serif family (Roboto on Android) with Fluent's
// slightly tighter, semi-bold-headed hierarchy instead of the HarmonyOS Sans scale.
val WinUiFontFamily: FontFamily = FontFamily.SansSerif

private fun TextStyle.winUi(): TextStyle = copy(fontFamily = WinUiFontFamily)

val WinUiType = GaswType(
    largeTitle = GaswDefaultType.largeTitle.copy(
        fontSize = 30.sp,
        lineHeight = 36.sp,
        fontWeight = FontWeight.SemiBold,
        letterSpacing = (-0.2).sp,
    ).winUi(),
    title1 = GaswDefaultType.title1.copy(
        fontSize = 26.sp,
        lineHeight = 32.sp,
        fontWeight = FontWeight.SemiBold,
        letterSpacing = (-0.2).sp,
    ).winUi(),
    title2 = GaswDefaultType.title2.copy(
        fontSize = 21.sp,
        lineHeight = 27.sp,
        fontWeight = FontWeight.SemiBold,
        letterSpacing = (-0.1).sp,
    ).winUi(),
    headline = GaswDefaultType.headline.copy(
        fontSize = 16.sp,
        lineHeight = 21.sp,
        fontWeight = FontWeight.SemiBold,
        letterSpacing = (-0.05).sp,
    ).winUi(),
    body = GaswDefaultType.body.copy(
        fontSize = 15.sp,
        lineHeight = 20.sp,
        fontWeight = FontWeight.Normal,
    ).winUi(),
    callout = GaswDefaultType.callout.copy(fontSize = 14.sp, lineHeight = 19.sp).winUi(),
    subhead = GaswDefaultType.subhead.copy(fontSize = 13.sp, lineHeight = 18.sp).winUi(),
    footnote = GaswDefaultType.footnote.copy(fontSize = 12.sp, lineHeight = 16.sp).winUi(),
    caption = GaswDefaultType.caption.copy(fontSize = 11.sp, lineHeight = 14.sp, letterSpacing = 0.2.sp).winUi(),
    mono = GaswDefaultType.mono.copy(fontSize = 12.sp, lineHeight = 16.sp).winUi(),
    heroNumber = GaswDefaultType.heroNumber.copy(
        fontSize = 40.sp,
        lineHeight = 44.sp,
        fontWeight = FontWeight.SemiBold,
        letterSpacing = (-0.8).sp,
    ).winUi(),
    metric = GaswDefaultType.metric.copy(
        fontSize = 26.sp,
        lineHeight = 30.sp,
        fontWeight = FontWeight.SemiBold,
        letterSpacing = (-0.4).sp,
    ).winUi(),
    numeric = GaswDefaultType.numeric.copy(fontSize = 15.sp, lineHeight = 20.sp).winUi(),
)

/** Radius scale (DESIGN.md §3). */
object GaswRadius {
    val sm = 10.dp
    val md = 14.dp
    val lg = 20.dp
    val xl = 28.dp
}

/** Spacing scale (DESIGN.md §3). */
object GaswSpace {
    val x1 = 4.dp
    val x2 = 8.dp
    val x3 = 12.dp
    val x4 = 16.dp
    val x5 = 20.dp
    val x6 = 24.dp
    val x8 = 32.dp
    val x10 = 40.dp
    val gutter = 16.dp
    val cardPadding = 16.dp
    val compactPadding = 14.dp
}

val GaswShapes = Shapes(
    extraSmall = RoundedCornerShape(GaswRadius.sm),
    small = RoundedCornerShape(GaswRadius.md),
    medium = RoundedCornerShape(GaswRadius.lg),
    large = RoundedCornerShape(GaswRadius.xl),
    extraLarge = RoundedCornerShape(GaswRadius.xl),
)

/** Fluent corner scale: 8px cards, 4px controls. */
val WinUiShapes = Shapes(
    extraSmall = RoundedCornerShape(4.dp),
    small = RoundedCornerShape(6.dp),
    medium = RoundedCornerShape(8.dp),
    large = RoundedCornerShape(8.dp),
    extraLarge = RoundedCornerShape(8.dp),
)

/** 内置鸿蒙黑体（HarmonyOS Sans SC），保证各机型字形一致。 */
val HarmonySansFamily: FontFamily = FontFamily(
    Font(R.font.harmony_sans_regular, FontWeight.Normal),
    Font(R.font.harmony_sans_bold, FontWeight.Bold),
    Font(R.font.harmony_sans_bold, FontWeight.SemiBold),
    Font(R.font.harmony_sans_bold, FontWeight.Medium),
)
