package com.example.ui.theme

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Shapes
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp

private val LightColorScheme = lightColorScheme(
    primary = LiturgicalBurgundy,
    onPrimary = Color(0xFFFFFDF9),
    primaryContainer = BurgundyContainer,
    onPrimaryContainer = OnBurgundyContainer,
    secondary = AntiqueGold,
    onSecondary = Color(0xFFFFFDF9),
    secondaryContainer = GoldContainer,
    onSecondaryContainer = OnGoldContainer,
    tertiary = LiturgicalGreen,
    onTertiary = Color(0xFFFFFDF9),
    tertiaryContainer = LiturgicalGreenContainer,
    onTertiaryContainer = OnLiturgicalGreenContainer,
    background = ParchmentBackground,
    onBackground = DeepInk,
    surface = ParchmentSurface,
    onSurface = DeepInk,
    surfaceVariant = ParchmentSurfaceHigh,
    onSurfaceVariant = WarmMutedInk,
    surfaceContainerLowest = ParchmentSurfaceLow,
    surfaceContainerLow = ParchmentBackground,
    surfaceContainer = ParchmentSurface,
    surfaceContainerHigh = ParchmentSurfaceHigh,
    outline = SoftParchmentOutline,
    outlineVariant = SubtleParchmentDivider
)

private val DarkColorScheme = darkColorScheme(
    primary = VespersBurgundy,
    onPrimary = VespersOnBurgundy,
    primaryContainer = VespersBurgundyContainer,
    onPrimaryContainer = VespersOnBurgundyContainer,
    secondary = VespersGold,
    onSecondary = VespersOnGold,
    secondaryContainer = VespersGoldContainer,
    onSecondaryContainer = VespersOnGoldContainer,
    tertiary = VespersGreen,
    onTertiary = VespersOnGreen,
    tertiaryContainer = VespersGreenContainer,
    onTertiaryContainer = VespersOnGreenContainer,
    background = VespersBackground,
    onBackground = CandlelightText,
    surface = VespersSurface,
    onSurface = CandlelightText,
    surfaceVariant = VespersSurfaceHigh,
    onSurfaceVariant = CandlelightMuted,
    surfaceContainerLowest = VespersBackground,
    surfaceContainerLow = VespersSurfaceLow,
    surfaceContainer = VespersSurface,
    surfaceContainerHigh = VespersSurfaceHigh,
    outline = VespersOutline,
    outlineVariant = Color(0xFF332B24)
)

val OremusShapes = Shapes(
    extraSmall = RoundedCornerShape(8.dp),
    small = RoundedCornerShape(12.dp),
    medium = RoundedCornerShape(18.dp),
    large = RoundedCornerShape(24.dp),
    extraLarge = RoundedCornerShape(32.dp)
)

enum class AppThemeMode {
    SYSTEM, LIGHT, DARK
}

@Composable
fun OremusTheme(
    themeMode: AppThemeMode = AppThemeMode.SYSTEM,
    content: @Composable () -> Unit
) {
    val darkTheme = when (themeMode) {
        AppThemeMode.SYSTEM -> isSystemInDarkTheme()
        AppThemeMode.LIGHT -> false
        AppThemeMode.DARK -> true
    }
    val colorScheme = if (darkTheme) DarkColorScheme else LightColorScheme

    MaterialTheme(
        colorScheme = colorScheme,
        typography = Typography,
        shapes = OremusShapes,
        content = content
    )
}
