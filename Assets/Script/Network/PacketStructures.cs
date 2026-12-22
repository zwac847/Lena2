using System;
using System.IO;
using System.Text;

namespace Metin2Unity
{
    public enum PacketHeaders : byte
    {
        // Client to Game
        HEADER_CG_LOGIN = 1,
        HEADER_CG_ATTACK = 2,
        HEADER_CG_CHARACTER_CREATE = 4,
        HEADER_CG_CHARACTER_SELECT = 6,
        HEADER_CG_MOVE = 7,
        HEADER_CG_ENTERGAME = 10,
        HEADER_CG_LOGIN2 = 109,
        HEADER_CG_LOGIN3 = 111,
        HEADER_CG_CLIENT_VERSION = 0xfd,
        HEADER_CG_HANDSHAKE = 0xff,

        // Game to Client
        HEADER_GC_CHARACTER_ADD = 1,
        HEADER_GC_CHARACTER_DEL = 2,
        HEADER_GC_MOVE = 3,              // TPacketGCMove
        HEADER_GC_CHAT = 4,
        HEADER_GC_SYNC_POSITION = 5,
        HEADER_GC_LOGIN_SUCCESS = 6,
        HEADER_GC_LOGIN_FAILURE = 7,
        HEADER_GC_CHARACTER_CREATE_SUCCESS = 8,
        HEADER_GC_CHARACTER_CREATE_FAILURE = 9,
        HEADER_GC_ATTACK = 12,           // TPacketGCAttack
        HEADER_GC_STUN = 13,             // TPacketGCStun
        HEADER_GC_DEAD = 14,             // TPacketGCDead
        HEADER_GC_CHARACTER_POINTS = 16,
        HEADER_GC_CHARACTER_POINT_CHANGE = 17,
        HEADER_GC_CHANGE_SPEED = 18,
        HEADER_GC_CHARACTER_UPDATE = 19,
        HEADER_GC_ITEM_DEL = 20,         // TPacketGCItemDel (simple form)
        HEADER_GC_ITEM_SET = 21,         // TPacketGCItemSet
        HEADER_GC_ITEM_USE = 22,         // struct packet_item_use
        HEADER_GC_CHARACTER_UPDATE_NEW = 24,
        HEADER_GC_ITEM_UPDATE = 25,      // TPacketGCItemUpdate
        HEADER_GC_ITEM_GROUND_ADD = 26,  // TPacketGCItemGroundAdd
        HEADER_GC_ITEM_GROUND_DEL = 27,  // TPacketGCItemGroundDel
        HEADER_GC_QUICKSLOT_ADD = 28,    // TPacketGCQuickslotAdd
        HEADER_GC_QUICKSLOT_DEL = 29,    // TPacketGCQuickslotDel
        HEADER_GC_QUICKSLOT_SWAP = 30,   // TPacketGCQuickslotSwap
        HEADER_GC_ITEM_OWNERSHIP = 31,   // TPacketGCItemOwnership
        HEADER_GC_LOGIN_SUCCESS_NEWSLOT = 32,
        HEADER_GC_WHISPER = 34,
        HEADER_GC_MOTION = 36,           // struct packet_motion
        HEADER_GC_SHOP = 38,
        HEADER_GC_DUEL_START = 40,
        HEADER_GC_PVP = 41,              // TPacketGCPVP
        HEADER_GC_CHARACTER_POSITION = 43, // struct packet_position
        HEADER_GC_PING = 44,             // TPacketGCPing
        HEADER_GC_OWNERSHIP = 62,        // TPacketGCOwnership
        HEADER_GC_TARGET = 63,           // TPacketGCTarget
        HEADER_GC_WARP = 65,             // TPacketGCWarp
        HEADER_GC_CREATE_FLY = 70,       // TPacketGCCreateFly
        HEADER_GC_FLY_TARGETING = 71,    // TPacketGCFlyTargeting
        HEADER_GC_MESSENGER = 74,
        HEADER_GC_GUILD = 75,
        HEADER_GC_SKILL_LEVEL = 76,
        HEADER_GC_QUEST_INFO = 81,       // TPacketGCQuestInfo (variable size)
        HEADER_GC_EMPIRE = 90,
        HEADER_GC_MARK_BLOCK = 100,
        HEADER_GC_MARK_IDXLIST = 102,
        HEADER_GC_TIME = 106,
        HEADER_GC_DUNGEON = 110,
        HEADER_GC_WALK_MODE = 111,       // TPacketGCWalkMode
        HEADER_GC_SKILL_GROUP = 112,     // TPacketGCChangeSkillGroup
        HEADER_GC_MAIN_CHARACTER = 113,
        HEADER_GC_SPECIAL_EFFECT = 114,  // TPacketGCSpecialEffect
        HEADER_GC_NPC_POSITION = 115,
        HEADER_GC_CHANNEL = 121,
        HEADER_GC_TARGET_UPDATE = 123,   // TPacketGCTargetUpdate
        HEADER_GC_TARGET_DELETE = 124,   // TPacketGCTargetDelete
        HEADER_GC_TARGET_CREATE = 125,   // TPacketGCTargetCreate
        HEADER_GC_AFFECT_ADD = 126,
        HEADER_GC_AFFECT_REMOVE = 127,
        HEADER_GC_LAND_LIST = 130,
        HEADER_GC_SYMBOL_DATA = 133,
        HEADER_GC_DAMAGE_INFO = 135,     // TPacketGCDamageInfo
        HEADER_GC_CHAR_ADDITIONAL_INFO = 136,
        HEADER_GC_MAIN_CHARACTER3_BGM = 137,
        HEADER_GC_MAIN_CHARACTER4_BGM_VOL = 138,
        HEADER_GC_AUTH_SUCCESS = 150,
        HEADER_GC_HYBRIDCRYPT_KEYS = 152,
        HEADER_GC_HYBRIDCRYPT_SDB = 153,
        HEADER_GC_PHASE = 0xfd,
        HEADER_GC_HANDSHAKE = 0xff
    }

    public enum NetworkPhase : byte
    {
        Phase_Close = 0,
        Phase_Handshake = 1,
        Phase_Login = 2,
        Phase_Select = 3,
        Phase_Loading = 4,
        Phase_Game = 5,
        Phase_Dead = 6,
        Phase_ClientConnecting = 7,
        Phase_DbClient = 8,
        Phase_P2P = 9,
        Phase_Auth = 10,
        Phase_Teen = 11
    }

    public interface IPacket
    {
        void Write(BinaryWriter writer);
    }

    public static class PacketIOExtensions
    {
        // Helper to write fixed size character strings (similar to char szName[24] in C++)
        public static void WriteFixedString(this BinaryWriter writer, string value, int length)
        {
            byte[] bytes = new byte[length];
            if (!string.IsNullOrEmpty(value))
            {
                byte[] sourceBytes = Encoding.ASCII.GetBytes(value);
                int copyLength = Math.Min(sourceBytes.Length, length - 1); // Save space for null terminator
                Array.Copy(sourceBytes, bytes, copyLength);
            }
            writer.Write(bytes);
        }

        // Helper to read fixed size character strings and remove null terminators
        public static string ReadFixedString(this BinaryReader reader, int length)
        {
            byte[] bytes = reader.ReadBytes(length);
            int nullIndex = Array.IndexOf(bytes, (byte)0);
            int count = nullIndex >= 0 ? nullIndex : length;
            return Encoding.ASCII.GetString(bytes, 0, count);
        }
    }

    // HEADER_CG_HANDSHAKE = 0xff (13 bytes)
    public struct TPacketCGHandshake : IPacket
    {
        public byte bHeader;      // 0xff
        public uint dwHandshake;
        public uint dwTime;
        public int lDelta;

        public void Write(BinaryWriter writer)
        {
            writer.Write(bHeader);
            writer.Write(dwHandshake);
            writer.Write(dwTime);
            writer.Write(lDelta);
        }

        public static TPacketCGHandshake Read(byte header, BinaryReader reader)
        {
            return new TPacketCGHandshake
            {
                bHeader = header,
                dwHandshake = reader.ReadUInt32(),
                dwTime = reader.ReadUInt32(),
                lDelta = reader.ReadInt32()
            };
        }
    }

    // HEADER_CG_LOGIN3 = 111
    public struct TPacketCGLogin3 : IPacket
    {
        public byte header;       // 111
        public string login;      // char login[31]
        public string passwd;     // char passwd[33]
        public uint[] adwClientKey; // DWORD adwClientKey[4]

        public void Write(BinaryWriter writer)
        {
            writer.Write(header);
            writer.WriteFixedString(login, 31);
            writer.WriteFixedString(passwd, 33);
            for (int i = 0; i < 4; i++)
            {
                writer.Write(adwClientKey != null && adwClientKey.Length > i ? adwClientKey[i] : 0);
            }
        }
    }

    // HEADER_CG_LOGIN2 = 109
    public struct TPacketCGLogin2 : IPacket
    {
        public byte header;       // 109
        public string login;      // char login[31]
        public uint dwLoginKey;
        public uint[] adwClientKey; // DWORD adwClientKey[4]

        public void Write(BinaryWriter writer)
        {
            writer.Write(header);
            writer.WriteFixedString(login, 31);
            writer.Write(dwLoginKey);
            for (int i = 0; i < 4; i++)
            {
                writer.Write(adwClientKey != null && adwClientKey.Length > i ? adwClientKey[i] : 0);
            }
        }
    }

    // HEADER_CG_CHARACTER_SELECT = 6
    public struct TPacketCGPlayerSelect : IPacket
    {
        public byte header;
        public byte index;

        public void Write(BinaryWriter writer)
        {
            writer.Write(header);
            writer.Write(index);
        }
    }

    // HEADER_CG_CLIENT_VERSION = 0xfd
    public struct TPacketCGClientVersion : IPacket
    {
        public byte header;              // 0xfd
        public string szName;            // char szName[32]
        public uint dwVersion;           // DWORD dwVersion
        public string szDeviceUID;       // char szDeviceUID[64]

        public void Write(BinaryWriter writer)
        {
            writer.Write(header);
            writer.WriteFixedString(szName, 32);
            writer.Write(dwVersion);
            writer.WriteFixedString(szDeviceUID, 64);
        }
    }

    // HEADER_GC_PHASE = 0xfd (2 bytes)
    public struct TPacketGCPhase
    {
        public byte bHeader;
        public byte bPhase;

        public static TPacketGCPhase Read(byte header, BinaryReader reader)
        {
            return new TPacketGCPhase
            {
                bHeader = header,
                bPhase = reader.ReadByte()
            };
        }
    }

    // TSimplePlayer = 64 bytes
    public struct TSimplePlayer
    {
        public uint dwID;
        public string szName;        // char[24]
        public byte byJob;
        public byte byLevel;
        public uint dwPlayMinutes;
        public byte byST;
        public byte byHT;
        public byte byDX;
        public byte byIQ;
        public ushort wMainPart;
        public byte bChangeName;
        public ushort wHairPart;
        public ushort wAccePart;
        public byte[] bDummy;       // byte[4]
        public int x;
        public int y;
        public int lAddr;
        public ushort wPort;
        public byte skillGroup;

        public static TSimplePlayer Read(BinaryReader reader)
        {
            TSimplePlayer player = new TSimplePlayer();
            player.dwID = reader.ReadUInt32();
            player.szName = reader.ReadFixedString(24);
            player.byJob = reader.ReadByte();
            player.byLevel = reader.ReadByte();
            player.dwPlayMinutes = reader.ReadUInt32();
            player.byST = reader.ReadByte();
            player.byHT = reader.ReadByte();
            player.byDX = reader.ReadByte();
            player.byIQ = reader.ReadByte();
            player.wMainPart = reader.ReadUInt16();
            player.bChangeName = reader.ReadByte();
            player.wHairPart = reader.ReadUInt16();
            player.wAccePart = reader.ReadUInt16();
            player.bDummy = reader.ReadBytes(4);
            player.x = reader.ReadInt32();
            player.y = reader.ReadInt32();
            player.lAddr = reader.ReadInt32();
            player.wPort = reader.ReadUInt16();
            player.skillGroup = reader.ReadByte();
            return player;
        }
    }

    // HEADER_GC_LOGIN_SUCCESS = 6 (409 bytes)
    public struct TPacketGCLoginSuccess
    {
        public byte bHeader;
        public TSimplePlayer[] players;     // size 5
        public uint[] guildId;              // size 5
        public string[] guildName;          // size 5, each char[12]
        public uint handle;
        public uint randomKey;

        public static TPacketGCLoginSuccess Read(byte header, BinaryReader reader)
        {
            TPacketGCLoginSuccess packet = new TPacketGCLoginSuccess();
            packet.bHeader = header;
            
            packet.players = new TSimplePlayer[5];
            for (int i = 0; i < 5; i++)
            {
                packet.players[i] = TSimplePlayer.Read(reader);
            }

            packet.guildId = new uint[5];
            for (int i = 0; i < 5; i++)
            {
                packet.guildId[i] = reader.ReadUInt32();
            }

            packet.guildName = new string[5];
            for (int i = 0; i < 5; i++)
            {
                packet.guildName[i] = reader.ReadFixedString(12);
            }

            packet.handle = reader.ReadUInt32();
            packet.randomKey = reader.ReadUInt32();

            return packet;
        }
    }

    // HEADER_GC_LOGIN_FAILURE = 7 (271 bytes)
    public struct TPacketGCLoginFailure
    {
        public byte header;
        public string szStatus; // char[9]
        public byte bIsBlocked;
        public string szReason; // char[256]
        public uint dwTime;

        public static TPacketGCLoginFailure Read(byte header, BinaryReader reader)
        {
            return new TPacketGCLoginFailure
            {
                header = header,
                szStatus = reader.ReadFixedString(9),
                bIsBlocked = reader.ReadByte(),
                szReason = reader.ReadFixedString(256),
                dwTime = reader.ReadUInt32()
            };
        }
    }

    // HEADER_GC_AUTH_SUCCESS = 150 (6 bytes total, 1 byte header + 5 bytes payload)
    public struct TPacketGCAuthSuccess
    {
        public byte bHeader;
        public uint dwLoginKey;
        public byte bResult;

        public static TPacketGCAuthSuccess Read(byte header, BinaryReader reader)
        {
            return new TPacketGCAuthSuccess
            {
                bHeader = header,
                dwLoginKey = reader.ReadUInt32(),
                bResult = reader.ReadByte()
            };
        }
    }

    // HEADER_GC_EMPIRE = 90 (2 bytes total, 1 byte header + 1 byte payload)
    public struct TPacketGCEmpire
    {
        public byte bHeader;
        public byte bEmpire;

        public static TPacketGCEmpire Read(byte header, BinaryReader reader)
        {
            return new TPacketGCEmpire
            {
                bHeader = header,
                bEmpire = reader.ReadByte()
            };
        }
    }

    // HEADER_CG_CHARACTER_CREATE = 4
    public struct TPacketCGPlayerCreate : IPacket
    {
        public byte header; // 4
        public byte index;
        public string name; // CHARACTER_NAME_MAX_LEN + 1 = 25
        public ushort job;
        public byte shape;
        public byte Con;
        public byte Int;
        public byte Str;
        public byte Dex;

        public void Write(BinaryWriter writer)
        {
            writer.Write(header);
            writer.Write(index);
            writer.WriteFixedString(name, 25);
            writer.Write(job);
            writer.Write(shape);
            writer.Write(Con);
            writer.Write(Int);
            writer.Write(Str);
            writer.Write(Dex);
        }
    }

    // HEADER_GC_CHARACTER_CREATE_SUCCESS = 8
    public struct TPacketGCPlayerCreateSuccess
    {
        public byte header; // 8
        public byte bAccountCharacterIndex;
        public TSimplePlayer player;

        public static TPacketGCPlayerCreateSuccess Read(byte header, BinaryReader reader)
        {
            return new TPacketGCPlayerCreateSuccess
            {
                header = header,
                bAccountCharacterIndex = reader.ReadByte(),
                player = TSimplePlayer.Read(reader)
            };
        }
    }

    // HEADER_GC_CHARACTER_CREATE_FAILURE = 9
    public struct TPacketGCCreateFailure
    {
        public byte header; // 9
        public byte bType;

        public static TPacketGCCreateFailure Read(byte header, BinaryReader reader)
        {
            return new TPacketGCCreateFailure
            {
                header = header,
                bType = reader.ReadByte()
            };
        }
    }

    // HEADER_CG_ENTERGAME = 10
    public struct TPacketCGEnterGame : IPacket
    {
        public byte header; // 10

        public void Write(BinaryWriter writer)
        {
            writer.Write(header);
        }
    }

    // HEADER_GC_CHARACTER_POINT_CHANGE = 17 (17 bytes total, 1 byte header read + 16 bytes payload)
    public struct TPacketGCPointChange
    {
        public byte bHeader;      // Header byte (17)
        public byte[] padding;    // 3 bytes padding (since header in C++ is int)
        public uint dwVID;
        public byte type;
        public int amount;        // 4 bytes in 32-bit
        public int value;         // 4 bytes in 32-bit

        public static TPacketGCPointChange Read(byte header, BinaryReader reader)
        {
            return new TPacketGCPointChange
            {
                bHeader = header,
                padding = reader.ReadBytes(3),
                dwVID = reader.ReadUInt32(),
                type = reader.ReadByte(),
                amount = reader.ReadInt32(),
                value = reader.ReadInt32()
            };
        }
    }

    // HEADER_GC_CHANGE_SPEED = 18 (7 bytes total, 1 byte header read + 6 bytes payload)
    public struct TPacketGCChangeSpeed
    {
        public byte header;       // 18
        public uint vid;          // DWORD
        public ushort moving_speed; // WORD

        public static TPacketGCChangeSpeed Read(byte header, BinaryReader reader)
        {
            return new TPacketGCChangeSpeed
            {
                header = header,
                vid = reader.ReadUInt32(),
                moving_speed = reader.ReadUInt16()
            };
        }
    }

    // HEADER_GC_CHAT = 4 (Variable size)
    public struct TPacketGCChat
    {
        public byte header; // 4
        public ushort size; // WORD
        public byte type;   // BYTE
        public uint id;     // DWORD (VID)
        public byte bEmpire; // BYTE
        public string szText; // Message string

        public static TPacketGCChat Read(byte header, BinaryReader reader, int totalSize)
        {
            TPacketGCChat packet = new TPacketGCChat();
            packet.header = header;
            packet.size = reader.ReadUInt16();
            packet.type = reader.ReadByte();
            packet.id = reader.ReadUInt32();
            packet.bEmpire = reader.ReadByte();

            // Total struct fields size without string is 1 (header) + 2 (size) + 1 (type) + 4 (id) + 1 (bEmpire) = 9 bytes
            int strLen = totalSize - 9;
            if (strLen > 0)
            {
                packet.szText = reader.ReadFixedString(strLen);
            }
            else
            {
                packet.szText = "";
            }
            return packet;
        }
    }

    // HEADER_GC_TIME = 106 (5 bytes)
    public struct TPacketGCTime
    {
        public byte header;
        public uint time; // time_t (4 bytes under 32-bit compilation)

        public static TPacketGCTime Read(byte header, BinaryReader reader)
        {
            return new TPacketGCTime
            {
                header = header,
                time = reader.ReadUInt32()
            };
        }
    }

    // HEADER_GC_CHANNEL = 121 (2 bytes)
    public struct TPacketGCChannel
    {
        public byte header;
        public byte channel;

        public static TPacketGCChannel Read(byte header, BinaryReader reader)
        {
            return new TPacketGCChannel
            {
                header = header,
                channel = reader.ReadByte()
            };
        }
    }

    // HEADER_GC_CHARACTER_ADD = 1 (35 bytes)
    public struct TPacketGCCharacterAdd
    {
        public byte header; // 1
        public uint dwVID;
        public float angle;
        public int x;
        public int y;
        public int z;
        public byte bType;
        public ushort wRaceNum;
        public byte bMovingSpeed;
        public byte bAttackSpeed;
        public byte bStateFlag;
        public uint[] dwAffectFlag; // size 2

        public static TPacketGCCharacterAdd Read(byte header, BinaryReader reader)
        {
            TPacketGCCharacterAdd packet = new TPacketGCCharacterAdd();
            packet.header = header;
            packet.dwVID = reader.ReadUInt32();
            packet.angle = reader.ReadSingle();
            packet.x = reader.ReadInt32();
            packet.y = reader.ReadInt32();
            packet.z = reader.ReadInt32();
            packet.bType = reader.ReadByte();
            packet.wRaceNum = reader.ReadUInt16();
            packet.bMovingSpeed = reader.ReadByte();
            packet.bAttackSpeed = reader.ReadByte();
            packet.bStateFlag = reader.ReadByte();
            packet.dwAffectFlag = new uint[2];
            packet.dwAffectFlag[0] = reader.ReadUInt32();
            packet.dwAffectFlag[1] = reader.ReadUInt32();
            return packet;
        }
    }

    // HEADER_GC_CHARACTER_DEL = 2 (5 bytes)
    public struct TPacketGCCharacterDelete
    {
        public byte header; // 2
        public uint id;

        public static TPacketGCCharacterDelete Read(byte header, BinaryReader reader)
        {
            return new TPacketGCCharacterDelete
            {
                header = header,
                id = reader.ReadUInt32()
            };
        }
    }

    // HEADER_GC_CHARACTER_UPDATE = 19 (39 bytes)
    public struct TPacketGCCharacterUpdate
    {
        public byte header; // 19
        public uint dwVID;
        public ushort[] awPart; // size 4
        public byte bMovingSpeed;
        public byte bAttackSpeed;
        public byte bStateFlag;
        public uint[] dwAffectFlag; // size 2
        public uint dwGuildID;
        public short sAlignment;
        public uint dwLevel;
        public uint dwMountVnum;

        public static TPacketGCCharacterUpdate Read(byte header, BinaryReader reader)
        {
            TPacketGCCharacterUpdate packet = new TPacketGCCharacterUpdate();
            packet.header = header;
            packet.dwVID = reader.ReadUInt32();
            packet.awPart = new ushort[4];
            for (int i = 0; i < 4; i++)
            {
                packet.awPart[i] = reader.ReadUInt16();
            }
            packet.bMovingSpeed = reader.ReadByte();
            packet.bAttackSpeed = reader.ReadByte();
            packet.bStateFlag = reader.ReadByte();
            packet.dwAffectFlag = new uint[2];
            packet.dwAffectFlag[0] = reader.ReadUInt32();
            packet.dwAffectFlag[1] = reader.ReadUInt32();
            packet.dwGuildID = reader.ReadUInt32();
            packet.sAlignment = reader.ReadInt16();
            packet.dwLevel = reader.ReadUInt32();
            packet.dwMountVnum = reader.ReadUInt32();
            return packet;
        }
    }

    // HEADER_GC_CHAR_ADDITIONAL_INFO = 136 (54 bytes)
    public struct TPacketGCCharacterAdditionalInfo
    {
        public byte header; // 136
        public uint dwVID;
        public string name; // 25 bytes
        public ushort[] awPart; // size 4
        public byte bEmpire;
        public uint dwGuildID;
        public uint dwLevel;
        public short sAlignment;
        public byte bPKMode;
        public uint dwMountVnum;

        public static TPacketGCCharacterAdditionalInfo Read(byte header, BinaryReader reader)
        {
            TPacketGCCharacterAdditionalInfo packet = new TPacketGCCharacterAdditionalInfo();
            packet.header = header;
            packet.dwVID = reader.ReadUInt32();
            packet.name = reader.ReadFixedString(25);
            packet.awPart = new ushort[4];
            for (int i = 0; i < 4; i++)
            {
                packet.awPart[i] = reader.ReadUInt16();
            }
            packet.bEmpire = reader.ReadByte();
            packet.dwGuildID = reader.ReadUInt32();
            packet.dwLevel = reader.ReadUInt32();
            packet.sAlignment = reader.ReadInt16();
            packet.bPKMode = reader.ReadByte();
            packet.dwMountVnum = reader.ReadUInt32();
            return packet;
        }
    }

    // TPacketAffectElement (21 bytes)
    public struct TPacketAffectElement
    {
        public uint dwType;
        public byte bApplyOn;
        public int lApplyValue;
        public uint dwFlag;
        public int lDuration;
        public int lSPCost;

        public static TPacketAffectElement Read(BinaryReader reader)
        {
            return new TPacketAffectElement
            {
                dwType = reader.ReadUInt32(),
                bApplyOn = reader.ReadByte(),
                lApplyValue = reader.ReadInt32(),
                dwFlag = reader.ReadUInt32(),
                lDuration = reader.ReadInt32(),
                lSPCost = reader.ReadInt32()
            };
        }
    }

    // HEADER_GC_AFFECT_ADD = 126 (22 bytes)
    public struct TPacketGCAffectAdd
    {
        public byte bHeader;
        public TPacketAffectElement elem;

        public static TPacketGCAffectAdd Read(byte header, BinaryReader reader)
        {
            return new TPacketGCAffectAdd
            {
                bHeader = header,
                elem = TPacketAffectElement.Read(reader)
            };
        }
    }

    // HEADER_GC_AFFECT_REMOVE = 127 (6 bytes)
    public struct TPacketGCAffectRemove
    {
        public byte bHeader;
        public uint dwType;
        public byte bApplyOn;

        public static TPacketGCAffectRemove Read(byte header, BinaryReader reader)
        {
            return new TPacketGCAffectRemove
            {
                bHeader = header,
                dwType = reader.ReadUInt32(),
                bApplyOn = reader.ReadByte()
            };
        }
    }

    // HEADER_GC_MOVE = 3 (24 bytes total, 23 bytes payload)
    // typedef struct packet_move { BYTE bHeader; BYTE bFunc; BYTE bArg; BYTE bRot; DWORD dwVID; long lX; long lY; DWORD dwTime; DWORD dwDuration; } TPacketGCMove;
    public struct TPacketGCMove
    {
        public byte bHeader;
        public byte bFunc;        // EMoveFuncType
        public byte bArg;
        public byte bRot;         // Rotation (0-255 = 0-360 degrees)
        public uint dwVID;
        public int lX;
        public int lY;
        public uint dwTime;
        public uint dwDuration;

        public static TPacketGCMove Read(byte header, BinaryReader reader)
        {
            return new TPacketGCMove
            {
                bHeader = header,
                bFunc = reader.ReadByte(),
                bArg = reader.ReadByte(),
                bRot = reader.ReadByte(),
                dwVID = reader.ReadUInt32(),
                lX = reader.ReadInt32(),
                lY = reader.ReadInt32(),
                dwTime = reader.ReadUInt32(),
                dwDuration = reader.ReadUInt32()
            };
        }
    }

    // HEADER_GC_ATTACK = 12 (8 bytes total, 7 bytes payload)
    // Server sends attack notification: header + bType + dwVID + bCRC1 + bCRC2
    public struct TPacketGCAttack
    {
        public byte bHeader;
        public byte bType;
        public uint dwVID;
        public byte bCRCMagicCubeProcPiece;
        public byte bCRCMagicCubeFilePiece;

        public static TPacketGCAttack Read(byte header, BinaryReader reader)
        {
            return new TPacketGCAttack
            {
                bHeader = header,
                bType = reader.ReadByte(),
                dwVID = reader.ReadUInt32(),
                bCRCMagicCubeProcPiece = reader.ReadByte(),
                bCRCMagicCubeFilePiece = reader.ReadByte()
            };
        }
    }

    // HEADER_GC_STUN = 13 (5 bytes total, 4 bytes payload)
    // typedef struct packet_stun { BYTE header; DWORD vid; } TPacketGCStun;
    public struct TPacketGCStun
    {
        public byte bHeader;
        public uint vid;

        public static TPacketGCStun Read(byte header, BinaryReader reader)
        {
            return new TPacketGCStun
            {
                bHeader = header,
                vid = reader.ReadUInt32()
            };
        }
    }

    // HEADER_GC_DEAD = 14 (5 bytes total, 4 bytes payload)
    // typedef struct packet_dead { BYTE header; DWORD vid; } TPacketGCDead;
    public struct TPacketGCDead
    {
        public byte bHeader;
        public uint vid;

        public static TPacketGCDead Read(byte header, BinaryReader reader)
        {
            return new TPacketGCDead
            {
                bHeader = header,
                vid = reader.ReadUInt32()
            };
        }
    }

    // HEADER_GC_PING = 44 (1 byte total, 0 bytes payload)
    // typedef struct packet_ping { BYTE header; } TPacketGCPing;
    public struct TPacketGCPing
    {
        public byte bHeader;

        public static TPacketGCPing Read(byte header)
        {
            return new TPacketGCPing { bHeader = header };
        }
    }

    // HEADER_GC_WARP = 65 (15 bytes total, 14 bytes payload)
    // typedef struct packet_warp { BYTE bHeader; long lX; long lY; long lAddr; WORD wPort; } TPacketGCWarp;
    public struct TPacketGCWarp
    {
        public byte bHeader;
        public int lX;
        public int lY;
        public int lAddr;
        public ushort wPort;

        public static TPacketGCWarp Read(byte header, BinaryReader reader)
        {
            return new TPacketGCWarp
            {
                bHeader = header,
                lX = reader.ReadInt32(),
                lY = reader.ReadInt32(),
                lAddr = reader.ReadInt32(),
                wPort = reader.ReadUInt16()
            };
        }
    }

    // HEADER_GC_TARGET = 63 (6 bytes total, 5 bytes payload)
    // typedef struct packet_target { BYTE header; DWORD dwVID; BYTE bHPPercent; } TPacketGCTarget;
    public struct TPacketGCTarget
    {
        public byte bHeader;
        public uint dwVID;
        public byte bHPPercent;

        public static TPacketGCTarget Read(byte header, BinaryReader reader)
        {
            return new TPacketGCTarget
            {
                bHeader = header,
                dwVID = reader.ReadUInt32(),
                bHPPercent = reader.ReadByte()
            };
        }
    }

    // HEADER_GC_OWNERSHIP = 62 (9 bytes total, 8 bytes payload)
    // typedef struct packet_ownership { BYTE bHeader; DWORD dwOwnerVID; DWORD dwVictimVID; } TPacketGCOwnership;
    public struct TPacketGCOwnership
    {
        public byte bHeader;
        public uint dwOwnerVID;
        public uint dwVictimVID;

        public static TPacketGCOwnership Read(byte header, BinaryReader reader)
        {
            return new TPacketGCOwnership
            {
                bHeader = header,
                dwOwnerVID = reader.ReadUInt32(),
                dwVictimVID = reader.ReadUInt32()
            };
        }
    }

    // HEADER_GC_MOTION = 36 (11 bytes total, 10 bytes payload)
    // struct packet_motion { BYTE header; DWORD vid; DWORD victim_vid; WORD motion; };
    public struct TPacketGCMotion
    {
        public byte bHeader;
        public uint vid;
        public uint victim_vid;
        public ushort motion;

        public static TPacketGCMotion Read(byte header, BinaryReader reader)
        {
            return new TPacketGCMotion
            {
                bHeader = header,
                vid = reader.ReadUInt32(),
                victim_vid = reader.ReadUInt32(),
                motion = reader.ReadUInt16()
            };
        }
    }

    // HEADER_GC_WALK_MODE = 111 (6 bytes total, 5 bytes payload)
    // typedef struct SPacketGCWalkMode { BYTE header; DWORD vid; BYTE mode; } TPacketGCWalkMode;
    public struct TPacketGCWalkMode
    {
        public byte bHeader;
        public uint vid;
        public byte mode;

        public static TPacketGCWalkMode Read(byte header, BinaryReader reader)
        {
            return new TPacketGCWalkMode
            {
                bHeader = header,
                vid = reader.ReadUInt32(),
                mode = reader.ReadByte()
            };
        }
    }

    // HEADER_GC_SKILL_GROUP = 112 (2 bytes total, 1 byte payload)
    // typedef struct SPacketGCChangeSkillGroup { BYTE header; BYTE skill_group; } TPacketGCChangeSkillGroup;
    public struct TPacketGCChangeSkillGroup
    {
        public byte bHeader;
        public byte skill_group;

        public static TPacketGCChangeSkillGroup Read(byte header, BinaryReader reader)
        {
            return new TPacketGCChangeSkillGroup
            {
                bHeader = header,
                skill_group = reader.ReadByte()
            };
        }
    }

    // HEADER_GC_SPECIAL_EFFECT = 114 (6 bytes total, 5 bytes payload)
    // typedef struct SPacketGCSpecialEffect { BYTE header; BYTE type; DWORD vid; } TPacketGCSpecialEffect;
    public struct TPacketGCSpecialEffect
    {
        public byte bHeader;
        public byte type;
        public uint vid;

        public static TPacketGCSpecialEffect Read(byte header, BinaryReader reader)
        {
            return new TPacketGCSpecialEffect
            {
                bHeader = header,
                type = reader.ReadByte(),
                vid = reader.ReadUInt32()
            };
        }
    }

    // HEADER_GC_DAMAGE_INFO = 135 (10 bytes total, 9 bytes payload)
    // typedef struct packet_damage_info { BYTE header; DWORD dwVID; BYTE flag; int damage; } TPacketGCDamageInfo;
    public struct TPacketGCDamageInfo
    {
        public byte bHeader;
        public uint dwVID;
        public byte flag;
        public int damage;

        public static TPacketGCDamageInfo Read(byte header, BinaryReader reader)
        {
            return new TPacketGCDamageInfo
            {
                bHeader = header,
                dwVID = reader.ReadUInt32(),
                flag = reader.ReadByte(),
                damage = reader.ReadInt32()
            };
        }
    }

    // HEADER_GC_PVP = 41 (10 bytes total, 9 bytes payload)
    // typedef struct packet_pvp { BYTE bHeader; DWORD dwVIDSrc; DWORD dwVIDDst; BYTE bMode; } TPacketGCPVP;
    public struct TPacketGCPVP
    {
        public byte bHeader;
        public uint dwVIDSrc;
        public uint dwVIDDst;
        public byte bMode;

        public static TPacketGCPVP Read(byte header, BinaryReader reader)
        {
            return new TPacketGCPVP
            {
                bHeader = header,
                dwVIDSrc = reader.ReadUInt32(),
                dwVIDDst = reader.ReadUInt32(),
                bMode = reader.ReadByte()
            };
        }
    }

    // HEADER_GC_CREATE_FLY = 70 (10 bytes total, 9 bytes payload)
    // typedef struct packet_fly { BYTE bHeader; BYTE bType; DWORD dwStartVID; DWORD dwEndVID; } TPacketGCCreateFly;
    public struct TPacketGCCreateFly
    {
        public byte bHeader;
        public byte bType;
        public uint dwStartVID;
        public uint dwEndVID;

        public static TPacketGCCreateFly Read(byte header, BinaryReader reader)
        {
            return new TPacketGCCreateFly
            {
                bHeader = header,
                bType = reader.ReadByte(),
                dwStartVID = reader.ReadUInt32(),
                dwEndVID = reader.ReadUInt32()
            };
        }
    }

    // HEADER_GC_FLY_TARGETING = 71 (17 bytes total, 16 bytes payload)
    // typedef struct packet_fly_targeting { BYTE bHeader; DWORD dwShooterVID; DWORD dwTargetVID; long x, y; } TPacketGCFlyTargeting;
    public struct TPacketGCFlyTargeting
    {
        public byte bHeader;
        public uint dwShooterVID;
        public uint dwTargetVID;
        public int x;
        public int y;

        public static TPacketGCFlyTargeting Read(byte header, BinaryReader reader)
        {
            return new TPacketGCFlyTargeting
            {
                bHeader = header,
                dwShooterVID = reader.ReadUInt32(),
                dwTargetVID = reader.ReadUInt32(),
                x = reader.ReadInt32(),
                y = reader.ReadInt32()
            };
        }
    }

    // HEADER_GC_ITEM_DEL = 20 (2 bytes total, 1 byte payload)
    // typedef struct packet_item_del { BYTE header; BYTE pos; } TPacketGCItemDel;
    public struct TPacketGCItemDel
    {
        public byte bHeader;
        public byte pos;

        public static TPacketGCItemDel Read(byte header, BinaryReader reader)
        {
            return new TPacketGCItemDel
            {
                bHeader = header,
                pos = reader.ReadByte()
            };
        }
    }

    // HEADER_GC_ITEM_GROUND_ADD = 26 (21 bytes total, 20 bytes payload)
    // typedef struct packet_item_ground_add { BYTE bHeader; long x, y, z; DWORD dwVID; DWORD dwVnum; } TPacketGCItemGroundAdd;
    public struct TPacketGCItemGroundAdd
    {
        public byte bHeader;
        public int x;
        public int y;
        public int z;
        public uint dwVID;
        public uint dwVnum;

        public static TPacketGCItemGroundAdd Read(byte header, BinaryReader reader)
        {
            return new TPacketGCItemGroundAdd
            {
                bHeader = header,
                x = reader.ReadInt32(),
                y = reader.ReadInt32(),
                z = reader.ReadInt32(),
                dwVID = reader.ReadUInt32(),
                dwVnum = reader.ReadUInt32()
            };
        }
    }

    // HEADER_GC_ITEM_GROUND_DEL = 27 (5 bytes total, 4 bytes payload)
    // typedef struct packet_item_ground_del { BYTE bHeader; DWORD dwVID; } TPacketGCItemGroundDel;
    public struct TPacketGCItemGroundDel
    {
        public byte bHeader;
        public uint dwVID;

        public static TPacketGCItemGroundDel Read(byte header, BinaryReader reader)
        {
            return new TPacketGCItemGroundDel
            {
                bHeader = header,
                dwVID = reader.ReadUInt32()
            };
        }
    }

    // HEADER_GC_ITEM_OWNERSHIP = 31 (29 bytes total, 28 bytes payload)
    // typedef struct packet_item_ownership { BYTE bHeader; DWORD dwVID; char szName[25]; } TPacketGCItemOwnership;
    public struct TPacketGCItemOwnership
    {
        public byte bHeader;
        public uint dwVID;
        public string szName; // 25 bytes

        public static TPacketGCItemOwnership Read(byte header, BinaryReader reader)
        {
            return new TPacketGCItemOwnership
            {
                bHeader = header,
                dwVID = reader.ReadUInt32(),
                szName = reader.ReadFixedString(25)
            };
        }
    }

    // HEADER_GC_CHARACTER_POSITION = 43 (6 bytes total, 5 bytes payload)
    // struct packet_position { BYTE header; DWORD vid; BYTE position; };
    public struct TPacketGCCharacterPosition
    {
        public byte bHeader;
        public uint vid;
        public byte position;

        public static TPacketGCCharacterPosition Read(byte header, BinaryReader reader)
        {
            return new TPacketGCCharacterPosition
            {
                bHeader = header,
                vid = reader.ReadUInt32(),
                position = reader.ReadByte()
            };
        }
    }

    // HEADER_GC_QUICKSLOT_ADD = 28, HEADER_GC_QUICKSLOT_DEL = 29, HEADER_GC_QUICKSLOT_SWAP = 30
    // TQuickslot = { BYTE Type; DWORD Value; } = 5 bytes
    // QuickslotAdd: header(1) + pos(1) + slot(5) = 7 bytes total, 6 bytes payload
    // QuickslotDel: header(1) + pos(1) = 2 bytes total, 1 byte payload
    // QuickslotSwap: header(1) + pos(1) + pos_to(1) = 3 bytes total, 2 bytes payload
    public struct TPacketGCQuickslotAdd
    {
        public byte bHeader;
        public byte pos;
        public byte slotType;  // TQuickslot.Type
        public uint slotValue; // TQuickslot.Value

        public static TPacketGCQuickslotAdd Read(byte header, BinaryReader reader)
        {
            return new TPacketGCQuickslotAdd
            {
                bHeader = header,
                pos = reader.ReadByte(),
                slotType = reader.ReadByte(),
                slotValue = reader.ReadUInt32()
            };
        }
    }

    public struct TPacketGCQuickslotDel
    {
        public byte bHeader;
        public byte pos;

        public static TPacketGCQuickslotDel Read(byte header, BinaryReader reader)
        {
            return new TPacketGCQuickslotDel
            {
                bHeader = header,
                pos = reader.ReadByte()
            };
        }
    }

    public struct TPacketGCQuickslotSwap
    {
        public byte bHeader;
        public byte pos;
        public byte pos_to;

        public static TPacketGCQuickslotSwap Read(byte header, BinaryReader reader)
        {
            return new TPacketGCQuickslotSwap
            {
                bHeader = header,
                pos = reader.ReadByte(),
                pos_to = reader.ReadByte()
            };
        }
    }

    // TItemPos helper = { BYTE window_type; WORD cell; } = 3 bytes (pack(1))
    public struct TItemPos
    {
        public byte window_type;
        public ushort cell;

        public static TItemPos Read(BinaryReader reader)
        {
            return new TItemPos
            {
                window_type = reader.ReadByte(),
                cell = reader.ReadUInt16()
            };
        }
    }

    // TPlayerItemAttribute = { BYTE bType; short sValue; } = 3 bytes (pack(1))
    public struct TPlayerItemAttribute
    {
        public byte bType;
        public short sValue;

        public static TPlayerItemAttribute Read(BinaryReader reader)
        {
            return new TPlayerItemAttribute
            {
                bType = reader.ReadByte(),
                sValue = reader.ReadInt16()
            };
        }
    }

    // HEADER_GC_ITEM_SET = 21 (51 bytes total, 50 bytes payload)
    // TItemPos(3) + DWORD vnum(4) + BYTE count(1) + DWORD flags(4) + DWORD anti_flags(4) + bool highlight(1) + long[3](12) + TPlayerItemAttribute[7](21) = 50
    public struct TPacketGCItemSet
    {
        public byte bHeader;
        public TItemPos Cell;         // 3 bytes
        public uint vnum;             // 4 bytes
        public byte count;            // 1 byte
        public uint flags;            // 4 bytes
        public uint anti_flags;       // 4 bytes
        public byte highlight;        // 1 byte (bool = 1 byte)
        public int[] alSockets;       // 3 * 4 = 12 bytes
        public TPlayerItemAttribute[] aAttr; // 7 * 3 = 21 bytes

        public static TPacketGCItemSet Read(byte header, BinaryReader reader)
        {
            var pkt = new TPacketGCItemSet
            {
                bHeader = header,
                Cell = TItemPos.Read(reader),
                vnum = reader.ReadUInt32(),
                count = reader.ReadByte(),
                flags = reader.ReadUInt32(),
                anti_flags = reader.ReadUInt32(),
                highlight = reader.ReadByte(),
                alSockets = new int[3],
                aAttr = new TPlayerItemAttribute[7]
            };
            for (int i = 0; i < 3; i++) pkt.alSockets[i] = reader.ReadInt32();
            for (int i = 0; i < 7; i++) pkt.aAttr[i] = TPlayerItemAttribute.Read(reader);
            return pkt;
        }
    }

    // HEADER_GC_ITEM_USE = 22 (16 bytes total, 15 bytes payload)
    // struct packet_item_use { BYTE header; TItemPos Cell(3); DWORD ch_vid(4); DWORD victim_vid(4); DWORD vnum(4); }
    public struct TPacketGCItemUse
    {
        public byte bHeader;
        public TItemPos Cell;
        public uint ch_vid;
        public uint victim_vid;
        public uint vnum;

        public static TPacketGCItemUse Read(byte header, BinaryReader reader)
        {
            return new TPacketGCItemUse
            {
                bHeader = header,
                Cell = TItemPos.Read(reader),
                ch_vid = reader.ReadUInt32(),
                victim_vid = reader.ReadUInt32(),
                vnum = reader.ReadUInt32()
            };
        }
    }

    // HEADER_GC_ITEM_UPDATE = 25 (38 bytes total, 37 bytes payload)
    // TItemPos Cell(3) + BYTE count(1) + long[3](12) + TPlayerItemAttribute[7](21) = 37
    public struct TPacketGCItemUpdate
    {
        public byte bHeader;
        public TItemPos Cell;
        public byte count;
        public int[] alSockets;
        public TPlayerItemAttribute[] aAttr;

        public static TPacketGCItemUpdate Read(byte header, BinaryReader reader)
        {
            var pkt = new TPacketGCItemUpdate
            {
                bHeader = header,
                Cell = TItemPos.Read(reader),
                count = reader.ReadByte(),
                alSockets = new int[3],
                aAttr = new TPlayerItemAttribute[7]
            };
            for (int i = 0; i < 3; i++) pkt.alSockets[i] = reader.ReadInt32();
            for (int i = 0; i < 7; i++) pkt.aAttr[i] = TPlayerItemAttribute.Read(reader);
            return pkt;
        }
    }

    // HEADER_GC_QUEST_INFO = 81 (Variable size)
    public struct TPacketGCQuestInfo
    {
        public byte bHeader;
        public ushort wSize;
        public ushort wIndex;
        public byte bFlag;

        public byte isBegin;
        public string szTitle;
        public string szClockName;
        public int iClockValue;
        public string szCounterName;
        public int iCounterValue;
        public string szIconFileName;

        public static TPacketGCQuestInfo Read(byte header, BinaryReader reader)
        {
            var pkt = new TPacketGCQuestInfo
            {
                bHeader = header,
                wSize = reader.ReadUInt16(),
                wIndex = reader.ReadUInt16(),
                bFlag = reader.ReadByte()
            };

            if ((pkt.bFlag & (1 << 0)) != 0) pkt.isBegin = reader.ReadByte();
            if ((pkt.bFlag & (1 << 1)) != 0) pkt.szTitle = reader.ReadFixedString(31);
            if ((pkt.bFlag & (1 << 2)) != 0) pkt.szClockName = reader.ReadFixedString(17);
            if ((pkt.bFlag & (1 << 3)) != 0) pkt.iClockValue = reader.ReadInt32();
            if ((pkt.bFlag & (1 << 4)) != 0) pkt.szCounterName = reader.ReadFixedString(17);
            if ((pkt.bFlag & (1 << 5)) != 0) pkt.iCounterValue = reader.ReadInt32();
            if ((pkt.bFlag & (1 << 6)) != 0) pkt.szIconFileName = reader.ReadFixedString(25);

            return pkt;
        }
    }

    // HEADER_CG_MOVE = 7 (16 bytes)
    public struct TPacketCGMove : IPacket
    {
        public byte bHeader;   // 7
        public byte bFunc;     // EMoveFuncType
        public byte bArg;      // 0
        public byte bRot;      // yaw / 5
        public int lX;         // server global X coordinate
        public int lY;         // server global Y coordinate (Unity Z)
        public uint dwTime;    // synchronized client-server time

        public void Write(BinaryWriter writer)
        {
            writer.Write(bHeader);
            writer.Write(bFunc);
            writer.Write(bArg);
            writer.Write(bRot);
            writer.Write(lX);
            writer.Write(lY);
            writer.Write(dwTime);
        }
    }

    public struct TPacketGCSyncPositionElement
    {
        public uint dwVID;
        public int lX;
        public int lY;

        public static TPacketGCSyncPositionElement Read(BinaryReader reader)
        {
            return new TPacketGCSyncPositionElement
            {
                dwVID = reader.ReadUInt32(),
                lX = reader.ReadInt32(),
                lY = reader.ReadInt32()
            };
        }
    }

    // HEADER_CG_ATTACK = 2 (8 bytes total)
    public struct TPacketCGAttack : IPacket
    {
        public byte bHeader;
        public byte bType;
        public uint dwVID;
        public byte bCRCMagicCubeProcPiece;
        public byte bCRCMagicCubeFilePiece;

        public void Write(BinaryWriter writer)
        {
            writer.Write(bHeader);
            writer.Write(bType);
            writer.Write(dwVID);
            writer.Write(bCRCMagicCubeProcPiece);
            writer.Write(bCRCMagicCubeFilePiece);
        }
    }
}

