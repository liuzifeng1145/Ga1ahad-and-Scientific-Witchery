package top.liuzifeng.gasw

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import top.liuzifeng.gasw.data.Account
import top.liuzifeng.gasw.data.CapabilitiesInfo
import org.json.JSONObject
import top.liuzifeng.gasw.data.AuthProvider
import top.liuzifeng.gasw.data.CloudDevice
import top.liuzifeng.gasw.data.ConnTarget
import top.liuzifeng.gasw.data.Endpoints
import top.liuzifeng.gasw.data.GaswClient
import top.liuzifeng.gasw.data.HelloInfo
import top.liuzifeng.gasw.data.LocalStatus
import top.liuzifeng.gasw.data.PollResult
import top.liuzifeng.gasw.data.ProcInfo
import top.liuzifeng.gasw.data.Protocol
import top.liuzifeng.gasw.data.RelayApi
import top.liuzifeng.gasw.data.SeriesBuffer
import top.liuzifeng.gasw.data.ServerConfig
import top.liuzifeng.gasw.data.ServerKind
import top.liuzifeng.gasw.data.SnapshotInfo
import top.liuzifeng.gasw.data.Store
import top.liuzifeng.gasw.data.TempUnit
import top.liuzifeng.gasw.data.ThemeMode
import top.liuzifeng.gasw.data.UiMode
import top.liuzifeng.gasw.data.Threshold
import top.liuzifeng.gasw.data.TickInfo
import top.liuzifeng.gasw.data.Units
import top.liuzifeng.gasw.ui.CachedLive
import top.liuzifeng.gasw.ui.CloudUi
import top.liuzifeng.gasw.ui.ConnUi
import top.liuzifeng.gasw.ui.DeviceCard
import top.liuzifeng.gasw.ui.FanReading
import top.liuzifeng.gasw.ui.HistoryUi
import top.liuzifeng.gasw.ui.Live
import top.liuzifeng.gasw.ui.OnboardUi
import top.liuzifeng.gasw.ui.RootTab
import top.liuzifeng.gasw.ui.Screen
import top.liuzifeng.gasw.ui.SensorState
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch

/**
 * Single source of truth for the whole app: navigation, the active connection,
 * the rolling sensor history accumulated in memory, cloud sign-in and settings.
 */
class AppViewModel(app: Application) : AndroidViewModel(app) {

    private companion object {
        const val DEMO_PIN = "1337"
        const val CONNECT_TIMEOUT_MS = 20_000L
        const val SERIES_CAPACITY = 180
        const val SENSOR_CAPACITY = 300
        const val PERSIST_EVERY = 10L
    }

    private val store = Store(app)

    /** 自定义背景（null = 未设置）。 */
    val backgroundPath: String? get() = store.backgroundPath
    private val _backgroundVersion = MutableStateFlow(0)
    val backgroundVersion = _backgroundVersion

    fun updateBackground(path: String?) {
        store.backgroundPath = path
        _backgroundVersion.value = _backgroundVersion.value + 1
    }
    private val api = RelayApi()
    val client = GaswClient()
    private val scope = viewModelScope

    // ------------------------------------------------------------------ navigation

    private val _screen = MutableStateFlow<Screen>(Screen.Root)
    val screen: StateFlow<Screen> = _screen

    private val _rootTab = MutableStateFlow(RootTab.DEVICES)
    val rootTab: StateFlow<RootTab> = _rootTab

    // ---------------------------------------------------------------------- servers

    private val _servers = MutableStateFlow(store.servers)
    val servers: StateFlow<List<ServerConfig>> = _servers

    private val _activeId = MutableStateFlow(store.activeId)
    val activeId: StateFlow<String?> = _activeId

    val activeServer: StateFlow<ServerConfig?> = combine(_servers, _activeId) { list, id ->
        list.firstOrNull { it.id == id }
    }.stateIn(scope, SharingStarted.Eagerly, null)

    private val _cached = MutableStateFlow<Map<String, CachedLive>>(emptyMap())

    // --------------------------------------------------------------------- settings

    private val _theme = MutableStateFlow(store.themeMode)
    val theme: StateFlow<ThemeMode> = _theme

    // Read after themeMode on purpose: reading themeMode migrates a legacy
    // "XP" preference into UiMode.WINUI3 before uiMode is loaded below.
    private val _uiMode = MutableStateFlow(store.uiMode)
    val uiMode: StateFlow<UiMode> = _uiMode

    private val _tempUnit = MutableStateFlow(store.tempUnit)
    val tempUnit: StateFlow<TempUnit> = _tempUnit

    private val _relayUrl = MutableStateFlow(store.relayUrl)
    val relayUrl: StateFlow<String> = _relayUrl

    private val _account = MutableStateFlow(store.account)
    val account: StateFlow<Account?> = _account

    private val _signedIn = MutableStateFlow(store.jwt != null)
    val signedIn: StateFlow<Boolean> = _signedIn

    // ------------------------------------------------------------------ live data

    private val _conn = MutableStateFlow<ConnUi>(ConnUi.Idle)
    val conn: StateFlow<ConnUi> = _conn

    private val _hello = MutableStateFlow<HelloInfo?>(null)
    val hello: StateFlow<HelloInfo?> = _hello

    private val _capabilities = MutableStateFlow<CapabilitiesInfo?>(null)
    val capabilities: StateFlow<CapabilitiesInfo?> = _capabilities
    private val _capabilityError = MutableStateFlow<String?>(null)
    val capabilityError: StateFlow<String?> = _capabilityError
    private var capabilityTimeoutJob: Job? = null

    private val _snapshot = MutableStateFlow<SnapshotInfo?>(null)
    val snapshot: StateFlow<SnapshotInfo?> = _snapshot

    private val _live = MutableStateFlow(Live())
    val live: StateFlow<Live> = _live

    private val _sensors = MutableStateFlow(SensorState())
    val sensors: StateFlow<SensorState> = _sensors

    private val _processes = MutableStateFlow<List<ProcInfo>>(emptyList())
    val processes: StateFlow<List<ProcInfo>> = _processes

    private val _history = MutableStateFlow<HistoryUi>(HistoryUi.Idle)
    val history: StateFlow<HistoryUi> = _history

    private val _alerts = MutableStateFlow<List<top.liuzifeng.gasw.data.AlertInfo>>(emptyList())
    val alerts: StateFlow<List<top.liuzifeng.gasw.data.AlertInfo>> = _alerts

    private val _pinExpired = MutableStateFlow(false)
    val pinExpired: StateFlow<Boolean> = _pinExpired

    // ---------------------------------------------------------------- onboarding

    private val _onboard = MutableStateFlow<OnboardUi>(OnboardUi.Idle)
    val onboard: StateFlow<OnboardUi> = _onboard

    private val _cloud = MutableStateFlow<CloudUi>(CloudUi.Idle)
    val cloud: StateFlow<CloudUi> = _cloud

    /** Sign-in providers advertised by the relay (?/providers). */
    private val _providers = MutableStateFlow<List<AuthProvider>>(emptyList())
    val providers: StateFlow<List<AuthProvider>> = _providers

    /** Relay-local owner account state (zero-registration "米家式" login). */
    private val _localAuth = MutableStateFlow(LocalStatus(false, false, ""))
    val localAuth: StateFlow<LocalStatus> = _localAuth

    /** URLs that must be opened in the system browser (QQ / WeChat sign-in). */
    private val _openExternal = MutableSharedFlow<String>(extraBufferCapacity = 4)
    val openExternal: SharedFlow<String> = _openExternal

    private val _refreshing = MutableStateFlow(false)
    val refreshing: StateFlow<Boolean> = _refreshing

    val deviceCards: StateFlow<List<DeviceCard>> = combine(
        _servers,
        _activeId,
        _live,
        _conn,
        _cached,
    ) { servers, activeId, live, conn, cached ->
        servers.map { server ->
            val active = server.id == activeId
            val cache = cached[server.id]
            DeviceCard(
                server = server,
                online = active && conn is ConnUi.Connected,
                active = active,
                cpu = if (active) live.cpuLoad else cache?.cpu,
                gpu = if (active) live.gpuLoad else cache?.gpu,
                gpuPresent = if (active) live.gpuPresent else cache?.gpuPresent ?: false,
                mem = if (active) Units.ratio(live.memUsed, live.memTotal) else Units.ratio(cache?.memUsed, cache?.memTotal),
                memUsed = if (active) live.memUsed else cache?.memUsed,
                memTotal = if (active) live.memTotal else cache?.memTotal,
                cpuTemp = if (active) live.cpuTemp else null,
                cpuClock = if (active) live.cpuClock else null,
                gpuTemp = if (active) live.gpuTemp else null,
                gpuClock = if (active) live.gpuClock else null,
                gpuFanRpm = if (active) live.gpuFanRpm else null,
                gpuMemUsed = if (active) live.gpuMemUsed else null,
                gpuMemTotal = if (active) live.gpuMemTotal else null,
                storageUsed = if (active) live.storageUsed else null,
                storageTemp = if (active) live.storageTemp else null,
                downBps = if (active) live.downBps else null,
                upBps = if (active) live.upBps else null,
                watts = if (active) live.watts else null,
                lastSeen = server.lastSeen,
            )
        }
    }.stateIn(scope, SharingStarted.Eagerly, emptyList())

    // ------------------------------------------------------------------ in-memory history

    private val cpuSeries = SeriesBuffer(SERIES_CAPACITY)
    private val gpuSeries = SeriesBuffer(SERIES_CAPACITY)
    private val memSeries = SeriesBuffer(SERIES_CAPACITY)
    private val tempSeries = SeriesBuffer(SERIES_CAPACITY)
    private val downSeries = SeriesBuffer(SERIES_CAPACITY)
    private val upSeries = SeriesBuffer(SERIES_CAPACITY)
    private val sensorSeries = HashMap<String, SeriesBuffer>()
    private var sensorCatalog: List<top.liuzifeng.gasw.data.SensorDef> = emptyList()

    private var pendingServer: ServerConfig? = null
    private var pendingJob: Job? = null
    private var cloudJob: Job? = null
    private var backgroundJob: Job? = null
    private var requestedHistory: Int? = null
    private var historyCounter = 0

    init {
        reloadCache()
        scope.launch { client.state.collect(::onClientState) }
        scope.launch { client.frames.collect(::onFrame) }
    }

    override fun onCleared() {
        super.onCleared()
        pendingJob?.cancel()
        cloudJob?.cancel()
        backgroundJob?.cancel()
        client.stop()
    }

    // ------------------------------------------------------------------ lifecycle

    fun onForeground() {
        backgroundJob?.cancel()
        val server = activeServer.value ?: return
        when (client.state.value) {
            is GaswClient.State.Connected,
            is GaswClient.State.Connecting,
            is GaswClient.State.Reconnecting,
            -> Unit
            else -> connectInternal(server, persist = true)
        }
    }

    fun onBackground() {
        backgroundJob?.cancel()
        backgroundJob = scope.launch {
            delay(30_000)
            client.pause()
        }
    }

    // ------------------------------------------------------------------ navigation

    fun openDevices() {
        _rootTab.value = RootTab.DEVICES
        _screen.value = Screen.Root
    }

    fun setRootTab(tab: RootTab) {
        _rootTab.value = tab
    }

    fun openSettings() {
        _rootTab.value = RootTab.SETTINGS
        _screen.value = Screen.Root
    }

    fun openAddDevice() {
        _onboard.value = OnboardUi.Idle
        _cloud.value = CloudUi.Idle
        _screen.value = Screen.AddDevice
    }

    fun openDevice(server: ServerConfig) {
        if (server.id != _activeId.value || client.state.value !is GaswClient.State.Connected) {
            connectInternal(server, persist = true)
        }
        _screen.value = Screen.Detail(server.id)
    }

    fun back() {
        when (val screen = _screen.value) {
            is Screen.Capabilities -> _screen.value = Screen.Detail(screen.serverId)
            is Screen.Detail -> _screen.value = Screen.Root
            is Screen.AddDevice -> {
                cancelCloud()
                pendingServer = null
                pendingJob?.cancel()
                _onboard.value = OnboardUi.Idle
                _screen.value = Screen.Root
            }
            else -> Unit
        }
    }

    fun openCapabilities() {
        val id = _activeId.value ?: return
        _screen.value = Screen.Capabilities(id)
        loadCapabilities()
    }

    // --------------------------------------------------------------- server mutations

    fun connectLan(hostInput: String, portInput: String, pinInput: String) {
        val port = portInput.toIntOrNull() ?: 8899
        val endpoint = Endpoints.parseLan(hostInput, port)
        if (endpoint == null) {
            _onboard.value = OnboardUi.Failed("host_required")
            return
        }
        val pin = pinInput.ifBlank { endpoint.pin }.filter { it.isDigit() }
        if (pin.length != 4) {
            _onboard.value = OnboardUi.Failed("pin_required")
            return
        }
        val server = ServerConfig(
            kind = ServerKind.DIRECT,
            name = endpoint.host,
            host = endpoint.host,
            port = endpoint.port,
            pin = pin,
        )
        pendingServer = server
        _onboard.value = OnboardUi.Connecting
        pendingJob?.cancel()
        pendingJob = scope.launch {
            delay(CONNECT_TIMEOUT_MS)
            if (pendingServer != null) {
                pendingServer = null
                client.stop()
                _onboard.value = OnboardUi.Failed("timeout")
            }
        }
        connectInternal(server, persist = false)
    }

    fun updatePin(pin: String) {
        val server = activeServer.value ?: return
        if (server.kind != ServerKind.DIRECT) return
        val clean = pin.filter { it.isDigit() }.take(4)
        if (clean.length != 4) return
        val updated = server.copy(pin = clean)
        store.upsertServer(updated)
        _servers.value = store.servers
        _pinExpired.value = false
        connectInternal(updated, persist = true)
    }

    fun dismissPinExpired() {
        _pinExpired.value = false
    }

    fun removeServer(server: ServerConfig) {
        store.removeServer(server.id)
        _servers.value = store.servers
        if (_activeId.value == server.id) {
            client.stop()
            _activeId.value = null
            store.activeId = null
            _live.value = Live()
            _snapshot.value = null
            _sensors.value = SensorState()
            _processes.value = emptyList()
            _history.value = HistoryUi.Idle
        }
        reloadCache()
        _cached.value = _cached.value - server.id
    }

    fun refresh() {
        if (_refreshing.value) return
        _refreshing.value = true
        scope.launch {
            val active = activeServer.value
            if (active?.kind == ServerKind.CLOUD) {
                store.jwt?.let { token ->
                    api.devices(active.relay.ifBlank { _relayUrl.value }, token).onSuccess { updateCloudStatus(it) }
                }
            }
            reloadCache()
            client.reconnectNow()
            delay(900)
            _refreshing.value = false
        }
    }

    fun reconnect() {
        activeServer.value?.let { connectInternal(it, persist = true) }
    }

    // ------------------------------------------------------------------ settings

    fun setTheme(mode: ThemeMode) {
        store.themeMode = mode
        _theme.value = mode
    }

    fun setUiMode(mode: UiMode) {
        store.uiMode = mode
        _uiMode.value = mode
    }

    fun setTempUnit(unit: TempUnit) {
        store.tempUnit = unit
        _tempUnit.value = unit
    }

    fun setRelayUrl(url: String) {
        val clean = Endpoints.relayRoot(url)
        store.relayUrl = clean
        _relayUrl.value = clean
    }

    // ------------------------------------------------------------------ cloud auth

    /** Refresh the provider list (called when the add-device screen opens). */
    fun refreshProviders() {
        scope.launch {
            api.providers(_relayUrl.value).onSuccess { _providers.value = it }
            api.localStatus(_relayUrl.value).onSuccess { _localAuth.value = it }
        }
    }

    /** Enter the 6-digit code shown by the PC to join that account (no password). */
    fun signInWithPairCode(code: String) {
        cloudJob?.cancel()
        cloudJob = scope.launch {
            _cloud.value = CloudUi.Requesting
            when (val result = api.pairCode(_relayUrl.value, code).getOrElse { PollResult.Failed(it.message ?: "network") }) {
                is PollResult.Ok -> onCloudSignedIn(result)
                is PollResult.Failed -> _cloud.value = CloudUi.Error(result.reason)
                PollResult.Pending -> _cloud.value = CloudUi.Error("invalid_code")
            }
        }
    }

    /** 远程访问：设备 ID + 访问密码。 */
    fun signInRemote(deviceCode: String, pin: String) {
        cloudJob?.cancel()
        cloudJob = scope.launch {
            _cloud.value = CloudUi.Requesting
            when (val result = api.joinRemote(_relayUrl.value, deviceCode, pin).getOrElse { PollResult.Failed(it.message ?: "network") }) {
                is PollResult.Ok -> onCloudSignedIn(result)
                is PollResult.Failed -> _cloud.value = CloudUi.Error(result.reason)
                PollResult.Pending -> _cloud.value = CloudUi.Error("bad_credentials")
            }
        }
    }

    /** Sign in with the relay-local account name + passphrase. */
    fun signInLocal(name: String, passphrase: String) {
        cloudJob?.cancel()
        cloudJob = scope.launch {
            _cloud.value = CloudUi.Requesting
            when (val result = api.localLogin(_relayUrl.value, name, passphrase).getOrElse { PollResult.Failed(it.message ?: "network") }) {
                is PollResult.Ok -> onCloudSignedIn(result)
                is PollResult.Failed -> _cloud.value = CloudUi.Error(result.reason)
                PollResult.Pending -> _cloud.value = CloudUi.Error("invalid_code")
            }
        }
    }

    /** Single entry point for the sign-in buttons; picks device-code or browser flow. */
    fun signInProvider(providerId: String) {
        if (providerId == "ms" || providerId == "demo") {
            startCloudSignIn()
            return
        }
        cloudJob?.cancel()
        cloudJob = scope.launch {
            _cloud.value = CloudUi.Requesting
            val relay = _relayUrl.value
            val start = api.startRedirect(relay, providerId).getOrElse {
                _cloud.value = CloudUi.Error(it.message ?: "network")
                return@launch
            }
            val label = _providers.value.firstOrNull { it.id == providerId }?.label ?: providerId
            _cloud.value = CloudUi.WaitingExternal(providerId, label, start.url)
            _openExternal.tryEmit(start.url)

            val deadline = System.currentTimeMillis() + 10 * 60 * 1000L
            while (isActive && System.currentTimeMillis() < deadline) {
                delay(2_500)
                when (val poll = api.session(relay, start.state).getOrElse { PollResult.Failed(it.message ?: "network") }) {
                    is PollResult.Ok -> {
                        onCloudSignedIn(poll)
                        return@launch
                    }
                    is PollResult.Failed -> {
                        _cloud.value = CloudUi.Error(poll.reason)
                        return@launch
                    }
                    PollResult.Pending -> Unit
                }
            }
            _cloud.value = CloudUi.Error("expired")
        }
    }

    fun startCloudSignIn() {
        cloudJob?.cancel()
        cloudJob = scope.launch {
            _cloud.value = CloudUi.Requesting
            val relay = _relayUrl.value
            val code = api.deviceCode(relay).getOrElse {
                _cloud.value = CloudUi.Error(it.message ?: "network")
                return@launch
            }
            _cloud.value = CloudUi.Waiting(code)
            val deadline = System.currentTimeMillis() + code.expiresIn.coerceAtLeast(60) * 1000L
            var waiting = true
            while (isActive && waiting && System.currentTimeMillis() < deadline) {
                delay(code.interval.coerceIn(2, 30) * 1000L)
                when (val poll = api.poll(relay, code.deviceCode).getOrElse { PollResult.Failed(it.message ?: "network") }) {
                    is PollResult.Ok -> {
                        waiting = false
                        onCloudSignedIn(poll)
                    }
                    is PollResult.Failed -> {
                        waiting = false
                        _cloud.value = CloudUi.Error(poll.reason)
                    }
                    PollResult.Pending -> Unit
                }
            }
            if (waiting) _cloud.value = CloudUi.Error("expired")
        }
    }

    fun signInDemo(name: String) {
        cloudJob?.cancel()
        cloudJob = scope.launch {
            _cloud.value = CloudUi.Requesting
            api.demo(_relayUrl.value, name.ifBlank { "Ga1ahad and Scientific Witchery Demo" }, DEMO_PIN)
                .onSuccess { onCloudSignedIn(it) }
                .onFailure { _cloud.value = CloudUi.Error(it.message ?: "network") }
        }
    }

    fun cancelCloud() {
        cloudJob?.cancel()
        cloudJob = null
        _cloud.value = CloudUi.Idle
    }

    fun chooseCloudDevice(token: String, device: CloudDevice) {
        val relay = _relayUrl.value
        val existing = _servers.value.firstOrNull { it.kind == ServerKind.CLOUD && it.deviceId == device.deviceId }
        val lastSeenMs = if (device.lastSeen in 1..99_999_999_999L) device.lastSeen * 1000 else device.lastSeen
        val server = (existing ?: ServerConfig(kind = ServerKind.CLOUD)).copy(
            kind = ServerKind.CLOUD,
            name = device.name,
            relay = relay,
            deviceId = device.deviceId,
            token = token,
            lastSeen = lastSeenMs,
        )
        store.upsertServer(server)
        _servers.value = store.servers
        connectInternal(server, persist = true)
        _cloud.value = CloudUi.Idle
        _onboard.value = OnboardUi.Connected(server.name)
        _screen.value = Screen.Detail(server.id)
    }

    fun signOut() {
        cloudJob?.cancel()
        _cloud.value = CloudUi.Idle
        store.clearSession()
        _account.value = null
        _signedIn.value = false
        val cloudServers = _servers.value.filter { it.kind == ServerKind.CLOUD }
        cloudServers.forEach { store.removeServer(it.id) }
        _servers.value = store.servers
        if (activeServer.value?.kind == ServerKind.CLOUD) {
            client.stop()
            _activeId.value = null
            store.activeId = null
            _live.value = Live()
        }
        reloadCache()
    }

    private fun onCloudSignedIn(result: PollResult.Ok) {
        store.jwt = result.token
        store.account = result.account
        _account.value = result.account
        _signedIn.value = true
        _cloud.value = if (result.devices.size == 1) {
            CloudUi.Devices(result.token, result.account, result.devices)
        } else {
            CloudUi.Devices(result.token, result.account, result.devices)
        }
        if (result.devices.size == 1) chooseCloudDevice(result.token, result.devices.first())
    }

    private fun updateCloudStatus(devices: List<CloudDevice>) {
        if (devices.isEmpty()) return
        val updated = _servers.value.map { server ->
            if (server.kind != ServerKind.CLOUD) return@map server
            val remote = devices.firstOrNull { it.deviceId == server.deviceId } ?: return@map server
            val lastSeenMs = if (remote.lastSeen in 1..99_999_999_999L) remote.lastSeen * 1000 else remote.lastSeen
            server.copy(name = remote.name, lastSeen = maxOf(server.lastSeen, lastSeenMs))
        }
        if (updated != _servers.value) {
            _servers.value = updated
            store.servers = updated
        }
    }

    // ------------------------------------------------------------------ connection

    private fun onClientState(state: GaswClient.State) {
        when (state) {
            is GaswClient.State.Idle -> _conn.value = ConnUi.Idle
            is GaswClient.State.Connecting -> _conn.value = ConnUi.Connecting
            is GaswClient.State.Connected -> {
                _hello.value = state.hello
                _conn.value = ConnUi.Connected(state.hello.device.name)
                _pinExpired.value = false
                completePendingServer(state.hello)
                onConnected()
            }
            is GaswClient.State.Reconnecting -> _conn.value = ConnUi.Reconnecting(state.attempt)
            is GaswClient.State.Paused -> _conn.value = ConnUi.Paused
            is GaswClient.State.Failed -> {
                _conn.value = ConnUi.Failed(state.reason)
                val pending = pendingServer
                if (pending != null) {
                    pendingServer = null
                    pendingJob?.cancel()
                    _onboard.value = OnboardUi.Failed(state.reason)
                } else if (state.reason == "unauthorized" && activeServer.value?.kind == ServerKind.DIRECT) {
                    _pinExpired.value = true
                }
            }
        }
    }

    private fun onConnected() {
        val server = activeServer.value ?: return
        store.touch(server.id)
        _servers.value = store.servers
        client.subscribe()
        // Warm the registry as soon as the socket is ready; the capability tab
        // must never be the first thing that discovers a dead request.
        loadCapabilities()
        requestedHistory?.let { requestHistory(it, force = true) }
    }

    private fun completePendingServer(hello: HelloInfo) {
        val pending = pendingServer ?: return
        pendingServer = null
        pendingJob?.cancel()
        val existing = _servers.value.firstOrNull {
            it.kind == ServerKind.DIRECT && it.host == pending.host && it.port == pending.port
        }
        val server = (existing ?: pending).copy(
            kind = ServerKind.DIRECT,
            name = hello.device.name.ifBlank { pending.name.ifBlank { pending.host } },
            host = pending.host,
            port = pending.port,
            pin = pending.pin,
            deviceId = hello.device.id,
            lastSeen = System.currentTimeMillis(),
        )
        store.upsertServer(server)
        _servers.value = store.servers
        _activeId.value = server.id
        store.activeId = server.id
        _onboard.value = OnboardUi.Connected(server.name)
        _screen.value = Screen.Detail(server.id)
        reloadCache()
    }

    private fun connectInternal(server: ServerConfig, persist: Boolean) {
        _activeId.value = server.id
        if (persist) store.activeId = server.id
        _hello.value = null
        _pinExpired.value = false
        _sensors.value = SensorState()
        _processes.value = emptyList()
        _history.value = HistoryUi.Idle
        cpuSeries.clear()
        gpuSeries.clear()
        memSeries.clear()
        tempSeries.clear()
        downSeries.clear()
        upSeries.clear()
        sensorSeries.clear()
        _snapshot.value = loadCachedSnapshot(server.id)
        sensorCatalog = _snapshot.value?.sensors.orEmpty()
        _live.value = Live()
        restoreCachedLive(server.id)
        val target = when (server.kind) {
            ServerKind.DIRECT -> ConnTarget.Direct(server.host, server.port, server.pin)
            ServerKind.CLOUD -> ConnTarget.Relay(
                baseUrl = server.relay.ifBlank { _relayUrl.value },
                token = server.token.ifBlank { store.jwt.orEmpty() },
                deviceId = server.deviceId,
            )
        }
        client.start(target)
    }

    // ------------------------------------------------------------------ frames

    private fun onFrame(frame: Protocol.Frame) {
        when (frame) {
            is Protocol.Frame.Snapshot -> {
                _snapshot.value = frame.info
                sensorCatalog = frame.info.sensors
                val id = _activeId.value
                if (id != null && frame.raw.isNotEmpty()) store.saveSnapshot(id, frame.raw)
            }
            is Protocol.Frame.Tick -> applyTick(frame.info, frame.raw)
            is Protocol.Frame.History -> {
                val seconds = requestedHistory ?: 3600
                _history.value = HistoryUi.Ready(seconds, frame.info)
            }
            is Protocol.Frame.Alert -> addAlert(frame.info)
            is Protocol.Frame.Capabilities -> {
                capabilityTimeoutJob?.cancel()
                _capabilities.value = frame.info
                _capabilityError.value = null
            }
            is Protocol.Frame.Invoke -> {
                capabilityTimeoutJob?.cancel()
                if (frame.info.ok) {
                    _capabilityError.value = null
                    client.capabilities()
                } else {
                    _capabilityError.value = frame.info.error
                        ?: getApplication<Application>().getString(R.string.cap_error_invoke_failed)
                }
            }
            is Protocol.Frame.ProtocolError -> {
                capabilityTimeoutJob?.cancel()
                if (_capabilities.value == null) _capabilityError.value = frame.message.ifBlank { frame.code }
            }
            else -> Unit
        }
    }

    private fun applyTick(tick: TickInfo, raw: String) {
        tick.metrics.cpu?.load?.let(cpuSeries::add)
        tick.metrics.gpu?.load?.let { if (tick.metrics.gpu != null) gpuSeries.add(it) }
        Units.memRatio(tick.metrics.memory)?.let { memSeries.add(it * 100f) }
        tick.metrics.cpu?.temp?.let(tempSeries::add)
        tick.metrics.network?.downBps?.let { downSeries.add(it.toFloat()) }
        tick.metrics.network?.upBps?.let { upSeries.add(it.toFloat()) }

        tick.hist?.let { hist ->
            if (hist.cpu.size > 1) cpuSeries.replace(hist.cpu)
            if (hist.gpu.size > 1) gpuSeries.replace(hist.gpu)
            val memTotal = tick.metrics.memory?.total
            if (hist.mem.size > 1 && memTotal != null && memTotal > 0L) {
                memSeries.replace(hist.mem.map { it.toFloat() / memTotal.toFloat() * 100f })
            }
            if (hist.temp.size > 1) tempSeries.replace(hist.temp)
            if (hist.netDown.size > 1) downSeries.replace(hist.netDown.map { it.toFloat() })
            if (hist.netUp.size > 1) upSeries.replace(hist.netUp.map { it.toFloat() })
        }

        val stats = HashMap<String, top.liuzifeng.gasw.data.SeriesStats>(tick.sensors.size)
        tick.sensors.forEach { (id, value) ->
            val buffer = sensorSeries.getOrPut(id) { SeriesBuffer(SENSOR_CAPACITY) }
            buffer.add(value)
            buffer.stats()?.let { stats[id] = it }
        }
        _sensors.value = SensorState(seq = tick.seq, values = tick.sensors, stats = stats)

        val fans = sensorCatalog
            .filter { it.type == "fan" }
            .mapNotNull { def -> tick.sensors[def.id]?.let { FanReading(def.name, def.source, it) } }

        _live.value = buildLive(tick, fresh = true, fans = fans)
        _processes.value = tick.processes

        val id = _activeId.value
        if (id != null && raw.isNotEmpty()) {
            if (tick.seq % PERSIST_EVERY == 0L) {
                store.saveTick(id, raw)
                store.touch(id)
            }
            // 桌面小组件：把最新一帧写进 SharedPreferences
            try {
                val devName = _servers.value.firstOrNull { it.id == id }?.name ?: ""
                val cu = tick.metrics.cpu
                val gu = tick.metrics.gpu
                val me = tick.metrics.memory
                top.liuzifeng.gasw.widget.LiveWidget.write(getApplication(), top.liuzifeng.gasw.widget.LiveWidget.Snapshot(
                    device = devName,
                    cpu = cu?.load?.toInt() ?: -1,
                    cpuTemp = cu?.temp?.toInt() ?: -1,
                    gpu = gu?.load?.toInt() ?: -1,
                    gpuTemp = gu?.temp?.toInt() ?: -1,
                    memPercent = top.liuzifeng.gasw.widget.LiveWidget.percent(me?.used, me?.total),
                    ts = System.currentTimeMillis(),
                    online = true,
                ))
                top.liuzifeng.gasw.widget.LiveWidget.refresh(getApplication())
            } catch (_: Throwable) { }
            _cached.value = _cached.value + (id to CachedLive(
                cpu = tick.metrics.cpu?.load,
                gpu = tick.metrics.gpu?.load,
                gpuPresent = hasGpu(tick),
                memUsed = tick.metrics.memory?.used,
                memTotal = tick.metrics.memory?.total,
                ts = System.currentTimeMillis(),
            ))
        }
    }

    private fun buildLive(tick: TickInfo, fresh: Boolean, fans: List<FanReading>): Live {
        val cpu = tick.metrics.cpu
        val gpu = tick.metrics.gpu
        val memory = tick.metrics.memory
        val storage = Units.primaryStorage(tick.metrics)
        val network = tick.metrics.network
        val power = tick.metrics.power
        return Live(
            seq = tick.seq,
            ts = tick.ts,
            fresh = fresh,
            uptimeSec = tick.uptimeSec ?: _snapshot.value?.device?.uptimeSec,
            cpuLoad = cpu?.load,
            cpuTemp = cpu?.temp,
            cpuClock = cpu?.clock,
            cpuPower = cpu?.power,
            cpuVoltage = cpu?.voltage,
            gpuPresent = hasGpu(tick),
            gpuLoad = gpu?.load,
            gpuTemp = gpu?.temp,
            gpuHotspot = gpu?.hotspot,
            gpuPower = gpu?.power,
            gpuClock = gpu?.clock,
            gpuFanRpm = gpu?.fanRpm,
            gpuMemUsed = gpu?.memUsed,
            gpuMemTotal = gpu?.memTotal,
            memUsed = memory?.used,
            memTotal = memory?.total,
            memCached = memory?.cached,
            storageLabel = storage?.label,
            storageUsed = storage?.used,
            storageTotal = storage?.total,
            storageTemp = storage?.temp,
            disks = tick.metrics.storage,
            storageEvents = tick.metrics.storageEvents,
            deviceEvents = tick.metrics.deviceEvents,
            media = tick.metrics.media,
            downBps = network?.downBps,
            upBps = network?.upBps,
            totalDown = network?.totalDown,
            totalUp = network?.totalUp,
            netIfaceName = network?.ifaceName,
            netIfaceType = network?.ifaceType,
            netIfaceIp = network?.ifaceIp,
            netIfaceHotplug = network?.ifaceHotplug ?: false,
            batteryPercent = power?.batteryPercent,
            plugged = power?.plugged,
            watts = power?.watts,
            fans = fans,
            cpuSeries = cpuSeries.toArray(),
            gpuSeries = gpuSeries.toArray(),
            memSeries = memSeries.toArray(),
            tempSeries = tempSeries.toArray(),
            downSeries = downSeries.toArray(),
            upSeries = upSeries.toArray(),
        )
    }

    private fun hasGpu(tick: TickInfo): Boolean {
        val gpu = tick.metrics.gpu ?: return false
        return gpu.load != null || gpu.temp != null || gpu.memTotal != null || gpu.power != null
    }

    private fun restoreCachedLive(serverId: String) {
        val raw = store.loadTick(serverId) ?: return
        val frame = Protocol.frame(raw) as? Protocol.Frame.Tick ?: return
        val tick = frame.info
        val fans = sensorCatalog
            .filter { it.type == "fan" }
            .mapNotNull { def -> tick.sensors[def.id]?.let { FanReading(def.name, def.source, it) } }
        _live.value = buildLive(tick, fresh = false, fans = fans)
    }

    private fun loadCachedSnapshot(serverId: String): SnapshotInfo? {
        val raw = store.loadSnapshot(serverId) ?: return null
        return (Protocol.frame(raw) as? Protocol.Frame.Snapshot)?.info
    }

    private fun reloadCache() {
        val map = HashMap<String, CachedLive>()
        _servers.value.forEach { server ->
            val raw = store.loadTick(server.id) ?: return@forEach
            val tick = (Protocol.frame(raw) as? Protocol.Frame.Tick)?.info ?: return@forEach
            map[server.id] = CachedLive(
                cpu = tick.metrics.cpu?.load,
                gpu = tick.metrics.gpu?.load,
                gpuPresent = hasGpu(tick),
                memUsed = tick.metrics.memory?.used,
                memTotal = tick.metrics.memory?.total,
                ts = (tick.ts * 1000).toLong(),
            )
        }
        _cached.value = map
    }

    // ------------------------------------------------------------------ alerts

    private fun addAlert(alert: top.liuzifeng.gasw.data.AlertInfo) {
        val item = if (alert.ts > 0) alert else alert.copy(ts = System.currentTimeMillis() / 1000.0)
        _alerts.value = (_alerts.value + item).takeLast(3)
        scope.launch {
            delay(10_000)
            _alerts.value = _alerts.value - item
        }
    }

    fun dismissAlert(alert: top.liuzifeng.gasw.data.AlertInfo) {
        _alerts.value = _alerts.value - alert
    }

    // ------------------------------------------------------------------ history

    fun requestHistory(seconds: Int, force: Boolean = false) {
        if (!force && _history.value is HistoryUi.Ready && (_history.value as HistoryUi.Ready).seconds == seconds) return
        requestedHistory = seconds
        _history.value = HistoryUi.Loading(seconds)
        val id = "req-${++historyCounter}"
        val step = if (seconds <= 3600) 5 else 30
        if (!client.request(id, "history", seconds, step)) {
            _history.value = HistoryUi.Failed(seconds)
        }
    }

    fun retryHistory() {
        requestedHistory?.let { requestHistory(it, force = true) }
    }

    // ------------------------------------------------------------------ misc lookups

    fun thresholdFor(key: String): Threshold? = _snapshot.value?.thresholds?.firstOrNull { it.key == key }

    fun sensorSamples(id: String): FloatArray = sensorSeries[id]?.toArray() ?: FloatArray(0)

    fun sensorStats(id: String): top.liuzifeng.gasw.data.SeriesStats? = sensorSeries[id]?.stats()

    fun sensorDefinitions(): List<top.liuzifeng.gasw.data.SensorDef> = sensorCatalog

    /** 发送媒体控制命令给 PC 端（playpause / next / prev）。 */
    fun mediaCommand(op: String) {
        client.command("media") { put("op", op) }
    }

    /** 能力发现：由 Agent 的注册表驱动，手机端不硬编码列表。 */
    fun loadCapabilities() {
        capabilityTimeoutJob?.cancel()
        if (!client.connected) {
            if (_capabilities.value == null) {
                _capabilityError.value = getApplication<Application>().getString(R.string.cap_error_not_connected)
            }
            return
        }
        _capabilityError.value = null
        // The capability registry is a core feature: keep the last known registry
        // visible while refreshing, and retry automatically instead of failing on
        // the first slow round trip (e.g. a relay that is catching up).
        client.capabilities()
        capabilityTimeoutJob = viewModelScope.launch {
            delay(2500)
            if (_capabilities.value == null && _capabilityError.value == null) {
                client.capabilities()
            }
            delay(3500)
            if (_capabilities.value == null && _capabilityError.value == null) {
                _capabilityError.value = getApplication<Application>().getString(R.string.cap_error_no_response)
            }
        }
    }

    fun invokeCapability(id: String, params: Map<String, Any> = emptyMap()) {
        val obj = JSONObject()
        params.forEach { (k, v) -> obj.put(k, v) }
        client.invokeCapability(id, obj)
    }

    /** 切换 MSI Afterburner 预设（1–5）。 */
    fun fanProfile(n: Int) {
        client.command("fan") { put("profile", n) }
    }

    fun fanPercent(n: Int) {
        client.command("fan") { put("percent", n) }
    }

    fun fanCurve(on: Boolean) {
        client.command("fan") { put("curve", on) }
    }

    fun fanAuto() {
        client.command("fan") { put("auto", true) }
    }

    /** 上传 8 点曲线：temps 与 percents 等长。 */
    fun fanPoints(temps: List<Int>, percents: List<Int>) {
        client.command("fan") {
            val arr = org.json.JSONArray()
            for (i in temps.indices) {
                if (i >= percents.size) break
                arr.put(org.json.JSONArray().put(temps[i]).put(percents[i]))
            }
            put("points", arr)
        }
    }
}