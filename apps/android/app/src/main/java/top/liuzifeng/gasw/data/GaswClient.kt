package top.liuzifeng.gasw.data

import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.channels.BufferOverflow
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asSharedFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.suspendCancellableCoroutine
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import org.json.JSONObject
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.atomic.AtomicReference
import kotlin.coroutines.resume
import kotlin.math.min
import kotlin.random.Random

sealed interface ConnTarget {
    data class Direct(val host: String, val port: Int, val pin: String) : ConnTarget
    data class Relay(val baseUrl: String, val token: String, val deviceId: String) : ConnTarget
}

/**
 * WebSocket client for both transports with the protocol's liveness rules:
 * JSON `ping` every 20 s, reconnect with 1 s → 30 s exponential backoff, fatal
 * `unauthorized` stops retrying so the UI can ask for a fresh PIN / sign-in.
 */
class GaswClient(
    private val http: OkHttpClient = OkHttpClient.Builder()
        .connectTimeout(12, TimeUnit.SECONDS)
        .readTimeout(0, TimeUnit.MILLISECONDS)
        .writeTimeout(15, TimeUnit.SECONDS)
        .retryOnConnectionFailure(true)
        .build(),
) {
    sealed interface State {
        data object Idle : State
        data object Connecting : State
        data class Connected(val hello: HelloInfo) : State
        data class Reconnecting(val attempt: Int, val nextDelayMs: Long) : State
        data class Failed(val reason: String) : State
        data object Paused : State
    }

    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private val _state = MutableStateFlow<State>(State.Idle)
    private val _frames = MutableSharedFlow<Protocol.Frame>(
        replay = 0,
        extraBufferCapacity = 128,
        onBufferOverflow = BufferOverflow.DROP_OLDEST,
    )

    val state: StateFlow<State> = _state.asStateFlow()
    val frames: SharedFlow<Protocol.Frame> = _frames.asSharedFlow()

    @Volatile private var target: ConnTarget? = null
    @Volatile private var socket: WebSocket? = null
    private var loopJob: Job? = null

    val connected: Boolean get() = _state.value is State.Connected

    // ------------------------------------------------------------------ commands

    fun start(t: ConnTarget) {
        target = t
        loopJob?.cancel()
        socket?.cancel()
        socket = null
        loopJob = scope.launch { loop(t) }
    }

    /** Manual retry (pull-to-refresh, reconnect button). */
    fun reconnectNow() {
        val t = target ?: return
        start(t)
    }

    fun stop() {
        loopJob?.cancel()
        loopJob = null
        socket?.close(1000, "bye")
        socket = null
        _state.value = State.Idle
    }

    fun pause() {
        loopJob?.cancel()
        loopJob = null
        socket?.close(1000, "paused")
        socket = null
        _state.value = State.Paused
    }

    fun resume() {
        val t = target ?: return
        if (_state.value is State.Paused || _state.value is State.Failed) start(t)
    }

    fun clearTarget() {
        stop()
        target = null
    }

    fun send(json: JSONObject): Boolean = socket?.send(json.toString()) ?: false

    fun subscribe(): Boolean = send(
        JSONObject()
            .put("type", "subscribe")
            .put("topics", org.json.JSONArray().put("tick").put("alert"))
            .put("intervalMs", 1000),
    )

    fun request(requestId: String, what: String, seconds: Int? = null, step: Int? = null): Boolean {
        val o = JSONObject().put("type", "request").put("id", requestId).put("what", what)
        if (seconds != null) o.put("seconds", seconds)
        if (step != null) o.put("step", step)
        return send(o)
    }

    fun command(action: String, payload: JSONObject.() -> Unit = {}): Boolean = send(
        JSONObject().put("type", "command").put("action", action).apply(payload),
    )

    /** Capability discovery uses a dedicated frame, not a device command. */
    fun capabilities(): Boolean = send(JSONObject().put("type", "capabilities"))

    fun invokeCapability(capabilityId: String, params: JSONObject): Boolean = send(
        JSONObject()
            .put("type", "invoke")
            .put("id", "cap-" + System.nanoTime())
            .put("capability", capabilityId)
            .put("params", params),
    )

    // -------------------------------------------------------------------- engine

    private suspend fun loop(t: ConnTarget) {
        var attempt = 0
        while (currentCoroutineContext().isActive) {
            if (attempt == 0) {
                _state.value = State.Connecting
            } else {
                val wait = backoffMs(attempt)
                _state.value = State.Reconnecting(attempt, wait)
                delay(wait)
            }
            val result = runSession(t)
            if (result.fatalCode != null) {
                _state.value = State.Failed(result.fatalCode)
                return
            }
            attempt = if (result.hadHello) 1 else attempt + 1
        }
    }

    internal fun backoffMs(attempt: Int): Long {
        if (attempt <= 0) return 0L
        val base = min(30_000L, 1_000L shl (attempt - 1).coerceIn(0, 5))
        val jitter = Random.nextDouble(0.85, 1.15)
        return (base * jitter).toLong().coerceIn(800L, 30_000L)
    }

    private suspend fun runSession(t: ConnTarget): SessionResult {
        val helloSeen = AtomicBoolean(false)
        val fatal = AtomicReference<String?>(null)
        var heartbeat: Job? = null
        var watchdog: Job? = null

        val result = suspendCancellableCoroutine<SessionResult> { cont ->
            val listener = object : WebSocketListener() {
                override fun onOpen(webSocket: WebSocket, response: Response) {
                    socket = webSocket
                    if (t is ConnTarget.Relay) webSocket.send(authFrame(t).toString())
                    heartbeat = scope.launch {
                        while (isActive) {
                            delay(HEARTBEAT_MS)
                            val ts = System.currentTimeMillis() / 1000.0
                            webSocket.send(JSONObject().put("type", "ping").put("ts", ts).toString())
                        }
                    }
                    watchdog = scope.launch {
                        delay(HELLO_TIMEOUT_MS)
                        if (!helloSeen.get()) webSocket.cancel()
                    }
                }

                override fun onMessage(webSocket: WebSocket, text: String) {
                    val frame = Protocol.frame(text)
                    when (frame) {
                        is Protocol.Frame.Hello -> {
                            helloSeen.set(true)
                            watchdog?.cancel()
                            _state.value = State.Connected(frame.info)
                            subscribe()
                        }
                        is Protocol.Frame.ProtocolError -> {
                            if (!helloSeen.get()) fatal.set(frame.code)
                        }
                        else -> Unit
                    }
                    _frames.tryEmit(frame)
                }

                override fun onFailure(webSocket: WebSocket, error: Throwable, response: Response?) {
                    socket = null
                    if (response?.code == 401 || response?.code == 403) fatal.set("unauthorized")
                    if (cont.isActive) {
                        cont.resume(
                            SessionResult(
                                hadHello = helloSeen.get(),
                                reason = error.message ?: error::class.java.simpleName,
                                fatalCode = fatal.get(),
                            ),
                        )
                    }
                }

                override fun onClosing(webSocket: WebSocket, code: Int, reason: String) {
                    webSocket.close(1000, null)
                }

                override fun onClosed(webSocket: WebSocket, code: Int, reason: String) {
                    socket = null
                    if (cont.isActive) {
                        cont.resume(
                            SessionResult(
                                hadHello = helloSeen.get(),
                                reason = reason.ifBlank { "closed($code)" },
                                fatalCode = fatal.get(),
                            ),
                        )
                    }
                }
            }
            val ws = http.newWebSocket(buildRequest(t), listener)
            socket = ws
            cont.invokeOnCancellation {
                heartbeat?.cancel()
                watchdog?.cancel()
                ws.cancel()
            }
        }
        heartbeat?.cancel()
        watchdog?.cancel()
        socket = null
        return result
    }

    private fun buildRequest(t: ConnTarget): Request {
        val url = when (t) {
            is ConnTarget.Direct -> Endpoints.directUrl(LanEndpoint(t.host, t.port, t.pin))
            is ConnTarget.Relay -> Endpoints.relayWsUrl(t.baseUrl)
        }
        return Request.Builder().url(url).build()
    }

    private fun authFrame(t: ConnTarget.Relay): JSONObject = JSONObject()
        .put("type", "auth")
        .put("role", "viewer")
        .put("token", t.token)
        .put("deviceId", t.deviceId)

    private data class SessionResult(val hadHello: Boolean, val reason: String, val fatalCode: String?)

    private companion object {
        const val HEARTBEAT_MS = 20_000L
        const val HELLO_TIMEOUT_MS = 15_000L
    }
}
