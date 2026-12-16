package top.liuzifeng.gasw

import android.app.Activity
import android.content.Context
import android.content.res.Configuration
import java.util.Locale
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.getValue
import androidx.compose.ui.platform.LocalView
import androidx.core.view.WindowCompat
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import top.liuzifeng.gasw.data.ThemeMode
import top.liuzifeng.gasw.ui.GaswApp
import top.liuzifeng.gasw.ui.theme.GaswTheme

class MainActivity : ComponentActivity() {

    private val vm: AppViewModel by viewModels()

    /** 语言由 SharedPreferences 决定，在 attachBaseContext 里应用，切完 recreate 即生效。 */
    override fun attachBaseContext(newBase: Context) {
        val tag = newBase.getSharedPreferences("gasw", Context.MODE_PRIVATE)
            .getString("lang", "zh-CN") ?: "zh-CN"
        val locale = Locale.forLanguageTag(tag)
        Locale.setDefault(locale)
        val config = Configuration(newBase.resources.configuration)
        config.setLocale(locale)
        super.attachBaseContext(newBase.createConfigurationContext(config))
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        // Launch theme paints the dark window background / API 31 splash, then we
        // switch to the real edge-to-edge theme before the first frame.
        setTheme(R.style.Theme_Gasw)
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent {
            val theme by vm.theme.collectAsStateWithLifecycle()
            val uiMode by vm.uiMode.collectAsStateWithLifecycle()
            val dark = when (theme) {
                ThemeMode.SYSTEM -> isSystemInDarkTheme()
                ThemeMode.LIGHT -> false
                ThemeMode.GASW, ThemeMode.OLED, ThemeMode.DARK -> true
            }
            GaswTheme(theme = theme, uiMode = uiMode) {
                BarIconAppearance(dark)
                GaswApp(vm)
            }
        }
    }

    override fun onStart() {
        super.onStart()
        vm.onForeground()
    }

    override fun onStop() {
        super.onStop()
        vm.onBackground()
    }
}

/** Transparent system bars with icon polarity that follows the in-app theme. */
@androidx.compose.runtime.Composable
private fun BarIconAppearance(dark: Boolean) {
    val view = LocalView.current
    if (view.isInEditMode) return
    SideEffect {
        val window = (view.context as? Activity)?.window ?: return@SideEffect
        val controller = WindowCompat.getInsetsController(window, view)
        controller.isAppearanceLightStatusBars = !dark
        controller.isAppearanceLightNavigationBars = !dark
    }
}
