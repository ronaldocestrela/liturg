package com.example.data.model

enum class PrayerCategory(val label: String) {
    ESSENCIAIS("Essenciais"),
    MARIANAS("Marianas"),
    EUCARISTICAS("Eucarísticas"),
    DIA_E_NOITE("Manhã e Noite"),
    SANTOS("Santos")
}

data class CatholicPrayer(
    val id: String,
    val title: String,
    val subtitle: String,
    val category: PrayerCategory,
    val latinTitle: String? = null,
    val text: String
)
