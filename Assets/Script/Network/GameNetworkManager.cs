using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using Metin2Unity;

public class GameNetworkManager : MonoBehaviour
{
    public static GameNetworkManager Instance { get; private set; }

    // UI Events
    public event Action<TSimplePlayer[]> OnLoginSuccessEvent;
    public event Action<string> OnLoginFailureEvent;
    public event Action<byte, TSimplePlayer> OnCharacterCreateSuccessEvent;
    public event Action<byte> OnCharacterCreateFailureEvent;

    [Header("Server Connection")]
    public string serverIP = "77.83.37.43";
    public int authPort = 11002;
    public int gamePort = 13000;
    public int lanPort = 7777;

    public enum LocalModeType { None, HostOffline, LanClient }
    [Header("Local / LAN World Mode")]
    public LocalModeType localMode = LocalModeType.None;
    public bool IsLocalOrLanMode => localMode != LocalModeType.None;
    public bool IsGM => localMode == LocalModeType.HostOffline;
    public int ActiveLocalSlot { get; private set; } = 0;
    private string _pendingLanHostIP = "";
    private volatile string _pendingConnectionError = null;

    [Header("Credentials")]
    public string username = "deneme";
    public string password = "testpassword";

    private NetworkClient _networkClient;
    private NetworkPhase _currentPhase = NetworkPhase.Phase_Close;
    private uint _loginKey = 0;
    private bool _isAuthServerConnection = true;

    [Header("Main Character State")]
    public uint mainCharacterVID = 0;
    public ushort mainCharacterRaceNum = 0;
    public Vector3 initialPlayerPosition = Vector3.zero;
    public bool hasInitialPosition = false;
    public int movingSpeedPoint = 100;
    public uint globalTime = 0; // Calendar UNIX time in seconds
    public float globalEntityScale = 0.6f; // Global scale multiplier for all players/NPCs

    [Header("Network Spawning")]
    public GameObject wildDogPrefab;

    [Header("Local Player Prefabs")]
    public GameObject warriorLocalPrefab;
    public GameObject ninjaLocalPrefab;
    public GameObject suraLocalPrefab;
    public GameObject shamanLocalPrefab;

    [Header("Remote Player Prefabs")]
    public GameObject warriorRemotePrefab;
    public GameObject ninjaRemotePrefab;
    public GameObject suraRemotePrefab;
    public GameObject shamanRemotePrefab;

    private Dictionary<uint, GameObject> _activeEntities = new Dictionary<uint, GameObject>();

    public struct MapBounds
    {
        public string Name;
        public int MapIndex;
        public int BaseX;
        public int BaseY;
        public int SizeX;
        public int SizeY;
    }

    private static readonly MapBounds[] AllMaps = new MapBounds[]
    {
        new MapBounds { Name = "Shinsoo 1", MapIndex = 1, BaseX = 409600, BaseY = 896000, SizeX = 6, SizeY = 6 },
        new MapBounds { Name = "Shinsoo 2", MapIndex = 3, BaseX = 307200, BaseY = 819200, SizeX = 6, SizeY = 6 },
        new MapBounds { Name = "Chunjo 1", MapIndex = 21, BaseX = 0, BaseY = 102400, SizeX = 6, SizeY = 6 },
        new MapBounds { Name = "Chunjo 2", MapIndex = 23, BaseX = 102400, BaseY = 204800, SizeX = 6, SizeY = 6 },
        new MapBounds { Name = "Jinno 1", MapIndex = 41, BaseX = 921600, BaseY = 204800, SizeX = 4, SizeY = 5 },
        new MapBounds { Name = "Jinno 2", MapIndex = 43, BaseX = 819200, BaseY = 204800, SizeX = 6, SizeY = 6 },
        new MapBounds { Name = "Sohan", MapIndex = 61, BaseX = 358400, BaseY = 153600, SizeX = 6, SizeY = 6 },
        new MapBounds { Name = "Doyyumhwan", MapIndex = 62, BaseX = 588800, BaseY = 614400, SizeX = 6, SizeY = 6 },
        new MapBounds { Name = "Desert", MapIndex = 63, BaseX = 204800, BaseY = 486400, SizeX = 6, SizeY = 6 },
        new MapBounds { Name = "Temple", MapIndex = 65, BaseX = 537600, BaseY = 51200, SizeX = 6, SizeY = 6 },
        new MapBounds { Name = "Spider 1", MapIndex = 104, BaseX = 51200, BaseY = 486400, SizeX = 6, SizeY = 6 }
    };

    private int _currentBaseX = 921600; // default to Jinno 1
    private int _currentBaseY = 204800;

    public void UpdateCurrentMapBase(int gx, int gy)
    {
        foreach (var map in AllMaps)
        {
            int widthCm = map.SizeX * 256 * 100;
            int heightCm = map.SizeY * 256 * 100;
            if (gx >= map.BaseX && gx < map.BaseX + widthCm &&
                gy >= map.BaseY && gy < map.BaseY + heightCm)
            {
                _currentBaseX = map.BaseX;
                _currentBaseY = map.BaseY;
                Debug.Log($"[Network] Detected map: {map.Name} (Base: {_currentBaseX}, {_currentBaseY})");
                return;
            }
        }
        
        // Fallback: closest map
        int closestBaseX = 921600;
        int closestBaseY = 204800;
        long minDistanceSq = long.MaxValue;
        foreach (var map in AllMaps)
        {
            long dx = gx - map.BaseX;
            long dy = gy - map.BaseY;
            long distSq = dx * dx + dy * dy;
            if (distSq < minDistanceSq)
            {
                minDistanceSq = distSq;
                closestBaseX = map.BaseX;
                closestBaseY = map.BaseY;
            }
        }
        _currentBaseX = closestBaseX;
        _currentBaseY = closestBaseY;
        Debug.LogWarning($"[Network] Map not found for global position ({gx}, {gy}). Fallback to closest BasePosition: ({_currentBaseX}, {_currentBaseY})");
    }

    [Header("Animator Controllers")]
    public RuntimeAnimatorController playerAnimatorController; // Default / Warrior Male & Female
    public RuntimeAnimatorController ninjaAnimatorController;
    public RuntimeAnimatorController suraAnimatorController;
    public RuntimeAnimatorController shamanAnimatorController;

    // Time Sync
    private uint _lastServerTime = 0;
    private float _lastServerTimeReceivedLocalTime = 0f;
    private volatile bool _shouldClearEntitiesOnMainThread = false;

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
            return;
        }

        _networkClient = new NetworkClient();

        // Setup socket events
        _networkClient.OnConnected += HandleOnConnected;
        _networkClient.OnDisconnected += HandleOnDisconnected;
        _networkClient.OnConnectionFailed += HandleOnConnectionFailed;

        // Enforce Landscape orientation on mobile at runtime
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.LandscapeLeft;

        // Setup scene loaded event
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (_networkClient != null)
        {
            _networkClient.Disconnect();
        }
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (scene.name == "SampleScene")
        {
            PositionLocalPlayer();
            MobileControlsHUD.EnsureInScene();
            if (IsLocalOrLanMode)
            {
                StartLanSessionAfterSceneLoad();
            }
        }
    }

    public void StartLocalHostLobby()
    {
        localMode = LocalModeType.HostOffline;
        _pendingLanHostIP = "";
        TSimplePlayer[] localSlots = LocalSaveManager.GetLobbySlots();
        OnLoginSuccessEvent?.Invoke(localSlots);
    }

    public void StartLanClientLobby(string hostIp, int port)
    {
        localMode = LocalModeType.LanClient;
        _pendingLanHostIP = hostIp.Trim();
        lanPort = port > 0 ? port : 7777;
        TSimplePlayer[] localSlots = LocalSaveManager.GetLobbySlots();
        OnLoginSuccessEvent?.Invoke(localSlots);
    }

    private void StartLanSessionAfterSceneLoad()
    {
        var ch = LocalSaveManager.GetCharacter(ActiveLocalSlot);
        string pName = ch != null ? ch.charName : "Oyuncu";
        PlayerMovement pm = FindFirstObjectByType<PlayerMovement>();
        Vector3 startPos = pm != null ? pm.transform.position : initialPlayerPosition;

        if (LanWorldHostClient.Instance == null)
        {
            GameObject lanObj = new GameObject("LanWorldHostClient");
            lanObj.AddComponent<LanWorldHostClient>();
        }

        if (localMode == LocalModeType.HostOffline)
        {
            mainCharacterVID = 1001;
            LanWorldHostClient.Instance.StartHost(lanPort, pName, mainCharacterRaceNum, startPos);
        }
        else if (localMode == LocalModeType.LanClient)
        {
            LanWorldHostClient.Instance.StartClient(_pendingLanHostIP, lanPort, pName, mainCharacterRaceNum, startPos);
        }

        LanWorldHostClient.Instance.SyncAllExistingPeersToScene();
    }

    // Call this from a UI Login Button
    public void ConnectAndLogin()
    {
        Debug.Log($"[Network] Connecting to Auth Server at {serverIP}:{authPort}...");
        _currentPhase = NetworkPhase.Phase_Close;
        _isAuthServerConnection = true;
        _networkClient.Connect(serverIP, authPort);
    }

    private void ConnectToGameServer()
    {
        Debug.Log($"[Network] Connecting to Game Server (Channel 1) at {serverIP}:{gamePort}...");
        _currentPhase = NetworkPhase.Phase_Close;
        _isAuthServerConnection = false;
        _networkClient.Connect(serverIP, gamePort);
    }

    private void Update()
    {
        if (_shouldClearEntitiesOnMainThread)
        {
            _shouldClearEntitiesOnMainThread = false;
            ClearAllEntities();
        }

        if (!string.IsNullOrEmpty(_pendingConnectionError))
        {
            string err = _pendingConnectionError;
            _pendingConnectionError = null;
            OnLoginFailureEvent?.Invoke(err);
        }

        if (_networkClient == null || !_networkClient.IsConnected) return;

        // Poll packets queued by the socket thread and process them on Unity main thread
        while (_networkClient.PollPacket(out var packet))
        {
            ProcessIncomingPacket(packet.Header, packet.Payload);
        }
    }

    private void ProcessIncomingPacket(byte header, byte[] payload)
    {
        using (MemoryStream ms = new MemoryStream(payload))
        using (BinaryReader reader = new BinaryReader(ms))
        {
            PacketHeaders headerType = (PacketHeaders)header;
            Debug.Log($"[Network] Received Packet Header: {headerType} ({header}) - Payload Size: {payload.Length} bytes");

            switch (headerType)
            {
                case PacketHeaders.HEADER_GC_HANDSHAKE:
                    HandleHandshakePacket(reader);
                    break;

                case PacketHeaders.HEADER_GC_PHASE:
                    HandlePhasePacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_LOGIN_SUCCESS:
                case PacketHeaders.HEADER_GC_LOGIN_SUCCESS_NEWSLOT:
                    HandleLoginSuccessPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_LOGIN_FAILURE:
                    HandleLoginFailurePacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_EMPIRE:
                    HandleEmpirePacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_SYNC_POSITION:
                    HandleSyncPositionPacket(header, reader, payload.Length + 1);
                    break;

                case PacketHeaders.HEADER_GC_AUTH_SUCCESS:
                    HandleAuthSuccessPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_CHARACTER_POINT_CHANGE:
                    HandlePointChangePacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_CHANGE_SPEED:
                    HandleChangeSpeedPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_CHARACTER_CREATE_SUCCESS:
                    HandleCharacterCreateSuccessPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_CHARACTER_CREATE_FAILURE:
                    HandleCharacterCreateFailurePacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_CHAT:
                    HandleChatPacket(header, reader, payload.Length + 1);
                    break;

                case PacketHeaders.HEADER_GC_TIME:
                    HandleTimePacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_CHANNEL:
                    HandleChannelPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_CHARACTER_ADD:
                    HandleCharacterAddPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_CHARACTER_DEL:
                    HandleCharacterDeletePacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_CHARACTER_UPDATE:
                    HandleCharacterUpdatePacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_CHAR_ADDITIONAL_INFO:
                    HandleCharacterAdditionalInfoPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_AFFECT_ADD:
                    HandleAffectAddPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_AFFECT_REMOVE:
                    HandleAffectRemovePacket(header, reader);
                    break;

                // --- Inventory / Item Packets ---
                case PacketHeaders.HEADER_GC_ITEM_SET:
                    HandleItemSetPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_ITEM_USE:
                    HandleItemUsePacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_ITEM_UPDATE:
                    HandleItemUpdatePacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_CHARACTER_POINTS:
                    HandleCharacterPointsPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_SKILL_LEVEL:
                    HandleSkillLevelPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_QUEST_INFO:
                    HandleQuestInfoPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_MAIN_CHARACTER:
                    HandleMainCharacterPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_MAIN_CHARACTER3_BGM:
                    HandleMainCharacter3BGMPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_MAIN_CHARACTER4_BGM_VOL:
                    HandleMainCharacter4BGMVolPacket(header, reader);
                    break;

                // --- Game Phase Packets ---
                case PacketHeaders.HEADER_GC_MOVE:
                    HandleMovePacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_ATTACK:
                    HandleAttackPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_STUN:
                    HandleStunPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_DEAD:
                    HandleDeadPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_PING:
                    HandlePingPacket(header);
                    break;

                case PacketHeaders.HEADER_GC_WARP:
                    HandleWarpPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_TARGET:
                    HandleTargetPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_OWNERSHIP:
                    HandleOwnershipPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_MOTION:
                    HandleMotionPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_WALK_MODE:
                    HandleWalkModePacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_SKILL_GROUP:
                    HandleSkillGroupPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_SPECIAL_EFFECT:
                    HandleSpecialEffectPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_DAMAGE_INFO:
                    HandleDamageInfoPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_PVP:
                    HandlePVPPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_CREATE_FLY:
                    HandleCreateFlyPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_FLY_TARGETING:
                    HandleFlyTargetingPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_ITEM_DEL:
                    HandleItemDelPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_ITEM_GROUND_ADD:
                    HandleItemGroundAddPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_ITEM_GROUND_DEL:
                    HandleItemGroundDelPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_ITEM_OWNERSHIP:
                    HandleItemOwnershipPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_CHARACTER_POSITION:
                    HandleCharacterPositionPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_QUICKSLOT_ADD:
                    HandleQuickslotAddPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_QUICKSLOT_DEL:
                    HandleQuickslotDelPacket(header, reader);
                    break;

                case PacketHeaders.HEADER_GC_QUICKSLOT_SWAP:
                    HandleQuickslotSwapPacket(header, reader);
                    break;

                default:
                    Debug.LogWarning($"[Network] Unhandled packet header: {header}");
                    break;
            }
        }
    }

    private void HandleOnConnected()
    {
        Debug.Log("[Network] Socket connected! Waiting for server Handshake...");
    }

    private void HandleHandshakePacket(BinaryReader reader)
    {
        TPacketCGHandshake serverHandshake = TPacketCGHandshake.Read((byte)PacketHeaders.HEADER_GC_HANDSHAKE, reader);
        Debug.Log($"[Network] Handshake received from server: dwHandshake={serverHandshake.dwHandshake}, dwTime={serverHandshake.dwTime}, lDelta={serverHandshake.lDelta}");

        // Initialize time synchronization reference using the server handshake time
        _lastServerTime = serverHandshake.dwTime;
        _lastServerTimeReceivedLocalTime = Time.realtimeSinceStartup;

        // Send Handshake response back to the server containing the same dwHandshake value
        TPacketCGHandshake responseHandshake = new TPacketCGHandshake
        {
            bHeader = (byte)PacketHeaders.HEADER_CG_HANDSHAKE,
            dwHandshake = serverHandshake.dwHandshake,
            dwTime = serverHandshake.dwTime,
            lDelta = serverHandshake.lDelta
        };

        Debug.Log($"[Network] Sending Handshake response (dwHandshake={responseHandshake.dwHandshake})...");
        _networkClient.SendPacket(responseHandshake);

        // Send Client Version packet to identify client version signature
        TPacketCGClientVersion versionPacket = new TPacketCGClientVersion
        {
            header = (byte)PacketHeaders.HEADER_CG_CLIENT_VERSION,
            szName = "1215955205",
            dwVersion = 1215955205, // Standard Metin2 client version signature
            szDeviceUID = SystemInfo.deviceUniqueIdentifier ?? "Unity_Editor"
        };

        Debug.Log("[Network] Sending Client Version packet...");
        _networkClient.SendPacket(versionPacket);
    }

    private void HandlePhasePacket(byte header, BinaryReader reader)
    {
        TPacketGCPhase phasePacket = TPacketGCPhase.Read(header, reader);
        _currentPhase = (NetworkPhase)phasePacket.bPhase;
        
        Debug.Log($"[Network] Server phase transition: {_currentPhase} ({phasePacket.bPhase})");

        // Clear spawned entities when returning to selection/login or starting fresh loading
        // We do not clear them when transitioning to the Game or Dead phase (retaining entities)
        if (_currentPhase != NetworkPhase.Phase_Game && _currentPhase != NetworkPhase.Phase_Dead)
        {
            ClearAllEntities();
        }

        // If the server transitions to Login or Auth Phase, we can send credentials immediately
        if (_currentPhase == NetworkPhase.Phase_Login || _currentPhase == NetworkPhase.Phase_Auth)
        {
            SendLoginCredentials();
        }
        else if (_currentPhase == NetworkPhase.Phase_Loading)
        {
            SendEnterGame();
            
            // Switch to gameplay scene
            Debug.Log("[Network] Loading Gameplay Scene (SampleScene)...");
            UnityEngine.SceneManagement.SceneManager.LoadScene("SampleScene");
        }
        else if (_currentPhase == NetworkPhase.Phase_Game)
        {
            // Deactivate Lobby UI to reveal the gameplay world
            LobbyUIController lobbyUI = FindObjectOfType<LobbyUIController>();
            if (lobbyUI != null)
            {
                lobbyUI.gameObject.SetActive(false);
                Debug.Log("[Network] Hiding Lobby UI for Phase_Game.");
            }
        }
    }

    private void SendLoginCredentials()
    {
        if (_isAuthServerConnection)
        {
            Debug.Log($"[Network] Sending Login3 Packet for user: {username}...");

            TPacketCGLogin3 loginPacket = new TPacketCGLogin3
            {
                header = (byte)PacketHeaders.HEADER_CG_LOGIN3,
                login = username,
                passwd = password,
                adwClientKey = new uint[4] { 0, 0, 0, 0 }
            };

            _networkClient.SendPacket(loginPacket);
        }
        else
        {
            Debug.Log($"[Network] Sending LoginByKey (Login2) Packet for user: {username} (Key: {_loginKey})...");

            TPacketCGLogin2 login2Packet = new TPacketCGLogin2
            {
                header = (byte)PacketHeaders.HEADER_CG_LOGIN2,
                login = username,
                dwLoginKey = _loginKey,
                adwClientKey = new uint[4] { 0, 0, 0, 0 }
            };

            _networkClient.SendPacket(login2Packet);
        }
    }

    private void HandleLoginSuccessPacket(byte header, BinaryReader reader)
    {
        TPacketGCLoginSuccess success = TPacketGCLoginSuccess.Read(header, reader);
        Debug.Log("[Network] LOGIN SUCCESSFUL! Parsing character slots...");

        for (int i = 0; i < success.players.Length; i++)
        {
            TSimplePlayer player = success.players[i];
            if (player.dwID != 0) // Slot is not empty
            {
                Debug.Log($"[Character Slot {i}] Name: {player.szName}, Level: {player.byLevel}, Job (Class ID): {player.byJob}, Playtime: {player.dwPlayMinutes} mins, Coordinates: ({player.x}, {player.y})");
            }
            else
            {
                Debug.Log($"[Character Slot {i}] Empty");
            }
        }
        
        _currentPhase = NetworkPhase.Phase_Select;
        Debug.Log("[Network] Transitioned to Character Selection phase.");

        // Notify UI of success
        OnLoginSuccessEvent?.Invoke(success.players);
    }

    private void HandleLoginFailurePacket(byte header, BinaryReader reader)
    {
        TPacketGCLoginFailure failure = TPacketGCLoginFailure.Read(header, reader);
        Debug.LogError($"[Network] LOGIN FAILED! Reason: {failure.szReason} (Status: {failure.szStatus}, Blocked: {failure.bIsBlocked})");
        _networkClient.Disconnect();

        // Notify UI of failure
        OnLoginFailureEvent?.Invoke(failure.szReason);
    }

    private void HandleAuthSuccessPacket(byte header, BinaryReader reader)
    {
        TPacketGCAuthSuccess authSuccess = TPacketGCAuthSuccess.Read(header, reader);
        _loginKey = authSuccess.dwLoginKey;
        
        Debug.Log($"[Network] AUTHORIZATION SUCCESSFUL! LoginKey: {_loginKey}, Result: {authSuccess.bResult}");
        
        // Disconnect from Auth Server so we can connect to Game Server
        _networkClient.Disconnect();

        // Connect to Game Server after 1 second delay to allow socket cleanup
        Invoke("ConnectToGameServer", 1.0f);
    }

    private void HandleEmpirePacket(byte header, BinaryReader reader)
    {
        TPacketGCEmpire empirePacket = TPacketGCEmpire.Read(header, reader);
        Debug.Log($"[Network] Received Empire Packet: Empire ID = {empirePacket.bEmpire}");
    }

    private void HandlePointChangePacket(byte header, BinaryReader reader)
    {
        TPacketGCPointChange pointChange = TPacketGCPointChange.Read(header, reader);
        Debug.Log($"[Network] Point Change Packet: VID={pointChange.dwVID}, Type={pointChange.type}, Amount={pointChange.amount}, Value={pointChange.value}");
        if (pointChange.dwVID == mainCharacterVID && pointChange.type == 19) // 19 = POINT_MOV_SPEED
        {
            movingSpeedPoint = pointChange.value;
            Debug.Log($"[Network] Local player moving speed updated to: {movingSpeedPoint}");
        }
    }

    private void HandleChangeSpeedPacket(byte header, BinaryReader reader)
    {
        TPacketGCChangeSpeed speedChange = TPacketGCChangeSpeed.Read(header, reader);
        Debug.Log($"[Network] Speed Change Packet: VID={speedChange.vid}, Moving Speed={speedChange.moving_speed}");
        if (speedChange.vid == mainCharacterVID)
        {
            movingSpeedPoint = speedChange.moving_speed;
            Debug.Log($"[Network] Local player moving speed updated to: {movingSpeedPoint}");
        }
    }

    private void HandleCharacterCreateSuccessPacket(byte header, BinaryReader reader)
    {
        TPacketGCPlayerCreateSuccess success = TPacketGCPlayerCreateSuccess.Read(header, reader);
        Debug.Log($"[Network] CHARACTER CREATION SUCCESSFUL! Slot={success.bAccountCharacterIndex}, Name={success.player.szName}, Job={success.player.byJob}, Level={success.player.byLevel}");

        // Notify UI of success
        OnCharacterCreateSuccessEvent?.Invoke(success.bAccountCharacterIndex, success.player);
    }

    private void HandleCharacterCreateFailurePacket(byte header, BinaryReader reader)
    {
        TPacketGCCreateFailure failure = TPacketGCCreateFailure.Read(header, reader);
        Debug.LogError($"[Network] CHARACTER CREATION FAILED! Error Type={failure.bType}");

        // Notify UI of failure
        OnCharacterCreateFailureEvent?.Invoke(failure.bType);
    }

    // Public method to create a character
    public void SendCharacterCreate(byte slotIndex, string charName, ushort job, byte shape = 0, byte vit = 5, byte intel = 5, byte str = 5, byte dex = 5)
    {
        if (IsLocalOrLanMode)
        {
            var created = LocalSaveManager.CreateCharacter(slotIndex, charName, (byte)job);
            TSimplePlayer sp = new TSimplePlayer
            {
                dwID = created.charId,
                szName = created.charName,
                byJob = created.job,
                byLevel = created.level,
                byST = vit,
                byHT = 5,
                byDX = dex,
                byIQ = intel
            };
            OnCharacterCreateSuccessEvent?.Invoke(slotIndex, sp);
            return;
        }

        Debug.Log($"[Network] Sending Character Create Packet: Slot={slotIndex}, Name={charName}, Job={job}");
        TPacketCGPlayerCreate createPacket = new TPacketCGPlayerCreate
        {
            header = (byte)PacketHeaders.HEADER_CG_CHARACTER_CREATE,
            index = slotIndex,
            name = charName,
            job = job,
            shape = shape,
            Con = vit,
            Int = intel,
            Str = str,
            Dex = dex
        };

        _networkClient.SendPacket(createPacket);
    }

    // Public method to select a character slot
    public void SendCharacterSelect(byte slotIndex)
    {
        if (IsLocalOrLanMode)
        {
            ActiveLocalSlot = slotIndex;
            var ch = LocalSaveManager.GetCharacter(slotIndex);
            if (ch == null)
            {
                ch = LocalSaveManager.CreateCharacter(slotIndex, $"Oyuncu{slotIndex + 1}", 0);
            }

            mainCharacterVID = ch.charId;
            mainCharacterRaceNum = ch.job;
            movingSpeedPoint = ch.moveSpeedPoint > 0 ? ch.moveSpeedPoint : 100;
            hasInitialPosition = ch.hasSavedPos;
            initialPlayerPosition = new Vector3(ch.posX, ch.posY, ch.posZ);

            UnityEngine.SceneManagement.SceneManager.LoadScene("SampleScene");
            return;
        }

        Debug.Log($"[Network] Sending Character Select Packet: Slot={slotIndex}");
        TPacketCGPlayerSelect selectPacket = new TPacketCGPlayerSelect
        {
            header = (byte)PacketHeaders.HEADER_CG_CHARACTER_SELECT,
            index = slotIndex
        };

        _networkClient.SendPacket(selectPacket);
    }

    // Public method to send enter game packet
    public void SendEnterGame()
    {
        // Send Client Version packet to identify client version signature while the character is active
        TPacketCGClientVersion versionPacket = new TPacketCGClientVersion
        {
            header = (byte)PacketHeaders.HEADER_CG_CLIENT_VERSION,
            szName = "1215955205",
            dwVersion = 1215955205, // Standard Metin2 client version signature
            szDeviceUID = SystemInfo.deviceUniqueIdentifier ?? "Unity_Editor"
        };

        Debug.Log("[Network] Sending Client Version packet before EnterGame...");
        _networkClient.SendPacket(versionPacket);

        Debug.Log("[Network] Sending Enter Game Packet...");
        TPacketCGEnterGame enterPacket = new TPacketCGEnterGame
        {
            header = (byte)PacketHeaders.HEADER_CG_ENTERGAME
        };

        _networkClient.SendPacket(enterPacket);
    }

    private void HandleChatPacket(byte header, BinaryReader reader, int totalSize)
    {
        TPacketGCChat chat = TPacketGCChat.Read(header, reader, totalSize);
        Debug.Log($"[Network] Chat Packet received: ID={chat.id}, Type={chat.type}, Empire={chat.bEmpire}, Message: {chat.szText}");
    }

    private void HandleTimePacket(byte header, BinaryReader reader)
    {
        TPacketGCTime timePacket = TPacketGCTime.Read(header, reader);
        globalTime = timePacket.time;
        Debug.Log($"[Network] Time Packet received: Time={timePacket.time} (UNIX Calendar Time)");
    }

    public uint GetServerTime()
    {
        if (_lastServerTime == 0)
        {
            return (uint)(Time.realtimeSinceStartup * 1000f);
        }
        float elapsed = Time.realtimeSinceStartup - _lastServerTimeReceivedLocalTime;
        return _lastServerTime + (uint)(elapsed * 1000f);
    }

    private void HandleChannelPacket(byte header, BinaryReader reader)
    {
        TPacketGCChannel channelPacket = TPacketGCChannel.Read(header, reader);
        Debug.Log($"[Network] Channel Packet received: Channel={channelPacket.channel}");
    }

    private void HandleCharacterAddPacket(byte header, BinaryReader reader)
    {
        TPacketGCCharacterAdd charAdd = TPacketGCCharacterAdd.Read(header, reader);
        Debug.Log($"[Network] Character Add Packet received: VID={charAdd.dwVID}, RaceNum={charAdd.wRaceNum}, Angle={charAdd.angle}, Pos=({charAdd.x}, {charAdd.y}, {charAdd.z})");
        SpawnEntity(charAdd.dwVID, charAdd.wRaceNum, charAdd.x, charAdd.y, charAdd.angle);
    }

    private void HandleCharacterDeletePacket(byte header, BinaryReader reader)
    {
        TPacketGCCharacterDelete charDel = TPacketGCCharacterDelete.Read(header, reader);
        Debug.Log($"[Network] Character Delete Packet received: VID={charDel.id}");
        DestroyEntity(charDel.id);
    }

    private void HandleCharacterUpdatePacket(byte header, BinaryReader reader)
    {
        TPacketGCCharacterUpdate charUpdate = TPacketGCCharacterUpdate.Read(header, reader);
        Debug.Log($"[Network] Character Update Packet received: VID={charUpdate.dwVID}, Level={charUpdate.dwLevel}, GuildID={charUpdate.dwGuildID}");
    }

    private void HandleCharacterAdditionalInfoPacket(byte header, BinaryReader reader)
    {
        TPacketGCCharacterAdditionalInfo additionalInfo = TPacketGCCharacterAdditionalInfo.Read(header, reader);
        Debug.Log($"[Network] Character Additional Info received: VID={additionalInfo.dwVID}, Name={additionalInfo.name}, Level={additionalInfo.dwLevel}, GuildID={additionalInfo.dwGuildID}");
    }

    private void HandleAffectAddPacket(byte header, BinaryReader reader)
    {
        TPacketGCAffectAdd affectAdd = TPacketGCAffectAdd.Read(header, reader);
        Debug.Log($"[Network] Affect Add Packet received: Type={affectAdd.elem.dwType}, ApplyOn={affectAdd.elem.bApplyOn}, Value={affectAdd.elem.lApplyValue}, Duration={affectAdd.elem.lDuration}");
    }

    private void HandleAffectRemovePacket(byte header, BinaryReader reader)
    {
        TPacketGCAffectRemove affectRemove = TPacketGCAffectRemove.Read(header, reader);
        Debug.Log($"[Network] Affect Remove Packet received: Type={affectRemove.dwType}, ApplyOn={affectRemove.bApplyOn}");
    }

    private void HandleMovePacket(byte header, BinaryReader reader)
    {
        TPacketGCMove move = TPacketGCMove.Read(header, reader);
        Debug.Log($"[Network] Move Packet: VID={move.dwVID}, Func={move.bFunc}, Rot={move.bRot}, Pos=({move.lX}, {move.lY}), Time={move.dwTime}, Duration={move.dwDuration}");
        if (move.dwVID == mainCharacterVID)
        {
            SyncLocalPlayerPosition(move.lX, move.lY);
        }
        else
        {
            UpdateEntityPosition(move.dwVID, move.lX, move.lY, move.bRot * 5.0f);
        }
    }

    private void HandleAttackPacket(byte header, BinaryReader reader)
    {
        TPacketGCAttack attack = TPacketGCAttack.Read(header, reader);
        Debug.Log($"[Network] Attack Packet: VID={attack.dwVID}, Type={attack.bType}");
    }

    private void HandleStunPacket(byte header, BinaryReader reader)
    {
        TPacketGCStun stun = TPacketGCStun.Read(header, reader);
        Debug.Log($"[Network] Stun Packet: VID={stun.vid}");
    }

    private void HandleDeadPacket(byte header, BinaryReader reader)
    {
        TPacketGCDead dead = TPacketGCDead.Read(header, reader);
        Debug.Log($"[Network] Dead Packet: VID={dead.vid}");
    }

    private void HandlePingPacket(byte header)
    {
        Debug.Log("[Network] Ping Packet received");
        // Optionally send a pong response here
    }

    private void HandleWarpPacket(byte header, BinaryReader reader)
    {
        TPacketGCWarp warp = TPacketGCWarp.Read(header, reader);
        Debug.Log($"[Network] Warp Packet: Pos=({warp.lX}, {warp.lY}), Addr={warp.lAddr}, Port={warp.wPort}");
    }

    private void HandleTargetPacket(byte header, BinaryReader reader)
    {
        TPacketGCTarget target = TPacketGCTarget.Read(header, reader);
        Debug.Log($"[Network] Target Packet: VID={target.dwVID}, HP%={target.bHPPercent}");
    }

    private void HandleOwnershipPacket(byte header, BinaryReader reader)
    {
        TPacketGCOwnership ownership = TPacketGCOwnership.Read(header, reader);
        Debug.Log($"[Network] Ownership Packet: OwnerVID={ownership.dwOwnerVID}, VictimVID={ownership.dwVictimVID}");
    }

    private void HandleMotionPacket(byte header, BinaryReader reader)
    {
        TPacketGCMotion motion = TPacketGCMotion.Read(header, reader);
        Debug.Log($"[Network] Motion Packet: VID={motion.vid}, VictimVID={motion.victim_vid}, Motion={motion.motion}");
    }

    private void HandleWalkModePacket(byte header, BinaryReader reader)
    {
        TPacketGCWalkMode walkMode = TPacketGCWalkMode.Read(header, reader);
        Debug.Log($"[Network] Walk Mode Packet: VID={walkMode.vid}, Mode={walkMode.mode}");
    }

    private void HandleSkillGroupPacket(byte header, BinaryReader reader)
    {
        TPacketGCChangeSkillGroup skillGroup = TPacketGCChangeSkillGroup.Read(header, reader);
        Debug.Log($"[Network] Skill Group Packet: Group={skillGroup.skill_group}");
    }

    private void HandleSpecialEffectPacket(byte header, BinaryReader reader)
    {
        TPacketGCSpecialEffect effect = TPacketGCSpecialEffect.Read(header, reader);
        Debug.Log($"[Network] Special Effect Packet: Type={effect.type}, VID={effect.vid}");
    }

    private void HandleDamageInfoPacket(byte header, BinaryReader reader)
    {
        TPacketGCDamageInfo damageInfo = TPacketGCDamageInfo.Read(header, reader);
        Debug.Log($"[Network] Damage Info Packet: VID={damageInfo.dwVID}, Damage={damageInfo.damage}, Flag={damageInfo.flag}");
        SpawnDamageText(damageInfo.dwVID, damageInfo.damage, damageInfo.flag);
    }

    private void HandlePVPPacket(byte header, BinaryReader reader)
    {
        TPacketGCPVP pvp = TPacketGCPVP.Read(header, reader);
        Debug.Log($"[Network] PVP Packet: SrcVID={pvp.dwVIDSrc}, DstVID={pvp.dwVIDDst}, Mode={pvp.bMode}");
    }

    private void HandleCreateFlyPacket(byte header, BinaryReader reader)
    {
        TPacketGCCreateFly fly = TPacketGCCreateFly.Read(header, reader);
        Debug.Log($"[Network] Create Fly Packet: Type={fly.bType}, StartVID={fly.dwStartVID}, EndVID={fly.dwEndVID}");
    }

    private void HandleFlyTargetingPacket(byte header, BinaryReader reader)
    {
        TPacketGCFlyTargeting flyTargeting = TPacketGCFlyTargeting.Read(header, reader);
        Debug.Log($"[Network] Fly Targeting Packet: ShooterVID={flyTargeting.dwShooterVID}, TargetVID={flyTargeting.dwTargetVID}, Pos=({flyTargeting.x}, {flyTargeting.y})");
    }

    private void HandleItemDelPacket(byte header, BinaryReader reader)
    {
        TPacketGCItemDel itemDel = TPacketGCItemDel.Read(header, reader);
        Debug.Log($"[Network] Item Del Packet: Pos={itemDel.pos}");
    }

    private void HandleItemGroundAddPacket(byte header, BinaryReader reader)
    {
        TPacketGCItemGroundAdd itemAdd = TPacketGCItemGroundAdd.Read(header, reader);
        Debug.Log($"[Network] Item Ground Add Packet: VID={itemAdd.dwVID}, Vnum={itemAdd.dwVnum}, Pos=({itemAdd.x}, {itemAdd.y}, {itemAdd.z})");
    }

    private void HandleItemGroundDelPacket(byte header, BinaryReader reader)
    {
        TPacketGCItemGroundDel itemDel = TPacketGCItemGroundDel.Read(header, reader);
        Debug.Log($"[Network] Item Ground Del Packet: VID={itemDel.dwVID}");
    }

    private void HandleItemOwnershipPacket(byte header, BinaryReader reader)
    {
        TPacketGCItemOwnership itemOwnership = TPacketGCItemOwnership.Read(header, reader);
        Debug.Log($"[Network] Item Ownership Packet: VID={itemOwnership.dwVID}, Owner={itemOwnership.szName}");
    }

    private void HandleCharacterPositionPacket(byte header, BinaryReader reader)
    {
        TPacketGCCharacterPosition charPos = TPacketGCCharacterPosition.Read(header, reader);
        Debug.Log($"[Network] Character Position Packet: VID={charPos.vid}, Position={charPos.position}");
    }

    private void HandleQuickslotAddPacket(byte header, BinaryReader reader)
    {
        TPacketGCQuickslotAdd quickslot = TPacketGCQuickslotAdd.Read(header, reader);
        Debug.Log($"[Network] Quickslot Add Packet: Pos={quickslot.pos}, SlotType={quickslot.slotType}, SlotValue={quickslot.slotValue}");
    }

    private void HandleQuickslotDelPacket(byte header, BinaryReader reader)
    {
        TPacketGCQuickslotDel quickslot = TPacketGCQuickslotDel.Read(header, reader);
        Debug.Log($"[Network] Quickslot Del Packet: Pos={quickslot.pos}");
    }

    private void HandleQuickslotSwapPacket(byte header, BinaryReader reader)
    {
        TPacketGCQuickslotSwap quickslot = TPacketGCQuickslotSwap.Read(header, reader);
        Debug.Log($"[Network] Quickslot Swap Packet: Pos={quickslot.pos}, PosTo={quickslot.pos_to}");
    }

    // --- Character Stats & Main Character Handlers ---

    private void HandleCharacterPointsPacket(byte header, BinaryReader reader)
    {
        // TPacketGCPoints: INT points[POINT_MAX_NUM(255)] = 255 * 4 = 1020 bytes payload
        // Read all 255 int values
        int[] points = new int[255];
        for (int i = 0; i < 255; i++)
        {
            points[i] = reader.ReadInt32();
        }
        Debug.Log($"[Network] Character Points received: HP={points[4]}, MaxHP={points[5]}, SP={points[6]}, MaxSP={points[7]}, Level={points[0]}, Exp={points[1]}");
        if (points.Length > 19)
        {
            movingSpeedPoint = points[19]; // POINT_MOV_SPEED
            Debug.Log($"[Network] Local player initial moving speed: {movingSpeedPoint}");
        }
    }

    private void HandleSkillLevelPacket(byte header, BinaryReader reader)
    {
        // TPacketGCSkillLevel: TPlayerSkill skills[255], each 6 bytes = 1530 bytes total payload
        // TPlayerSkill = { BYTE bLevel; BYTE bMasterType; DWORD dwNextReadTime; } = 6 bytes
        byte[] skillData = reader.ReadBytes(255 * 6);
        Debug.Log($"[Network] Skill Level packet received: 255 skills ({skillData.Length} bytes)");
    }

    private void HandleMainCharacterPacket(byte header, BinaryReader reader)
    {
        // TPacketGCMainCharacter: header(1)+dwVID(4)+wRaceNum(2)+szName[25]+lx(4)+ly(4)+lz(4)+empire(1)+skill_group(1) = 46 bytes
        uint dwVID = reader.ReadUInt32();
        ushort wRaceNum = reader.ReadUInt16();
        string szName = reader.ReadFixedString(25);
        int lx = reader.ReadInt32();
        int ly = reader.ReadInt32();
        int lz = reader.ReadInt32();
        byte empire = reader.ReadByte();
        byte skill_group = reader.ReadByte();
        Debug.Log($"[Network] Main Character: VID={dwVID}, Race={wRaceNum}, Name={szName}, Pos=({lx},{ly},{lz}), Empire={empire}, SkillGroup={skill_group}");

        StoreMainCharacterInitialPosition(dwVID, wRaceNum, lx, ly, lz);
    }

    private void HandleMainCharacter3BGMPacket(byte header, BinaryReader reader)
    {
        // TPacketGCMainCharacter3_BGM: header(1)+dwVID(4)+wRaceNum(2)+szChrName[25]+szBGMName[25]+lx(4)+ly(4)+lz(4)+empire(1)+skill_group(1) = 71 bytes
        uint dwVID = reader.ReadUInt32();
        ushort wRaceNum = reader.ReadUInt16();
        string szChrName = reader.ReadFixedString(25);
        string szBGMName = reader.ReadFixedString(25);
        int lx = reader.ReadInt32();
        int ly = reader.ReadInt32();
        int lz = reader.ReadInt32();
        byte empire = reader.ReadByte();
        byte skill_group = reader.ReadByte();
        Debug.Log($"[Network] Main Character (BGM): VID={dwVID}, Race={wRaceNum}, Name={szChrName}, BGM={szBGMName}, Pos=({lx},{ly},{lz}), Empire={empire}");

        StoreMainCharacterInitialPosition(dwVID, wRaceNum, lx, ly, lz);
    }

    private void HandleMainCharacter4BGMVolPacket(byte header, BinaryReader reader)
    {
        // TPacketGCMainCharacter4_BGM_VOL: like BGM3 + fBGMVol(4) = 75 bytes
        uint dwVID = reader.ReadUInt32();
        ushort wRaceNum = reader.ReadUInt16();
        string szChrName = reader.ReadFixedString(25);
        string szBGMName = reader.ReadFixedString(25);
        float fBGMVol = reader.ReadSingle();
        int lx = reader.ReadInt32();
        int ly = reader.ReadInt32();
        int lz = reader.ReadInt32();
        byte empire = reader.ReadByte();
        byte skill_group = reader.ReadByte();
        Debug.Log($"[Network] Main Character (BGM+Vol): VID={dwVID}, Race={wRaceNum}, Name={szChrName}, BGM={szBGMName} Vol={fBGMVol}, Pos=({lx},{ly},{lz}), Empire={empire}");

        StoreMainCharacterInitialPosition(dwVID, wRaceNum, lx, ly, lz);
    }

    private void StoreMainCharacterInitialPosition(uint dwVID, ushort wRaceNum, int lx, int ly, int lz)
    {
        UpdateCurrentMapBase(lx, ly);
        mainCharacterVID = dwVID;
        mainCharacterRaceNum = wRaceNum;

        // Scale and map: base coords dynamically resolved
        // Note: Metin2 Y axis increases downward, which maps to Unity's negative Z axis.
        float localX = (lx - _currentBaseX) / 100.0f;
        float localZ = -(ly - _currentBaseY) / 100.0f;
        float localY = lz / 100.0f;

        initialPlayerPosition = new Vector3(localX, localY, localZ);
        hasInitialPosition = true;

        Debug.Log($"[Network] Stored Initial Position: {initialPlayerPosition} (Server Coords: {lx}, {ly}, {lz})");

        // Position player if the scene is loaded
        PositionLocalPlayer();
    }

    private GameObject GetLocalPlayerPrefab(ushort raceNum)
    {
        byte job = (byte)(raceNum % 4);
        switch (job)
        {
            case 0: return warriorLocalPrefab;
            case 1: return ninjaLocalPrefab != null ? ninjaLocalPrefab : warriorLocalPrefab;
            case 2: return suraLocalPrefab != null ? suraLocalPrefab : warriorLocalPrefab;
            case 3: return shamanLocalPrefab != null ? shamanLocalPrefab : warriorLocalPrefab;
            default: return warriorLocalPrefab;
        }
    }

    public RuntimeAnimatorController GetAnimatorControllerForRace(ushort raceNum)
    {
        byte job = (byte)(raceNum % 4);
        switch (job)
        {
            case 0: // Warrior
                return playerAnimatorController;
            case 1: // Ninja
                return ninjaAnimatorController != null ? ninjaAnimatorController : playerAnimatorController;
            case 2: // Sura
                return suraAnimatorController != null ? suraAnimatorController : playerAnimatorController;
            case 3: // Shaman
                return shamanAnimatorController != null ? shamanAnimatorController : playerAnimatorController;
            default:
                return playerAnimatorController;
        }
    }

    public void PositionLocalPlayer()
    {
        if (!hasInitialPosition && !IsLocalOrLanMode) return;

        PlayerMovement sceneDefaultPlayer = FindObjectOfType<PlayerMovement>();
        if (!hasInitialPosition && IsLocalOrLanMode)
        {
            initialPlayerPosition = sceneDefaultPlayer != null ? sceneDefaultPlayer.transform.position : Vector3.zero;
        }

        // Sample height from the correct terrain chunk in the grid and add 1.5m safety margin above
        float y = GetTerrainHeightAt(initialPlayerPosition) + 1.5f;
        Vector3 spawnPos = new Vector3(initialPlayerPosition.x, y, initialPlayerPosition.z);

        GameObject prefabToSpawn = GetLocalPlayerPrefab(mainCharacterRaceNum);
        PlayerMovement existingPlayer = FindObjectOfType<PlayerMovement>();

        if (prefabToSpawn != null)
        {
            // Try to capture the animator controller from the existing scene player before destroying it
            if (playerAnimatorController == null && existingPlayer != null)
            {
                Animator existingAnim = existingPlayer.GetComponentInChildren<Animator>();
                if (existingAnim != null && existingAnim.runtimeAnimatorController != null)
                {
                    playerAnimatorController = existingAnim.runtimeAnimatorController;
                    Debug.Log("[Network] Automatically captured RuntimeAnimatorController from the existing player in scene.");
                }
            }

            // If there's an existing player GameObject, destroy it
            if (existingPlayer != null)
            {
                // Safety: If the main camera is a child of the player being destroyed, unparent it first to prevent its destruction
                Camera mainCam = Camera.main;
                if (mainCam != null && mainCam.transform.IsChildOf(existingPlayer.transform))
                {
                    mainCam.transform.SetParent(null);
                    DontDestroyOnLoad(mainCam.gameObject); // Keep it alive
                    Debug.Log("[Network] Unparented and preserved Main Camera from the player being destroyed.");
                }

                Destroy(existingPlayer.gameObject);
            }

            // Spawn the correct player prefab
            GameObject newPlayerObj = Instantiate(prefabToSpawn, spawnPos, Quaternion.identity);
            newPlayerObj.transform.localScale = Vector3.Scale(newPlayerObj.transform.localScale, Vector3.one * globalEntityScale);

            // Auto-heal 1: Ensure PlayerMovement component exists
            PlayerMovement pm = newPlayerObj.GetComponent<PlayerMovement>();
            if (pm == null)
            {
                pm = newPlayerObj.AddComponent<PlayerMovement>();
                Debug.Log("[Network] Auto-healed: Added missing PlayerMovement component to local player.");
            }

            // Auto-heal 2: Ensure Animator exists and is assigned the correct class controller
            Animator anim = newPlayerObj.GetComponentInChildren<Animator>();
            if (anim == null)
            {
                anim = newPlayerObj.AddComponent<Animator>();
                Debug.Log("[Network] Auto-healed: Added missing Animator component to local player.");
            }

            RuntimeAnimatorController classController = GetAnimatorControllerForRace(mainCharacterRaceNum);
            if (anim != null && anim.runtimeAnimatorController == null && classController != null)
            {
                anim.runtimeAnimatorController = classController;
                Debug.Log($"[Network] Auto-healed: Assigned {classController.name} to local player's Animator.");
            }

            // Re-bind the camera
            CameraController camController = FindObjectOfType<CameraController>();
            if (camController != null)
            {
                camController.SetTarget(newPlayerObj.transform);
            }

            Debug.Log($"[Network] Instantiated local player class={mainCharacterRaceNum} (job={mainCharacterRaceNum % 4}) at starting coordinates: {spawnPos} and bound camera.");
        }
        else
        {
            // Fallback: teleport the existing player in the scene
            if (existingPlayer != null)
            {
                existingPlayer.transform.position = spawnPos;
                Debug.Log($"[Network] Teleported existing local player to starting coordinates: {spawnPos} (Fallback)");
            }
            else
            {
                Debug.LogWarning("[Network] No local player prefab set, and no PlayerMovement found in scene.");
            }
        }
    }

    public float GetTerrainHeightAt(Vector3 position)
    {
        float height = position.y;

        // 1. Try native Unity Terrains
        if (Terrain.activeTerrains != null && Terrain.activeTerrains.Length > 0)
        {
            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                if (terrain == null || terrain.terrainData == null) continue;

                Vector3 terrainPos = terrain.transform.position;
                Vector3 terrainSize = terrain.terrainData.size;

                // Check if the position falls within the horizontal bounds of this terrain chunk
                if (position.x >= terrainPos.x && position.x <= terrainPos.x + terrainSize.x &&
                    position.z >= terrainPos.z && position.z <= terrainPos.z + terrainSize.z)
                {
                    return terrain.SampleHeight(position) + terrainPos.y;
                }
            }
        }

        // 2. Fallback: Raycast downward from sky to find any MeshColliders (imported FBX map meshes)
        Ray ray = new Ray(new Vector3(position.x, 1000f, position.z), Vector3.down);
        RaycastHit[] hits = Physics.RaycastAll(ray, 1500f);
        float highestHit = -9999f;
        bool foundTerrain = false;

        foreach (var hit in hits)
        {
            // Ignore triggers, players, local/remote entity objects to prevent floating on self
            if (hit.collider.isTrigger) continue;
            if (hit.collider.CompareTag("Player")) continue;
            if (hit.collider.gameObject.name.Contains("Player") || hit.collider.gameObject.name.Contains("NPC")) continue;

            if (hit.point.y > highestHit)
            {
                highestHit = hit.point.y;
                foundTerrain = true;
            }
        }

        if (foundTerrain)
        {
            height = highestHit;
        }

        return height;
    }

    public void SendMove(byte bFunc, byte bRot, float localX, float localZ)
    {
        if (_networkClient == null || !_networkClient.IsConnected) return;

        // Convert back to server global coordinates (negating localZ back to positive server Y)
        int serverX = (int)(localX * 100.0f) + _currentBaseX;
        int serverY = (int)(-localZ * 100.0f) + _currentBaseY;

        TPacketCGMove movePacket = new TPacketCGMove
        {
            bHeader = (byte)PacketHeaders.HEADER_CG_MOVE,
            bFunc = bFunc,
            bArg = 0,
            bRot = bRot,
            lX = serverX,
            lY = serverY,
            dwTime = GetServerTime()
        };

        _networkClient.SendPacket(movePacket);
    }

    // --- Inventory / Item Handlers ---

    private void HandleItemSetPacket(byte header, BinaryReader reader)
    {
        TPacketGCItemSet item = TPacketGCItemSet.Read(header, reader);
        if (item.vnum != 0)
        {
            Debug.Log($"[Network] Item Set: Window={item.Cell.window_type}, Slot={item.Cell.cell}, Vnum={item.vnum}, Count={item.count}");
        }
        // vnum == 0 means empty slot - no log needed
    }

    private void HandleItemUsePacket(byte header, BinaryReader reader)
    {
        TPacketGCItemUse item = TPacketGCItemUse.Read(header, reader);
        Debug.Log($"[Network] Item Use: Window={item.Cell.window_type}, Slot={item.Cell.cell}, Vnum={item.vnum}, CharVID={item.ch_vid}, VictimVID={item.victim_vid}");
    }

    private void HandleItemUpdatePacket(byte header, BinaryReader reader)
    {
        TPacketGCItemUpdate item = TPacketGCItemUpdate.Read(header, reader);
        Debug.Log($"[Network] Item Update: Window={item.Cell.window_type}, Slot={item.Cell.cell}, Count={item.count}");
    }

    private void HandleQuestInfoPacket(byte header, BinaryReader reader)
    {
        TPacketGCQuestInfo questInfo = TPacketGCQuestInfo.Read(header, reader);
        Debug.Log($"[Network] Quest Info received: Index={questInfo.wIndex}, Flag={questInfo.bFlag}, Title={questInfo.szTitle}, Icon={questInfo.szIconFileName}");
    }

    private void HandleSyncPositionPacket(byte header, BinaryReader reader, int totalSize)
    {
        ushort size = reader.ReadUInt16();
        int elementCount = (size - 3) / 12; // Each element is 12 bytes
        
        for (int i = 0; i < elementCount; i++)
        {
            TPacketGCSyncPositionElement elem = TPacketGCSyncPositionElement.Read(reader);
            if (elem.dwVID == mainCharacterVID)
            {
                SyncLocalPlayerPosition(elem.lX, elem.lY);
            }
            else
            {
                UpdateEntityPosition(elem.dwVID, elem.lX, elem.lY, -1.0f);
            }
        }
    }

    public void SyncLocalPlayerPosition(int lx, int ly)
    {
        float targetX = (lx - _currentBaseX) / 100.0f;
        float targetZ = -(ly - _currentBaseY) / 100.0f;

        PlayerMovement player = FindObjectOfType<PlayerMovement>();
        if (player != null)
        {
            Vector3 currentPos = player.transform.position;
            float targetHeight = GetTerrainHeightAt(new Vector3(targetX, currentPos.y, targetZ)) + 1.5f;
            Vector3 targetPos = new Vector3(targetX, targetHeight, targetZ);

            float distance = Vector3.Distance(currentPos, targetPos);
            if (distance > 1.0f)
            {
                player.transform.position = targetPos;
                Debug.Log($"[Network] Position desync detected ({distance:F2}m). Synced player to: {targetPos}");
            }
        }
    }

    private GameObject CreatePlaceholderEntity(ushort raceNum, Vector3 position, Quaternion rotation)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        obj.transform.position = position;
        obj.transform.rotation = rotation;
        obj.transform.localScale = new Vector3(1f, 1.5f, 1f);

        Collider col = obj.GetComponent<Collider>();
        if (col != null) col.isTrigger = true;

        Renderer r = obj.GetComponent<Renderer>();
        if (r != null)
        {
            // Modify color of default primitive material to avoid dependency on "Standard" shader which can be null in URP/modern pipelines
            r.material.color = (raceNum < 8) ? Color.blue : Color.red;
        }
        return obj;
    }

    private GameObject GetRemotePlayerPrefab(ushort raceNum)
    {
        byte job = (byte)(raceNum % 4);
        switch (job)
        {
            case 0: return warriorRemotePrefab;
            case 1: return ninjaRemotePrefab != null ? ninjaRemotePrefab : warriorRemotePrefab;
            case 2: return suraRemotePrefab != null ? suraRemotePrefab : warriorRemotePrefab;
            case 3: return shamanRemotePrefab != null ? shamanRemotePrefab : warriorRemotePrefab;
            default: return warriorRemotePrefab;
        }
    }

    public void SpawnEntity(uint vid, ushort raceNum, float x, float z, float angle)
    {
        if (vid == mainCharacterVID) return; // Do not spawn local player
        if (_activeEntities.ContainsKey(vid)) return;

        float localX = (x - _currentBaseX) / 100.0f;
        float localZ = -(z - _currentBaseY) / 100.0f;
        float localY = GetTerrainHeightAt(new Vector3(localX, 0, localZ));

        Vector3 spawnPos = new Vector3(localX, localY, localZ);
        Quaternion spawnRot = Quaternion.Euler(0, angle, 0);

        GameObject entityObj = null;
        if ((raceNum == 101 || raceNum == 171) && wildDogPrefab != null)
        {
            entityObj = Instantiate(wildDogPrefab, spawnPos, spawnRot);
        }
        else if (raceNum < 8)
        {
            GameObject remotePrefab = GetRemotePlayerPrefab(raceNum);
            if (remotePrefab != null)
            {
                entityObj = Instantiate(remotePrefab, spawnPos, spawnRot);

                // Auto-heal Animator Controller for remote players
                Animator anim = entityObj.GetComponentInChildren<Animator>();
                if (anim == null)
                {
                    anim = entityObj.AddComponent<Animator>();
                    Debug.Log("[Network] Auto-healed: Added missing Animator component to remote player.");
                }

                RuntimeAnimatorController classController = GetAnimatorControllerForRace(raceNum);
                if (anim != null && anim.runtimeAnimatorController == null && classController != null)
                {
                    anim.runtimeAnimatorController = classController;
                    Debug.Log($"[Network] Auto-healed: Assigned {classController.name} to remote player's Animator.");
                }

                // Disable input-based movement for remote players to avoid control conflict
                PlayerMovement pm = entityObj.GetComponent<PlayerMovement>();
                if (pm != null)
                {
                    pm.enabled = false;
                }
            }
            else
            {
                entityObj = CreatePlaceholderEntity(raceNum, spawnPos, spawnRot);
            }
        }
        else
        {
            entityObj = CreatePlaceholderEntity(raceNum, spawnPos, spawnRot);
        }

        if (entityObj != null)
        {
            entityObj.transform.localScale = Vector3.Scale(entityObj.transform.localScale, Vector3.one * globalEntityScale);
        }

        entityObj.name = $"Entity_{vid}_Race_{raceNum}";

        NetworkedEntity netEntity = entityObj.AddComponent<NetworkedEntity>();
        netEntity.vid = vid;
        netEntity.raceNum = raceNum;
        netEntity.SetTargetPosition(localX, localZ, angle);

        _activeEntities[vid] = entityObj;
        Debug.Log($"[Network] Spawned entity VID={vid}, RaceNum={raceNum} at {spawnPos}");
    }

    public void UpdateEntityPosition(uint vid, float x, float z, float angle)
    {
        if (vid == mainCharacterVID) return;

        if (_activeEntities.TryGetValue(vid, out GameObject obj))
        {
            // If the object was destroyed externally, clean up dictionary and return
            if (obj == null)
            {
                _activeEntities.Remove(vid);
                return;
            }

            float localX = (x - _currentBaseX) / 100.0f;
            float localZ = -(z - _currentBaseY) / 100.0f;
            NetworkedEntity netEntity = obj.GetComponent<NetworkedEntity>();
            if (netEntity != null)
            {
                netEntity.SetTargetPosition(localX, localZ, angle);
            }
        }
    }

    public void DestroyEntity(uint vid)
    {
        if (_activeEntities.TryGetValue(vid, out GameObject obj))
        {
            Destroy(obj);
            _activeEntities.Remove(vid);
            Debug.Log($"[Network] Destroyed entity VID={vid}");
        }
    }

    public void ClearAllEntities()
    {
        foreach (var obj in _activeEntities.Values)
        {
            if (obj != null) Destroy(obj);
        }
        _activeEntities.Clear();
        Debug.Log("[Network] Cleared all spawned entities.");
    }

    public void SendAttack(byte bType, uint targetVID)
    {
        if (_networkClient == null || !_networkClient.IsConnected) return;

        TPacketCGAttack attackPacket = new TPacketCGAttack
        {
            bHeader = (byte)PacketHeaders.HEADER_CG_ATTACK,
            bType = bType,
            dwVID = targetVID,
            bCRCMagicCubeProcPiece = 0,
            bCRCMagicCubeFilePiece = 0
        };

        _networkClient.SendPacket(attackPacket);
    }

    private void SpawnDamageText(uint vid, int damage, byte flag)
    {
        GameObject targetObj = null;
        if (vid == mainCharacterVID)
        {
            PlayerMovement player = FindObjectOfType<PlayerMovement>();
            if (player != null) targetObj = player.gameObject;
        }
        else
        {
            _activeEntities.TryGetValue(vid, out targetObj);
        }

        if (targetObj == null) return;

        GameObject damageTextObj = new GameObject($"Damage_{damage}");
        Vector3 spawnPos = targetObj.transform.position + Vector3.up * 2.0f;
        damageTextObj.transform.position = spawnPos;

        TextMesh textMesh = damageTextObj.AddComponent<TextMesh>();
        textMesh.text = damage.ToString();
        textMesh.fontSize = 24;
        textMesh.characterSize = 0.1f;
        textMesh.anchor = TextAnchor.MiddleCenter;
        textMesh.alignment = TextAlignment.Center;

        if ((flag & 1) != 0) // Critical
        {
            textMesh.color = Color.yellow;
            textMesh.fontSize = 32;
            textMesh.text += "!";
        }
        else if ((flag & 2) != 0) // Critical? Or poison
        {
            textMesh.color = Color.red;
        }
        else
        {
            textMesh.color = Color.white;
        }

        FloatingText floatScript = damageTextObj.AddComponent<FloatingText>();
        floatScript.targetColor = textMesh.color;
    }

    private void HandleOnDisconnected()
    {
        Debug.LogWarning("[Network] Socket disconnected from server.");
        _currentPhase = NetworkPhase.Phase_Close;
        _shouldClearEntitiesOnMainThread = true;
    }

    public void SpawnLocalWorldEntity(uint vid, ushort raceNum, float localX, float localZ, float angle, string playerName = "")
    {
        if (vid == mainCharacterVID) return;
        if (_activeEntities.ContainsKey(vid)) return;

        float localY = GetTerrainHeightAt(new Vector3(localX, 0f, localZ));
        Vector3 spawnPos = new Vector3(localX, localY, localZ);
        Quaternion spawnRot = Quaternion.Euler(0f, angle, 0f);

        GameObject entityObj = null;
        GameObject remotePrefab = GetRemotePlayerPrefab(raceNum);
        if (remotePrefab != null)
        {
            entityObj = Instantiate(remotePrefab, spawnPos, spawnRot);
            Animator anim = entityObj.GetComponentInChildren<Animator>();
            if (anim == null) anim = entityObj.AddComponent<Animator>();

            RuntimeAnimatorController classController = GetAnimatorControllerForRace(raceNum);
            if (anim != null && anim.runtimeAnimatorController == null && classController != null)
            {
                anim.runtimeAnimatorController = classController;
            }

            PlayerMovement pm = entityObj.GetComponent<PlayerMovement>();
            if (pm != null) pm.enabled = false;
        }
        else
        {
            entityObj = CreatePlaceholderEntity(raceNum, spawnPos, spawnRot);
        }

        if (entityObj != null)
        {
            entityObj.transform.localScale = Vector3.Scale(entityObj.transform.localScale, Vector3.one * globalEntityScale);
            entityObj.name = string.IsNullOrEmpty(playerName) ? $"LAN_Player_{vid}" : $"LAN_{playerName}_{vid}";

            NetworkedEntity netEntity = entityObj.GetComponent<NetworkedEntity>();
            if (netEntity == null) netEntity = entityObj.AddComponent<NetworkedEntity>();
            netEntity.vid = vid;
            netEntity.raceNum = raceNum;
            netEntity.SetTargetPosition(localX, localZ, angle);

            _activeEntities[vid] = entityObj;
            Debug.Log($"[LAN] Spawned remote player VID={vid}, Name={playerName}, Race={raceNum} at {spawnPos}");
        }
    }

    public void UpdateLocalWorldEntity(uint vid, float localX, float localZ, float angle)
    {
        if (vid == mainCharacterVID) return;
        if (_activeEntities.TryGetValue(vid, out GameObject obj))
        {
            if (obj == null)
            {
                _activeEntities.Remove(vid);
                return;
            }
            NetworkedEntity netEntity = obj.GetComponent<NetworkedEntity>();
            if (netEntity != null)
            {
                netEntity.SetTargetPosition(localX, localZ, angle);
            }
        }
    }

    public void TriggerLocalWorldEntityAttack(uint vid)
    {
        if (_activeEntities.TryGetValue(vid, out GameObject obj) && obj != null)
        {
            Animator anim = obj.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                anim.SetTrigger("Attack");
            }
        }
    }

    private void HandleOnConnectionFailed(Exception ex)
    {
        Debug.LogError($"[Network] Connection failed: {ex.Message}");
        _currentPhase = NetworkPhase.Phase_Close;
        _pendingConnectionError = ex != null ? ex.Message : "Sunucuya baglanilamadi";
    }
}
