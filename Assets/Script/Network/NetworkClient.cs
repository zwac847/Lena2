using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Threading;

namespace Metin2Unity
{
    public class NetworkClient
    {
        private TcpClient _tcpClient;
        private NetworkStream _stream;
        private Thread _readThread;
        private bool _isRunning;
        private bool _isConnecting;

        // ConcurrentQueue for thread-safe packet dispatching on Unity's main thread
        private readonly ConcurrentQueue<ReceivedPacket> _incomingPackets = new ConcurrentQueue<ReceivedPacket>();

        public struct ReceivedPacket
        {
            public byte Header;
            public byte[] Payload;
        }

        public event Action OnConnected;
        public event Action OnDisconnected;
        public event Action<Exception> OnConnectionFailed;

        public bool IsConnected => _tcpClient != null && _tcpClient.Connected;

        public void Connect(string host, int port)
        {
            if (IsConnected || _isConnecting)
            {
                return;
            }

            _isConnecting = true;

            try
            {
                _tcpClient = new TcpClient();
                _tcpClient.BeginConnect(host, port, AsyncConnectCallback, null);
            }
            catch (Exception ex)
            {
                _isConnecting = false;
                OnConnectionFailed?.Invoke(ex);
            }
        }

        private void AsyncConnectCallback(IAsyncResult ar)
        {
            try
            {
                _tcpClient.EndConnect(ar);
                _stream = _tcpClient.GetStream();
                _isRunning = true;
                _isConnecting = false;

                // Start background reader thread
                _readThread = new Thread(ReadLoop) { IsBackground = true };
                _readThread.Start();

                OnConnected?.Invoke();
            }
            catch (Exception ex)
            {
                _isConnecting = false;
                OnConnectionFailed?.Invoke(ex);
                Disconnect();
            }
        }

        private void ReadLoop()
        {
            byte[] headerBuffer = new byte[1];

            try
            {
                while (_isRunning && _tcpClient.Connected)
                {
                    // 1. Read the Packet Header Byte (1 byte)
                    int bytesRead = _stream.Read(headerBuffer, 0, 1);
                    if (bytesRead == 0) // Server closed connection gracefully
                    {
                        break;
                    }

                    byte header = headerBuffer[0];
                    int payloadSize = GetPacketPayloadSize(header);

                    if (header == 81) // HEADER_GC_QUEST_INFO (requires special dynamic size calculation due to server size bug)
                    {
                        // 1. Read base payload (5 bytes: size(2), index(2), flag(1))
                        byte[] basePayload = new byte[5];
                        int baseRead = 0;
                        while (baseRead < 5)
                        {
                            int read = _stream.Read(basePayload, baseRead, 5 - baseRead);
                            if (read == 0)
                            {
                                throw new Exception("Connection lost while reading quest info base payload");
                            }
                            baseRead += read;
                        }

                        // Extract flag (index 4)
                        byte flag = basePayload[4];
                        int additionalBytes = 0;
                        if ((flag & (1 << 0)) != 0) additionalBytes += 1;
                        if ((flag & (1 << 1)) != 0) additionalBytes += 31;
                        if ((flag & (1 << 2)) != 0) additionalBytes += 17;
                        if ((flag & (1 << 3)) != 0) additionalBytes += 4;
                        if ((flag & (1 << 4)) != 0) additionalBytes += 17;
                        if ((flag & (1 << 5)) != 0) additionalBytes += 4;
                        if ((flag & (1 << 6)) != 0) additionalBytes += 25;

                        // 2. Read additional bytes
                        byte[] fullPayload = new byte[5 + additionalBytes];
                        Array.Copy(basePayload, 0, fullPayload, 0, 5);

                        int addRead = 0;
                        while (addRead < additionalBytes)
                        {
                            int read = _stream.Read(fullPayload, 5 + addRead, additionalBytes - addRead);
                            if (read == 0)
                            {
                                throw new Exception("Connection lost while reading quest info additional payload");
                            }
                            addRead += read;
                        }

                        // Correct the size field in fullPayload (bytes 0 and 1) to match true total packet size
                        ushort trueSize = (ushort)(fullPayload.Length + 1);
                        fullPayload[0] = (byte)(trueSize & 0xFF);
                        fullPayload[1] = (byte)((trueSize >> 8) & 0xFF);

                        // Queue the packet
                        _incomingPackets.Enqueue(new ReceivedPacket
                        {
                            Header = header,
                            Payload = fullPayload
                        });

                        continue;
                    }

                    if (payloadSize < 0)
                    {
                        // Check if it is a variable-sized packet
                        if (IsVariableSizePacket(header, out int sizeFieldBytes))
                        {
                            // Read size field from stream
                            byte[] sizeBuffer = new byte[sizeFieldBytes];
                            int sizeRead = 0;
                            while (sizeRead < sizeFieldBytes)
                            {
                                int read = _stream.Read(sizeBuffer, sizeRead, sizeFieldBytes - sizeRead);
                                if (read == 0)
                                {
                                    throw new Exception("Connection lost while reading packet size field");
                                }
                                sizeRead += read;
                            }

                            // Parse size
                            int totalSize = 0;
                            if (sizeFieldBytes == 2)
                            {
                                totalSize = BitConverter.ToUInt16(sizeBuffer, 0);
                            }
                            else if (sizeFieldBytes == 4)
                            {
                                totalSize = (int)BitConverter.ToUInt32(sizeBuffer, 0);
                            }

                            // The payload size we need to read from stream is: totalSize - 1 (header) - sizeFieldBytes
                            int remainingPayloadSize = totalSize - 1 - sizeFieldBytes;
                            if (remainingPayloadSize < 0)
                            {
                                throw new Exception($"Invalid variable packet size: {totalSize} for header: {header}");
                            }

                            // Construct payload including the size field bytes
                            byte[] payload = new byte[totalSize - 1];
                            Array.Copy(sizeBuffer, 0, payload, 0, sizeFieldBytes);

                            int totalPayloadRead = sizeFieldBytes;
                            while (totalPayloadRead < totalSize - 1)
                            {
                                int read = _stream.Read(payload, totalPayloadRead, (totalSize - 1) - totalPayloadRead);
                                if (read == 0)
                                {
                                    throw new Exception("Connection lost while reading variable packet payload");
                                }
                                totalPayloadRead += read;
                            }

                            // Queue the packet for the Unity main thread
                            _incomingPackets.Enqueue(new ReceivedPacket
                            {
                                Header = header,
                                Payload = payload
                            });

                            continue;
                        }

                        // Variable size packet or unknown packet! 
                        throw new Exception($"Variable or unknown packet header received: {header}");
                    }

                    // 2. Read packet payload of 'payloadSize' bytes
                    byte[] payloadBuffer = new byte[payloadSize];
                    int totalRead = 0;
                    while (totalRead < payloadSize)
                    {
                        int read = _stream.Read(payloadBuffer, totalRead, payloadSize - totalRead);
                        if (read == 0)
                        {
                            throw new Exception("Connection lost while reading packet payload");
                        }
                        totalRead += read;
                    }

                    // 3. Queue the packet for the Unity main thread
                    _incomingPackets.Enqueue(new ReceivedPacket
                    {
                        Header = header,
                        Payload = payloadBuffer
                    });
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[Network] ReadLoop exception: {ex.Message}\n{ex.StackTrace}");
            }
            finally
            {
                Disconnect();
            }
        }

        private bool IsVariableSizePacket(byte header, out int sizeFieldBytes)
        {
            sizeFieldBytes = 0;
            switch ((PacketHeaders)header)
            {
                // 4-byte size packets
                case PacketHeaders.HEADER_GC_MARK_IDXLIST:
                case PacketHeaders.HEADER_GC_MARK_BLOCK:
                    sizeFieldBytes = 4;
                    return true;

                // 2-byte size packets
                case PacketHeaders.HEADER_GC_CHAT:
                case PacketHeaders.HEADER_GC_WHISPER:
                case PacketHeaders.HEADER_GC_SHOP:
                case PacketHeaders.HEADER_GC_SYNC_POSITION:
                case PacketHeaders.HEADER_GC_DUNGEON:
                case PacketHeaders.HEADER_GC_MESSENGER:
                case PacketHeaders.HEADER_GC_GUILD:
                case PacketHeaders.HEADER_GC_NPC_POSITION:
                case PacketHeaders.HEADER_GC_LAND_LIST:
                case PacketHeaders.HEADER_GC_SYMBOL_DATA:
                case PacketHeaders.HEADER_GC_HYBRIDCRYPT_KEYS:
                case PacketHeaders.HEADER_GC_HYBRIDCRYPT_SDB:
                    sizeFieldBytes = 2;
                    return true;

                default:
                    return false;
            }
        }

        // Returns payload size (excluding header byte) for key login/select/game phase packets
        private int GetPacketPayloadSize(byte header)
        {
            switch ((PacketHeaders)header)
            {
                case PacketHeaders.HEADER_GC_PHASE:
                    return 1; // TPacketGCPhase: bPhase (1 byte)
                case PacketHeaders.HEADER_GC_LOGIN_SUCCESS:
                case PacketHeaders.HEADER_GC_LOGIN_SUCCESS_NEWSLOT:
                    return 408; // TPacketGCLoginSuccess: players[320] + guildId[20] + guildName[60] + handle[4] + randomKey[4] = 408 bytes
                case PacketHeaders.HEADER_GC_LOGIN_FAILURE:
                    return 270; // TPacketGCLoginFailure: szStatus[9] + bIsBlocked[1] + szReason[256] + dwTime[4] = 270 bytes
                case PacketHeaders.HEADER_GC_EMPIRE:
                    return 1; // TPacketGCEmpire: bEmpire (1 byte)
                case PacketHeaders.HEADER_GC_AUTH_SUCCESS:
                    return 5; // TPacketGCAuthSuccess: dwLoginKey (4) + bResult (1) = 5 bytes
                case PacketHeaders.HEADER_GC_HANDSHAKE:
                    return 12; 
                case PacketHeaders.HEADER_GC_CHARACTER_CREATE_SUCCESS:
                    return 65; // bAccountCharacterIndex (1) + TSimplePlayer (64) = 65 bytes
                case PacketHeaders.HEADER_GC_CHARACTER_CREATE_FAILURE:
                    return 1; // bType (1 byte)
                case PacketHeaders.HEADER_GC_MAIN_CHARACTER:
                    return 45; // PacketGCMainCharacter size (struct size 46 in 32-bit)
                case PacketHeaders.HEADER_GC_MAIN_CHARACTER3_BGM:
                    return 70; // PacketGCMainCharacter3_BGM size (struct size 71 in 32-bit)
                case PacketHeaders.HEADER_GC_MAIN_CHARACTER4_BGM_VOL:
                    return 74; // PacketGCMainCharacter4_BGM_VOL size (struct size 75 in 32-bit)
                case PacketHeaders.HEADER_GC_CHARACTER_POINTS:
                    return 1020; // TPacketGCPoints: INT points[255] = 1020 bytes (struct size 1021)
                case PacketHeaders.HEADER_GC_CHARACTER_POINT_CHANGE:
                    return 16; // TPacketGCPointChange: struct size 17 (1 header byte read + 16 payload bytes)
                case PacketHeaders.HEADER_GC_CHANGE_SPEED:
                    return 6; // TPacketGCChangeSpeed: struct size 7 (1 header byte read + 6 payload bytes)
                case PacketHeaders.HEADER_GC_SKILL_LEVEL:
                    return 1530; // TPacketGCSkillLevel: TPlayerSkill skills[255] = 255 * 6 = 1530 bytes (struct size 1531)
                case PacketHeaders.HEADER_GC_TIME:
                    return 4; // TPacketGCTime: 1 header + 4 payload (time_t is 4 bytes under 32-bit)
                case PacketHeaders.HEADER_GC_CHANNEL:
                    return 1; // TPacketGCChannel: 1 header + 1 payload
                case PacketHeaders.HEADER_GC_CHARACTER_ADD:
                    return 34; // TPacketGCCharacterAdd: 1 header + 34 payload (struct size 35 in 32-bit)
                case PacketHeaders.HEADER_GC_CHARACTER_DEL:
                    return 4; // TPacketGCCharacterDelete: 1 header + 4 payload (struct size 5)
                case PacketHeaders.HEADER_GC_CHARACTER_UPDATE:
                    return 38; // TPacketGCCharacterUpdate: 1 header + 38 payload (struct size 39 in 32-bit)
                case PacketHeaders.HEADER_GC_CHAR_ADDITIONAL_INFO:
                    return 53; // TPacketGCCharacterAdditionalInfo: 1 header + 53 payload (struct size 54 in 32-bit)
                case PacketHeaders.HEADER_GC_AFFECT_ADD:
                    return 21; // TPacketGCAffectAdd: 1 header + 21 payload (struct size 22 in 32-bit)
                case PacketHeaders.HEADER_GC_AFFECT_REMOVE:
                    return 5; // TPacketGCAffectRemove: 1 header + 5 payload (struct size 6)

                // --- Inventory / Item Packets ---
                case PacketHeaders.HEADER_GC_ITEM_SET:
                    return 50; // TPacketGCItemSet: TItemPos(3)+vnum(4)+count(1)+flags(4)+anti_flags(4)+highlight(1)+long[3](12)+TPlayerItemAttribute[7](21) = 50
                case PacketHeaders.HEADER_GC_ITEM_USE:
                    return 15; // packet_item_use: TItemPos(3)+ch_vid(4)+victim_vid(4)+vnum(4) = 15
                case PacketHeaders.HEADER_GC_ITEM_UPDATE:
                    return 37; // TPacketGCItemUpdate: TItemPos(3)+count(1)+long[3](12)+TPlayerItemAttribute[7](21) = 37

                case PacketHeaders.HEADER_GC_MOVE:
                    return 23; // TPacketGCMove: bFunc(1)+bArg(1)+bRot(1)+dwVID(4)+lX(4)+lY(4)+dwTime(4)+dwDuration(4) = 23 bytes payload
                case PacketHeaders.HEADER_GC_ATTACK:
                    return 7; // TPacketGCAttack: bType(1)+dwVID(4)+bCRC1(1)+bCRC2(1) = 7 bytes payload
                case PacketHeaders.HEADER_GC_STUN:
                    return 4; // TPacketGCStun: vid(4) = 4 bytes payload
                case PacketHeaders.HEADER_GC_DEAD:
                    return 4; // TPacketGCDead: vid(4) = 4 bytes payload
                case PacketHeaders.HEADER_GC_PING:
                    return 0; // TPacketGCPing: header only, 0 bytes payload
                case PacketHeaders.HEADER_GC_WARP:
                    return 14; // TPacketGCWarp: lX(4)+lY(4)+lAddr(4)+wPort(2) = 14 bytes payload
                case PacketHeaders.HEADER_GC_TARGET:
                    return 5; // TPacketGCTarget: dwVID(4)+bHPPercent(1) = 5 bytes payload
                case PacketHeaders.HEADER_GC_OWNERSHIP:
                    return 8; // TPacketGCOwnership: dwOwnerVID(4)+dwVictimVID(4) = 8 bytes payload
                case PacketHeaders.HEADER_GC_MOTION:
                    return 10; // struct packet_motion: vid(4)+victim_vid(4)+motion(2) = 10 bytes payload
                case PacketHeaders.HEADER_GC_WALK_MODE:
                    return 5; // TPacketGCWalkMode: vid(4)+mode(1) = 5 bytes payload
                case PacketHeaders.HEADER_GC_SKILL_GROUP:
                    return 1; // TPacketGCChangeSkillGroup: skill_group(1) = 1 byte payload
                case PacketHeaders.HEADER_GC_SPECIAL_EFFECT:
                    return 5; // TPacketGCSpecialEffect: type(1)+vid(4) = 5 bytes payload
                case PacketHeaders.HEADER_GC_DAMAGE_INFO:
                    return 9; // TPacketGCDamageInfo: dwVID(4)+flag(1)+damage(4) = 9 bytes payload
                case PacketHeaders.HEADER_GC_PVP:
                    return 9; // TPacketGCPVP: dwVIDSrc(4)+dwVIDDst(4)+bMode(1) = 9 bytes payload
                case PacketHeaders.HEADER_GC_CREATE_FLY:
                    return 9; // TPacketGCCreateFly: bType(1)+dwStartVID(4)+dwEndVID(4) = 9 bytes payload
                case PacketHeaders.HEADER_GC_FLY_TARGETING:
                    return 16; // TPacketGCFlyTargeting: dwShooterVID(4)+dwTargetVID(4)+x(4)+y(4) = 16 bytes payload
                case PacketHeaders.HEADER_GC_ITEM_DEL:
                    return 1; // TPacketGCItemDel: pos(1) = 1 byte payload
                case PacketHeaders.HEADER_GC_ITEM_GROUND_ADD:
                    return 20; // TPacketGCItemGroundAdd: x(4)+y(4)+z(4)+dwVID(4)+dwVnum(4) = 20 bytes payload
                case PacketHeaders.HEADER_GC_ITEM_GROUND_DEL:
                    return 4; // TPacketGCItemGroundDel: dwVID(4) = 4 bytes payload
                case PacketHeaders.HEADER_GC_ITEM_OWNERSHIP:
                    return 29; // TPacketGCItemOwnership: dwVID(4)+szName[25](25) = 29 bytes payload (CHARACTER_NAME_MAX_LEN+1=25)
                case PacketHeaders.HEADER_GC_CHARACTER_POSITION:
                    return 5; // struct packet_position: vid(4)+position(1) = 5 bytes payload
                case PacketHeaders.HEADER_GC_QUICKSLOT_ADD:
                    return 6; // QuickslotAdd: pos(1)+slotType(1)+slotValue(4) = 6 bytes payload
                case PacketHeaders.HEADER_GC_QUICKSLOT_DEL:
                    return 1; // QuickslotDel: pos(1) = 1 byte payload
                case PacketHeaders.HEADER_GC_QUICKSLOT_SWAP:
                    return 2; // QuickslotSwap: pos(1)+pos_to(1) = 2 bytes payload

                default:
                    return -1; // Unknown or not implemented packet header / variable size packet
            }
        }

        public void SendPacket<T>(T packet) where T : struct, IPacket
        {
            if (!IsConnected) return;

            try
            {
                using (MemoryStream ms = new MemoryStream())
                using (BinaryWriter writer = new BinaryWriter(ms))
                {
                    packet.Write(writer);
                    writer.Flush();

                    byte[] data = ms.ToArray();
                    _stream.Write(data, 0, data.Length);
                }
            }
            catch (Exception)
            {
                Disconnect();
            }
        }

        // Retrieves queued packets to be processed on the Unity main thread (call this inside Update())
        public bool PollPacket(out ReceivedPacket packet)
        {
            return _incomingPackets.TryDequeue(out packet);
        }

        public void Disconnect()
        {
            _isRunning = false;
            
            if (_stream != null)
            {
                _stream.Close();
                _stream = null;
            }

            if (_tcpClient != null)
            {
                _tcpClient.Close();
                _tcpClient = null;
            }

            if (_readThread != null && _readThread.IsAlive)
            {
                _readThread.Join(500);
                _readThread = null;
            }

            // Clear the queue
            while (_incomingPackets.TryDequeue(out _)) { }

            OnDisconnected?.Invoke();
        }
    }
}
