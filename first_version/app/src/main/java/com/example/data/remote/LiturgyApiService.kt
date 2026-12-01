package com.example.data.remote

import com.squareup.moshi.Json
import com.squareup.moshi.JsonClass
import com.squareup.moshi.Moshi
import com.squareup.moshi.kotlin.reflect.KotlinJsonAdapterFactory
import okhttp3.OkHttpClient
import retrofit2.Retrofit
import retrofit2.converter.moshi.MoshiConverterFactory
import retrofit2.http.GET
import retrofit2.http.Query
import java.util.concurrent.TimeUnit

@JsonClass(generateAdapter = true)
data class LiturgyApiResponse(
    @Json(name = "data") val data: String? = null,
    @Json(name = "liturgia") val liturgia: String? = null,
    @Json(name = "cor") val cor: String? = null,
    @Json(name = "oracoes") val oracoes: ApiOracoes? = null,
    @Json(name = "leituras") val leituras: ApiLeituras? = null,
    @Json(name = "antifonas") val antifonas: ApiAntifonas? = null
)

@JsonClass(generateAdapter = true)
data class ApiOracoes(
    @Json(name = "coleta") val coleta: String? = null,
    @Json(name = "oferendas") val oferendas: String? = null,
    @Json(name = "comunhao") val comunhao: String? = null
)

@JsonClass(generateAdapter = true)
data class ApiAntifonas(
    @Json(name = "entrada") val entrada: String? = null,
    @Json(name = "comunhao") val comunhao: String? = null
)

@JsonClass(generateAdapter = true)
data class ApiLeituras(
    @Json(name = "primeiraLeitura") val primeiraLeitura: List<ApiReadingItem>? = null,
    @Json(name = "salmo") val salmo: List<ApiPsalmItem>? = null,
    @Json(name = "segundaLeitura") val segundaLeitura: List<ApiReadingItem>? = null,
    @Json(name = "evangelho") val evangelho: List<ApiReadingItem>? = null
)

@JsonClass(generateAdapter = true)
data class ApiReadingItem(
    @Json(name = "referencia") val referencia: String? = null,
    @Json(name = "titulo") val titulo: String? = null,
    @Json(name = "texto") val texto: String? = null
)

@JsonClass(generateAdapter = true)
data class ApiPsalmItem(
    @Json(name = "referencia") val referencia: String? = null,
    @Json(name = "refrao") val refrao: String? = null,
    @Json(name = "texto") val texto: String? = null
)

interface LiturgyApiService {
    @GET("v2/")
    suspend fun getLiturgy(
        @Query("dia") day: Int,
        @Query("mes") month: Int,
        @Query("ano") year: Int
    ): LiturgyApiResponse

    companion object {
        private const val BASE_URL = "https://liturgia.up.railway.app/"

        fun create(): LiturgyApiService {
            val client = OkHttpClient.Builder()
                .connectTimeout(6, TimeUnit.SECONDS)
                .readTimeout(6, TimeUnit.SECONDS)
                .build()

            val moshi = Moshi.Builder()
                .add(KotlinJsonAdapterFactory())
                .build()

            return Retrofit.Builder()
                .baseUrl(BASE_URL)
                .client(client)
                .addConverterFactory(MoshiConverterFactory.create(moshi))
                .build()
                .create(LiturgyApiService::class.java)
        }
    }
}
