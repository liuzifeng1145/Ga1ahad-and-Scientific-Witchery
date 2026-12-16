package top.liuzifeng.gasw.ui.theme

import androidx.compose.animation.core.CubicBezierEasing
import androidx.compose.animation.core.Spring
import androidx.compose.animation.core.spring
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.LocalContentColor
import androidx.compose.material3.LocalTextStyle
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import top.liuzifeng.gasw.data.UiMode

/** Motion tokens (DESIGN.md §4). */
object GaswMotion {
    val standard = CubicBezierEasing(0.32f, 0.72f, 0f, 1f)
    const val standardMs = 280
    const val ringMs = 450
    const val sparkMs = 600
    val spring = spring<Float>(dampingRatio = 0.82f, stiffness = Spring.StiffnessMediumLow)
    val sheet = spring<Float>(dampingRatio = 0.9f, stiffness = Spring.StiffnessMediumLow)
}

private fun GaswColors.toScheme() = if (dark) {
    darkColorScheme(
        primary = accentA,
        onPrimary = Color.White,
        primaryContainer = accentA.copy(alpha = 0.18f),
        onPrimaryContainer = text,
        secondary = accentB,
        onSecondary = Color(0xFF04141A),
        background = bg,
        onBackground = text,
        surface = card,
        onSurface = text,
        surfaceVariant = card2,
        onSurfaceVariant = text2,
        outline = stroke,
        outlineVariant = sep,
        error = crit,
        onError = Color.White,
        scrim = Color.Black,
    )
} else {
    lightColorScheme(
        primary = accentA,
        onPrimary = Color.White,
        primaryContainer = accentA.copy(alpha = 0.12f),
        onPrimaryContainer = text,
        secondary = accentB,
        onSecondary = Color.White,
        background = bg,
        onBackground = text,
        surface = card,
        onSurface = text,
        surfaceVariant = card2,
        onSurfaceVariant = text2,
        outline = stroke,
        outlineVariant = sep,
        error = crit,
        onError = Color.White,
        scrim = Color.Black,
    )
}


private fun materialType(t: GaswType, f: FontFamily = HarmonySansFamily): Typography {
    val b = materialTypeBase(t)
    return b.copy(
        displayLarge = b.displayLarge.copy(fontFamily = f),
        displayMedium = b.displayMedium.copy(fontFamily = f),
        displaySmall = b.displaySmall.copy(fontFamily = f),
        headlineLarge = b.headlineLarge.copy(fontFamily = f),
        headlineMedium = b.headlineMedium.copy(fontFamily = f),
        headlineSmall = b.headlineSmall.copy(fontFamily = f),
        titleLarge = b.titleLarge.copy(fontFamily = f),
        titleMedium = b.titleMedium.copy(fontFamily = f),
        titleSmall = b.titleSmall.copy(fontFamily = f),
        bodyLarge = b.bodyLarge.copy(fontFamily = f),
        bodyMedium = b.bodyMedium.copy(fontFamily = f),
        bodySmall = b.bodySmall.copy(fontFamily = f),
        labelLarge = b.labelLarge.copy(fontFamily = f),
        labelMedium = b.labelMedium.copy(fontFamily = f),
        labelSmall = b.labelSmall.copy(fontFamily = f),
    )
}

private fun materialTypeBase(t: GaswType) = Typography(
    displayLarge = t.largeTitle,
    displayMedium = t.title1,
    displaySmall = t.title2,
    headlineLarge = t.title2,
    headlineMedium = t.title1,
    headlineSmall = t.title1,
    titleLarge = t.title2,
    titleMedium = t.headline,
    titleSmall = t.subhead,
    bodyLarge = t.body,
    bodyMedium = t.subhead,
    bodySmall = t.footnote,
    labelLarge = t.callout,
    labelMedium = t.footnote,
    labelSmall = t.caption,
)

/** Which of the two UI shells is active (standard design vs WinUI 3 / Fluent). */
val LocalUiMode = staticCompositionLocalOf { UiMode.STANDARD }

@Composable
fun GaswTheme(
    theme: top.liuzifeng.gasw.data.ThemeMode,
    uiMode: UiMode = UiMode.STANDARD,
    content: @Composable () -> Unit,
) {
    val winUi = uiMode == UiMode.WINUI3
    val dark = when (theme) {
        top.liuzifeng.gasw.data.ThemeMode.SYSTEM -> androidx.compose.foundation.isSystemInDarkTheme()
        top.liuzifeng.gasw.data.ThemeMode.LIGHT -> false
        // GASW is the special brand theme and the default; plain DARK is kept
        // for users who selected it before the brand mode existed.
        top.liuzifeng.gasw.data.ThemeMode.GASW,
        top.liuzifeng.gasw.data.ThemeMode.OLED,
        top.liuzifeng.gasw.data.ThemeMode.DARK -> true
    }
    val colors = if (winUi) {
        when {
            !dark -> WinUiLightColors
            theme == top.liuzifeng.gasw.data.ThemeMode.OLED -> WinUiOledColors
            else -> WinUiDarkColors
        }
    } else {
        when (theme) {
            top.liuzifeng.gasw.data.ThemeMode.OLED -> GaswOledColors
            top.liuzifeng.gasw.data.ThemeMode.LIGHT -> GaswLightColors
            top.liuzifeng.gasw.data.ThemeMode.SYSTEM ->
                if (androidx.compose.foundation.isSystemInDarkTheme()) GaswDarkColors else GaswLightColors
            top.liuzifeng.gasw.data.ThemeMode.GASW,
            top.liuzifeng.gasw.data.ThemeMode.DARK -> GaswDarkColors
        }
    }
    val type = if (winUi) WinUiType else GaswDefaultType
    val family = if (winUi) WinUiFontFamily else HarmonySansFamily
    CompositionLocalProvider(
        LocalGaswColors provides colors,
        LocalGaswType provides type,
        LocalUiMode provides uiMode,
        LocalContentColor provides colors.text,
        LocalTextStyle provides type.body.copy(color = colors.text, fontFamily = family),
    ) {
        MaterialTheme(
            colorScheme = colors.toScheme(),
            typography = materialType(type, family),
            shapes = if (winUi) WinUiShapes else GaswShapes,
            content = content,
        )
    }
}

object GaswTheme {
    val colors: GaswColors
        @Composable
        @ReadOnlyComposable
        get() = LocalGaswColors.current

    val type: GaswType
        @Composable
        @ReadOnlyComposable
        get() = LocalGaswType.current

    val uiMode: UiMode
        @Composable
        @ReadOnlyComposable
        get() = LocalUiMode.current

    val isWinUi: Boolean
        @Composable
        @ReadOnlyComposable
        get() = LocalUiMode.current == UiMode.WINUI3
}

/** Text/icon colour that sits on [GaswColors.accentA] in the active UI mode. */
@Composable
fun accentContentColor(): Color {
    val colors = GaswTheme.colors
    return if (GaswTheme.uiMode == UiMode.WINUI3) {
        if (colors.dark) Color(0xFF00131F) else Color.White
    } else {
        Color.White
    }
}

/** One physical pixel, the only kind of hairline this app draws. */
@Composable
fun hairline(): Dp = with(LocalDensity.current) { (1f / density).dp }

/** Secondary text style helper: apply a colour and keep the token style. */
@Composable
fun TextStyle.tinted(color: Color): TextStyle = copy(color = color)
