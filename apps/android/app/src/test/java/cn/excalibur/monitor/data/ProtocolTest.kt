package cn.excalibur.monitor.data

import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class ProtocolTest {

    private fun frame(text: String): Protocol.Frame = Protocol.frame(text)

    @Test
    fun `parses a full tick from the protocol spec`() {
        val json = """
            {
              "type": "tick",
              "seq": 9182,
              "ts": 1729806123.4,
              "uptimeSec": 27349,
              "metrics": {
                "cpu": { "load": 12.4, "temp": 57.0, "clock": 3086, "power": 95.2, "voltage": 1.048,
                         "cores": [ { "i": 1, "load": 10.2, "clock": 3086, "temp": 56.0 } ] },
                "gpu": { "load": 3.0, "temp": 41.0, "hotspot": 48.0, "memUsed": 1234567890,
                         "memTotal": 8589934592, "power": 22.4, "clock": 1515, "fanRpm": 0, "fanPercent": 30 },
                "memory": { "used": 12884901888, "total": 34282795008, "cached": 2147483648 },
                "storage": [ { "id": "C:", "label": "C:", "used": 224900000000, "total": 254000000000,
                               "temp": 38.0, "readBps": 0, "writeBps": 0 } ],
                "network": { "downBps": 234000, "upBps": 12000,
                             "totalDown": 123456789012, "totalUp": 2345678901,
                             "ifaces": [ { "name": "Ethernet", "ip": "192.168.1.5", "ssid": null,
                                           "rssi": null, "linkMbps": 1000, "downBps": 234000, "upBps": 12000 } ] },
                "power": { "batteryPercent": null, "plugged": true, "watts": null }
              },
              "sensors": { "TCC-1-1": 56.0, "TCC-1-2": 55.0, "FCPU": 1520, "VCPU": 1.048, "PCPUPKG": 95.2 },
              "processes": [ { "pid": 4242, "name": "chrome.exe", "cpu": 12.3, "mem": 1234567890 } ],
              "hist": { "step": 2, "cpu": [8.1, 9.4], "gpu": [1.0, 2.2], "mem": [131072, 131500],
                        "netDown": [1200, 900], "netUp": [300, 400], "temp": [54, 55] }
            }
        """.trimIndent()

        val tick = (frame(json) as Protocol.Frame.Tick).info
        assertEquals(9182L, tick.seq)
        assertEquals(27349L, tick.uptimeSec)
        assertEquals(12.4f, tick.metrics.cpu?.load)
        assertEquals(57.0f, tick.metrics.cpu?.temp)
        assertEquals(3086f, tick.metrics.cpu?.clock)
        assertEquals(1, tick.metrics.cpu?.cores?.size)
        assertEquals(56.0f, tick.metrics.cpu?.cores?.first()?.temp)
        assertEquals(41.0f, tick.metrics.gpu?.temp)
        assertEquals(48.0f, tick.metrics.gpu?.hotspot)
        assertEquals(12_884_901_888L, tick.metrics.memory?.used)
        assertEquals(34_282_795_008L, tick.metrics.memory?.total)
        assertEquals("C:", tick.metrics.storage.first().label)
        assertEquals(234_000L, tick.metrics.network?.downBps)
        assertEquals("Ethernet", tick.metrics.network?.ifaces?.first()?.name)
        assertEquals(true, tick.metrics.power?.plugged)
        assertNull(tick.metrics.power?.batteryPercent)
        assertEquals(5, tick.sensors.size)
        assertEquals(1520f, tick.sensors["FCPU"])
        assertEquals(1, tick.processes.size)
        assertEquals("chrome.exe", tick.processes.first().name)
        assertEquals(12.3f, tick.processes.first().cpu)
        assertEquals(2, tick.hist?.step)
        assertEquals(listOf(8.1f, 9.4f), tick.hist?.cpu)
        assertEquals(listOf(131072L, 131500L), tick.hist?.mem)
    }

    @Test
    fun `tolerates missing optional objects`() {
        val json = """{"type":"tick","seq":1,"ts":1.5,"metrics":{"cpu":{"load":5.0}}}"""
        val tick = (frame(json) as Protocol.Frame.Tick).info
        assertEquals(5.0f, tick.metrics.cpu?.load)
        assertNull(tick.metrics.gpu)
        assertNull(tick.metrics.memory)
        assertNull(tick.metrics.network)
        assertNull(tick.metrics.power)
        assertNull(tick.hist)
        assertTrue(tick.sensors.isEmpty())
        assertTrue(tick.processes.isEmpty())
        assertTrue(tick.metrics.storage.isEmpty())
    }

    @Test
    fun `accepts numeric strings and skips nulls in the sensor map`() {
        val json = """{"type":"tick","metrics":{},"sensors":{"A":"57.5","B":null,"C":12}}"""
        val tick = (frame(json) as Protocol.Frame.Tick).info
        assertEquals(57.5f, tick.sensors["A"])
        assertEquals(12f, tick.sensors["C"])
        assertNull(tick.sensors["B"])
    }

    @Test
    fun `unknown and malformed frames degrade gracefully`() {
        assertEquals(Protocol.Frame.Unknown, frame("""{"type":"quantum"}"""))
        assertEquals(Protocol.Frame.Invalid, frame("not json"))
        assertEquals(Protocol.Frame.Invalid, frame(""))
    }

    @Test
    fun `parses hello with defaults`() {
        val hello = (frame("""{"type":"hello","v":1,"device":{"id":"dev_7f3a","name":"X79"}}""") as Protocol.Frame.Hello).info
        assertEquals(1, hello.v)
        assertEquals("dev_7f3a", hello.device.id)
        assertEquals("X79", hello.device.name)
        assertEquals("direct", hello.mode)
        assertEquals(300, hello.retention.liveSec)
        assertEquals(86400, hello.retention.historySec)
        assertEquals(5, hello.retention.historyStepSec)
        assertTrue(hello.capabilities.isEmpty())
    }

    @Test
    fun `parses snapshot catalogue without values`() {
        val json = """
            {"type":"snapshot",
             "device":{"id":"dev_7f3a","name":"X79 WORKSTATION","cpuCores":12,"cpuThreads":24,
                       "memTotal":34282795008,"gpuModel":"NVIDIA GeForce RTX 2080"},
             "sources":{"primary":"aida64","confidence":0.98,
                        "items":[{"id":"aida64","label":"AIDA64 Extreme","state":"live","detail":"5 ms","sensors":84},
                                 {"id":"hwinfo","label":"HWiNFO64","state":"absent","detail":"not running"}]},
             "sensors":[{"id":"TCC-1-1","name":"CPU Core #1","sensor":"CPU","type":"temperature",
                         "unit":"°C","source":"aida64","key":"cpu.core1.temp"},
                        {"id":"FCPU","name":"CPU Fan","sensor":"Cooling","type":"fan","unit":"RPM",
                         "source":"aida64","key":null}],
             "thresholds":[{"key":"cpu.temp","warn":85,"crit":95}]}
        """.trimIndent()
        val snapshot = (frame(json) as Protocol.Frame.Snapshot).info
        assertEquals("X79 WORKSTATION", snapshot.device.name)
        assertEquals(12, snapshot.device.cpuCores)
        assertEquals(24, snapshot.device.cpuThreads)
        assertEquals("aida64", snapshot.sources?.primary)
        assertEquals("AIDA64 Extreme", snapshot.sources?.label("aida64"))
        assertEquals(2, snapshot.sensors.size)
        assertEquals("temperature", snapshot.sensors[0].type)
        assertEquals("°C", snapshot.sensors[0].unit)
        assertEquals("fan", snapshot.sensors[1].type)
        assertEquals(85.0, snapshot.thresholds.single().warn, 0.001)
        assertEquals(95.0, snapshot.thresholds.single().crit, 0.001)
    }

    @Test
    fun `parses history and alert frames`() {
        val history = (frame(
            """{"type":"history","reply":"req-9","step":5,"from":1,"to":2,
                "series":{"cpu":[1.0,2.0],"gpu":[0.5],"mem":[1024],"temp":[40,41],
                          "netDown":[10],"netUp":[20]}}""",
        ) as Protocol.Frame.History).info
        assertEquals(5, history.step)
        assertEquals(listOf(1f, 2f), history.series.cpu)
        assertEquals(listOf(1024L), history.series.mem)

        val alert = (frame("""{"type":"alert","level":"warn","key":"cpu.temp","title":"CPU 88 °C","body":"sustained 30 s"}""") as Protocol.Frame.Alert).info
        assertEquals("warn", alert.level)
        assertEquals("cpu.temp", alert.key)
        assertEquals("CPU 88 °C", alert.title)
        assertEquals("sustained 30 s", alert.body)
    }

    @Test
    fun `error frames keep their code`() {
        val error = frame("""{"type":"error","reply":"req-9","code":"bad_request","message":"unknown what"}""")
        assertEquals("bad_request", (error as Protocol.Frame.ProtocolError).code)
        assertEquals("unknown what", error.message)
    }

    @Test
    fun `json object helper survives trailing unknown fields`() {
        val tick = Protocol.tick(JSONObject("""{"seq":3,"future":{"nested":[1,2]},"metrics":{}}"""))
        assertEquals(3L, tick.seq)
    }
}
