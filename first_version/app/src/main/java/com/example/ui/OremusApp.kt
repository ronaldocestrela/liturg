package com.example.ui

import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.AutoAwesome
import androidx.compose.material.icons.filled.MenuBook
import androidx.compose.material.icons.filled.VolunteerActivism
import androidx.compose.material.icons.outlined.AutoAwesome
import androidx.compose.material.icons.outlined.MenuBook
import androidx.compose.material.icons.outlined.VolunteerActivism
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.NavigationBarItemDefaults
import androidx.compose.material3.NavigationRail
import androidx.compose.material3.NavigationRailItem
import androidx.compose.material3.NavigationRailItemDefaults
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.navigation.NavGraph.Companion.findStartDestination
import androidx.navigation.NavType
import androidx.navigation.compose.NavHost
import androidx.navigation.compose.composable
import androidx.navigation.compose.currentBackStackEntryAsState
import androidx.navigation.compose.rememberNavController
import androidx.navigation.navArgument
import com.example.R
import com.example.data.model.RosaryType
import com.example.ui.components.SettingsBottomSheet
import com.example.ui.screens.LiturgyScreen
import com.example.ui.screens.PrayerDetailScreen
import com.example.ui.screens.PrayersScreen
import com.example.ui.screens.RosaryHubScreen
import com.example.ui.screens.RosaryPlayerScreen
import com.example.ui.viewmodel.OremusViewModel

object OremusRoutes {
    const val ROUTE_LITURGY = "liturgy"
    const val ROUTE_ROSARY_HUB = "rosary_hub"
    const val ROUTE_ROSARY_PLAYER = "rosary_player"
    const val ROUTE_PRAYERS = "prayers"
    const val ROUTE_PRAYER_DETAIL = "prayer_detail/{prayerId}"

    fun prayerDetail(prayerId: String) = "prayer_detail/$prayerId"
}

private data class TopLevelDestination(
    val route: String,
    val labelRes: Int,
    val selectedIcon: ImageVector,
    val unselectedIcon: ImageVector,
    val testTag: String
)

private val topLevelDestinations = listOf(
    TopLevelDestination(
        route = OremusRoutes.ROUTE_LITURGY,
        labelRes = R.string.nav_liturgy,
        selectedIcon = Icons.Filled.MenuBook,
        unselectedIcon = Icons.Outlined.MenuBook,
        testTag = "nav_liturgy"
    ),
    TopLevelDestination(
        route = OremusRoutes.ROUTE_ROSARY_HUB,
        labelRes = R.string.nav_rosary,
        selectedIcon = Icons.Filled.AutoAwesome,
        unselectedIcon = Icons.Outlined.AutoAwesome,
        testTag = "nav_rosary"
    ),
    TopLevelDestination(
        route = OremusRoutes.ROUTE_PRAYERS,
        labelRes = R.string.nav_prayers,
        selectedIcon = Icons.Filled.VolunteerActivism,
        unselectedIcon = Icons.Outlined.VolunteerActivism,
        testTag = "nav_prayers"
    )
)

@Composable
fun OremusApp(
    viewModel: OremusViewModel,
    modifier: Modifier = Modifier
) {
    val navController = rememberNavController()
    val backStackEntry by navController.currentBackStackEntryAsState()
    val currentRoute = backStackEntry?.destination?.route

    val liturgyState by viewModel.liturgyState.collectAsStateWithLifecycle()
    val rosaryState by viewModel.rosaryState.collectAsStateWithLifecycle()
    val prayersState by viewModel.prayersState.collectAsStateWithLifecycle()
    val preferences by viewModel.preferences.collectAsStateWithLifecycle()

    var showSettingsSheet by rememberSaveable { mutableStateOf(false) }

    val showTopLevelNav = currentRoute in setOf(
        OremusRoutes.ROUTE_LITURGY,
        OremusRoutes.ROUTE_ROSARY_HUB,
        OremusRoutes.ROUTE_PRAYERS
    )

    fun navigateTopLevel(route: String) {
        navController.navigate(route) {
            popUpTo(navController.graph.findStartDestination().id) {
                saveState = true
            }
            launchSingleTop = true
            restoreState = true
        }
    }

    BoxWithConstraints(modifier = modifier.fillMaxSize()) {
        val useNavRail = maxWidth >= 600.dp

        Scaffold(
            contentWindowInsets = WindowInsets(0, 0, 0, 0),
            containerColor = MaterialTheme.colorScheme.background,
            bottomBar = {
                if (showTopLevelNav && !useNavRail) {
                    NavigationBar(
                        containerColor = MaterialTheme.colorScheme.surfaceContainerLowest,
                        tonalElevation = 2.dp
                    ) {
                        topLevelDestinations.forEach { dest ->
                            val selected = currentRoute == dest.route
                            NavigationBarItem(
                                selected = selected,
                                onClick = { navigateTopLevel(dest.route) },
                                icon = {
                                    Icon(
                                        imageVector = if (selected) dest.selectedIcon else dest.unselectedIcon,
                                        contentDescription = stringResource(dest.labelRes)
                                    )
                                },
                                label = {
                                    Text(
                                        text = stringResource(dest.labelRes),
                                        style = MaterialTheme.typography.labelMedium
                                    )
                                },
                                colors = NavigationBarItemDefaults.colors(
                                    selectedIconColor = MaterialTheme.colorScheme.primary,
                                    selectedTextColor = MaterialTheme.colorScheme.primary,
                                    indicatorColor = MaterialTheme.colorScheme.primaryContainer,
                                    unselectedIconColor = MaterialTheme.colorScheme.onSurfaceVariant,
                                    unselectedTextColor = MaterialTheme.colorScheme.onSurfaceVariant
                                ),
                                modifier = Modifier.testTag(dest.testTag)
                            )
                        }
                    }
                }
            }
        ) { innerPadding ->
            Row(
                modifier = Modifier
                    .fillMaxSize()
                    .padding(innerPadding)
            ) {
                if (showTopLevelNav && useNavRail) {
                    NavigationRail(
                        containerColor = MaterialTheme.colorScheme.surfaceContainerLowest,
                        modifier = Modifier.fillMaxHeight()
                    ) {
                        topLevelDestinations.forEach { dest ->
                            val selected = currentRoute == dest.route
                            NavigationRailItem(
                                selected = selected,
                                onClick = { navigateTopLevel(dest.route) },
                                icon = {
                                    Icon(
                                        imageVector = if (selected) dest.selectedIcon else dest.unselectedIcon,
                                        contentDescription = stringResource(dest.labelRes)
                                    )
                                },
                                label = {
                                    Text(
                                        text = stringResource(dest.labelRes),
                                        style = MaterialTheme.typography.labelSmall
                                    )
                                },
                                colors = NavigationRailItemDefaults.colors(
                                    selectedIconColor = MaterialTheme.colorScheme.primary,
                                    selectedTextColor = MaterialTheme.colorScheme.primary,
                                    indicatorColor = MaterialTheme.colorScheme.primaryContainer
                                ),
                                modifier = Modifier.testTag("${dest.testTag}_rail")
                            )
                        }
                    }
                }

                NavHost(
                    navController = navController,
                    startDestination = OremusRoutes.ROUTE_LITURGY,
                    modifier = Modifier.weight(1f)
                ) {
                    composable(OremusRoutes.ROUTE_LITURGY) {
                        LiturgyScreen(
                            uiState = liturgyState,
                            todayMysterySet = viewModel.todayMysterySet,
                            textScale = preferences.textScale,
                            onSelectDayOffset = { offset -> viewModel.loadLiturgyForOffset(offset) },
                            onRefresh = {
                                val offset = (liturgyState as? com.example.ui.viewmodel.LiturgyUiState.Success)
                                    ?.dayOffset ?: 0
                                viewModel.loadLiturgyForOffset(offset, forceRefresh = true)
                            },
                            onSelectTab = viewModel::selectLiturgyTab,
                            onQuickStartTodayRosary = {
                                viewModel.startRosary(
                                    rosaryType = RosaryType.SANTO_TERCO,
                                    mysterySet = viewModel.todayMysterySet,
                                    resumeStep = 0
                                )
                                navController.navigate(OremusRoutes.ROUTE_ROSARY_PLAYER)
                            },
                            onOpenSettings = { showSettingsSheet = true }
                        )
                    }

                    composable(OremusRoutes.ROUTE_ROSARY_HUB) {
                        RosaryHubScreen(
                            todayMysterySet = viewModel.todayMysterySet,
                            savedProgress = preferences.savedRosaryProgress,
                            onStartRosary = { type, set, resumeStep ->
                                viewModel.startRosary(type, set, resumeStep)
                                navController.navigate(OremusRoutes.ROUTE_ROSARY_PLAYER)
                            },
                            onOpenSettings = { showSettingsSheet = true }
                        )
                    }

                    composable(OremusRoutes.ROUTE_ROSARY_PLAYER) {
                        RosaryPlayerScreen(
                            state = rosaryState,
                            textScale = preferences.textScale,
                            hapticsEnabled = preferences.hapticsEnabled,
                            onBack = { navController.popBackStack() },
                            onNextStep = viewModel::nextRosaryStep,
                            onPreviousStep = viewModel::previousRosaryStep,
                            onRestart = viewModel::restartCurrentRosary,
                            onToggleHaptics = viewModel::setHapticsEnabled
                        )
                    }

                    composable(OremusRoutes.ROUTE_PRAYERS) {
                        PrayersScreen(
                            state = prayersState,
                            onSearchQueryChange = viewModel::updatePrayerSearch,
                            onSelectCategory = viewModel::selectPrayerCategory,
                            onOpenPrayer = { prayerId ->
                                navController.navigate(OremusRoutes.prayerDetail(prayerId))
                            },
                            onOpenSettings = { showSettingsSheet = true }
                        )
                    }

                    composable(
                        route = OremusRoutes.ROUTE_PRAYER_DETAIL,
                        arguments = listOf(navArgument("prayerId") { type = NavType.StringType })
                    ) { entry ->
                        val prayerId = entry.arguments?.getString("prayerId").orEmpty()
                        val prayer = viewModel.findPrayerById(prayerId)
                        if (prayer != null) {
                            PrayerDetailScreen(
                                prayer = prayer,
                                textScale = preferences.textScale,
                                onBack = { navController.popBackStack() },
                                onOpenSettings = { showSettingsSheet = true }
                            )
                        }
                    }
                }
            }
        }
    }

    if (showSettingsSheet) {
        SettingsBottomSheet(
            preferences = preferences,
            onDismiss = { showSettingsSheet = false },
            onSelectTextScale = viewModel::setTextScale,
            onToggleHaptics = viewModel::setHapticsEnabled,
            onSelectThemeMode = viewModel::setThemeMode
        )
    }
}
