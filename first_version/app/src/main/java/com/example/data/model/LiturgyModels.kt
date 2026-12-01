package com.example.data.model

import androidx.compose.ui.graphics.Color
import com.example.ui.theme.SeasonGreenBadge
import com.example.ui.theme.SeasonPurpleBadge
import com.example.ui.theme.SeasonRedBadge
import com.example.ui.theme.SeasonRoseBadge
import com.example.ui.theme.SeasonWhiteBadge

enum class LiturgicalColor(val label: String, val badgeColor: Color) {
    VERDE("Verde", SeasonGreenBadge),
    ROXO("Roxo", SeasonPurpleBadge),
    BRANCO("Branco", SeasonWhiteBadge),
    VERMELHO("Vermelho", SeasonRedBadge),
    ROSA("Rosa", SeasonRoseBadge);

    companion object {
        fun fromRaw(raw: String?): LiturgicalColor {
            val normalized = raw?.trim()?.lowercase().orEmpty()
            return when {
                "roxo" in normalized || "violeta" in normalized -> ROXO
                "branco" in normalized || "dourado" in normalized -> BRANCO
                "vermelho" in normalized -> VERMELHO
                "rosa" in normalized -> ROSA
                else -> VERDE
            }
        }
    }
}

data class LiturgyReading(
    val reference: String,
    val title: String,
    val text: String
)

data class LiturgyPsalm(
    val reference: String,
    val refrain: String,
    val text: String
)

data class LiturgyPrayers(
    val entranceAntiphon: String,
    val collect: String,
    val offerings: String,
    val communionAntiphon: String,
    val afterCommunion: String
)

data class DailyLiturgy(
    val dateKey: String,
    val formattedDate: String,
    val dayOfWeekLabel: String,
    val celebrationTitle: String,
    val liturgicalColor: LiturgicalColor,
    val firstReading: LiturgyReading,
    val psalm: LiturgyPsalm,
    val secondReading: LiturgyReading?,
    val gospel: LiturgyReading,
    val prayers: LiturgyPrayers,
    val meditation: String,
    val isLiveSource: Boolean
)

enum class LiturgyTab(val label: String) {
    FIRST_READING("1ª Leitura"),
    PSALM("Salmo"),
    SECOND_READING("2ª Leitura"),
    GOSPEL("Evangelho"),
    PRAYERS("Orações")
}
