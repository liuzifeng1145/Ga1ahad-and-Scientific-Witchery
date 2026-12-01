package cn.excalibur.monitor.data

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import org.json.JSONArray
import org.json.JSONObject
import java.util.concurrent.TimeUnit

data class CloudDevice(
    val deviceId: String,
    val name: String,
    val online: Boolean = false,
    val lastSeen: Long = 0L,
)

data class DeviceCode(
    val deviceCode: String,
    val userCode: String,
    val verificationUri: String,
    val interval: Int = 5,
    val expiresIn: Int = 900,
    val clientId: String = "",
)

data class AuthProvider(
    val id: String,
    val label: String,
    val kind: String,
    val accent: String,
    val ready: Boolean,
)

data class RedirectStart(val state: String, val url: String, val provider: String)

data class LocalStatus(val enabled: Boolean, val initialized: Boolean, val name: String)

sealed interface PollResult {
    data object Pending : PollResult

    data class Ok(
        val token: String,
        val account: Account,
        val devices: List<CloudDevice>,
    ) : PollResult

    data class Failed(val reason: String) : PollResult
}

/**
 * Minimal relay REST client (PROTOCOL.md §6): device-code sign-in, demo accounts,
 * account/device listing. Blocking OkHttp calls hop to [Dispatchers.IO].
 */
class RelayApi(
    private val http: OkHttpClient = OkHttpClient.Builder()
        .connectTimeout(10, TimeUnit.SECONDS)
        .readTimeout(20, TimeUnit.SECONDS)
        .build(),
) {
    private val jsonType = "application/json; charset=utf-8".toMediaType()

    suspend fun localStatus(base: String): Result<LocalStatus> = withContext(Dispatchers.IO) {
        runCatching {
            val body = JSONObject(getText("${Endpoints.restBase(base)}/auth/local/status", null))
            LocalStatus(
                enabled = body.optBoolean("enabled", false),
                initialized = body.optBoolean("initialized", false),
                name = body.optString("name"),
            )
        }
    }

    /** 远程访问：设备 ID + 访问密码 换取会话（不需要账户登录）。 */
    suspend fun joinRemote(base: String, deviceCode: String, pin: String): Result<PollResult> = withContext(Dispatchers.IO) {
        runCatching {
            parseSession(
                JSONObject(
                    postJson(
                        "${Endpoints.restBase(base)}/remote/join",
                        JSONObject().put("deviceCode", deviceCode).put("pin", pin),
                        null,
                    ),
                ),
            )
        }
    }

    suspend fun pairCode(base: String, code: String): Result<PollResult> = withContext(Dispatchers.IO) {
        runCatching {
            parseSession(
                JSONObject(
                    postJson("${Endpoints.restBase(base)}/auth/local/pair", JSONObject().put("code", code), null),
                ),
            )
        }
    }

    suspend fun localLogin(base: String, name: String, passphrase: String): Result<PollResult> = withContext(Dispatchers.IO) {
        runCatching {
            parseSession(
                JSONObject(
                    postJson(
                        "${Endpoints.restBase(base)}/auth/local/login",
                        JSONObject().put("name", name).put("passphrase", passphrase),
                        null,
                    ),
                ),
            )
        }
    }

    private fun parseSession(body: JSONObject): PollResult = when (body.optString("status")) {
        "ok" -> PollResult.Ok(
            token = body.optString("token"),
            account = account(body.optJSONObject("account")),
            devices = devices(body.optJSONArray("devices")),
        )
        "error" -> PollResult.Failed(body.optString("message", "sign_in_failed"))
        else -> PollResult.Pending
    }

    suspend fun providers(base: String): Result<List<AuthProvider>> = withContext(Dispatchers.IO) {
        runCatching {
            val root = JSONObject(getText("${Endpoints.restBase(base)}/providers", null))
            val arr = root.optJSONArray("providers") ?: JSONArray()
            (0 until arr.length()).mapNotNull { i ->
                val o = arr.optJSONObject(i) ?: return@mapNotNull null
                AuthProvider(
                    id = o.optString("id"),
                    label = o.optString("label"),
                    kind = o.optString("kind"),
                    accent = o.optString("accent"),
                    ready = o.optBoolean("ready", true),
                )
            }
        }
    }

    suspend fun startRedirect(base: String, provider: String): Result<RedirectStart> = withContext(Dispatchers.IO) {
        runCatching {
            val body = JSONObject(postJson("${Endpoints.restBase(base)}/auth/start", JSONObject().put("provider", provider), null))
            RedirectStart(
                state = body.optString("state"),
                url = body.optString("url"),
                provider = body.optString("provider", provider),
            )
        }
    }

    suspend fun session(base: String, state: String): Result<PollResult> = withContext(Dispatchers.IO) {
        runCatching {
            val body = JSONObject(
                postJson("${Endpoints.restBase(base)}/auth/session", JSONObject().put("state", state), null),
            )
            when (body.optString("status")) {
                "ok" -> {
                    val account = account(body.optJSONObject("account"))
                    val devices = devices(body.optJSONArray("devices"))
                    PollResult.Ok(body.optString("token"), account, devices)
                }
                "error" -> PollResult.Failed(body.optString("message", "sign_in_failed"))
                else -> PollResult.Pending
            }
        }
    }

    suspend fun deviceCode(base: String): Result<DeviceCode> = withContext(Dispatchers.IO) {
        runCatching {
            val body = JSONObject(postJson("${Endpoints.restBase(base)}/auth/device-code", JSONObject(), null))
            val code = DeviceCode(
                deviceCode = body.optString("deviceCode"),
                userCode = body.optString("userCode"),
                verificationUri = body.optString("verificationUri"),
                interval = body.optInt("interval", 5),
                expiresIn = body.optInt("expiresIn", 900),
                clientId = body.optString("clientId"),
            )
            require(code.deviceCode.isNotBlank() && code.userCode.isNotBlank()) { "malformed device-code response" }
            code
        }
    }

    suspend fun poll(base: String, deviceCode: String): Result<PollResult> = withContext(Dispatchers.IO) {
        runCatching {
            val body = JSONObject(
                postJson("${Endpoints.restBase(base)}/auth/poll", JSONObject().put("deviceCode", deviceCode), null),
            )
            when (body.optString("status")) {
                "ok" -> PollResult.Ok(
                    token = body.optString("token"),
                    account = account(body.optJSONObject("account")),
                    devices = devices(body.optJSONArray("devices")),
                )
                "pending" -> PollResult.Pending
                "expired" -> PollResult.Failed("expired")
                else -> PollResult.Failed(body.optString("error", "unknown"))
            }
        }
    }

    suspend fun demo(base: String, name: String, pin: String): Result<PollResult.Ok> = withContext(Dispatchers.IO) {
        runCatching {
            val body = JSONObject(
                postJson(
                    "${Endpoints.restBase(base)}/auth/demo",
                    JSONObject().put("name", name).put("pin", pin),
                    null,
                ),
            )
            val token = body.optString("token")
            require(token.isNotBlank()) { body.optString("error", "demo_unavailable") }
            PollResult.Ok(
                token = token,
                account = account(body.optJSONObject("account")),
                devices = devices(body.optJSONArray("devices")),
            )
        }
    }

    suspend fun me(base: String, token: String): Result<PollResult.Ok> = withContext(Dispatchers.IO) {
        runCatching {
            val body = JSONObject(getText("${Endpoints.restBase(base)}/me", token))
            PollResult.Ok(
                token = token,
                account = account(body.optJSONObject("account")),
                devices = devices(body.optJSONArray("devices")),
            )
        }
    }

    suspend fun devices(base: String, token: String): Result<List<CloudDevice>> = withContext(Dispatchers.IO) {
        runCatching {
            val text = getText("${Endpoints.restBase(base)}/devices", token).trim()
            when {
                text.startsWith("[") -> devices(JSONArray(text))
                text.isBlank() -> emptyList()
                else -> devices(JSONObject(text).optJSONArray("devices"))
            }
        }
    }

    suspend fun unbind(base: String, token: String, deviceId: String): Result<Unit> = withContext(Dispatchers.IO) {
        runCatching {
            val request = Request.Builder()
                .url("${Endpoints.restBase(base)}/devices/$deviceId")
                .delete()
                .header("Authorization", "Bearer $token")
                .build()
            http.newCall(request).execute().use { response ->
                if (!response.isSuccessful) error("HTTP ${response.code}")
            }
            Unit
        }
    }

    // ------------------------------------------------------------------ plumbing

    private fun getText(url: String, token: String?): String {
        val builder = Request.Builder().url(url).get().header("Accept", "application/json")
        if (!token.isNullOrBlank()) builder.header("Authorization", "Bearer $token")
        http.newCall(builder.build()).execute().use { response ->
            val text = response.body?.string().orEmpty()
            if (!response.isSuccessful) error(httpError(response.code, text))
            return text
        }
    }

    private fun postJson(url: String, payload: JSONObject, token: String?): String {
        val builder = Request.Builder()
            .url(url)
            .post(payload.toString().toRequestBody(jsonType))
            .header("Accept", "application/json")
        if (!token.isNullOrBlank()) builder.header("Authorization", "Bearer $token")
        http.newCall(builder.build()).execute().use { response ->
            val text = response.body?.string().orEmpty()
            if (!response.isSuccessful) error(httpError(response.code, text))
            return text
        }
    }

    private fun httpError(code: Int, body: String): String {
        val message = runCatching { JSONObject(body).optString("error") }.getOrDefault("")
        return "HTTP $code" + if (message.isNotBlank()) " · $message" else ""
    }

    private fun account(o: JSONObject?): Account = if (o == null) {
        Account()
    } else {
        Account(
            id = o.optString("id"),
            name = o.optString("name"),
            email = o.optString("email"),
        )
    }

    private fun devices(array: JSONArray?): List<CloudDevice> {
        if (array == null) return emptyList()
        val out = ArrayList<CloudDevice>(array.length())
        for (i in 0 until array.length()) {
            val o = array.optJSONObject(i) ?: continue
            val id = o.optString("deviceId").ifBlank { o.optString("id") }
            if (id.isBlank()) continue
            out += CloudDevice(
                deviceId = id,
                name = o.optString("name").ifBlank { id },
                online = o.optBoolean("online", false),
                lastSeen = o.optLong("lastSeen", 0L),
            )
        }
        return out
    }
}
