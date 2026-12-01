package cn.excalibur.monitor.data

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class EndpointsTest {

    @Test
    fun `plain host uses the default port`() {
        val endpoint = Endpoints.parseLan("192.168.1.5")!!
        assertEquals("192.168.1.5", endpoint.host)
        assertEquals(8899, endpoint.port)
        assertEquals("", endpoint.pin)
        assertEquals("http://192.168.1.5:8899/ws", Endpoints.directUrl(endpoint))
        assertEquals("ws://192.168.1.5:8899/ws", Endpoints.directWsUrl(endpoint))
    }

    @Test
    fun `host with port and scheme is normalised`() {
        val endpoint = Endpoints.parseLan("http://10.0.0.2:9000/ws")!!
        assertEquals("10.0.0.2", endpoint.host)
        assertEquals(9000, endpoint.port)
    }

    @Test
    fun `pasted ws url keeps its pin`() {
        val endpoint = Endpoints.parseLan("ws://192.168.1.7:8899/ws?pin=1234")!!
        assertEquals("192.168.1.7", endpoint.host)
        assertEquals(8899, endpoint.port)
        assertEquals("1234", endpoint.pin)
        assertEquals("http://192.168.1.7:8899/ws?pin=1234", Endpoints.directUrl(endpoint))
    }

    @Test
    fun `empty input is rejected`() {
        assertNull(Endpoints.parseLan(""))
        assertNull(Endpoints.parseLan("   "))
        assertNull(Endpoints.parseLan("http://"))
    }

    @Test
    fun `relay urls are canonical`() {
        assertEquals("https://relay.example.com", Endpoints.relayRoot("relay.example.com/"))
        assertEquals("https://relay.example.com", Endpoints.relayRoot("https://relay.example.com/api/v1"))
        assertEquals("http://localhost:8787", Endpoints.relayRoot("http://localhost:8787/"))
        assertEquals("https://relay.example.com/ws?role=viewer", Endpoints.relayWsUrl("relay.example.com"))
        assertEquals("https://relay.example.com/api/v1", Endpoints.restBase("relay.example.com"))
    }

    @Test
    fun `default relay is used for a blank value`() {
        assertEquals(Store.DEFAULT_RELAY, Endpoints.relayRoot(""))
    }

    @Test
    fun `verification uri gets the code when missing`() {
        assertEquals(
            "https://microsoft.com/link?code=ABCD",
            Endpoints.verificationUrl("https://microsoft.com/link", "ABCD"),
        )
        assertEquals(
            "https://microsoft.com/link?code=ABCD",
            Endpoints.verificationUrl("https://microsoft.com/link?code=ABCD", "ABCD"),
        )
    }
}
