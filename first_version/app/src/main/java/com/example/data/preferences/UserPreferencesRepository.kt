package com.example.data.preferences

import android.content.Context
import androidx.datastore.core.DataStore
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.booleanPreferencesKey
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.floatPreferencesKey
import androidx.datastore.preferences.core.intPreferencesKey
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.datastore.preferences.preferencesDataStore
import com.example.data.model.MysterySet
import com.example.data.model.RosaryType
import com.example.data.model.SavedRosaryProgress
import com.example.ui.theme.AppThemeMode
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.map

private val Context.oremusDataStore: DataStore<Preferences> by preferencesDataStore(
    name = "oremus_preferences"
)

data class UserPreferences(
    val textScale: Float = 1.0f,
    val hapticsEnabled: Boolean = true,
    val themeMode: AppThemeMode = AppThemeMode.SYSTEM,
    val savedRosaryProgress: SavedRosaryProgress? = null
)

class UserPreferencesRepository(private val context: Context) {

    private object Keys {
        val TEXT_SCALE = floatPreferencesKey("text_scale")
        val HAPTICS_ENABLED = booleanPreferencesKey("haptics_enabled")
        val THEME_MODE = stringPreferencesKey("theme_mode")
        val SAVED_ROSARY_TYPE = stringPreferencesKey("saved_rosary_type")
        val SAVED_MYSTERY_SET = stringPreferencesKey("saved_mystery_set")
        val SAVED_ROSARY_STEP = intPreferencesKey("saved_rosary_step")
    }

    val preferencesFlow: Flow<UserPreferences> = context.oremusDataStore.data.map { prefs ->
        val savedType = prefs[Keys.SAVED_ROSARY_TYPE]
        val savedMystery = prefs[Keys.SAVED_MYSTERY_SET]
        val savedStep = prefs[Keys.SAVED_ROSARY_STEP] ?: 0
        val progress = if (savedType != null && savedStep > 0) {
            SavedRosaryProgress(
                rosaryType = RosaryType.fromId(savedType),
                mysterySet = MysterySet.fromId(savedMystery ?: MysterySet.GOZOSOS.id),
                stepIndex = savedStep
            )
        } else {
            null
        }

        val themeMode = when (prefs[Keys.THEME_MODE]) {
            AppThemeMode.LIGHT.name -> AppThemeMode.LIGHT
            AppThemeMode.DARK.name -> AppThemeMode.DARK
            else -> AppThemeMode.SYSTEM
        }

        UserPreferences(
            textScale = prefs[Keys.TEXT_SCALE] ?: 1.0f,
            hapticsEnabled = prefs[Keys.HAPTICS_ENABLED] ?: true,
            themeMode = themeMode,
            savedRosaryProgress = progress
        )
    }

    suspend fun setTextScale(scale: Float) {
        context.oremusDataStore.edit { prefs ->
            prefs[Keys.TEXT_SCALE] = scale.coerceIn(0.85f, 1.35f)
        }
    }

    suspend fun setHapticsEnabled(enabled: Boolean) {
        context.oremusDataStore.edit { prefs ->
            prefs[Keys.HAPTICS_ENABLED] = enabled
        }
    }

    suspend fun setThemeMode(mode: AppThemeMode) {
        context.oremusDataStore.edit { prefs ->
            prefs[Keys.THEME_MODE] = mode.name
        }
    }

    suspend fun saveRosaryProgress(
        rosaryType: RosaryType,
        mysterySet: MysterySet,
        stepIndex: Int
    ) {
        context.oremusDataStore.edit { prefs ->
            if (stepIndex <= 0) {
                prefs.remove(Keys.SAVED_ROSARY_TYPE)
                prefs.remove(Keys.SAVED_MYSTERY_SET)
                prefs.remove(Keys.SAVED_ROSARY_STEP)
            } else {
                prefs[Keys.SAVED_ROSARY_TYPE] = rosaryType.id
                prefs[Keys.SAVED_MYSTERY_SET] = mysterySet.id
                prefs[Keys.SAVED_ROSARY_STEP] = stepIndex
            }
        }
    }

    suspend fun clearRosaryProgress() {
        context.oremusDataStore.edit { prefs ->
            prefs.remove(Keys.SAVED_ROSARY_TYPE)
            prefs.remove(Keys.SAVED_MYSTERY_SET)
            prefs.remove(Keys.SAVED_ROSARY_STEP)
        }
    }
}
