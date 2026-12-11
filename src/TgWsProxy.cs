using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

namespace ZapretGUI
{
    public sealed class AesCtrCipher : IDisposable
    {
        private readonly Aes _aes;
        private readonly ICryptoTransform _ecb;
        private readonly byte[] _counter = new byte[16];
        private readonly byte[] _keystream = new byte[16];
        private int _ksOffset = 16;
        private bool _disposed;

        public AesCtrCipher(byte[] key, byte[] iv)
        {
            if (key == null || key.Length != 32) throw new ArgumentException("Key must be 32 bytes.");
            if (iv == null || iv.Length != 16) throw new ArgumentException("IV must be 16 bytes.");

            _aes = Aes.Create();
            _aes.KeySize = 256;
            _aes.BlockSize = 128;
            _aes.Mode = CipherMode.ECB;
            _aes.Padding = PaddingMode.None;
            _aes.Key = key;
            _ecb = _aes.CreateEncryptor();
            Buffer.BlockCopy(iv, 0, _counter, 0, 16);
        }

        private void NextBlock()
        {
            _ecb.TransformBlock(_counter, 0, 16, _keystream, 0);
            _ksOffset = 0;
            for (int i = 15; i >= 0; i--)
            {
                byte next = (byte)(_counter[i] + 1);
                _counter[i] = next;
                if (next != 0) break;
            }
        }

        public void Process(byte[] src, int srcOffset, int count, byte[] dst, int dstOffset)
        {
            for (int i = 0; i < count; i++)
            {
                if (_ksOffset >= 16) NextBlock();
                dst[dstOffset + i] = (byte)(src[srcOffset + i] ^ _keystream[_ksOffset++]);
            }
        }

        public byte[] ProcessCopy(byte[] src, int offset, int count)
        {
            byte[] dst = new byte[count];
            Process(src, offset, count, dst, 0);
            return dst;
        }

        public void Skip(int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (_ksOffset >= 16) NextBlock();
                _ksOffset++;
            }
        }

        internal static byte[] TestAesCtr(byte[] key, byte[] iv, byte[] input)
        {
            using (AesCtrCipher c = new AesCtrCipher(key, iv))
            {
                return c.ProcessCopy(input, 0, input.Length);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _ecb.Dispose(); } catch { }
            try { _aes.Dispose(); } catch { }
        }
    }

    internal sealed class MsgSplitter
    {
        private readonly uint _proto;
        private byte[] _cipherBuf = new byte[4096];
        private byte[] _plainBuf = new byte[4096];
        private int _len;
        private bool _disabled;

        public MsgSplitter(uint protoInt)
        {
            _proto = protoInt;
        }

        private void EnsureCapacity(int needed)
        {
            if (needed <= _cipherBuf.Length) return;
            int nextCap = _cipherBuf.Length;
            while (nextCap < needed) nextCap *= 2;
            Array.Resize(ref _cipherBuf, nextCap);
            Array.Resize(ref _plainBuf, nextCap);
        }

        public List<byte[]> Split(byte[] chunk, byte[] plain, int count)
        {
            List<byte[]> parts = new List<byte[]>();
            if (count <= 0) return parts;

            if (_disabled)
            {
                byte[] copy = new byte[count];
                Buffer.BlockCopy(chunk, 0, copy, 0, count);
                parts.Add(copy);
                return parts;
            }

            EnsureCapacity(_len + count);
            Buffer.BlockCopy(chunk, 0, _cipherBuf, _len, count);
            Buffer.BlockCopy(plain, 0, _plainBuf, _len, count);
            _len += count;

            int offset = 0;
            while (offset < _len)
            {
                int packetLen = NextPacketLen(offset, _len - offset);
                if (packetLen < 0) break;

                if (packetLen == 0)
                {
                    int rem = _len - offset;
                    byte[] rest = new byte[rem];
                    Buffer.BlockCopy(_cipherBuf, offset, rest, 0, rem);
                    parts.Add(rest);
                    offset = _len;
                    _disabled = true;
                    break;
                }

                byte[] pkt = new byte[packetLen];
                Buffer.BlockCopy(_cipherBuf, offset, pkt, 0, packetLen);
                parts.Add(pkt);
                offset += packetLen;
            }

            if (offset > 0)
            {
                int rem = _len - offset;
                if (rem > 0)
                {
                    Buffer.BlockCopy(_cipherBuf, offset, _cipherBuf, 0, rem);
                    Buffer.BlockCopy(_plainBuf, offset, _plainBuf, 0, rem);
                }
                _len = rem;
            }

            return parts;
        }

        public byte[] Flush()
        {
            if (_len <= 0) return null;
            byte[] tail = new byte[_len];
            Buffer.BlockCopy(_cipherBuf, 0, tail, 0, _len);
            _len = 0;
            return tail;
        }

        private int NextPacketLen(int offset, int avail)
        {
            if (avail <= 0) return -1;
            if (_proto == TgWsProxyServer.ProtoAbridgedInt) return NextAbridgedLen(offset, avail);
            if (_proto == TgWsProxyServer.ProtoIntermediateInt || _proto == TgWsProxyServer.ProtoPaddedIntermediateInt)
            {
                return NextIntermediateLen(offset, avail);
            }
            return 0;
        }

        private int NextAbridgedLen(int offset, int avail)
        {
            byte first = _plainBuf[offset];
            int payloadLen;
            int headerLen;
            if (first == 0x7F || first == 0xFF)
            {
                if (avail < 4) return -1;
                payloadLen = (_plainBuf[offset + 1] | (_plainBuf[offset + 2] << 8) | (_plainBuf[offset + 3] << 16)) * 4;
                headerLen = 4;
            }
            else
            {
                payloadLen = (first & 0x7F) * 4;
                headerLen = 1;
            }
            if (payloadLen <= 0) return 0;
            int packetLen = headerLen + payloadLen;
            if (avail < packetLen) return -1;
            return packetLen;
        }

        private int NextIntermediateLen(int offset, int avail)
        {
            if (avail < 4) return -1;
            int raw = _plainBuf[offset] | (_plainBuf[offset + 1] << 8) | (_plainBuf[offset + 2] << 16) | (_plainBuf[offset + 3] << 24);
            int payloadLen = raw & 0x7FFFFFFF;
            if (payloadLen <= 0) return 0;
            int packetLen = 4 + payloadLen;
            if (avail < packetLen) return -1;
            return packetLen;
        }
    }

    internal sealed class RawWebSocketClient : IDisposable
    {
        private const byte OpCont = 0x0;
        private const byte OpText = 0x1;
        private const byte OpBinary = 0x2;
        private const byte OpClose = 0x8;
        private const byte OpPing = 0x9;
        private const byte OpPong = 0xA;
        private const int MaxMessageLen = 16 * 1024 * 1024;

        private readonly TcpClient _tcp;
        private readonly Stream _stream;
        private readonly object _writeLock = new object();
        private readonly RNGCryptoServiceProvider _rng = new RNGCryptoServiceProvider();
        private readonly MemoryStream _frag = new MemoryStream();
        private volatile bool _closed;

        private RawWebSocketClient(TcpClient tcp, Stream stream)
        {
            _tcp = tcp;
            _stream = stream;
        }

        public bool IsAlive
        {
            get
            {
                if (_closed || _tcp == null) return false;
                try
                {
                    Socket s = _tcp.Client;
                    if (s == null || !s.Connected) return false;
                    return !(s.Poll(0, SelectMode.SelectRead) && s.Available == 0);
                }
                catch
                {
                    return false;
                }
            }
        }

        public static RawWebSocketClient Connect(string host, string domain, int timeoutMs, string path, string sni, bool secure)
        {
            TcpClient tcp = new TcpClient();
            tcp.NoDelay = true;
            tcp.ReceiveBufferSize = 262144;
            tcp.SendBufferSize = 262144;
            tcp.ReceiveTimeout = timeoutMs;
            tcp.SendTimeout = timeoutMs;

            int port = secure ? 443 : 80;
            Stream stream = null;
            try
            {
                IAsyncResult ar = tcp.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(timeoutMs))
                {
                    try { tcp.Close(); } catch { }
                    throw new TimeoutException("WS TCP connect timed out.");
                }
                tcp.EndConnect(ar);

                Stream netStream = tcp.GetStream();
                if (secure)
                {
                    string targetHost = string.IsNullOrEmpty(sni) ? domain : sni;
                    bool isFronting = !string.IsNullOrEmpty(sni);
                    SslStream ssl = new SslStream(
                        netStream,
                        false,
                        delegate(object sender, X509Certificate cert, X509Chain chain, SslPolicyErrors errors)
                        {
                            if (cert == null) return false;
                            if (errors == SslPolicyErrors.None) return true;
                            if (isFronting && (errors & ~SslPolicyErrors.RemoteCertificateNameMismatch) == SslPolicyErrors.None)
                            {
                                return true;
                            }
                            return false;
                        });

                    SslProtocols proto = SslProtocols.Tls12;
                    try { proto = SslProtocols.Tls12 | (SslProtocols)3072; } catch { }
                    try
                    {
                        ssl.AuthenticateAsClient(targetHost, null, proto, false);
                    }
                    catch
                    {
                        ssl.AuthenticateAsClient(targetHost, null, SslProtocols.Tls12, false);
                    }
                    stream = ssl;
                }
                else
                {
                    stream = netStream;
                }

                byte[] keyBytes = new byte[16];
                using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
                {
                    rng.GetBytes(keyBytes);
                }
                string wsKey = Convert.ToBase64String(keyBytes);
                string reqText =
                    "GET " + path + " HTTP/1.1\r\n" +
                    "Host: " + domain + "\r\n" +
                    "Upgrade: websocket\r\n" +
                    "Connection: Upgrade\r\n" +
                    "Sec-WebSocket-Key: " + wsKey + "\r\n" +
                    "Sec-WebSocket-Version: 13\r\n" +
                    "Sec-WebSocket-Protocol: binary\r\n\r\n";

                byte[] reqBytes = Encoding.ASCII.GetBytes(reqText);
                stream.Write(reqBytes, 0, reqBytes.Length);
                stream.Flush();

                string statusLine = ReadHeaderLine(stream);
                if (string.IsNullOrEmpty(statusLine) || statusLine.IndexOf(" 101 ", StringComparison.Ordinal) < 0)
                {
                    throw new IOException("WebSocket upgrade failed: " + (statusLine ?? "<eof>"));
                }

                while (true)
                {
                    string hdr = ReadHeaderLine(stream);
                    if (hdr == null) throw new IOException("Unexpected EOF during WS handshake.");
                    if (hdr.Length == 0) break;
                }

                tcp.ReceiveTimeout = 90000;
                tcp.SendTimeout = 15000;
                return new RawWebSocketClient(tcp, stream);
            }
            catch
            {
                try { if (stream != null) stream.Dispose(); } catch { }
                try { tcp.Close(); } catch { }
                throw;
            }
        }

        private static string ReadHeaderLine(Stream s)
        {
            byte[] buf = new byte[1024];
            int pos = 0;
            while (pos < buf.Length)
            {
                int b = s.ReadByte();
                if (b < 0) return pos == 0 ? null : Encoding.ASCII.GetString(buf, 0, pos);
                if (b == '\n')
                {
                    int len = (pos > 0 && buf[pos - 1] == '\r') ? pos - 1 : pos;
                    return Encoding.ASCII.GetString(buf, 0, len);
                }
                buf[pos++] = (byte)b;
            }
            return Encoding.ASCII.GetString(buf, 0, pos);
        }

        public void SendBinary(byte[] data, int offset, int count)
        {
            if (_closed) throw new IOException("WebSocket closed.");
            byte[] frame = BuildFrame(OpBinary, data, offset, count);
            lock (_writeLock)
            {
                if (_closed) throw new IOException("WebSocket closed.");
                _stream.Write(frame, 0, frame.Length);
                _stream.Flush();
            }
        }

        public void SendBatch(List<byte[]> parts)
        {
            if (_closed || parts == null || parts.Count == 0) return;
            int total = 0;
            byte[][] frames = new byte[parts.Count][];
            for (int i = 0; i < parts.Count; i++)
            {
                frames[i] = BuildFrame(OpBinary, parts[i], 0, parts[i].Length);
                total += frames[i].Length;
            }
            byte[] combined = new byte[total];
            int pos = 0;
            for (int i = 0; i < frames.Length; i++)
            {
                Buffer.BlockCopy(frames[i], 0, combined, pos, frames[i].Length);
                pos += frames[i].Length;
            }
            lock (_writeLock)
            {
                if (_closed) throw new IOException("WebSocket closed.");
                _stream.Write(combined, 0, combined.Length);
                _stream.Flush();
            }
        }

        private byte[] BuildFrame(byte opcode, byte[] data, int offset, int count)
        {
            byte[] mask = new byte[4];
            lock (_rng) { _rng.GetBytes(mask); }

            int hdrLen = (count < 126) ? 6 : (count < 65536 ? 8 : 14);
            byte[] frame = new byte[hdrLen + count];
            frame[0] = (byte)(0x80 | opcode);

            if (count < 126)
            {
                frame[1] = (byte)(0x80 | count);
                Buffer.BlockCopy(mask, 0, frame, 2, 4);
            }
            else if (count < 65536)
            {
                frame[1] = (byte)(0x80 | 126);
                frame[2] = (byte)((count >> 8) & 0xFF);
                frame[3] = (byte)(count & 0xFF);
                Buffer.BlockCopy(mask, 0, frame, 4, 4);
            }
            else
            {
                frame[1] = (byte)(0x80 | 127);
                long len64 = count;
                for (int i = 0; i < 8; i++)
                {
                    frame[2 + i] = (byte)((len64 >> ((7 - i) * 8)) & 0xFF);
                }
                Buffer.BlockCopy(mask, 0, frame, 10, 4);
            }

            for (int i = 0; i < count; i++)
            {
                frame[hdrLen + i] = (byte)(data[offset + i] ^ mask[i & 3]);
            }
            return frame;
        }

        private static bool ReadExact(Stream s, byte[] buf, int offset, int count)
        {
            int done = 0;
            while (done < count)
            {
                int n = s.Read(buf, offset + done, count - done);
                if (n <= 0) return false;
                done += n;
            }
            return true;
        }

        public byte[] ReceiveMessage()
        {
            byte[] hdr = new byte[2];
            byte[] ext = new byte[8];
            byte[] mask = new byte[4];

            while (!_closed)
            {
                if (!ReadExact(_stream, hdr, 0, 2)) return null;
                bool fin = (hdr[0] & 0x80) != 0;
                byte opcode = (byte)(hdr[0] & 0x0F);
                bool masked = (hdr[1] & 0x80) != 0;
                long len = hdr[1] & 0x7F;

                if (len == 126)
                {
                    if (!ReadExact(_stream, ext, 0, 2)) return null;
                    len = (ext[0] << 8) | ext[1];
                }
                else if (len == 127)
                {
                    if (!ReadExact(_stream, ext, 0, 8)) return null;
                    len = 0;
                    for (int i = 0; i < 8; i++) len = (len << 8) | ext[i];
                }

                if (len < 0 || len > MaxMessageLen) throw new IOException("WS frame too large.");

                if (masked && !ReadExact(_stream, mask, 0, 4)) return null;

                byte[] payload = new byte[(int)len];
                if (len > 0 && !ReadExact(_stream, payload, 0, (int)len)) return null;

                if (masked)
                {
                    for (int i = 0; i < payload.Length; i++) payload[i] ^= mask[i & 3];
                }

                if (opcode == OpClose)
                {
                    _closed = true;
                    return null;
                }

                if (opcode == OpPing)
                {
                    try
                    {
                        byte[] pong = BuildFrame(OpPong, payload, 0, payload.Length);
                        lock (_writeLock)
                        {
                            if (!_closed)
                            {
                                _stream.Write(pong, 0, pong.Length);
                                _stream.Flush();
                            }
                        }
                    }
                    catch { }
                    continue;
                }

                if (opcode == OpPong) continue;

                if (opcode == OpCont || opcode == OpText || opcode == OpBinary)
                {
                    if (fin && _frag.Length == 0) return payload;
                    if (_frag.Length + payload.Length > MaxMessageLen) throw new IOException("WS message too large.");
                    _frag.Write(payload, 0, payload.Length);
                    if (!fin) continue;
                    byte[] msg = _frag.ToArray();
                    _frag.SetLength(0);
                    return msg;
                }
            }
            return null;
        }

        public void Dispose()
        {
            if (_closed) return;
            _closed = true;
            try { _stream.Dispose(); } catch { }
            try { _tcp.Close(); } catch { }
            try { _rng.Dispose(); } catch { }
            try { _frag.Dispose(); } catch { }
        }
    }

    public sealed class TgWsProxyServer : IDisposable
    {
        private const int HandshakeLen = 64;
        private const int SkipLen = 8;
        private const int PrekeyLen = 32;
        private const int KeyLen = 32;
        private const int IvLen = 16;
        private const int ProtoTagPos = 56;
        private const int DcIdxPos = 60;

        private const uint ProtoTagAbridged = 0xEFEFEFEFu;
        private const uint ProtoTagIntermediate = 0xEEEEEEEEu;
        private const uint ProtoTagSecure = 0xDDDDDDDDu;

        internal const uint ProtoAbridgedInt = 0xEFEFEFEFu;
        internal const uint ProtoIntermediateInt = 0xEEEEEEEEu;
        internal const uint ProtoPaddedIntermediateInt = 0xDDDDDDDDu;

        private const string CfDomainsUrl = "https://raw.githubusercontent.com/Flowseal/tg-ws-proxy/main/.github/cfproxy-domains.txt";

        private static readonly string[] CfEncodedDefaults = new string[]
        {
            "virkgj.com", "vmmzovy.com", "mkuosckvso.com", "zaewayzmplad.com", "twdmbzcm.com",
            "awzwsldi.com", "clngqrflngqin.com", "tjacxbqtj.com", "bxaxtxmrw.com", "dmohrsgmohcrwb.com",
            "vwbmtmoi.com", "khgrre.com", "ulihssf.com", "tmhqsdqmfpmk.com", "xwuwoqbm.com",
            "orgcnunpj.com", "zhkuldz.com", "zypoljnslxa.com", "efabnxaowuzs.com", "zaftuzsftqdq.com"
        };

        private static readonly Dictionary<int, string> DcDefaultIps = new Dictionary<int, string>
        {
            { 1, "149.154.175.50" },
            { 2, "149.154.167.51" },
            { 3, "149.154.175.100" },
            { 4, "149.154.167.91" },
            { 5, "149.154.171.5" },
            { 203, "91.105.192.100" }
        };

        private static readonly Dictionary<int, string> DcTestIps = new Dictionary<int, string>
        {
            { 1, "149.154.175.10" },
            { 2, "149.154.167.40" },
            { 3, "149.154.175.117" }
        };

        private static readonly Dictionary<int, string> DcWsRedirects = new Dictionary<int, string>
        {
            { 2, "149.154.167.220" },
            { 4, "149.154.167.220" }
        };

        private sealed class PooledWsEntry
        {
            public RawWebSocketClient Client;
            public DateTime CreatedUtc;
        }

        private readonly object _sync = new object();
        private readonly List<TcpClient> _activeClients = new List<TcpClient>();
        private readonly Dictionary<string, Queue<PooledWsEntry>> _wsPool = new Dictionary<string, Queue<PooledWsEntry>>();
        private readonly Dictionary<string, DateTime> _cfCooldownUntil = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, int> _tcpFailures = new Dictionary<string, int>();
        private readonly Dictionary<string, DateTime> _tcpCooldownUntil = new Dictionary<string, DateTime>();
        private readonly Dictionary<int, string> _cfDcDomain = new Dictionary<int, string>();
        private readonly RNGCryptoServiceProvider _rng = new RNGCryptoServiceProvider();

        private List<string> _cfDomains = new List<string>();
        private volatile bool _running;
        private volatile bool _preferFronting;
        private volatile bool _cfPreferTls = true;
        private TcpListener _listener;
        private Thread _acceptThread;
        private byte[] _secretBytes = new byte[16];

        public string Host { get { return "127.0.0.1"; } }
        public int BoundPort { get; private set; }
        public string SecretHex { get; private set; }
        public bool IsRunning { get { return _running; } }

        public string ProxyLink
        {
            get
            {
                if (BoundPort <= 0 || string.IsNullOrEmpty(SecretHex)) return string.Empty;
                return string.Format("tg://proxy?server={0}&port={1}&secret=dd{2}", Host, BoundPort, SecretHex);
            }
        }

        public TgWsProxyServer()
        {
            BoundPort = 1443;
            SecretHex = GenerateSecretHex();
            for (int i = 0; i < CfEncodedDefaults.Length; i++)
            {
                _cfDomains.Add(DecodeCfDomain(CfEncodedDefaults[i]));
            }
        }

        public static string GenerateSecretHex()
        {
            byte[] buf = new byte[16];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(buf);
            }
            StringBuilder sb = new StringBuilder(32);
            for (int i = 0; i < buf.Length; i++) sb.Append(buf[i].ToString("x2"));
            return sb.ToString();
        }

        public static bool IsValidSecretHex(string hex)
        {
            if (string.IsNullOrEmpty(hex) || hex.Length != 32) return false;
            for (int i = 0; i < hex.Length; i++)
            {
                char c = hex[i];
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!ok) return false;
            }
            return true;
        }

        public static bool IsSafeTgProxyLink(string link)
        {
            if (string.IsNullOrEmpty(link)) return false;
            return link.StartsWith("tg://proxy?server=127.0.0.1&port=", StringComparison.OrdinalIgnoreCase) &&
                   link.IndexOf("&secret=dd", StringComparison.OrdinalIgnoreCase) > 0;
        }

        private static string DecodeCfDomain(string encoded)
        {
            if (string.IsNullOrEmpty(encoded) || !encoded.EndsWith(".com", StringComparison.Ordinal))
            {
                return encoded;
            }
            string prefix = encoded.Substring(0, encoded.Length - 4);
            int shift = 0;
            for (int i = 0; i < prefix.Length; i++)
            {
                char c = prefix[i];
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) shift++;
            }
            StringBuilder sb = new StringBuilder(prefix.Length + 6);
            for (int i = 0; i < prefix.Length; i++)
            {
                char c = prefix[i];
                if (c >= 'a' && c <= 'z')
                {
                    int idx = (c - 'a' - shift) % 26;
                    if (idx < 0) idx += 26;
                    sb.Append((char)('a' + idx));
                }
                else if (c >= 'A' && c <= 'Z')
                {
                    int idx = (c - 'A' - shift) % 26;
                    if (idx < 0) idx += 26;
                    sb.Append((char)('A' + idx));
                }
                else
                {
                    sb.Append(c);
                }
            }
            sb.Append(".co.uk");
            return sb.ToString();
        }

        private static byte[] HexToBytes(string hex)
        {
            byte[] res = new byte[16];
            for (int i = 0; i < 16; i++)
            {
                res[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            }
            return res;
        }

        public bool Start(string secretHex)
        {
            lock (_sync)
            {
                if (_running) return true;
                if (!IsValidSecretHex(secretHex)) secretHex = GenerateSecretHex();
                SecretHex = secretHex.ToLowerInvariant();
                _secretBytes = HexToBytes(SecretHex);
                _cfCooldownUntil.Clear();
                _tcpFailures.Clear();
                _tcpCooldownUntil.Clear();

                TcpListener started = null;
                int chosenPort = 0;
                for (int port = 1443; port <= 1450; port++)
                {
                    TcpListener candidate = null;
                    try
                    {
                        candidate = new TcpListener(IPAddress.Loopback, port);
                        candidate.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                        candidate.Start(128);
                        started = candidate;
                        chosenPort = port;
                        break;
                    }
                    catch
                    {
                        if (candidate != null) { try { candidate.Stop(); } catch { } }
                    }
                }

                if (started == null) return false;

                _listener = started;
                BoundPort = chosenPort;
                _running = true;

                _acceptThread = new Thread(AcceptLoop);
                _acceptThread.IsBackground = true;
                _acceptThread.Start();
            }

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                RefreshCfDomainsSafe();
                WarmupPoolSafe();
            });
            return true;
        }

        public void Stop()
        {
            TcpListener listenerToStop;
            List<TcpClient> clientsToClose;
            List<RawWebSocketClient> pooledToClose = new List<RawWebSocketClient>();

            lock (_sync)
            {
                if (!_running && _listener == null) return;
                _running = false;
                listenerToStop = _listener;
                _listener = null;

                clientsToClose = new List<TcpClient>(_activeClients);
                _activeClients.Clear();

                foreach (KeyValuePair<string, Queue<PooledWsEntry>> kv in _wsPool)
                {
                    while (kv.Value.Count > 0) pooledToClose.Add(kv.Value.Dequeue().Client);
                }
                _wsPool.Clear();
            }

            if (listenerToStop != null)
            {
                try { listenerToStop.Stop(); } catch { }
            }
            for (int i = 0; i < clientsToClose.Count; i++)
            {
                try { clientsToClose[i].Close(); } catch { }
            }
            for (int i = 0; i < pooledToClose.Count; i++)
            {
                try { pooledToClose[i].Dispose(); } catch { }
            }
        }

        public void RefreshCloudflareDomainsAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate(object st) { RefreshCfDomainsSafe(); });
        }

        private void RefreshCfDomainsSafe()
        {
            try
            {
                try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072; }
                catch { try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; } catch { } }

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(CfDomainsUrl);
                req.Method = "GET";
                req.UserAgent = "tg-ws-proxy";
                req.Timeout = 4000;
                req.ReadWriteTimeout = 4000;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string body = sr.ReadToEnd();
                    string[] lines = body.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    List<string> decoded = new List<string>();
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string t = lines[i].Trim();
                        if (t.Length == 0 || t.StartsWith("#")) continue;
                        decoded.Add(DecodeCfDomain(t));
                    }
                    if (decoded.Count >= 3)
                    {
                        lock (_sync) { _cfDomains = decoded; }
                    }
                }
            }
            catch
            {
            }
        }

        private void WarmupPoolSafe()
        {
            if (!_running) return;
            foreach (KeyValuePair<int, string> kv in DcWsRedirects)
            {
                if (!_running) break;
                int dc = kv.Key;
                string ip = kv.Value;
                ThreadPool.QueueUserWorkItem(delegate(object st) { TryRefillPool(dc, false, ip); });
                ThreadPool.QueueUserWorkItem(delegate(object st) { TryRefillPool(dc, true, ip); });
            }
        }

        private void TryRefillPool(int dc, bool isMedia, string targetIp)
        {
            if (!_running) return;
            string key = dc.ToString() + ":" + (isMedia ? "m" : "s");
            int currentCount;
            lock (_sync)
            {
                Queue<PooledWsEntry> q;
                currentCount = _wsPool.TryGetValue(key, out q) ? q.Count : 0;
            }
            if (currentCount >= 2) return;

            string[] domains = GetWsDomains(dc, isMedia);
            RawWebSocketClient ws = ConnectTelegramWs(targetIp, domains, "/apiws", 6000);
            if (ws == null) return;

            lock (_sync)
            {
                if (!_running) { ws.Dispose(); return; }
                Queue<PooledWsEntry> q;
                if (!_wsPool.TryGetValue(key, out q))
                {
                    q = new Queue<PooledWsEntry>();
                    _wsPool[key] = q;
                }
                if (q.Count >= 3)
                {
                    ws.Dispose();
                    return;
                }
                PooledWsEntry entry = new PooledWsEntry();
                entry.Client = ws;
                entry.CreatedUtc = DateTime.UtcNow;
                q.Enqueue(entry);
            }
        }

        private RawWebSocketClient TakePooledWs(int dc, bool isMedia, bool isTestDc)
        {
            string targetIp;
            if (!DcWsRedirects.TryGetValue(dc, out targetIp)) return null;

            string key = dc.ToString() + ":" + (isMedia ? "m" : "s") + (isTestDc ? ":t" : "");
            DateTime cutoff = DateTime.UtcNow.AddSeconds(-110);
            lock (_sync)
            {
                Queue<PooledWsEntry> q;
                if (_wsPool.TryGetValue(key, out q))
                {
                    while (q.Count > 0)
                    {
                        PooledWsEntry entry = q.Dequeue();
                        if (entry.CreatedUtc >= cutoff && entry.Client.IsAlive)
                        {
                            ThreadPool.QueueUserWorkItem(delegate(object st) { TryRefillPool(dc, isMedia, targetIp); });
                            return entry.Client;
                        }
                        try { entry.Client.Dispose(); } catch { }
                    }
                }
            }

            string path = isTestDc ? "/apiws_test" : "/apiws";
            RawWebSocketClient direct = ConnectTelegramWs(targetIp, GetWsDomains(dc, isMedia), path, 6500);
            if (!isTestDc)
            {
                ThreadPool.QueueUserWorkItem(delegate(object st) { TryRefillPool(dc, isMedia, targetIp); });
            }
            return direct;
        }

        private static string[] GetWsDomains(int dc, bool isMedia)
        {
            if (dc == 203) dc = 2;
            if (!isMedia) return new string[] { string.Format("kws{0}.web.telegram.org", dc) };
            return new string[]
            {
                string.Format("kws{0}-1.web.telegram.org", dc),
                string.Format("kws{0}.web.telegram.org", dc)
            };
        }

        private RawWebSocketClient ConnectTelegramWs(string targetIp, string[] domains, string path, int timeoutMs)
        {
            bool frontFirst = _preferFronting;
            for (int d = 0; d < domains.Length; d++)
            {
                if (!_running) return null;
                string domain = domains[d];
                for (int pass = 0; pass < 2; pass++)
                {
                    bool fronted = (pass == 0) ? frontFirst : !frontFirst;
                    try
                    {
                        RawWebSocketClient ws = RawWebSocketClient.Connect(
                            targetIp,
                            domain,
                            timeoutMs,
                            path,
                            fronted ? "sprinthost.ru" : null,
                            true);
                        _preferFronting = fronted;
                        return ws;
                    }
                    catch
                    {
                    }
                }
            }
            return null;
        }

        private RawWebSocketClient ConnectCfFallbackWs(int dc, out string chosenBase)
        {
            chosenBase = null;
            List<string> candidates;
            lock (_sync)
            {
                candidates = new List<string>(_cfDomains);
                string preferred;
                if (_cfDcDomain.TryGetValue(dc, out preferred) && candidates.Remove(preferred))
                {
                    candidates.Insert(0, preferred);
                }
            }

            int[] timeouts = new int[] { 3000, 3000, 5000, 5000, 8000 };
            int attempts = Math.Min(candidates.Count, timeouts.Length);
            bool tlsFirst = _cfPreferTls;

            for (int i = 0; i < attempts; i++)
            {
                if (!_running) return null;
                string baseDom = candidates[i];
                string host = string.Format("kws{0}.{1}", dc == 203 ? 2 : dc, baseDom);
                bool useTls = (i % 2 == 0) ? tlsFirst : !tlsFirst;
                string cdKey = baseDom + ":" + (useTls ? "1" : "0");

                lock (_sync)
                {
                    DateTime until;
                    if (_cfCooldownUntil.TryGetValue(cdKey, out until) && DateTime.UtcNow < until)
                    {
                        continue;
                    }
                }

                try
                {
                    RawWebSocketClient ws = RawWebSocketClient.Connect(host, host, timeouts[i], "/apiws", null, useTls);
                    _cfPreferTls = useTls;
                    lock (_sync)
                    {
                        _cfCooldownUntil.Remove(cdKey);
                        _cfDcDomain[dc] = baseDom;
                    }
                    chosenBase = baseDom;
                    return ws;
                }
                catch
                {
                    lock (_sync) { _cfCooldownUntil[cdKey] = DateTime.UtcNow.AddSeconds(30); }
                }
            }
            return null;
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                TcpListener listener = _listener;
                if (listener == null) break;
                try
                {
                    TcpClient client = listener.AcceptTcpClient();
                    lock (_sync)
                    {
                        if (!_running)
                        {
                            try { client.Close(); } catch { }
                            break;
                        }
                        _activeClients.Add(client);
                    }
                    ThreadPool.QueueUserWorkItem(HandleClientThread, client);
                }
                catch
                {
                    if (!_running) break;
                    Thread.Sleep(50);
                }
            }
        }

        private static bool ReadExactTcp(NetworkStream s, byte[] buf, int offset, int count)
        {
            int done = 0;
            while (done < count)
            {
                int n = s.Read(buf, offset + done, count - done);
                if (n <= 0) return false;
                done += n;
            }
            return true;
        }

        private static byte[] Sha256Concat(byte[] a, int aOff, int aLen, byte[] b)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] buf = new byte[aLen + b.Length];
                Buffer.BlockCopy(a, aOff, buf, 0, aLen);
                Buffer.BlockCopy(b, 0, buf, aLen, b.Length);
                return sha.ComputeHash(buf);
            }
        }

        private static bool TryHandshake(byte[] handshake, byte[] secret, out int dc, out bool isMedia, out uint protoTag, out byte[] decPrekeyIv)
        {
            dc = 0;
            isMedia = false;
            protoTag = 0;
            decPrekeyIv = new byte[PrekeyLen + IvLen];
            Buffer.BlockCopy(handshake, SkipLen, decPrekeyIv, 0, PrekeyLen + IvLen);

            byte[] decKey = Sha256Concat(decPrekeyIv, 0, PrekeyLen, secret);
            byte[] decIv = new byte[IvLen];
            Buffer.BlockCopy(decPrekeyIv, PrekeyLen, decIv, 0, IvLen);

            byte[] decrypted;
            using (AesCtrCipher dec = new AesCtrCipher(decKey, decIv))
            {
                decrypted = dec.ProcessCopy(handshake, 0, HandshakeLen);
            }

            uint tag = (uint)(decrypted[ProtoTagPos] | (decrypted[ProtoTagPos + 1] << 8) | (decrypted[ProtoTagPos + 2] << 16) | (decrypted[ProtoTagPos + 3] << 24));
            if (tag != ProtoTagAbridged && tag != ProtoTagIntermediate && tag != ProtoTagSecure)
            {
                return false;
            }

            short dcIdx = (short)(decrypted[DcIdxPos] | (decrypted[DcIdxPos + 1] << 8));
            dc = Math.Abs((int)dcIdx);
            if (dc == 0) return false;
            isMedia = dcIdx < 0;
            protoTag = tag;
            return true;
        }

        private byte[] GenerateRelayInit(uint protoTag, short dcIdx)
        {
            byte[] rnd = new byte[HandshakeLen];
            while (true)
            {
                lock (_rng) { _rng.GetBytes(rnd); }
                if (rnd[0] == 0xEF) continue;
                uint first4 = (uint)((rnd[0] << 24) | (rnd[1] << 16) | (rnd[2] << 8) | rnd[3]);
                if (first4 == 0x48454144u || first4 == 0x504F5354u || first4 == 0x47455420u ||
                    first4 == 0xEEEEEEEEu || first4 == 0xDDDDDDDDu || first4 == 0x16030102u ||
                    first4 == 0x4F505449u)
                {
                    continue;
                }
                if (rnd[4] == 0 && rnd[5] == 0 && rnd[6] == 0 && rnd[7] == 0) continue;
                break;
            }

            byte[] encKey = new byte[KeyLen];
            byte[] encIv = new byte[IvLen];
            Buffer.BlockCopy(rnd, SkipLen, encKey, 0, KeyLen);
            Buffer.BlockCopy(rnd, SkipLen + PrekeyLen, encIv, 0, IvLen);

            byte[] encryptedFull;
            using (AesCtrCipher enc = new AesCtrCipher(encKey, encIv))
            {
                encryptedFull = enc.ProcessCopy(rnd, 0, HandshakeLen);
            }

            byte[] tailPlain = new byte[8];
            tailPlain[0] = (byte)(protoTag & 0xFF);
            tailPlain[1] = (byte)((protoTag >> 8) & 0xFF);
            tailPlain[2] = (byte)((protoTag >> 16) & 0xFF);
            tailPlain[3] = (byte)((protoTag >> 24) & 0xFF);
            tailPlain[4] = (byte)(dcIdx & 0xFF);
            tailPlain[5] = (byte)((dcIdx >> 8) & 0xFF);
            byte[] rand2 = new byte[2];
            lock (_rng) { _rng.GetBytes(rand2); }
            tailPlain[6] = rand2[0];
            tailPlain[7] = rand2[1];

            for (int i = 0; i < 8; i++)
            {
                byte ks = (byte)(encryptedFull[56 + i] ^ rnd[56 + i]);
                rnd[56 + i] = (byte)(tailPlain[i] ^ ks);
            }
            return rnd;
        }

        private static void BuildCryptoCtx(
            byte[] clientDecPrekeyIv,
            byte[] secret,
            byte[] relayInit,
            out AesCtrCipher cltDec,
            out AesCtrCipher cltEnc,
            out AesCtrCipher tgEnc,
            out AesCtrCipher tgDec)
        {
            byte[] cltDecKey = Sha256Concat(clientDecPrekeyIv, 0, PrekeyLen, secret);
            byte[] cltDecIv = new byte[IvLen];
            Buffer.BlockCopy(clientDecPrekeyIv, PrekeyLen, cltDecIv, 0, IvLen);

            byte[] revClient = new byte[PrekeyLen + IvLen];
            for (int i = 0; i < revClient.Length; i++) revClient[i] = clientDecPrekeyIv[revClient.Length - 1 - i];
            byte[] cltEncKey = Sha256Concat(revClient, 0, PrekeyLen, secret);
            byte[] cltEncIv = new byte[IvLen];
            Buffer.BlockCopy(revClient, PrekeyLen, cltEncIv, 0, IvLen);

            cltDec = new AesCtrCipher(cltDecKey, cltDecIv);
            cltDec.Skip(HandshakeLen);
            cltEnc = new AesCtrCipher(cltEncKey, cltEncIv);

            byte[] relayEncKey = new byte[KeyLen];
            byte[] relayEncIv = new byte[IvLen];
            Buffer.BlockCopy(relayInit, SkipLen, relayEncKey, 0, KeyLen);
            Buffer.BlockCopy(relayInit, SkipLen + PrekeyLen, relayEncIv, 0, IvLen);

            byte[] revRelay = new byte[PrekeyLen + IvLen];
            for (int i = 0; i < revRelay.Length; i++) revRelay[i] = relayInit[SkipLen + revRelay.Length - 1 - i];
            byte[] relayDecKey = new byte[KeyLen];
            byte[] relayDecIv = new byte[IvLen];
            Buffer.BlockCopy(revRelay, 0, relayDecKey, 0, KeyLen);
            Buffer.BlockCopy(revRelay, KeyLen, relayDecIv, 0, IvLen);

            tgEnc = new AesCtrCipher(relayEncKey, relayEncIv);
            tgEnc.Skip(HandshakeLen);
            tgDec = new AesCtrCipher(relayDecKey, relayDecIv);
        }

        private void HandleClientThread(object state)
        {
            TcpClient client = state as TcpClient;
            if (client == null) return;

            AesCtrCipher cltDec = null;
            AesCtrCipher cltEnc = null;
            AesCtrCipher tgEnc = null;
            AesCtrCipher tgDec = null;
            RawWebSocketClient ws = null;
            TcpClient tcpFallback = null;

            try
            {
                client.NoDelay = true;
                client.ReceiveBufferSize = 262144;
                client.SendBufferSize = 262144;
                client.ReceiveTimeout = 10000;
                NetworkStream cltStream = client.GetStream();

                byte[] handshake = new byte[HandshakeLen];
                if (!ReadExactTcp(cltStream, handshake, 0, HandshakeLen)) return;

                int dc;
                bool isMedia;
                uint protoTag;
                byte[] decPrekeyIv;
                if (!TryHandshake(handshake, _secretBytes, out dc, out isMedia, out protoTag, out decPrekeyIv))
                {
                    return;
                }

                client.ReceiveTimeout = 90000;
                bool isTestDc = dc >= 10000;
                if (isTestDc) dc -= 10000;

                short dcIdx = (short)(isMedia ? -dc : dc);
                byte[] relayInit = GenerateRelayInit(protoTag, dcIdx);
                BuildCryptoCtx(decPrekeyIv, _secretBytes, relayInit, out cltDec, out cltEnc, out tgEnc, out tgDec);

                ws = TakePooledWs(dc, isMedia, isTestDc);
                if (ws == null && !isTestDc)
                {
                    string chosenCf;
                    ws = ConnectCfFallbackWs(dc, out chosenCf);
                }

                if (ws != null)
                {
                    ws.SendBinary(relayInit, 0, relayInit.Length);
                    BridgeWsSession(cltStream, ws, protoTag, cltDec, cltEnc, tgEnc, tgDec);
                    return;
                }

                // Direct TCP fallback (:443)
                string fallbackIp = null;
                if (isTestDc) DcTestIps.TryGetValue(dc, out fallbackIp);
                else DcDefaultIps.TryGetValue(dc, out fallbackIp);
                if (string.IsNullOrEmpty(fallbackIp)) return;

                lock (_sync)
                {
                    DateTime until;
                    if (_tcpCooldownUntil.TryGetValue(fallbackIp, out until) && DateTime.UtcNow < until)
                    {
                        return;
                    }
                }

                try
                {
                    tcpFallback = new TcpClient();
                    tcpFallback.NoDelay = true;
                    IAsyncResult ar = tcpFallback.BeginConnect(fallbackIp, 443, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(8000)) throw new TimeoutException();
                    tcpFallback.EndConnect(ar);
                    lock (_sync)
                    {
                        _tcpFailures.Remove(fallbackIp);
                        _tcpCooldownUntil.Remove(fallbackIp);
                    }
                    NetworkStream remoteStream = tcpFallback.GetStream();
                    remoteStream.Write(relayInit, 0, relayInit.Length);
                    remoteStream.Flush();
                    BridgeTcpSession(cltStream, remoteStream, cltDec, cltEnc, tgEnc, tgDec);
                }
                catch
                {
                    lock (_sync)
                    {
                        int fails;
                        _tcpFailures.TryGetValue(fallbackIp, out fails);
                        fails++;
                        _tcpFailures[fallbackIp] = fails;
                        double delay = Math.Min(30.0 * Math.Pow(2.0, Math.Min(fails - 1, 7)), 3600.0);
                        _tcpCooldownUntil[fallbackIp] = DateTime.UtcNow.AddSeconds(delay);
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (ws != null) { try { ws.Dispose(); } catch { } }
                if (tcpFallback != null) { try { tcpFallback.Close(); } catch { } }
                if (cltDec != null) cltDec.Dispose();
                if (cltEnc != null) cltEnc.Dispose();
                if (tgEnc != null) tgEnc.Dispose();
                if (tgDec != null) tgDec.Dispose();
                lock (_sync) { _activeClients.Remove(client); }
                try { client.Close(); } catch { }
            }
        }

        private static void BridgeWsSession(
            NetworkStream cltStream,
            RawWebSocketClient ws,
            uint protoTag,
            AesCtrCipher cltDec,
            AesCtrCipher cltEnc,
            AesCtrCipher tgEnc,
            AesCtrCipher tgDec)
        {
            MsgSplitter splitter = new MsgSplitter(protoTag);
            ManualResetEvent done = new ManualResetEvent(false);

            Thread downThread = new Thread(delegate()
            {
                try
                {
                    while (true)
                    {
                        byte[] data = ws.ReceiveMessage();
                        if (data == null) break;
                        if (data.Length == 0) continue;
                        byte[] plain = tgDec.ProcessCopy(data, 0, data.Length);
                        byte[] outEnc = cltEnc.ProcessCopy(plain, 0, plain.Length);
                        cltStream.Write(outEnc, 0, outEnc.Length);
                        cltStream.Flush();
                    }
                }
                catch
                {
                }
                finally
                {
                    try { cltStream.Close(); } catch { }
                    try { ws.Dispose(); } catch { }
                    try { done.Set(); } catch { }
                }
            });
            downThread.IsBackground = true;
            downThread.Start();

            try
            {
                byte[] buf = new byte[65536];
                byte[] plainBuf = new byte[65536];
                byte[] encBuf = new byte[65536];
                while (true)
                {
                    int n = cltStream.Read(buf, 0, buf.Length);
                    if (n <= 0)
                    {
                        byte[] tail = splitter.Flush();
                        if (tail != null && tail.Length > 0) ws.SendBinary(tail, 0, tail.Length);
                        break;
                    }
                    cltDec.Process(buf, 0, n, plainBuf, 0);
                    tgEnc.Process(plainBuf, 0, n, encBuf, 0);
                    List<byte[]> parts = splitter.Split(encBuf, plainBuf, n);
                    if (parts.Count == 1)
                    {
                        ws.SendBinary(parts[0], 0, parts[0].Length);
                    }
                    else if (parts.Count > 1)
                    {
                        ws.SendBatch(parts);
                    }
                }
            }
            catch
            {
            }
            finally
            {
                try { ws.Dispose(); } catch { }
                try { cltStream.Close(); } catch { }
                try { done.WaitOne(2000); } catch { }
                try { done.Dispose(); } catch { }
            }
        }

        private static void BridgeTcpSession(
            NetworkStream cltStream,
            NetworkStream remoteStream,
            AesCtrCipher cltDec,
            AesCtrCipher cltEnc,
            AesCtrCipher tgEnc,
            AesCtrCipher tgDec)
        {
            ManualResetEvent done = new ManualResetEvent(false);
            Thread downThread = new Thread(delegate()
            {
                try
                {
                    byte[] buf = new byte[65536];
                    byte[] plain = new byte[65536];
                    byte[] outEnc = new byte[65536];
                    while (true)
                    {
                        int n = remoteStream.Read(buf, 0, buf.Length);
                        if (n <= 0) break;
                        tgDec.Process(buf, 0, n, plain, 0);
                        cltEnc.Process(plain, 0, n, outEnc, 0);
                        cltStream.Write(outEnc, 0, n);
                        cltStream.Flush();
                    }
                }
                catch
                {
                }
                finally
                {
                    try { cltStream.Close(); } catch { }
                    try { remoteStream.Close(); } catch { }
                    try { done.Set(); } catch { }
                }
            });
            downThread.IsBackground = true;
            downThread.Start();

            try
            {
                byte[] buf = new byte[65536];
                byte[] plain = new byte[65536];
                byte[] outEnc = new byte[65536];
                while (true)
                {
                    int n = cltStream.Read(buf, 0, buf.Length);
                    if (n <= 0) break;
                    cltDec.Process(buf, 0, n, plain, 0);
                    tgEnc.Process(plain, 0, n, outEnc, 0);
                    remoteStream.Write(outEnc, 0, n);
                    remoteStream.Flush();
                }
            }
            catch
            {
            }
            finally
            {
                try { remoteStream.Close(); } catch { }
                try { cltStream.Close(); } catch { }
                try { done.WaitOne(2000); } catch { }
                try { done.Dispose(); } catch { }
            }
        }

        public ServiceProbeResult ProbeTelegram(int timeoutMs)
        {
            ServiceProbeResult result = new ServiceProbeResult();
            result.IsReachable = false;
            result.LatencyMs = 0;
            result.Endpoint = string.Empty;

            if (!_running) return result;

            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                using (RawWebSocketClient ws = RawWebSocketClient.Connect(
                    "149.154.167.220", "kws2.web.telegram.org", Math.Min(timeoutMs, 3500), "/apiws", null, true))
                {
                    sw.Stop();
                    result.IsReachable = true;
                    result.LatencyMs = (int)Math.Max(1, sw.ElapsedMilliseconds);
                    result.Endpoint = "wss://kws2.web.telegram.org/apiws";
                    return result;
                }
            }
            catch
            {
            }

            try
            {
                sw.Restart();
                using (RawWebSocketClient ws = RawWebSocketClient.Connect(
                    "149.154.167.220", "kws2.web.telegram.org", Math.Min(timeoutMs, 3500), "/apiws", "sprinthost.ru", true))
                {
                    sw.Stop();
                    result.IsReachable = true;
                    result.LatencyMs = (int)Math.Max(1, sw.ElapsedMilliseconds);
                    result.Endpoint = "wss://kws2.web.telegram.org/apiws (fronting)";
                    return result;
                }
            }
            catch
            {
            }

            return result;
        }

        public void Dispose()
        {
            Stop();
            lock (_sync)
            {
                try { _rng.Dispose(); } catch { }
            }
        }
    }
}
