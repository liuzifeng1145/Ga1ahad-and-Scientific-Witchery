using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using GASW.Core;

namespace GASW.Net
{
    /// <summary>
    /// Minimal RFC 6455 implementation for both directions: server-side upgrade on a plain
    /// <see cref="Stream"/> and a client that speaks ws:// or wss://. Text frames only, with
    /// ping/pong, close handshake and a 4 MiB payload guard.
    /// </summary>
    public sealed class WsConnection : IDisposable
    {
        const int MaxPayload = 4 * 1024 * 1024;
        static readonly byte[] Empty = new byte[0];

        readonly Stream _stream;
        readonly bool _maskOutgoing;
        readonly object _writeLock = new object();
        readonly object _stateLock = new object();
        Thread _reader;
        volatile bool _open;
        bool _closeSent;

        public event Action<string> TextReceived;
        public event Action Closed;
        public string Name = "ws";

        public bool IsOpen { get { return _open; } }

        /// <param name="maskOutgoing">true for client connections: RFC 6455 requires every client frame to be masked.</param>
        public WsConnection(Stream stream, bool maskOutgoing = false)
        {
            _stream = stream;
            _maskOutgoing = maskOutgoing;
            _open = true;
        }

        public void StartReadLoop()
        {
            _reader = new Thread(ReadLoop) { IsBackground = true, Name = "ws-read-" + Name };
            _reader.Start();
        }

        public static string AcceptKey(string clientKey)
        {
            return Convert.ToBase64String(SHA1.Create().ComputeHash(
                Encoding.ASCII.GetBytes(clientKey.Trim() + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
        }

        public static byte[] HandshakeResponse(string clientKey, string protocol = null)
        {
            var sb = new StringBuilder();
            sb.Append("HTTP/1.1 101 Switching Protocols\r\n");
            sb.Append("Upgrade: websocket\r\n");
            sb.Append("Connection: Upgrade\r\n");
            sb.Append("Sec-WebSocket-Accept: ").Append(AcceptKey(clientKey)).Append("\r\n");
            if (!string.IsNullOrEmpty(protocol)) sb.Append("Sec-WebSocket-Protocol: ").Append(protocol).Append("\r\n");
            sb.Append("\r\n");
            return Encoding.ASCII.GetBytes(sb.ToString());
        }

        public void Send(string text)
        {
            byte[] payload = Encoding.UTF8.GetBytes(text);
            SendFrame(0x1, payload, 0, payload.Length);
        }

        void SendFrame(byte opcode, byte[] payload, int offset, int count)
        {
            if (!_open && opcode != 0x8) return;
            var lockWait = Stopwatch.StartNew();
            lock (_writeLock)
            {
                if (lockWait.ElapsedMilliseconds > 300)
                    Log.Warn("ws send lock wait " + Name + " " + lockWait.ElapsedMilliseconds + "ms opcode=" + opcode + " len=" + count);
                var writeTime = Stopwatch.StartNew();
                try
                {
                    var header = new byte[14];
                    int headerLen = 2;
                    int maskBit = _maskOutgoing ? 0x80 : 0;
                    header[0] = (byte)(0x80 | opcode);
                    if (count < 126)
                    {
                        header[1] = (byte)(maskBit | count);
                        headerLen = 2;
                    }
                    else if (count <= 0xFFFF)
                    {
                        header[1] = (byte)(maskBit | 126);
                        header[2] = (byte)(count >> 8);
                        header[3] = (byte)count;
                        headerLen = 4;
                    }
                    else
                    {
                        header[1] = (byte)(maskBit | 127);
                        long len = count;
                        for (int i = 0; i < 8; i++) header[2 + i] = (byte)(len >> (56 - 8 * i));
                        headerLen = 10;
                    }
                    if (_maskOutgoing)
                    {
                        var mask = new byte[4];
                        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(mask);
                        Array.Copy(mask, 0, header, headerLen, 4);
                        headerLen += 4;
                        var masked = new byte[count];
                        for (int i = 0; i < count; i++) masked[i] = (byte)(payload[offset + i] ^ mask[i % 4]);
                        _stream.Write(header, 0, headerLen);
                        if (count > 0) _stream.Write(masked, 0, count);
                    }
                    else
                    {
                        _stream.Write(header, 0, headerLen);
                        if (count > 0) _stream.Write(payload, offset, count);
                    }
                    _stream.Flush();
                    if (writeTime.ElapsedMilliseconds > 300)
                        Log.Warn("ws send slow " + Name + " " + writeTime.ElapsedMilliseconds + "ms opcode=" + opcode + " len=" + count);
                }
                catch (Exception ex)
                {
                    Log.Debug("ws send failed: " + ex.Message);
                    CloseTransport();
                }
            }
        }

        public void Ping()
        {
            SendFrame(0x9, Empty, 0, 0);
        }

        public void Close(int code = 1000, string reason = "")
        {
            lock (_stateLock)
            {
                if (_closeSent) return;
                _closeSent = true;
            }
            byte[] reasonBytes = Encoding.UTF8.GetBytes(reason ?? "");
            var payload = new byte[2 + reasonBytes.Length];
            payload[0] = (byte)(code >> 8);
            payload[1] = (byte)code;
            Array.Copy(reasonBytes, 0, payload, 2, reasonBytes.Length);
            SendFrame(0x8, payload, 0, payload.Length);
            try { _stream.Flush(); } catch { }
            CloseTransport();
        }

        void CloseTransport()
        {
            bool wasOpen = _open;
            _open = false;
            try { _stream.Close(); } catch { }
            if (wasOpen)
            {
                try { Closed?.Invoke(); } catch { }
            }
        }

        void ReadLoop()
        {
            var buffer = new byte[8192];
            var message = new MemoryStream();
            try
            {
                while (_open)
                {
                    int b0 = _stream.ReadByte();
                    if (b0 < 0) break;
                    int b1 = _stream.ReadByte();
                    if (b1 < 0) break;

                    bool fin = (b0 & 0x80) != 0;
                    int opcode = b0 & 0x0F;
                    bool masked = (b1 & 0x80) != 0;
                    long length = b1 & 0x7F;
                    if (length == 126)
                    {
                        if (!ReadExact(buffer, 2)) break;
                        length = (buffer[0] << 8) | buffer[1];
                    }
                    else if (length == 127)
                    {
                        if (!ReadExact(buffer, 8)) break;
                        length = 0;
                        for (int i = 0; i < 8; i++) length = (length << 8) | buffer[i];
                    }
                    if (length < 0 || length > MaxPayload) { Close(1009, "too big"); return; }

                    var mask = new byte[4];
                    if (masked && !ReadExact(mask, 4)) break;
                    var payload = new byte[length];
                    if (length > 0 && !ReadExact(payload, (int)length)) break;
                    if (masked)
                        for (int i = 0; i < payload.Length; i++) payload[i] ^= mask[i % 4];

                    switch (opcode)
                    {
                        case 0x8:
                            Close(1000, "");
                            return;
                        case 0x9:
                            SendFrame(0xA, payload, 0, payload.Length);
                            continue;
                        case 0xA:
                            continue;
                        case 0x0:
                        case 0x1:
                        case 0x2:
                            message.Write(payload, 0, payload.Length);
                            if (fin)
                            {
                                string text = Encoding.UTF8.GetString(message.ToArray());
                                message.SetLength(0);
                                if (!string.IsNullOrEmpty(text))
                                {
                                    try { TextReceived?.Invoke(text); }
                                    catch (Exception ex) { Log.Error("ws handler", ex); }
                                }
                            }
                            continue;
                        default:
                            Close(1002, "bad opcode");
                            return;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Debug("ws read ended: " + ex.Message);
            }
            finally
            {
                message.Dispose();
                CloseTransport();
            }
        }

        bool ReadExact(byte[] buffer, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = _stream.Read(buffer, read, count - read);
                if (n <= 0) return false;
                read += n;
            }
            return true;
        }

        public void Dispose() { Close(1001, "bye"); }
    }

    /// <summary>Client-side websocket with optional TLS, used for the relay link.</summary>
    public static class WsClient
    {
        public static WsConnection Connect(string url, Dictionary<string, string> extraHeaders, int timeoutMs = 8000)
        {
            var uri = new Uri(url);
            if (uri.Scheme != "ws" && uri.Scheme != "wss") throw new ArgumentException("unsupported scheme " + uri.Scheme);
            bool tls = uri.Scheme == "wss";
            int port = uri.Port > 0 ? uri.Port : (tls ? 443 : 80);
            string host = uri.Host;

            var tcp = new TcpClient();
            tcp.NoDelay = true;
            IAsyncResult ar = tcp.BeginConnect(host, port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(timeoutMs)) { tcp.Close(); throw new TimeoutException("connect timeout " + host + ":" + port); }
            tcp.EndConnect(ar);

            Stream stream = tcp.GetStream();
            if (tls)
            {
                bool insecure = Util.Env("GASW_TLS_INSECURE") == "1";
                var ssl = new SslStream(stream, false, (s, cert, chain, errors) => insecure || errors == SslPolicyErrors.None);
                ssl.AuthenticateAsClient(host, null, SslProtocols.Tls12, false);
                stream = ssl;
            }
            stream.ReadTimeout = 30000;

            string key = Convert.ToBase64String(Guid.NewGuid().ToByteArray());
            var sb = new StringBuilder();
            sb.Append("GET ").Append(string.IsNullOrEmpty(uri.PathAndQuery) ? "/" : uri.PathAndQuery).Append(" HTTP/1.1\r\n");
            sb.Append("Host: ").Append(uri.IsDefaultPort ? host : host + ":" + port).Append("\r\n");
            sb.Append("Upgrade: websocket\r\nConnection: Upgrade\r\n");
            sb.Append("Sec-WebSocket-Key: ").Append(key).Append("\r\n");
            sb.Append("Sec-WebSocket-Version: 13\r\n");
            sb.Append("User-Agent: GASW-Agent/1.0\r\n");
            if (extraHeaders != null)
                foreach (var kv in extraHeaders) sb.Append(kv.Key).Append(": ").Append(kv.Value).Append("\r\n");
            sb.Append("\r\n");
            byte[] req = Encoding.ASCII.GetBytes(sb.ToString());
            stream.Write(req, 0, req.Length);
            stream.Flush();

            string statusLine = ReadHeaderLine(stream);
            if (statusLine == null || !statusLine.Contains("101")) throw new IOException("websocket upgrade rejected: " + statusLine);
            while (true)
            {
                string line = ReadHeaderLine(stream);
                if (string.IsNullOrEmpty(line)) break;
            }
            var conn = new WsConnection(stream, true);
            conn.StartReadLoop();
            return conn;
        }

        static string ReadHeaderLine(Stream stream)
        {
            var sb = new StringBuilder();
            while (true)
            {
                int b = stream.ReadByte();
                if (b < 0) return sb.Length > 0 ? sb.ToString() : null;
                if (b == '\n') break;
                if (b != '\r') sb.Append((char)b);
            }
            return sb.ToString();
        }
    }
}
