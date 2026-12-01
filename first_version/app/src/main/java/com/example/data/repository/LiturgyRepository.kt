package com.example.data.repository

import com.example.data.content.FallbackLiturgyCatalog
import com.example.data.model.DailyLiturgy
import com.example.data.model.LiturgicalColor
import com.example.data.model.LiturgyPrayers
import com.example.data.model.LiturgyPsalm
import com.example.data.model.LiturgyReading
import com.example.data.remote.LiturgyApiService
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.text.SimpleDateFormat
import java.util.Calendar
import java.util.Locale
import java.util.concurrent.ConcurrentHashMap

class LiturgyRepository(
    private val apiService: LiturgyApiService = LiturgyApiService.create()
) {
    private val cache = ConcurrentHashMap<String, DailyLiturgy>()
    private val keyFormat = SimpleDateFormat("yyyy-MM-dd", Locale.US)

    suspend fun getLiturgyForDate(calendar: Calendar, forceRefresh: Boolean = false): DailyLiturgy {
        val dateCopy = calendar.clone() as Calendar
        val key = keyFormat.format(dateCopy.time)

        if (!forceRefresh) {
            cache[key]?.let { return it }
        }

        val fallback = FallbackLiturgyCatalog.forDate(dateCopy)

        return withContext(Dispatchers.IO) {
            try {
                val day = dateCopy.get(Calendar.DAY_OF_MONTH)
                val month = dateCopy.get(Calendar.MONTH) + 1
                val year = dateCopy.get(Calendar.YEAR)

                val response = apiService.getLiturgy(day = day, month = month, year = year)
                val firstApi = response.leituras?.primeiraLeitura?.firstOrNull()
                val psalmApi = response.leituras?.salmo?.firstOrNull()
                val secondApi = response.leituras?.segundaLeitura?.firstOrNull()
                val gospelApi = response.leituras?.evangelho?.firstOrNull()

                if (firstApi?.texto.isNullOrBlank() || gospelApi?.texto.isNullOrBlank()) {
                    cache[key] = fallback
                    return@withContext fallback
                }

                val liveLiturgy = DailyLiturgy(
                    dateKey = fallback.dateKey,
                    formattedDate = fallback.formattedDate,
                    dayOfWeekLabel = fallback.dayOfWeekLabel,
                    celebrationTitle = response.liturgia?.takeIf { it.isNotBlank() }
                        ?: fallback.celebrationTitle,
                    liturgicalColor = LiturgicalColor.fromRaw(response.cor),
                    firstReading = LiturgyReading(
                        reference = firstApi?.referencia.orEmpty().ifBlank { fallback.firstReading.reference },
                        title = firstApi?.titulo.orEmpty().ifBlank { fallback.firstReading.title },
                        text = firstApi?.texto.orEmpty().trim()
                    ),
                    psalm = LiturgyPsalm(
                        reference = psalmApi?.referencia.orEmpty().ifBlank { fallback.psalm.reference },
                        refrain = psalmApi?.refrao.orEmpty().ifBlank { fallback.psalm.refrain },
                        text = psalmApi?.texto.orEmpty().trim().ifBlank { fallback.psalm.text }
                    ),
                    secondReading = secondApi?.takeIf { !it.texto.isNullOrBlank() }?.let { sec ->
                        LiturgyReading(
                            reference = sec.referencia.orEmpty(),
                            title = sec.titulo.orEmpty().ifBlank { "Segunda Leitura" },
                            text = sec.texto.orEmpty().trim()
                        )
                    },
                    gospel = LiturgyReading(
                        reference = gospelApi?.referencia.orEmpty().ifBlank { fallback.gospel.reference },
                        title = gospelApi?.titulo.orEmpty().ifBlank { fallback.gospel.title },
                        text = gospelApi?.texto.orEmpty().trim()
                    ),
                    prayers = LiturgyPrayers(
                        entranceAntiphon = response.antifonas?.entrada?.takeIf { it.isNotBlank() }
                            ?: fallback.prayers.entranceAntiphon,
                        collect = response.oracoes?.coleta?.takeIf { it.isNotBlank() }
                            ?: fallback.prayers.collect,
                        offerings = response.oracoes?.oferendas?.takeIf { it.isNotBlank() }
                            ?: fallback.prayers.offerings,
                        communionAntiphon = response.antifonas?.comunhao?.takeIf { it.isNotBlank() }
                            ?: fallback.prayers.communionAntiphon,
                        afterCommunion = response.oracoes?.comunhao?.takeIf { it.isNotBlank() }
                            ?: fallback.prayers.afterCommunion
                    ),
                    meditation = fallback.meditation,
                    isLiveSource = true
                )
                cache[key] = liveLiturgy
                liveLiturgy
            } catch (_: Exception) {
                cache[key] = fallback
                fallback
            }
        }
    }
}
