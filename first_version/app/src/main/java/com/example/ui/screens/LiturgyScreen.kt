package com.example.ui.screens

import android.content.Context
import android.content.Intent
import androidx.compose.animation.AnimatedContent
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.togetherWith
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material.icons.automirrored.filled.ArrowForward
import androidx.compose.material.icons.automirrored.filled.KeyboardArrowRight
import androidx.compose.material.icons.filled.AutoAwesome
import androidx.compose.material.icons.filled.MenuBook
import androidx.compose.material.icons.filled.Refresh
import androidx.compose.material.icons.filled.Share
import androidx.compose.material.icons.filled.Tune
import androidx.compose.material.icons.outlined.AutoStories
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.FilledTonalIconButton
import androidx.compose.material3.FilterChip
import androidx.compose.material3.FilterChipDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.IconButtonDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.font.FontStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.withStyle
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.example.R
import com.example.data.model.DailyLiturgy
import com.example.data.model.LiturgyTab
import com.example.data.model.MysterySet
import com.example.ui.components.LiturgicalColorBadge
import com.example.ui.components.SacredOrnamentDivider
import com.example.ui.theme.CormorantGaramondFontFamily
import com.example.ui.viewmodel.LiturgyUiState

@Composable
fun LiturgyScreen(
    uiState: LiturgyUiState,
    todayMysterySet: MysterySet,
    textScale: Float,
    onSelectDayOffset: (Int) -> Unit,
    onRefresh: () -> Unit,
    onSelectTab: (LiturgyTab) -> Unit,
    onQuickStartTodayRosary: () -> Unit,
    onOpenSettings: () -> Unit,
    modifier: Modifier = Modifier
) {
    val context = LocalContext.current

    Box(
        modifier = modifier
            .fillMaxSize()
            .background(MaterialTheme.colorScheme.background),
        contentAlignment = Alignment.TopCenter
    ) {
        when (uiState) {
            is LiturgyUiState.Loading -> {
                Column(
                    modifier = Modifier.fillMaxSize(),
                    verticalArrangement = Arrangement.Center,
                    horizontalAlignment = Alignment.CenterHorizontally
                ) {
                    CircularProgressIndicator(
                        color = MaterialTheme.colorScheme.primary,
                        strokeWidth = 2.5.dp
                    )
                    Spacer(modifier = Modifier.height(16.dp))
                    Text(
                        text = "Preparando a Liturgia do Dia...",
                        style = MaterialTheme.typography.titleMedium,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                }
            }

            is LiturgyUiState.Success -> {
                val liturgy = uiState.liturgy
                val availableTabs = buildList {
                    add(LiturgyTab.FIRST_READING)
                    add(LiturgyTab.PSALM)
                    if (liturgy.secondReading != null) add(LiturgyTab.SECOND_READING)
                    add(LiturgyTab.GOSPEL)
                    add(LiturgyTab.PRAYERS)
                }

                LazyColumn(
                    modifier = Modifier
                        .fillMaxSize()
                        .widthIn(max = 720.dp),
                    contentPadding = PaddingValues(bottom = 32.dp)
                ) {
                    // Editorial Stained-Glass Hero Banner
                    item(key = "hero") {
                        LiturgyHeroBanner(
                            liturgy = liturgy,
                            dayOffset = uiState.dayOffset,
                            onPreviousDay = { onSelectDayOffset(uiState.dayOffset - 1) },
                            onNextDay = { onSelectDayOffset(uiState.dayOffset + 1) },
                            onJumpToday = { onSelectDayOffset(0) },
                            onOpenSettings = onOpenSettings,
                            onRefresh = onRefresh
                        )
                    }

                    // Contextual shortcut to Today's Rosary
                    item(key = "today_rosary_shortcut") {
                        TodayRosaryQuickCard(
                            mysterySet = todayMysterySet,
                            onClick = onQuickStartTodayRosary,
                            modifier = Modifier.padding(horizontal = 16.dp, vertical = 14.dp)
                        )
                    }

                    // Reading Tabs
                    item(key = "reading_tabs") {
                        LazyRow(
                            contentPadding = PaddingValues(horizontal = 16.dp),
                            horizontalArrangement = Arrangement.spacedBy(8.dp),
                            modifier = Modifier.padding(bottom = 14.dp)
                        ) {
                            items(availableTabs, key = { it.name }) { tab ->
                                val selected = tab == uiState.selectedTab
                                FilterChip(
                                    selected = selected,
                                    onClick = { onSelectTab(tab) },
                                    label = {
                                        Text(
                                            text = tab.label,
                                            style = MaterialTheme.typography.labelLarge
                                        )
                                    },
                                    colors = FilterChipDefaults.filterChipColors(
                                        selectedContainerColor = MaterialTheme.colorScheme.primary,
                                        selectedLabelColor = MaterialTheme.colorScheme.onPrimary,
                                        containerColor = MaterialTheme.colorScheme.surfaceContainerLowest
                                    ),
                                    border = FilterChipDefaults.filterChipBorder(
                                        enabled = true,
                                        selected = selected,
                                        borderColor = MaterialTheme.colorScheme.outlineVariant
                                    ),
                                    modifier = Modifier.testTag("liturgy_tab_${tab.name.lowercase()}")
                                )
                            }
                        }
                    }

                    // Reading Content Card
                    item(key = "reading_content") {
                        AnimatedContent(
                            targetState = uiState.selectedTab,
                            transitionSpec = { fadeIn() togetherWith fadeOut() },
                            label = "liturgy_tab_transition"
                        ) { currentTab ->
                            LiturgyReadingCard(
                                liturgy = liturgy,
                                selectedTab = currentTab,
                                textScale = textScale,
                                onShare = { shareLiturgySection(context, liturgy, currentTab) },
                                modifier = Modifier.padding(horizontal = 16.dp)
                            )
                        }
                    }

                    // Daily Meditation Card
                    item(key = "meditation") {
                        MeditationCard(
                            meditation = liturgy.meditation,
                            textScale = textScale,
                            modifier = Modifier.padding(horizontal = 16.dp, vertical = 16.dp)
                        )
                    }
                }
            }
        }
    }
}

@Composable
private fun LiturgyHeroBanner(
    liturgy: DailyLiturgy,
    dayOffset: Int,
    onPreviousDay: () -> Unit,
    onNextDay: () -> Unit,
    onJumpToday: () -> Unit,
    onOpenSettings: () -> Unit,
    onRefresh: () -> Unit
) {
    Box(
        modifier = Modifier
            .fillMaxWidth()
            .height(308.dp)
    ) {
        Image(
            painter = painterResource(id = R.drawable.img_liturgy_hero),
            contentDescription = stringResource(R.string.cd_liturgy_hero),
            contentScale = ContentScale.Crop,
            modifier = Modifier.fillMaxSize()
        )
        Box(
            modifier = Modifier
                .fillMaxSize()
                .background(
                    Brush.verticalGradient(
                        colors = listOf(
                            Color(0xA6190B0E),
                            Color(0x661E1014),
                            Color(0xE81C0E11)
                        )
                    )
                )
        )

        Column(
            modifier = Modifier
                .fillMaxSize()
                .statusBarsPadding()
                .padding(horizontal = 16.dp, vertical = 12.dp),
            verticalArrangement = Arrangement.SpaceBetween
        ) {
            // Top bar inside hero
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    LiturgicalColorBadge(
                        liturgicalColor = liturgy.liturgicalColor,
                        onDarkImage = true
                    )
                    Surface(
                        shape = MaterialTheme.shapes.extraLarge,
                        color = Color.Black.copy(alpha = 0.36f)
                    ) {
                        Text(
                            text = if (liturgy.isLiveSource) {
                                stringResource(R.string.liturgy_online_badge)
                            } else {
                                stringResource(R.string.liturgy_offline_badge)
                            },
                            style = MaterialTheme.typography.labelSmall,
                            color = Color(0xFFF3E2BC),
                            modifier = Modifier.padding(horizontal = 10.dp, vertical = 5.dp)
                        )
                    }
                }

                Row(horizontalArrangement = Arrangement.spacedBy(4.dp)) {
                    IconButton(
                        onClick = onRefresh,
                        modifier = Modifier.testTag("liturgy_refresh_button")
                    ) {
                        Icon(
                            imageVector = Icons.Filled.Refresh,
                            contentDescription = stringResource(R.string.liturgy_retry),
                            tint = Color(0xFFFFF8EC)
                        )
                    }
                    IconButton(
                        onClick = onOpenSettings,
                        modifier = Modifier.testTag("open_settings_button")
                    ) {
                        Icon(
                            imageVector = Icons.Filled.Tune,
                            contentDescription = stringResource(R.string.cd_settings),
                            tint = Color(0xFFFFF8EC)
                        )
                    }
                }
            }

            // Center-Bottom Celebration Title & Date Navigator
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(
                    text = "${liturgy.dayOfWeekLabel} • ${liturgy.formattedDate}",
                    style = MaterialTheme.typography.labelLarge,
                    color = Color(0xFFEBD197)
                )
                Text(
                    text = liturgy.celebrationTitle,
                    style = MaterialTheme.typography.headlineLarge,
                    color = Color(0xFFFFFBF4),
                    maxLines = 2
                )

                // Day navigation controls
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.SpaceBetween
                ) {
                    Row(
                        verticalAlignment = Alignment.CenterVertically,
                        horizontalArrangement = Arrangement.spacedBy(6.dp)
                    ) {
                        FilledTonalIconButton(
                            onClick = onPreviousDay,
                            colors = IconButtonDefaults.filledTonalIconButtonColors(
                                containerColor = Color.White.copy(alpha = 0.16f),
                                contentColor = Color(0xFFFFFBF4)
                            ),
                            modifier = Modifier.testTag("liturgy_prev_day_button")
                        ) {
                            Icon(
                                imageVector = Icons.AutoMirrored.Filled.ArrowBack,
                                contentDescription = stringResource(R.string.cd_previous_day)
                            )
                        }
                        FilledTonalIconButton(
                            onClick = onNextDay,
                            colors = IconButtonDefaults.filledTonalIconButtonColors(
                                containerColor = Color.White.copy(alpha = 0.16f),
                                contentColor = Color(0xFFFFFBF4)
                            ),
                            modifier = Modifier.testTag("liturgy_next_day_button")
                        ) {
                            Icon(
                                imageVector = Icons.AutoMirrored.Filled.ArrowForward,
                                contentDescription = stringResource(R.string.cd_next_day)
                            )
                        }
                    }

                    if (dayOffset != 0) {
                        TextButton(
                            onClick = onJumpToday,
                            modifier = Modifier.testTag("liturgy_today_button")
                        ) {
                            Text(
                                text = "Voltar para Hoje",
                                style = MaterialTheme.typography.labelLarge,
                                color = Color(0xFFEBD197)
                            )
                        }
                    } else {
                        Surface(
                            shape = MaterialTheme.shapes.extraLarge,
                            color = Color(0x38EBD197)
                        ) {
                            Text(
                                text = stringResource(R.string.liturgy_today),
                                style = MaterialTheme.typography.labelMedium,
                                color = Color(0xFFFFF5DC),
                                modifier = Modifier.padding(horizontal = 12.dp, vertical = 6.dp)
                            )
                        }
                    }
                }
            }
        }
    }
}

@Composable
private fun TodayRosaryQuickCard(
    mysterySet: MysterySet,
    onClick: () -> Unit,
    modifier: Modifier = Modifier
) {
    Card(
        onClick = onClick,
        shape = MaterialTheme.shapes.large,
        colors = CardDefaults.cardColors(
            containerColor = MaterialTheme.colorScheme.secondaryContainer.copy(alpha = 0.65f)
        ),
        border = BorderStroke(1.dp, MaterialTheme.colorScheme.secondary.copy(alpha = 0.25f)),
        modifier = modifier
            .fillMaxWidth()
            .testTag("liturgy_quick_rosary_card")
    ) {
        Row(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 16.dp, vertical = 14.dp),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.SpaceBetween
        ) {
            Row(
                verticalAlignment = Alignment.CenterVertically,
                modifier = Modifier.weight(1f)
            ) {
                Surface(
                    shape = MaterialTheme.shapes.medium,
                    color = MaterialTheme.colorScheme.primary,
                    modifier = Modifier.size(44.dp)
                ) {
                    Box(contentAlignment = Alignment.Center) {
                        Icon(
                            imageVector = Icons.Filled.AutoAwesome,
                            contentDescription = null,
                            tint = MaterialTheme.colorScheme.onPrimary,
                            modifier = Modifier.size(22.dp)
                        )
                    }
                }
                Spacer(modifier = Modifier.width(14.dp))
                Column {
                    Text(
                        text = "TERÇO DE HOJE • ${mysterySet.daysLabel.uppercase()}",
                        style = MaterialTheme.typography.labelSmall,
                        color = MaterialTheme.colorScheme.primary
                    )
                    Text(
                        text = mysterySet.title,
                        style = MaterialTheme.typography.titleLarge,
                        color = MaterialTheme.colorScheme.onSurface
                    )
                }
            }
            Icon(
                imageVector = Icons.AutoMirrored.Filled.KeyboardArrowRight,
                contentDescription = stringResource(R.string.rosary_start),
                tint = MaterialTheme.colorScheme.primary
            )
        }
    }
}

@Composable
private fun LiturgyReadingCard(
    liturgy: DailyLiturgy,
    selectedTab: LiturgyTab,
    textScale: Float,
    onShare: () -> Unit,
    modifier: Modifier = Modifier
) {
    val bodyFontSize = (17f * textScale).sp
    val bodyLineHeight = (29f * textScale).sp

    Card(
        shape = MaterialTheme.shapes.large,
        colors = CardDefaults.cardColors(
            containerColor = MaterialTheme.colorScheme.surfaceContainerLowest
        ),
        border = BorderStroke(1.dp, MaterialTheme.colorScheme.outlineVariant),
        elevation = CardDefaults.cardElevation(defaultElevation = 1.dp),
        modifier = modifier.fillMaxWidth()
    ) {
        Column(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 22.dp, vertical = 22.dp)
        ) {
            when (selectedTab) {
                LiturgyTab.FIRST_READING -> {
                    ReadingHeaderRow(
                        kicker = "PRIMEIRA LEITURA",
                        reference = liturgy.firstReading.reference,
                        title = liturgy.firstReading.title,
                        onShare = onShare
                    )
                    SacredOrnamentDivider(modifier = Modifier.padding(vertical = 12.dp))
                    DropCapScriptureText(
                        text = liturgy.firstReading.text,
                        fontSizeSp = bodyFontSize.value,
                        lineHeightSp = bodyLineHeight.value
                    )
                    Spacer(modifier = Modifier.height(20.dp))
                    LiturgicalAcclamationBox(
                        prompt = stringResource(R.string.liturgy_word_of_lord),
                        response = stringResource(R.string.liturgy_thanks_be_to_god)
                    )
                }

                LiturgyTab.PSALM -> {
                    ReadingHeaderRow(
                        kicker = "SALMO RESPONSORIAL",
                        reference = liturgy.psalm.reference,
                        title = "Responso e Estrofes",
                        onShare = onShare
                    )
                    Spacer(modifier = Modifier.height(14.dp))
                    Surface(
                        shape = MaterialTheme.shapes.medium,
                        color = MaterialTheme.colorScheme.primaryContainer.copy(alpha = 0.55f),
                        modifier = Modifier.fillMaxWidth()
                    ) {
                        Column(modifier = Modifier.padding(16.dp)) {
                            Text(
                                text = "REFRÃO",
                                style = MaterialTheme.typography.labelSmall,
                                color = MaterialTheme.colorScheme.primary
                            )
                            Spacer(modifier = Modifier.height(4.dp))
                            Text(
                                text = "— ${liturgy.psalm.refrain}",
                                style = MaterialTheme.typography.headlineSmall.copy(
                                    fontStyle = FontStyle.Italic,
                                    fontSize = (20f * textScale).sp,
                                    lineHeight = (28f * textScale).sp
                                ),
                                color = MaterialTheme.colorScheme.onPrimaryContainer
                            )
                        }
                    }
                    Spacer(modifier = Modifier.height(16.dp))
                    Text(
                        text = liturgy.psalm.text,
                        style = MaterialTheme.typography.bodyLarge.copy(
                            fontSize = bodyFontSize,
                            lineHeight = bodyLineHeight
                        ),
                        color = MaterialTheme.colorScheme.onSurface
                    )
                }

                LiturgyTab.SECOND_READING -> {
                    val second = liturgy.secondReading
                    if (second != null) {
                        ReadingHeaderRow(
                            kicker = "SEGUNDA LEITURA",
                            reference = second.reference,
                            title = second.title,
                            onShare = onShare
                        )
                        SacredOrnamentDivider(modifier = Modifier.padding(vertical = 12.dp))
                        DropCapScriptureText(
                            text = second.text,
                            fontSizeSp = bodyFontSize.value,
                            lineHeightSp = bodyLineHeight.value
                        )
                        Spacer(modifier = Modifier.height(20.dp))
                        LiturgicalAcclamationBox(
                            prompt = stringResource(R.string.liturgy_word_of_lord),
                            response = stringResource(R.string.liturgy_thanks_be_to_god)
                        )
                    }
                }

                LiturgyTab.GOSPEL -> {
                    ReadingHeaderRow(
                        kicker = "SANTO EVANGELHO",
                        reference = liturgy.gospel.reference,
                        title = liturgy.gospel.title,
                        onShare = onShare
                    )
                    Spacer(modifier = Modifier.height(8.dp))
                    Text(
                        text = "— Glória a vós, Senhor.",
                        style = MaterialTheme.typography.bodyMedium.copy(fontStyle = FontStyle.Italic),
                        color = MaterialTheme.colorScheme.secondary
                    )
                    SacredOrnamentDivider(modifier = Modifier.padding(vertical = 12.dp))
                    DropCapScriptureText(
                        text = liturgy.gospel.text,
                        fontSizeSp = bodyFontSize.value,
                        lineHeightSp = bodyLineHeight.value
                    )
                    Spacer(modifier = Modifier.height(20.dp))
                    LiturgicalAcclamationBox(
                        prompt = stringResource(R.string.liturgy_word_of_salvation),
                        response = stringResource(R.string.liturgy_glory_to_you_lord)
                    )
                }

                LiturgyTab.PRAYERS -> {
                    ReadingHeaderRow(
                        kicker = "ORAÇÕES DA MISSA",
                        reference = liturgy.formattedDate,
                        title = "Antífonas e Coleta",
                        onShare = onShare
                    )
                    SacredOrnamentDivider(modifier = Modifier.padding(vertical = 12.dp))
                    PrayerSubsection("Antífona de Entrada", liturgy.prayers.entranceAntiphon, bodyFontSize.value, bodyLineHeight.value)
                    PrayerSubsection("Oração do Dia (Coleta)", liturgy.prayers.collect, bodyFontSize.value, bodyLineHeight.value)
                    PrayerSubsection("Sobre as Oferendas", liturgy.prayers.offerings, bodyFontSize.value, bodyLineHeight.value)
                    PrayerSubsection("Antífona da Comunhão", liturgy.prayers.communionAntiphon, bodyFontSize.value, bodyLineHeight.value)
                    PrayerSubsection("Depois da Comunhão", liturgy.prayers.afterCommunion, bodyFontSize.value, bodyLineHeight.value)
                }
            }
        }
    }
}

@Composable
private fun ReadingHeaderRow(
    kicker: String,
    reference: String,
    title: String,
    onShare: () -> Unit
) {
    Row(
        modifier = Modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.SpaceBetween,
        verticalAlignment = Alignment.Top
    ) {
        Column(modifier = Modifier.weight(1f)) {
            Text(
                text = "$kicker • $reference",
                style = MaterialTheme.typography.labelMedium,
                color = MaterialTheme.colorScheme.primary
            )
            Spacer(modifier = Modifier.height(4.dp))
            Text(
                text = title,
                style = MaterialTheme.typography.headlineMedium,
                color = MaterialTheme.colorScheme.onSurface
            )
        }
        IconButton(
            onClick = onShare,
            modifier = Modifier.testTag("liturgy_share_button")
        ) {
            Icon(
                imageVector = Icons.Filled.Share,
                contentDescription = stringResource(R.string.liturgy_share),
                tint = MaterialTheme.colorScheme.secondary
            )
        }
    }
}

@Composable
private fun DropCapScriptureText(
    text: String,
    fontSizeSp: Float,
    lineHeightSp: Float
) {
    val trimmed = text.trim()
    if (trimmed.isEmpty()) return

    val annotated = buildAnnotatedString {
        withStyle(
            SpanStyle(
                fontFamily = CormorantGaramondFontFamily,
                fontWeight = FontWeight.Bold,
                fontSize = (fontSizeSp * 1.9f).sp,
                color = MaterialTheme.colorScheme.primary
            )
        ) {
            append(trimmed.first())
        }
        append(trimmed.drop(1))
    }

    Text(
        text = annotated,
        style = MaterialTheme.typography.bodyLarge.copy(
            fontSize = fontSizeSp.sp,
            lineHeight = lineHeightSp.sp
        ),
        color = MaterialTheme.colorScheme.onSurface
    )
}

@Composable
private fun LiturgicalAcclamationBox(
    prompt: String,
    response: String
) {
    Surface(
        shape = MaterialTheme.shapes.medium,
        color = MaterialTheme.colorScheme.surfaceContainer,
        modifier = Modifier.fillMaxWidth()
    ) {
        Column(
            modifier = Modifier.padding(horizontal = 16.dp, vertical = 12.dp),
            verticalArrangement = Arrangement.spacedBy(2.dp)
        ) {
            Text(
                text = "— $prompt",
                style = MaterialTheme.typography.bodyMedium,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
            Text(
                text = "— $response",
                style = MaterialTheme.typography.titleMedium,
                color = MaterialTheme.colorScheme.primary
            )
        }
    }
}

@Composable
private fun PrayerSubsection(
    heading: String,
    body: String,
    fontSizeSp: Float,
    lineHeightSp: Float
) {
    if (body.isBlank()) return
    Column(modifier = Modifier.padding(bottom = 16.dp)) {
        Text(
            text = heading.uppercase(),
            style = MaterialTheme.typography.labelMedium,
            color = MaterialTheme.colorScheme.secondary
        )
        Spacer(modifier = Modifier.height(6.dp))
        Text(
            text = body,
            style = MaterialTheme.typography.bodyLarge.copy(
                fontSize = fontSizeSp.sp,
                lineHeight = lineHeightSp.sp
            ),
            color = MaterialTheme.colorScheme.onSurface
        )
    }
}

@Composable
private fun MeditationCard(
    meditation: String,
    textScale: Float,
    modifier: Modifier = Modifier
) {
    Card(
        shape = MaterialTheme.shapes.large,
        colors = CardDefaults.cardColors(
            containerColor = MaterialTheme.colorScheme.surfaceContainer
        ),
        border = BorderStroke(1.dp, MaterialTheme.colorScheme.secondary.copy(alpha = 0.25f)),
        modifier = modifier.fillMaxWidth()
    ) {
        Column(
            modifier = Modifier.padding(20.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            Row(
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                Icon(
                    imageVector = Icons.Outlined.AutoStories,
                    contentDescription = null,
                    tint = MaterialTheme.colorScheme.secondary,
                    modifier = Modifier.size(20.dp)
                )
                Text(
                    text = stringResource(R.string.liturgy_reflection_title),
                    style = MaterialTheme.typography.titleLarge,
                    color = MaterialTheme.colorScheme.onSurface
                )
            }
            Text(
                text = meditation,
                style = MaterialTheme.typography.bodyLarge.copy(
                    fontSize = (15.5f * textScale).sp,
                    lineHeight = (25f * textScale).sp,
                    fontStyle = FontStyle.Italic
                ),
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
        }
    }
}

private fun shareLiturgySection(context: Context, liturgy: DailyLiturgy, tab: LiturgyTab) {
    val content = when (tab) {
        LiturgyTab.FIRST_READING ->
            "${liturgy.celebrationTitle} (${liturgy.formattedDate})\n\n1ª Leitura (${liturgy.firstReading.reference})\n${liturgy.firstReading.text}"
        LiturgyTab.PSALM ->
            "${liturgy.celebrationTitle} (${liturgy.formattedDate})\n\nSalmo Responsorial (${liturgy.psalm.reference})\nR. ${liturgy.psalm.refrain}\n\n${liturgy.psalm.text}"
        LiturgyTab.SECOND_READING ->
            "${liturgy.celebrationTitle} (${liturgy.formattedDate})\n\n2ª Leitura (${liturgy.secondReading?.reference.orEmpty()})\n${liturgy.secondReading?.text.orEmpty()}"
        LiturgyTab.GOSPEL ->
            "${liturgy.celebrationTitle} (${liturgy.formattedDate})\n\nEvangelho (${liturgy.gospel.reference})\n${liturgy.gospel.text}"
        LiturgyTab.PRAYERS ->
            "${liturgy.celebrationTitle} (${liturgy.formattedDate})\n\nOração do Dia:\n${liturgy.prayers.collect}"
    }
    val intent = Intent(Intent.ACTION_SEND).apply {
        type = "text/plain"
        putExtra(Intent.EXTRA_SUBJECT, "Liturgia Diária — Oremus")
        putExtra(Intent.EXTRA_TEXT, "$content\n\n— Compartilhado via Oremus")
    }
    context.startActivity(Intent.createChooser(intent, "Compartilhar Liturgia"))
}
