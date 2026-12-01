package com.example.ui.viewmodel

import androidx.lifecycle.ViewModel
import androidx.lifecycle.ViewModelProvider
import androidx.lifecycle.viewModelScope
import com.example.data.content.PrayersCatalog
import com.example.data.content.RosaryCatalog
import com.example.data.model.CatholicPrayer
import com.example.data.model.DailyLiturgy
import com.example.data.model.LiturgyTab
import com.example.data.model.MysterySet
import com.example.data.model.PrayerCategory
import com.example.data.model.RosaryStep
import com.example.data.model.RosaryType
import com.example.data.preferences.UserPreferences
import com.example.data.preferences.UserPreferencesRepository
import com.example.data.repository.LiturgyRepository
import com.example.ui.theme.AppThemeMode
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.util.Calendar

sealed interface LiturgyUiState {
    data object Loading : LiturgyUiState
    data class Success(
        val liturgy: DailyLiturgy,
        val selectedTab: LiturgyTab,
        val dayOffset: Int
    ) : LiturgyUiState
}

data class RosaryPlayerState(
    val rosaryType: RosaryType = RosaryType.SANTO_TERCO,
    val mysterySet: MysterySet = RosaryCatalog.todayMysterySet(),
    val steps: List<RosaryStep> = RosaryCatalog.buildSteps(
        RosaryType.SANTO_TERCO,
        RosaryCatalog.todayMysterySet()
    ),
    val currentStepIndex: Int = 0,
    val isCompleted: Boolean = false
) {
    val currentStep: RosaryStep
        get() = steps.getOrElse(currentStepIndex) { steps.first() }

    val progressFraction: Float
        get() = if (steps.size <= 1) 1f else currentStepIndex.toFloat() / (steps.size - 1).toFloat()
}

data class PrayersUiState(
    val searchQuery: String = "",
    val selectedCategory: PrayerCategory? = null,
    val prayers: List<CatholicPrayer> = PrayersCatalog.allPrayers
) {
    val filteredPrayers: List<CatholicPrayer>
        get() = prayers.filter { prayer ->
            val matchesCategory = selectedCategory == null || prayer.category == selectedCategory
            val q = searchQuery.trim().lowercase()
            val matchesQuery = q.isEmpty() ||
                prayer.title.lowercase().contains(q) ||
                prayer.subtitle.lowercase().contains(q) ||
                prayer.text.lowercase().contains(q)
            matchesCategory && matchesQuery
        }
}

class OremusViewModel(
    private val liturgyRepository: LiturgyRepository,
    private val preferencesRepository: UserPreferencesRepository
) : ViewModel() {

    val todayMysterySet: MysterySet = RosaryCatalog.todayMysterySet()

    val preferences: StateFlow<UserPreferences> = preferencesRepository.preferencesFlow
        .stateIn(
            scope = viewModelScope,
            started = SharingStarted.WhileSubscribed(5_000),
            initialValue = UserPreferences()
        )

    private val _liturgyState = MutableStateFlow<LiturgyUiState>(LiturgyUiState.Loading)
    val liturgyState: StateFlow<LiturgyUiState> = _liturgyState.asStateFlow()

    private var currentDayOffset: Int = 0

    private val _rosaryState = MutableStateFlow(RosaryPlayerState(mysterySet = todayMysterySet))
    val rosaryState: StateFlow<RosaryPlayerState> = _rosaryState.asStateFlow()

    private val _prayersState = MutableStateFlow(PrayersUiState())
    val prayersState: StateFlow<PrayersUiState> = _prayersState.asStateFlow()

    init {
        loadLiturgyForOffset(0)
    }

    fun loadLiturgyForOffset(dayOffset: Int, forceRefresh: Boolean = false) {
        currentDayOffset = dayOffset
        viewModelScope.launch {
            val previousTab = (_liturgyState.value as? LiturgyUiState.Success)?.selectedTab
                ?: LiturgyTab.FIRST_READING
            _liturgyState.value = LiturgyUiState.Loading

            val cal = Calendar.getInstance().apply {
                add(Calendar.DAY_OF_YEAR, dayOffset)
            }
            val liturgy = liturgyRepository.getLiturgyForDate(cal, forceRefresh = forceRefresh)
            val validTab = if (previousTab == LiturgyTab.SECOND_READING && liturgy.secondReading == null) {
                LiturgyTab.FIRST_READING
            } else {
                previousTab
            }

            _liturgyState.value = LiturgyUiState.Success(
                liturgy = liturgy,
                selectedTab = validTab,
                dayOffset = dayOffset
            )
        }
    }

    fun selectLiturgyTab(tab: LiturgyTab) {
        _liturgyState.update { state ->
            if (state is LiturgyUiState.Success) state.copy(selectedTab = tab) else state
        }
    }

    fun startRosary(
        rosaryType: RosaryType,
        mysterySet: MysterySet = todayMysterySet,
        resumeStep: Int = 0
    ) {
        val steps = RosaryCatalog.buildSteps(rosaryType, mysterySet)
        val clampedStep = resumeStep.coerceIn(0, steps.lastIndex)
        _rosaryState.value = RosaryPlayerState(
            rosaryType = rosaryType,
            mysterySet = mysterySet,
            steps = steps,
            currentStepIndex = clampedStep,
            isCompleted = false
        )
        persistRosaryProgress(rosaryType, mysterySet, clampedStep)
    }

    fun nextRosaryStep() {
        val state = _rosaryState.value
        if (state.isCompleted) return

        if (state.currentStepIndex >= state.steps.lastIndex) {
            _rosaryState.value = state.copy(isCompleted = true)
            viewModelScope.launch { preferencesRepository.clearRosaryProgress() }
        } else {
            val nextIdx = state.currentStepIndex + 1
            _rosaryState.value = state.copy(currentStepIndex = nextIdx)
            persistRosaryProgress(state.rosaryType, state.mysterySet, nextIdx)
        }
    }

    fun previousRosaryStep() {
        val state = _rosaryState.value
        if (state.isCompleted) {
            _rosaryState.value = state.copy(isCompleted = false)
            return
        }
        if (state.currentStepIndex > 0) {
            val prevIdx = state.currentStepIndex - 1
            _rosaryState.value = state.copy(currentStepIndex = prevIdx)
            persistRosaryProgress(state.rosaryType, state.mysterySet, prevIdx)
        }
    }

    fun restartCurrentRosary() {
        val state = _rosaryState.value
        _rosaryState.value = state.copy(currentStepIndex = 0, isCompleted = false)
        viewModelScope.launch { preferencesRepository.clearRosaryProgress() }
    }

    private fun persistRosaryProgress(
        rosaryType: RosaryType,
        mysterySet: MysterySet,
        stepIndex: Int
    ) {
        viewModelScope.launch {
            preferencesRepository.saveRosaryProgress(rosaryType, mysterySet, stepIndex)
        }
    }

    fun updatePrayerSearch(query: String) {
        _prayersState.update { it.copy(searchQuery = query) }
    }

    fun selectPrayerCategory(category: PrayerCategory?) {
        _prayersState.update { it.copy(selectedCategory = category) }
    }

    fun findPrayerById(id: String): CatholicPrayer? {
        return PrayersCatalog.allPrayers.firstOrNull { it.id == id }
    }

    fun setTextScale(scale: Float) {
        viewModelScope.launch { preferencesRepository.setTextScale(scale) }
    }

    fun setHapticsEnabled(enabled: Boolean) {
        viewModelScope.launch { preferencesRepository.setHapticsEnabled(enabled) }
    }

    fun setThemeMode(mode: AppThemeMode) {
        viewModelScope.launch { preferencesRepository.setThemeMode(mode) }
    }

    class Factory(
        private val preferencesRepository: UserPreferencesRepository
    ) : ViewModelProvider.Factory {
        @Suppress("UNCHECKED_CAST")
        override fun <T : ViewModel> create(modelClass: Class<T>): T {
            return OremusViewModel(
                liturgyRepository = LiturgyRepository(),
                preferencesRepository = preferencesRepository
            ) as T
        }
    }
}
