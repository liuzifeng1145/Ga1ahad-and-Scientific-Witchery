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

/** 内置鸿蒙黑体（HarmonyOS Sans SC），保证各机型字形一致。 */
val HarmonySansFamily: FontFamily = FontFamily(
    Font(R.font.harmony_sans_regular, FontWeight.Normal),
    Font(R.font.harmony_sans_bold, FontWeight.Bold),
    Font(R.font.harmony_sans_bold, FontWeight.SemiBold),
    Font(R.font.harmony_sans_bold, FontWeight.Medium),
)
