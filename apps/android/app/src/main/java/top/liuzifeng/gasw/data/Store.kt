package top.liuzifeng.gasw.data

import android.content.Context
import org.json.JSONArray
import org.json.JSONObject
import java.util.UUID

enum class ThemeMode { SYSTEM, DARK, LIGHT, GASW, OLED }

/**
 * Top-level UI shell. [STANDARD] is the original design; [WINUI3] is the full
 * second WinUI 3-style UI. The old "XP" colour theme slot maps to [WINUI3].
 */
enum class UiMode { STANDARD, WINUI3 }

enum class TempUnit { C, F }

val TempUnit.symbol: String get() = if (this == TempUnit.F) "°F" else "°C"

enum class ServerKind { DIRECT, CLOUD }

data class ServerConfig(
    val id: String = UUID.randomUUID().toString(),
    val kind: ServerKind = ServerKind.DIRECT,
    val name: String = "",
    val host: String = "",
    val port: Int = 8899,
    val pin: String = "",
    val relay: String = "",
    val deviceId: String = "",
    val token: String = "",
    val lastSeen: Long = 0L,
)

data class Account(
    val id: String = "",
    val name: String = "",
    val email: String = "",
)

/**
 * SharedPreferences persistence only (no Room): servers, the cloud JWT/account,
 * appearance settings and one cached snapshot+tick per device for offline browsing.
 */
class Store(context: Context) {

    companion object {
        const val DEFAULT_RELAY = "https://relay.liuzifeng.top"

        private const val PREFS = "gasw.v1"
        private const val KEY_SERVERS = "servers"
        private const val KEY_ACTIVE = "active_id"
        private const val KEY_THEME = "theme"
        private const val KEY_UI_MODE = "ui_mode"
        private const val KEY_UNIT = "temp_unit"
        private const val LEGACY_XP_THEME = "XP"
        private const val KEY_RELAY = "relay"
        private const val KEY_JWT = "jwt"
        private const val KEY_ACCOUNT_ID = "account_id"
        private const val KEY_ACCOUNT_NAME = "account_name"
        private const val KEY_ACCOUNT_EMAIL = "account_email"
        private const val KEY_TICK_PREFIX = "tick_"
        private const val KEY_SNAPSHOT_PREFIX = "snapshot_"
    }

    private val prefs = context.applicationContext.getSharedPreferences(PREFS, Context.MODE_PRIVATE)

    var servers: List<ServerConfig>
        get() = runCatching { decodeServers(prefs.getString(KEY_SERVERS, null)) }.getOrDefault(emptyList())
        set(value) {
            prefs.edit().putString(KEY_SERVERS, encodeServers(value)).apply()
        }

    var activeId: String?
        get() = prefs.getString(KEY_ACTIVE, null)
        set(value) {
            prefs.edit().putString(KEY_ACTIVE, value).apply()
        }

    var themeMode: ThemeMode
        get() {
            val raw = prefs.getString(KEY_THEME, null) ?: return ThemeMode.GASW
            if (raw == LEGACY_XP_THEME) {
                // Migration: the old XP appearance slot became the WinUI 3 UI mode.
                // Fall back to the default colour theme and persist the new state.
                prefs.edit()
                    .putString(KEY_THEME, ThemeMode.GASW.name)
                    .putString(KEY_UI_MODE, UiMode.WINUI3.name)
                    .apply()
                return ThemeMode.GASW
            }
            return runCatching { ThemeMode.valueOf(raw) }.getOrDefault(ThemeMode.GASW)
        }
        set(value) {
            prefs.edit().putString(KEY_THEME, value.name).apply()
        }

    var uiMode: UiMode
        get() = runCatching { UiMode.valueOf(prefs.getString(KEY_UI_MODE, null) ?: "") }
            .getOrDefault(UiMode.STANDARD)
        set(value) {
            prefs.edit().putString(KEY_UI_MODE, value.name).apply()
        }

    var tempUnit: TempUnit
        get() = runCatching { TempUnit.valueOf(prefs.getString(KEY_UNIT, null) ?: "") }
            .getOrDefault(TempUnit.C)
        set(value) {
            prefs.edit().putString(KEY_UNIT, value.name).apply()
        }

    /** 自定义背景图（应用私有目录内的绝对路径，空表示未设置）。 */
    var backgroundPath: String?
        get() = prefs.getString("backgroundPath", null)
        set(value) = prefs.edit().putString("backgroundPath", value).apply()

    var relayUrl: String
        get() = prefs.getString(KEY_RELAY, null)?.takeIf { it.isNotBlank() } ?: DEFAULT_RELAY
        set(value) {
            prefs.edit().putString(KEY_RELAY, value).apply()
        }

    var jwt: String?
        get() = prefs.getString(KEY_JWT, null)?.takeIf { it.isNotBlank() }
        set(value) {
            prefs.edit().putString(KEY_JWT, value).apply()
        }

    var account: Account?
        get() {
            val id = prefs.getString(KEY_ACCOUNT_ID, null) ?: return null
            return Account(
                id = id,
                name = prefs.getString(KEY_ACCOUNT_NAME, "").orEmpty(),
                email = prefs.getString(KEY_ACCOUNT_EMAIL, "").orEmpty(),
            )
        }
        set(value) {
            prefs.edit()
                .putString(KEY_ACCOUNT_ID, value?.id)
                .putString(KEY_ACCOUNT_NAME, value?.name)
                .putString(KEY_ACCOUNT_EMAIL, value?.email)
                .apply()
        }

    fun upsertServer(server: ServerConfig) {
        val current = servers
        servers = if (current.any { it.id == server.id }) {
            current.map { if (it.id == server.id) server else it }
        } else {
            current + server
        }
    }

    fun removeServer(id: String) {
        servers = servers.filterNot { it.id == id }
        prefs.edit().remove(KEY_TICK_PREFIX + id).remove(KEY_SNAPSHOT_PREFIX + id).apply()
        if (activeId == id) activeId = null
    }

    fun touch(id: String, atMillis: Long = System.currentTimeMillis()) {
        val current = servers
        if (current.none { it.id == id }) return
        servers = current.map { if (it.id == id) it.copy(lastSeen = atMillis) else it }
    }

    fun saveTick(serverId: String, raw: String) {
        prefs.edit().putString(KEY_TICK_PREFIX + serverId, raw).apply()
    }

    fun loadTick(serverId: String): String? = prefs.getString(KEY_TICK_PREFIX + serverId, null)

    fun saveSnapshot(serverId: String, raw: String) {
        prefs.edit().putString(KEY_SNAPSHOT_PREFIX + serverId, raw).apply()
    }

    fun loadSnapshot(serverId: String): String? = prefs.getString(KEY_SNAPSHOT_PREFIX + serverId, null)

    fun clearSession() {
        prefs.edit()
            .remove(KEY_JWT)
            .remove(KEY_ACCOUNT_ID)
            .remove(KEY_ACCOUNT_NAME)
            .remove(KEY_ACCOUNT_EMAIL)
            .apply()
    }

    // ------------------------------------------------------------- serialisation

    private fun encodeServers(list: List<ServerConfig>): String {
        val array = JSONArray()
        list.forEach { s ->
            array.put(
                JSONObject()
                    .put("id", s.id)
                    .put("kind", s.kind.name)
                    .put("name", s.name)
                    .put("host", s.host)
                    .put("port", s.port)
                    .put("pin", s.pin)
                    .put("relay", s.relay)
                    .put("deviceId", s.deviceId)
                    .put("token", s.token)
                    .put("lastSeen", s.lastSeen),
            )
        }
        return array.toString()
    }

    private fun decodeServers(raw: String?): List<ServerConfig> {
        if (raw.isNullOrBlank()) return emptyList()
        val array = JSONArray(raw)
        val out = ArrayList<ServerConfig>(array.length())
        for (i in 0 until array.length()) {
            val o = array.optJSONObject(i) ?: continue
            out += ServerConfig(
                id = o.optString("id").ifBlank { UUID.randomUUID().toString() },
                kind = runCatching { ServerKind.valueOf(o.optString("kind")) }.getOrDefault(ServerKind.DIRECT),
                name = o.optString("name"),
                host = o.optString("host"),
                port = o.optInt("port", 8899),
                pin = o.optString("pin"),
                relay = o.optString("relay"),
                deviceId = o.optString("deviceId"),
                token = o.optString("token"),
                lastSeen = o.optLong("lastSeen", 0L),
            )
        }
        return out
    }
}
