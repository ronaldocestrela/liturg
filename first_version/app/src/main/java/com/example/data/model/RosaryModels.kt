package com.example.data.model

enum class RosaryType(
    val id: String,
    val title: String,
    val subtitle: String,
    val durationLabel: String
) {
    SANTO_TERCO(
        id = "SANTO_TERCO",
        title = "Santo Terço",
        subtitle = "Os Mistérios de Cristo contemplados com Maria",
        durationLabel = "~18 min"
    ),
    DIVINA_MISERICORDIA(
        id = "DIVINA_MISERICORDIA",
        title = "Terço da Misericórdia",
        subtitle = "Revelado a Santa Faustina • Hora da Misericórdia (15h)",
        durationLabel = "~10 min"
    ),
    SAO_JOSE(
        id = "SAO_JOSE",
        title = "Terço de São José",
        subtitle = "Devoção ao Patrono da Igreja e Guardião da Sagrada Família",
        durationLabel = "~12 min"
    );

    companion object {
        fun fromId(id: String): RosaryType = entries.firstOrNull { it.id == id } ?: SANTO_TERCO
    }
}

enum class MysterySet(
    val id: String,
    val title: String,
    val shortTitle: String,
    val daysLabel: String,
    val description: String
) {
    GOZOSOS(
        id = "GOZOSOS",
        title = "Mistérios Gozosos",
        shortTitle = "Gozosos",
        daysLabel = "Segundas e Sábados",
        description = "A alegria da Encarnação e da infância de Jesus em Nazaré."
    ),
    DOLOROSOS(
        id = "DOLOROSOS",
        title = "Mistérios Dolorosos",
        shortTitle = "Dolorosos",
        daysLabel = "Terças e Sextas",
        description = "O amor redentor de Cristo em Sua Paixão e Cruz."
    ),
    GLORIOSOS(
        id = "GLORIOSOS",
        title = "Mistérios Gloriosos",
        shortTitle = "Gloriosos",
        daysLabel = "Quartas e Domingos",
        description = "A vitória da Ressurreição, Pentecostes e a Glória de Maria."
    ),
    LUMINOSOS(
        id = "LUMINOSOS",
        title = "Mistérios Luminosos",
        shortTitle = "Luminosos",
        daysLabel = "Quintas-feiras",
        description = "A vida pública de Jesus, Luz do mundo e Reino de Deus."
    );

    companion object {
        fun fromId(id: String): MysterySet = entries.firstOrNull { it.id == id } ?: GOZOSOS
    }
}

data class RosaryMystery(
    val number: Int,
    val title: String,
    val scriptureRef: String,
    val fruit: String,
    val meditation: String
)

enum class BeadKind {
    INTRO_CROSS,
    INTRO_BEAD,
    MYSTERY_ANNOUNCE,
    DECADE_PATER,
    DECADE_AVE,
    DECADE_GLORY,
    CLOSING
}

data class RosaryStep(
    val index: Int,
    val sectionLabel: String,
    val prayerTitle: String,
    val prayerText: String,
    val beadKind: BeadKind,
    val decadeNumber: Int, // 0 = intro, 1..5 = decades, 6 = closing
    val aveIndexInDecade: Int, // 0 for Pater/Intro/Glory, 1..10 for Ave-Maria
    val mystery: RosaryMystery? = null
)

data class SavedRosaryProgress(
    val rosaryType: RosaryType,
    val mysterySet: MysterySet,
    val stepIndex: Int
)
