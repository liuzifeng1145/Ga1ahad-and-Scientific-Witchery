package top.liuzifeng.gasw.ui.theme

import androidx.compose.runtime.Immutable
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.graphics.Color

/**
 * Design tokens from DESIGN.md §1. Dark is the primary theme; light is a real theme,
 * not a filter. Series colours stay semantically stable across themes.
 */
@Immutable
data class GaswColors(
    val dark: Boolean,
    val bg: Color,
    val bg2: Color,
    val card: Color,
    val card2: Color,
    val stroke: Color,
    val text: Color,
    val text2: Color,
    val text3: Color,
    val sep: Color,
    val fill: Color,
    val accentA: Color,
    val accentB: Color,
    val ok: Color,
    val warn: Color,
    val crit: Color,
    val cpu: Color,
    val gpu: Color,
    val mem: Color,
    val storage: Color,
    val netDown: Color,
    val netUp: Color,
    val temp: Color,
    val fan: Color,
)

val GaswDarkColors = GaswColors(
    dark = true,
    bg = Color(0xFF08110D),
    bg2 = Color(0xFF0D1713),
    card = Color(0xFF141D18),
    card2 = Color(0xFF1A2620),
    stroke = Color(0x13FFFFFF),
    text = Color(0xFFF4F5F2),
    text2 = Color(0xFF9AA8A0),
    text3 = Color(0xFF66756D),
    sep = Color(0x14FFFFFF),
    fill = Color(0x0FFFFFFF),
    accentA = Color(0xFF5EEAD4),
    accentB = Color(0xFFE7C27A),
    ok = Color(0xFF30D158),
    warn = Color(0xFFFFD60A),
    crit = Color(0xFFFF453A),
    cpu = Color(0xFF5EEAD4),
    gpu = Color(0xFF7DD3FC),
    mem = Color(0xFFE7C27A),
    storage = Color(0xFF93C5FD),
    netDown = Color(0xFFFBBF24),
    netUp = Color(0xFFF472B6),
    temp = Color(0xFFFB7185),
    fan = Color(0xFF94A3B8),
)

val GaswOledColors = GaswColors(
    dark = true,
    // True OLED: the page background is pure black; cards stay near-black so
    // contrast and the GASW gold/emerald accents remain readable.
    bg = Color(0xFF000000),
    bg2 = Color(0xFF000000),
    card = Color(0xFF080B09),
    card2 = Color(0xFF0D1210),
    stroke = Color(0x18FFFFFF),
    text = Color(0xFFF4F5F2),
    text2 = Color(0xFF9AA8A0),
    text3 = Color(0xFF66756D),
    sep = Color(0x1AFFFFFF),
    fill = Color(0x14FFFFFF),
    accentA = Color(0xFF5EEAD4),
    accentB = Color(0xFFE7C27A),
    ok = Color(0xFF30D158),
    warn = Color(0xFFFFD60A),
    crit = Color(0xFFFF453A),
    cpu = Color(0xFF5EEAD4),
    gpu = Color(0xFF7DD3FC),
    mem = Color(0xFFE7C27A),
    storage = Color(0xFF93C5FD),
    netDown = Color(0xFFFBBF24),
    netUp = Color(0xFFF472B6),
    temp = Color(0xFFFB7185),
    fan = Color(0xFF94A3B8),
)

val GaswLightColors = GaswColors(
    dark = false,
    bg = Color(0xFFF2F2F7),
    bg2 = Color(0xFFFFFFFF),
    card = Color(0xFFFFFFFF),
    card2 = Color(0xFFF7F7FA),
    stroke = Color(0x11000000),
    text = Color(0xFF0B0C10),
    text2 = Color(0xFF6B7280),
    text3 = Color(0xFF9CA3AF),
    sep = Color(0x333C3C43),
    fill = Color(0x1F787880),
    accentA = Color(0xFF0F766E),
    accentB = Color(0xFFA16207),
    ok = Color(0xFF248A3D),
    warn = Color(0xFFB25000),
    crit = Color(0xFFD70015),
    cpu = Color(0xFF0F766E),
    gpu = Color(0xFF0369A1),
    mem = Color(0xFFA16207),
    storage = Color(0xFF2563EB),
    netDown = Color(0xFFB45309),
    netUp = Color(0xFFBE185D),
    temp = Color(0xFFE11D48),
    fan = Color(0xFF475569),
)

val LocalGaswColors = staticCompositionLocalOf { GaswDarkColors }

/**
 * WinUI 3 (Fluent) palette. Mica-like translucent cards sit on the app's gradient
 * backdrop; accent is WinUI blue: #60CDFF in dark, #005FB8 in light. These are used
 * only by the second (WinUI 3) UI mode and never by the standard design.
 */
val WinUiDarkColors = GaswColors(
    dark = true,
    bg = Color(0xFF17191D),
    bg2 = Color(0xFF20242A),
    card = Color(0xE62B3036),
    card2 = Color(0xE6353A41),
    stroke = Color(0x1FFFFFFF),
    text = Color(0xFFF5F5F5),
    text2 = Color(0xFFC9C9C9),
    text3 = Color(0xFF9A9A9A),
    sep = Color(0x24FFFFFF),
    fill = Color(0x14FFFFFF),
    accentA = Color(0xFF60CDFF),
    accentB = Color(0xFF9BD5FF),
    ok = Color(0xFF6CCB5F),
    warn = Color(0xFFFFD60A),
    crit = Color(0xFFFF6B6B),
    cpu = Color(0xFF60CDFF),
    gpu = Color(0xFFB4A7FF),
    mem = Color(0xFF9BD5FF),
    storage = Color(0xFF7FDBFF),
    netDown = Color(0xFFFFB86B),
    netUp = Color(0xFFFF8FCF),
    temp = Color(0xFFFF8A8A),
    fan = Color(0xFFB0B0B0),
)

/** WinUI 3 dark on pure black for the "OLED" colour theme. */
val WinUiOledColors = WinUiDarkColors.copy(
    bg = Color(0xFF000000),
    bg2 = Color(0xFF000000),
    card = Color(0xE6101012),
    card2 = Color(0xE61A1A1C),
)

val WinUiLightColors = GaswColors(
    dark = false,
    bg = Color(0xFFF3F3F3),
    bg2 = Color(0xFFFFFFFF),
    card = Color(0xE6FFFFFF),
    card2 = Color(0xE6F7F7F7),
    stroke = Color(0x16000000),
    text = Color(0xFF1A1A1A),
    text2 = Color(0xFF5C5C5C),
    text3 = Color(0xFF8A8A8A),
    sep = Color(0x1F000000),
    fill = Color(0x0F000000),
    accentA = Color(0xFF005FB8),
    accentB = Color(0xFF0F6CBD),
    ok = Color(0xFF0F7B0F),
    warn = Color(0xFF9D5D00),
    crit = Color(0xFFC42B1C),
    cpu = Color(0xFF005FB8),
    gpu = Color(0xFF7A4FD8),
    mem = Color(0xFF0F6CBD),
    storage = Color(0xFF2B7CD3),
    netDown = Color(0xFFB45309),
    netUp = Color(0xFFBE185D),
    temp = Color(0xFFD13438),
    fan = Color(0xFF5C5C5C),
)
