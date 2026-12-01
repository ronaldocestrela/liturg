package com.example.ui.components

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilterChip
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.SegmentedButton
import androidx.compose.material3.SegmentedButtonDefaults
import androidx.compose.material3.SingleChoiceSegmentedButtonRow
import androidx.compose.material3.Surface
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.example.R
import com.example.data.model.LiturgicalColor
import com.example.data.preferences.UserPreferences
import com.example.ui.theme.AppThemeMode

@Composable
fun LiturgicalColorBadge(
    liturgicalColor: LiturgicalColor,
    modifier: Modifier = Modifier,
    onDarkImage: Boolean = false
) {
    val containerColor = if (onDarkImage) {
        Color.Black.copy(alpha = 0.45f)
    } else {
        MaterialTheme.colorScheme.surfaceContainerHigh
    }
    val textColor = if (onDarkImage) {
        Color(0xFFFFFBF2)
    } else {
        MaterialTheme.colorScheme.onSurface
    }

    Surface(
        shape = MaterialTheme.shapes.extraLarge,
        color = containerColor,
        modifier = modifier
    ) {
        Row(
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(8.dp),
            modifier = Modifier.padding(horizontal = 12.dp, vertical = 6.dp)
        ) {
            Box(
                modifier = Modifier
                    .size(10.dp)
                    .clip(CircleShape)
                    .background(liturgicalColor.badgeColor)
            )
            Text(
                text = "${stringResource(R.string.liturgy_color_prefix)} ${liturgicalColor.label}",
                style = MaterialTheme.typography.labelMedium,
                color = textColor
            )
        }
    }
}

@Composable
fun SacredOrnamentDivider(
    modifier: Modifier = Modifier
) {
    val gold = MaterialTheme.colorScheme.secondary.copy(alpha = 0.55f)
    Canvas(
        modifier = modifier
            .fillMaxWidth()
            .height(20.dp)
    ) {
        val midY = size.height / 2f
        val midX = size.width / 2f
        val crossHalfW = 5.dp.toPx()
        val crossHalfH = 7.dp.toPx()
        val gap = 14.dp.toPx()
        val stroke = 1.2.dp.toPx()

        // Left hairline
        drawLine(
            color = gold,
            start = Offset(0f, midY),
            end = Offset(midX - gap, midY),
            strokeWidth = stroke
        )
        // Right hairline
        drawLine(
            color = gold,
            start = Offset(midX + gap, midY),
            end = Offset(size.width, midY),
            strokeWidth = stroke
        )
        // Small Latin cross
        drawLine(
            color = gold,
            start = Offset(midX, midY - crossHalfH),
            end = Offset(midX, midY + crossHalfH),
            strokeWidth = 1.6.dp.toPx()
        )
        drawLine(
            color = gold,
            start = Offset(midX - crossHalfW, midY - crossHalfH * 0.28f),
            end = Offset(midX + crossHalfW, midY - crossHalfH * 0.28f),
            strokeWidth = 1.6.dp.toPx()
        )
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun SettingsBottomSheet(
    preferences: UserPreferences,
    onDismiss: () -> Unit,
    onSelectTextScale: (Float) -> Unit,
    onToggleHaptics: (Boolean) -> Unit,
    onSelectThemeMode: (AppThemeMode) -> Unit
) {
    ModalBottomSheet(
        onDismissRequest = onDismiss,
        containerColor = MaterialTheme.colorScheme.surfaceContainerLowest
    ) {
        Column(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 24.dp)
                .padding(bottom = 28.dp)
                .navigationBarsPadding(),
            verticalArrangement = Arrangement.spacedBy(20.dp)
        ) {
            Text(
                text = stringResource(R.string.settings_title),
                style = MaterialTheme.typography.headlineSmall,
                color = MaterialTheme.colorScheme.onSurface
            )

            // Font size selector
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(
                    text = stringResource(R.string.settings_text_size),
                    style = MaterialTheme.typography.titleSmall,
                    color = MaterialTheme.colorScheme.onSurface
                )
                val scales = listOf(
                    0.92f to "Pequeno",
                    1.0f to "Normal",
                    1.15f to "Grande",
                    1.3f to "Extra"
                )
                Row(
                    horizontalArrangement = Arrangement.spacedBy(8.dp),
                    modifier = Modifier.fillMaxWidth()
                ) {
                    scales.forEach { (scale, label) ->
                        val selected = kotlin.math.abs(preferences.textScale - scale) < 0.04f
                        FilterChip(
                            selected = selected,
                            onClick = { onSelectTextScale(scale) },
                            label = { Text(label) },
                            modifier = Modifier
                                .weight(1f)
                                .testTag("font_scale_$label")
                        )
                    }
                }
            }

            // Appearance selector
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(
                    text = stringResource(R.string.settings_theme),
                    style = MaterialTheme.typography.titleSmall,
                    color = MaterialTheme.colorScheme.onSurface
                )
                val modes = listOf(
                    AppThemeMode.SYSTEM to stringResource(R.string.settings_theme_system),
                    AppThemeMode.LIGHT to stringResource(R.string.settings_theme_light),
                    AppThemeMode.DARK to stringResource(R.string.settings_theme_dark)
                )
                SingleChoiceSegmentedButtonRow(modifier = Modifier.fillMaxWidth()) {
                    modes.forEachIndexed { index, (mode, label) ->
                        SegmentedButton(
                            selected = preferences.themeMode == mode,
                            onClick = { onSelectThemeMode(mode) },
                            shape = SegmentedButtonDefaults.itemShape(index = index, count = modes.size),
                            modifier = Modifier.testTag("theme_mode_${mode.name.lowercase()}")
                        ) {
                            Text(label, style = MaterialTheme.typography.labelMedium)
                        }
                    }
                }
            }

            // Haptics switch
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Column(
                    modifier = Modifier
                        .weight(1f)
                        .padding(end = 16.dp)
                ) {
                    Text(
                        text = stringResource(R.string.settings_haptics),
                        style = MaterialTheme.typography.titleSmall,
                        color = MaterialTheme.colorScheme.onSurface
                    )
                    Spacer(modifier = Modifier.height(2.dp))
                    Text(
                        text = stringResource(R.string.settings_haptics_subtitle),
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                }
                Switch(
                    checked = preferences.hapticsEnabled,
                    onCheckedChange = onToggleHaptics,
                    modifier = Modifier.testTag("haptics_switch")
                )
            }
        }
    }
}
