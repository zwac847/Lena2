using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

public class LanWorldHostClient : MonoBehaviour
{
    public static LanWorldHostClient Instance { get; private set; }

    public bool IsHost { get; private set; }
    public bool IsClient { get; private set; }
    public bool IsRunning => IsHost || IsClient;
    public int Port { get; private set; } = 7777;
    public uint LocalVid { get; private set; } = 1001;
    public string HostIpDisplay { get; private set; } = "";
    public string StatusMessage { get; private set; } = "";
    public int ConnectedPlayerCount => 1 + _remotePeers.Count;

    private TcpListener _listener;
    private Thread _acceptThread;
    private volatile bool _running;

    private readonly object _clientsLock = new object();
    private readonly Dictionary<uint, PeerConnection> _hostClients = new Dictionary<uint, PeerConnection>();
    private readonly Dictionary<uint, PeerState> _remotePeers = new Dictionary<uint, PeerState>();
    private uint _nextAssignedVid = 2001;

    private TcpClient _clientSocket;
    private StreamWriter _clientWriter;
    private Thread _clientReadThread;

    private readonly ConcurrentQueue<Action> _mainThreadQueue = new ConcurrentQueue<Action>();

    private string _localName = "Oyuncu";
    private ushort _localRace = 0;
    private Vector3 _localPos = Vector3.zero;
    private float _localAngle = 0f;

    private class PeerConnection
    {
        public uint Vid;
        public TcpClient Socket;
        public StreamWriter Writer;
        public PeerState State;
    }

    public class PeerState
    {
        public uint Vid;
        public ushort RaceNum;
        public float X;
        public float Z;
        public float Angle;
        public string Name;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        StopAll();
    }

    private void OnApplicationQuit()
    {
        StopAll();
    }

    private void Update()
    {
        while (_mainThreadQueue.TryDequeue(out Action act))
        {
            try
            {
                act?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LAN] Main thread action error: {ex.Message}");
            }
        }
    }

    public void StartHost(int port, string playerName, ushort raceNum, Vector3 startPos)
    {
        StopAll();

        Port = port > 0 ? port : 7777;
        IsHost = true;
        IsClient = false;
        LocalVid = 1001;
        _nextAssignedVid = 2001;
        _localName = Sanitize(playerName);
        _localRace = raceNum;
        _localPos = startPos;
        _localAngle = 0f;
        HostIpDisplay = GetLocalIPv4Summary();
        StatusMessage = $"HOST ACIK ({HostIpDisplay}:{Port})";

        try
        {
            _listener = new TcpListener(IPAddress.Any, Port);
            _listener.Start();
            _running = true;

            _acceptThread = new Thread(AcceptLoop) { IsBackground = true };
            _acceptThread.Start();

            Debug.Log($"[LAN] Host baslatildi. IP: {HostIpDisplay} Port: {Port}");
        }
        catch (Exception ex)
        {
            StatusMessage = $"Host port hatasi (Offline devam): {ex.Message}";
            Debug.LogWarning($"[LAN] Host dinleme baslatilamadi, offline devam ediliyor: {ex.Message}");
        }
    }

    public void StartClient(string hostIp, int port, string playerName, ushort raceNum, Vector3 startPos)
    {
        StopAll();

        Port = port > 0 ? port : 7777;
        IsHost = false;
        IsClient = true;
        LocalVid = 0;
        _localName = Sanitize(playerName);
        _localRace = raceNum;
        _localPos = startPos;
        _localAngle = 0f;
        HostIpDisplay = hostIp.Trim();
        StatusMessage = $"Baglaniliyor: {HostIpDisplay}:{Port}...";

        _running = true;
        _clientReadThread = new Thread(() => ClientConnectAndRead(HostIpDisplay, Port)) { IsBackground = true };
        _clientReadThread.Start();
    }

    public void StopAll()
    {
        _running = false;
        IsHost = false;
        IsClient = false;

        try { _listener?.Stop(); } catch { }
        _listener = null;

        lock (_clientsLock)
        {
            foreach (var kv in _hostClients)
            {
                try { kv.Value.Socket?.Close(); } catch { }
            }
            _hostClients.Clear();
        }

        try { _clientSocket?.Close(); } catch { }
        _clientSocket = null;
        _clientWriter = null;

        _remotePeers.Clear();
    }

    public void SyncAllExistingPeersToScene()
    {
        if (GameNetworkManager.Instance == null) return;
        foreach (var kv in _remotePeers)
        {
            PeerState p = kv.Value;
            GameNetworkManager.Instance.SpawnLocalWorldEntity(p.Vid, p.RaceNum, p.X, p.Z, p.Angle, p.Name);
        }
    }

    public void SendLocalMove(float x, float z, float angle)
    {
        _localPos = new Vector3(x, _localPos.y, z);
        _localAngle = angle;

        if (!_running) return;

        string line = string.Format(
            CultureInfo.InvariantCulture,
            "MOVE|{0}|{1:F2}|{2:F2}|{3:F1}",
            LocalVid, x, z, angle);

        if (IsHost)
        {
            BroadcastFromHost(line, 0);
        }
        else if (IsClient && LocalVid != 0)
        {
            SendToHost(line);
        }
    }

    public void SendLocalAttack(uint targetVid)
    {
        if (!_running) return;

        string line = $"ATK|{LocalVid}|{targetVid}";
        if (IsHost)
        {
            BroadcastFromHost(line, 0);
        }
        else if (IsClient && LocalVid != 0)
        {
            SendToHost(line);
        }
    }

    private void AcceptLoop()
    {
        while (_running && _listener != null)
        {
            try
            {
                TcpClient client = _listener.AcceptTcpClient();
                client.NoDelay = true;
                uint vid = _nextAssignedVid++;

                var conn = new PeerConnection
                {
                    Vid = vid,
                    Socket = client,
                    Writer = new StreamWriter(client.GetStream(), Encoding.UTF8) { AutoFlush = true },
                    State = new PeerState
                    {
                        Vid = vid,
                        RaceNum = 0,
                        X = _localPos.x,
                        Z = _localPos.z,
                        Angle = 0f,
                        Name = $"Oyuncu_{vid}"
                    }
                };

                lock (_clientsLock)
                {
                    _hostClients[vid] = conn;
                }

                Thread t = new Thread(() => HostHandleClient(conn)) { IsBackground = true };
                t.Start();
            }
            catch
            {
                if (!_running) break;
            }
        }
    }

    private void HostHandleClient(PeerConnection conn)
    {
        try
        {
            // 1. Send assigned VID and host state
            SafeWrite(conn.Writer, $"WELCOME|{conn.Vid}");
            string hostJoinLine = string.Format(
                CultureInfo.InvariantCulture,
                "JOIN|{0}|{1}|{2:F2}|{3:F2}|{4:F1}|{5}",
                LocalVid, _localRace, _localPos.x, _localPos.z, _localAngle, _localName);
            SafeWrite(conn.Writer, hostJoinLine);

            // 2. Send all currently connected peers to the new client
            lock (_clientsLock)
            {
                foreach (var kv in _hostClients)
                {
                    if (kv.Key == conn.Vid) continue;
                    PeerState s = kv.Value.State;
                    string peerLine = string.Format(
                        CultureInfo.InvariantCulture,
                        "JOIN|{0}|{1}|{2:F2}|{3:F2}|{4:F1}|{5}",
                        s.Vid, s.RaceNum, s.X, s.Z, s.Angle, s.Name);
                    SafeWrite(conn.Writer, peerLine);
                }
            }

            using (var reader = new StreamReader(conn.Socket.GetStream(), Encoding.UTF8))
            {
                string line;
                while (_running && (line = reader.ReadLine()) != null)
                {
                    ProcessHostIncomingLine(conn, line);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.Log($"[LAN] Client ayrildi (VID={conn.Vid}): {ex.Message}");
        }
        finally
        {
            lock (_clientsLock)
            {
                _hostClients.Remove(conn.Vid);
            }
            try { conn.Socket?.Close(); } catch { }

            BroadcastFromHost($"LEAVE|{conn.Vid}", conn.Vid);
            _mainThreadQueue.Enqueue(() =>
            {
                _remotePeers.Remove(conn.Vid);
                if (GameNetworkManager.Instance != null)
                {
                    GameNetworkManager.Instance.DestroyEntity(conn.Vid);
                }
                StatusMessage = $"HOST ACIK ({HostIpDisplay}:{Port}) | Oyuncu: {ConnectedPlayerCount}";
            });
        }
    }

    private void ProcessHostIncomingLine(PeerConnection conn, string line)
    {
        string[] parts = line.Split('|');
        if (parts.Length == 0) return;

        switch (parts[0])
        {
            case "HELLO":
                if (parts.Length >= 6)
                {
                    ushort.TryParse(parts[1], out ushort race);
                    float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float x);
                    float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float z);
                    float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float ang);
                    string pname = Sanitize(parts[5]);

                    conn.State.RaceNum = race;
                    conn.State.X = x;
                    conn.State.Z = z;
                    conn.State.Angle = ang;
                    conn.State.Name = pname;

                    string joinMsg = string.Format(
                        CultureInfo.InvariantCulture,
                        "JOIN|{0}|{1}|{2:F2}|{3:F2}|{4:F1}|{5}",
                        conn.Vid, race, x, z, ang, pname);

                    BroadcastFromHost(joinMsg, conn.Vid);

                    _mainThreadQueue.Enqueue(() =>
                    {
                        _remotePeers[conn.Vid] = conn.State;
                        if (GameNetworkManager.Instance != null)
                        {
                            GameNetworkManager.Instance.SpawnLocalWorldEntity(conn.Vid, race, x, z, ang, pname);
                        }
                        StatusMessage = $"HOST ACIK ({HostIpDisplay}:{Port}) | Oyuncu: {ConnectedPlayerCount}";
                    });
                }
                break;

            case "MOVE":
                if (parts.Length >= 5)
                {
                    float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float x);
                    float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float z);
                    float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float ang);

                    conn.State.X = x;
                    conn.State.Z = z;
                    conn.State.Angle = ang;

                    string relay = string.Format(
                        CultureInfo.InvariantCulture,
                        "MOVE|{0}|{1:F2}|{2:F2}|{3:F1}",
                        conn.Vid, x, z, ang);
                    BroadcastFromHost(relay, conn.Vid);

                    _mainThreadQueue.Enqueue(() =>
                    {
                        if (GameNetworkManager.Instance != null)
                        {
                            GameNetworkManager.Instance.UpdateLocalWorldEntity(conn.Vid, x, z, ang);
                        }
                    });
                }
                break;

            case "ATK":
                BroadcastFromHost($"ATK|{conn.Vid}|0", conn.Vid);
                _mainThreadQueue.Enqueue(() =>
                {
                    if (GameNetworkManager.Instance != null)
                    {
                        GameNetworkManager.Instance.TriggerLocalWorldEntityAttack(conn.Vid);
                    }
                });
                break;
        }
    }

    private void ClientConnectAndRead(string hostIp, int port)
    {
        try
        {
            _clientSocket = new TcpClient();
            _clientSocket.NoDelay = true;
            var result = _clientSocket.BeginConnect(hostIp, port, null, null);
            bool connected = result.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(5));
            if (!connected)
            {
                throw new Exception("Zaman asimi (Host bulunamadi)");
            }
            _clientSocket.EndConnect(result);

            _clientWriter = new StreamWriter(_clientSocket.GetStream(), Encoding.UTF8) { AutoFlush = true };

            string hello = string.Format(
                CultureInfo.InvariantCulture,
                "HELLO|{0}|{1:F2}|{2:F2}|{3:F1}|{4}",
                _localRace, _localPos.x, _localPos.z, _localAngle, _localName);
            SafeWrite(_clientWriter, hello);

            _mainThreadQueue.Enqueue(() =>
            {
                StatusMessage = $"ONLINE ({hostIp}:{port})";
            });

            using (var reader = new StreamReader(_clientSocket.GetStream(), Encoding.UTF8))
            {
                string line;
                while (_running && (line = reader.ReadLine()) != null)
                {
                    ProcessClientIncomingLine(line);
                }
            }
        }
        catch (Exception ex)
        {
            _mainThreadQueue.Enqueue(() =>
            {
                StatusMessage = $"Baglanti kesildi (Offline): {ex.Message}";
            });
            Debug.LogWarning($"[LAN] Client baglanti hatasi: {ex.Message}");
        }
    }

    private void ProcessClientIncomingLine(string line)
    {
        string[] parts = line.Split('|');
        if (parts.Length == 0) return;

        switch (parts[0])
        {
            case "WELCOME":
                if (parts.Length >= 2 && uint.TryParse(parts[1], out uint assignedVid))
                {
                    LocalVid = assignedVid;
                    _mainThreadQueue.Enqueue(() =>
                    {
                        if (GameNetworkManager.Instance != null)
                        {
                            GameNetworkManager.Instance.mainCharacterVID = assignedVid;
                        }
                    });
                }
                break;

            case "JOIN":
                if (parts.Length >= 7)
                {
                    uint.TryParse(parts[1], out uint vid);
                    ushort.TryParse(parts[2], out ushort race);
                    float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float x);
                    float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float z);
                    float.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out float ang);
                    string pname = parts[6];

                    _mainThreadQueue.Enqueue(() =>
                    {
                        if (vid == LocalVid) return;
                        _remotePeers[vid] = new PeerState { Vid = vid, RaceNum = race, X = x, Z = z, Angle = ang, Name = pname };
                        if (GameNetworkManager.Instance != null)
                        {
                            GameNetworkManager.Instance.SpawnLocalWorldEntity(vid, race, x, z, ang, pname);
                        }
                        StatusMessage = $"ONLINE ({HostIpDisplay}:{Port}) | Oyuncu: {ConnectedPlayerCount}";
                    });
                }
                break;

            case "MOVE":
                if (parts.Length >= 5)
                {
                    uint.TryParse(parts[1], out uint vid);
                    float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float x);
                    float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float z);
                    float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float ang);

                    _mainThreadQueue.Enqueue(() =>
                    {
                        if (vid == LocalVid) return;
                        if (GameNetworkManager.Instance != null)
                        {
                            GameNetworkManager.Instance.UpdateLocalWorldEntity(vid, x, z, ang);
                        }
                    });
                }
                break;

            case "ATK":
                if (parts.Length >= 2 && uint.TryParse(parts[1], out uint atkVid))
                {
                    _mainThreadQueue.Enqueue(() =>
                    {
                        if (atkVid == LocalVid) return;
                        if (GameNetworkManager.Instance != null)
                        {
                            GameNetworkManager.Instance.TriggerLocalWorldEntityAttack(atkVid);
                        }
                    });
                }
                break;

            case "LEAVE":
                if (parts.Length >= 2 && uint.TryParse(parts[1], out uint leaveVid))
                {
                    _mainThreadQueue.Enqueue(() =>
                    {
                        _remotePeers.Remove(leaveVid);
                        if (GameNetworkManager.Instance != null)
                        {
                            GameNetworkManager.Instance.DestroyEntity(leaveVid);
                        }
                        StatusMessage = $"ONLINE ({HostIpDisplay}:{Port}) | Oyuncu: {ConnectedPlayerCount}";
                    });
                }
                break;
        }
    }

    private void BroadcastFromHost(string line, uint excludeVid)
    {
        lock (_clientsLock)
        {
            foreach (var kv in _hostClients)
            {
                if (kv.Key == excludeVid) continue;
                SafeWrite(kv.Value.Writer, line);
            }
        }
    }

    private void SendToHost(string line)
    {
        if (_clientWriter != null)
        {
            SafeWrite(_clientWriter, line);
        }
    }

    private void SafeWrite(StreamWriter writer, string line)
    {
        if (writer == null) return;
        try
        {
            lock (writer)
            {
                writer.WriteLine(line);
            }
        }
        catch { }
    }

    private static string Sanitize(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "Oyuncu";
        return input.Replace("|", "").Replace("\r", "").Replace("\n", "").Trim();
    }

    public static string GetLocalIPv4Summary()
    {
        List<string> ips = new List<string>();
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                foreach (UnicastIPAddressInformation ip in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ip.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip.Address))
                    {
                        string s = ip.Address.ToString();
                        if (!ips.Contains(s)) ips.Add(s);
                    }
                }
            }
        }
        catch { }

        if (ips.Count == 0) return "127.0.0.1";
        return string.Join(" / ", ips);
    }
}
