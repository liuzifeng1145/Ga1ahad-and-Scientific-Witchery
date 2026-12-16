package top.liuzifeng.gasw.data

import android.content.Context
import android.content.res.Configuration
import java.util.Locale
import top.liuzifeng.gasw.R

/**
 * 应用内语言选择（不依赖 appcompat）。
 *
 * 做法：选择结果存 SharedPreferences，Activity 在 attachBaseContext 里用
 * [wrap] 覆盖 Configuration.locale，然后 recreate()。这样所有 stringResource
 * 都会从对应 values-* 目录取，且不受系统语言影响。
 *
 * 支持的 tag：zh-CN（默认，values/）、zh-TW、zh-HK、en、ja
 */
object LangPref {

    private const val PREFS = "gasw_prefs"
    private const val KEY = "app_lang"
    const val SYSTEM = "system"

    fun options(context: Context): List<Pair<String, String>> = listOf(
        "zh-CN" to context.getString(R.string.lang_name_zh_cn),
        "zh-TW" to context.getString(R.string.lang_name_zh_tw),
        "zh-HK" to context.getString(R.string.lang_name_zh_hk),
        "en" to context.getString(R.string.lang_name_en),
        "ja" to context.getString(R.string.lang_name_ja),
    )

    fun current(context: Context): String =
        context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).getString(KEY, "zh-CN") ?: "zh-CN"

    fun set(context: Context, tag: String) {
        context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit().putString(KEY, tag).apply()
    }

    /** 返回一个按当前选择切换了 locale 的 Context（用于 attachBaseContext）。 */
    fun wrap(base: Context): Context {
        val tag = current(base)
        if (tag == SYSTEM) return base
        val locale = parse(tag)
        Locale.setDefault(locale)
        val config = Configuration(base.resources.configuration)
        config.setLocale(locale)
        return base.createConfigurationContext(config)
    }

    private fun parse(tag: String): Locale = when {
        tag.contains("-") -> {
            val parts = tag.split("-")
            Locale(parts[0], parts[1])
        }
        else -> Locale(tag)
    }

    /** 语言列表里显示当前选中项。 */
    fun labelOf(context: Context, tag: String): String {
        val options = options(context)
        return options.firstOrNull { it.first == tag }?.second ?: options.first().second
    }
}
