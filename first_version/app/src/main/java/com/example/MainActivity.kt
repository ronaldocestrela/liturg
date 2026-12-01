package com.example

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.runtime.getValue
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import com.example.data.preferences.UserPreferencesRepository
import com.example.ui.OremusApp
import com.example.ui.theme.OremusTheme
import com.example.ui.viewmodel.OremusViewModel

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()

        val preferencesRepository = UserPreferencesRepository(applicationContext)
        val factory = OremusViewModel.Factory(preferencesRepository)

        setContent {
            val viewModel: OremusViewModel = viewModel(factory = factory)
            val preferences by viewModel.preferences.collectAsStateWithLifecycle()

            OremusTheme(themeMode = preferences.themeMode) {
                OremusApp(viewModel = viewModel)
            }
        }
    }
}
