package top.liuzifeng.gasw.data

/**
 * URL shaping for both transports. Kept pure so unit tests can pin the exact
 * strings the app connects to.
 */
data class LanEndpoint(val host: String, val port: Int = 8899, val pin: String = "")

object Endpoints {

    /** Accepts `192.168.1.5`, `10.0.0.2:8899`, `ws://host:8899/ws?pin=1234`, `http://host`. */
    fun parseLan(input: String, defaultPort: Int = 8899): LanEndpoint? {
        var s = input.trim()
        if (s.isEmpty()) return null
        for (scheme in listOf("ws://", "wss://", "http://", "https://")) {
            if (s.startsWith(scheme, ignoreCase = true)) {
                s = s.substring(scheme.length)
                break
            }
        }
        var pin = ""
        val q = s.indexOf('?')
        if (q >= 0) {
            val query = s.substring(q + 1)
            s = s.substring(0, q)
            query.split('&').forEach { pair ->
                if (pair.substringBefore('=').equals("pin", true)) pin = pair.substringAfter('=', "")
            }
        }
        s = s.substringBefore('/')
        var host = s
        var port = defaultPort
        val firstColon = s.indexOf(':')
        val lastColon = s.lastIndexOf(':')
        if (firstColon > 0 && firstColon == lastColon) {
            host = s.substring(0, firstColon)
            port = s.substring(lastColon + 1).toIntOrNull() ?: defaultPort
        }
        if (host.isBlank()) return null
        return LanEndpoint(host = host, port = port, pin = pin)
    }

    /** OkHttp needs an http(s) URL; it upgrades to ws(s) for WebSocket calls. */
    fun directUrl(endpoint: LanEndpoint): String {
        val base = "http://${endpoint.host}:${endpoint.port}/ws"
        return if (endpoint.pin.isBlank()) base else "$base?pin=${endpoint.pin}"
    }

    fun directWsUrl(endpoint: LanEndpoint): String {
        val base = "ws://${endpoint.host}:${endpoint.port}/ws"
        return if (endpoint.pin.isBlank()) base else "$base?pin=${endpoint.pin}"
    }

    /** `relay.example.com` → `https://relay.example.com`; explicit schemes win; strips a pasted `/api/v1`. */
    fun relayRoot(base: String, default: String = Store.DEFAULT_RELAY): String {
        var s = base.trim().ifEmpty { default }
        val hasScheme = s.startsWith("http://", true) || s.startsWith("https://", true)
        if (!hasScheme) s = "https://$s"
        return try {
            val uri = java.net.URI(s)
            val host = uri.host ?: return s.trimEnd('/')
            val isLocal = host == "localhost" || host == "127.0.0.1" || host.matches(Regex("""^\d{1,3}(\.\d{1,3}){3}$"""))
            val scheme = if (isLocal) "http" else (uri.scheme ?: "https")
            if (uri.port > 0) "$scheme://$host:${uri.port}" else "$scheme://$host"
        } catch (e: Exception) {
            s.trimEnd('/')
        }
    }

    fun relayWsUrl(base: String): String = "${relayRoot(base)}/ws?role=viewer"

    fun restBase(base: String): String = "${relayRoot(base)}/api/v1"

    fun verificationUrl(uri: String, userCode: String): String {
        if (!uri.contains("code", true) || !uri.contains("=", true)) {
            return "$uri?code=$userCode"
        }
        return uri
    }
}
