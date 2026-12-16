package top.liuzifeng.gasw.ui.components

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.interaction.FocusInteraction
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import top.liuzifeng.gasw.data.UiMode
import top.liuzifeng.gasw.ui.theme.GaswTheme
import top.liuzifeng.gasw.ui.theme.hairline

/**
 * Inset text field: 12 radius, `fill` background, accent focus ring. Matches the
 * grouped-list language instead of Material's filled/outlined looks.
 */
@Composable
fun GaswTextField(
    value: String,
    onValueChange: (String) -> Unit,
    placeholder: String,
    modifier: Modifier = Modifier,
    keyboardType: KeyboardType = KeyboardType.Text,
    imeAction: ImeAction = ImeAction.Done,
    singleLine: Boolean = true,
    enabled: Boolean = true,
    leadingIcon: ImageVector? = null,
    trailing: (@Composable () -> Unit)? = null,
) {
    val colors = GaswTheme.colors
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    var focused by remember { mutableStateOf(false) }
    val shape = RoundedCornerShape(if (winui) 4.dp else 12.dp)
    val interaction = remember { MutableInteractionSource() }

    LaunchedEffect(interaction) {
        interaction.interactions.collect { event ->
            when (event) {
                is FocusInteraction.Focus -> focused = true
                is FocusInteraction.Unfocus -> focused = false
                else -> Unit
            }
        }
    }

    BasicTextField(
        value = value,
        onValueChange = onValueChange,
        enabled = enabled,
        singleLine = singleLine,
        textStyle = GaswTheme.type.body.copy(color = colors.text),
        cursorBrush = SolidColor(colors.accentA),
        keyboardOptions = KeyboardOptions(keyboardType = keyboardType, imeAction = imeAction),
        interactionSource = interaction,
        modifier = modifier.fillMaxWidth(),
        decorationBox = { innerTextField ->
            Row(
                Modifier
                    .fillMaxWidth()
                    .heightIn(min = if (winui) 44.dp else 50.dp)
                    .clip(shape)
                    .background(colors.fill)
                    .border(
                        width = if (focused) 1.dp else if (winui) 1.dp else hairline(),
                        color = if (focused) colors.accentA else if (winui) colors.stroke else colors.stroke,
                        shape = shape,
                    )
                    .padding(horizontal = if (winui) 12.dp else 14.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                if (leadingIcon != null) {
                    Icon(leadingIcon, null, tint = colors.text3, modifier = Modifier.size(18.dp))
                    Spacer(Modifier.width(10.dp))
                }
                Box(Modifier.weight(1f)) {
                    if (value.isEmpty()) {
                        Text(placeholder, style = GaswTheme.type.body, color = colors.text3, maxLines = 1)
                    }
                    innerTextField()
                }
                if (trailing != null) {
                    Spacer(Modifier.width(8.dp))
                    trailing()
                }
            }
        },
    )
}

/** Search field for the sensor catalogue. */
@Composable
fun GaswSearchField(
    value: String,
    onValueChange: (String) -> Unit,
    placeholder: String,
    modifier: Modifier = Modifier,
    clearDescription: String? = null,
    onClear: (() -> Unit)? = null,
) {
    val colors = GaswTheme.colors
    GaswTextField(
        value = value,
        onValueChange = onValueChange,
        placeholder = placeholder,
        modifier = modifier,
        keyboardType = KeyboardType.Text,
        imeAction = ImeAction.Search,
        leadingIcon = GaswIcons.Search,
        trailing = {
            if (value.isNotEmpty() && onClear != null) {
                Box(
                    Modifier
                        .size(22.dp)
                        .clip(RoundedCornerShape(999.dp))
                        .background(colors.text3.copy(alpha = 0.25f))
                        .padding(4.dp),
                    contentAlignment = Alignment.Center,
                ) {
                    Icon(
                        GaswIcons.Close,
                        contentDescription = clearDescription,
                        tint = colors.bg,
                        modifier = Modifier.size(13.dp),
                    )
                }
            }
        },
    )
}

/** Small caption label placed above a field. */
@Composable
fun FieldLabel(text: String, modifier: Modifier = Modifier) {
    val winui = GaswTheme.uiMode == UiMode.WINUI3
    Text(
        text = if (winui) text else text.uppercase(),
        style = if (winui) {
            GaswTheme.type.footnote.copy(fontWeight = androidx.compose.ui.text.font.FontWeight.Medium)
        } else {
            GaswTheme.type.caption.copy(letterSpacing = 0.6.sp)
        },
        color = GaswTheme.colors.text2,
        modifier = modifier.padding(start = 2.dp, bottom = 6.dp),
    )
}

@Composable
fun InlineUnit(text: String, color: Color = GaswTheme.colors.text3) {
    Text(text, style = GaswTheme.type.callout, color = color)
}
