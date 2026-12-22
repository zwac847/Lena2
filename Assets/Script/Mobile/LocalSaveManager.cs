using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Metin2Unity;

[Serializable]
public class LocalItemEntry
{
    public uint vnum;
    public string itemName;
    public int count;
}

[Serializable]
public class LocalCharacterData
{
    public int slotIndex;
    public uint charId;
    public string charName;
    public byte job; // 0=Warrior, 1=Assassin, 2=Sura, 3=Shaman
    public byte level = 1;
    public long yang = 10000;
    public long ep = 0;
    public int moveSpeedPoint = 100;
    public bool hasSavedPos = false;
    public float posX;
    public float posY;
    public float posZ;
    public List<LocalItemEntry> inventory = new List<LocalItemEntry>();
}

[Serializable]
public class LocalSaveDatabase
{
    public List<LocalCharacterData> characters = new List<LocalCharacterData>();
    public string lastHostIP = "192.168.1.10";
    public int lastLanPort = 7777;
}

public static class LocalSaveManager
{
    private const string SaveFileName = "lena2_local_save.json";
    private static LocalSaveDatabase _db;

    public static readonly Dictionary<uint, string> ItemCatalog = new Dictionary<uint, string>
    {
        { 19, "Kilic +9" },
        { 149, "Muharebe Kilici +9" },
        { 299, "Dolunay Kilici +9" },
        { 3219, "Kirmizi Demir Pala +9" },
        { 11299, "Siyah Celik Zirh +9" },
        { 11499, "Siyah Ruzgar Takimi +9" },
        { 11699, "Kara Buyu Zirh +9" },
        { 11899, "Siyah Elbise +9" },
        { 13069, "Sahin Kalkan +9" },
        { 14209, "Cennetin Gozu Bilezik +9" },
        { 16209, "Cennetin Gozu Kolye +9" },
        { 17109, "Abanoz Kupe +9" },
        { 27003, "Kirmizi Iksir (B)" },
        { 27006, "Mavi Iksir (B)" },
        { 27102, "Hiz Iksiri (Yesil)" },
        { 27105, "Saldiri Iksiri (Mor)" },
        { 50050, "At Madalyonu" },
        { 50513, "Ruh Tasi" },
        { 71084, "Efsun Nesnesi" },
        { 71085, "Arttirma Kagidi" }
    };

    private static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);

    public static LocalSaveDatabase Load()
    {
        if (_db != null) return _db;

        try
        {
            if (File.Exists(SavePath))
            {
                string json = File.ReadAllText(SavePath);
                if (!string.IsNullOrEmpty(json))
                {
                    _db = JsonUtility.FromJson<LocalSaveDatabase>(json);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[LocalSave] Kayit okunamadi, yenisi olusturuluyor: {ex.Message}");
        }

        if (_db == null)
        {
            _db = new LocalSaveDatabase();
        }
        if (_db.characters == null)
        {
            _db.characters = new List<LocalCharacterData>();
        }

        return _db;
    }

    public static void Save()
    {
        if (_db == null) Load();

        try
        {
            string json = JsonUtility.ToJson(_db, true);
            File.WriteAllText(SavePath, json);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[LocalSave] Kayit yazilamadi: {ex.Message}");
        }
    }

    public static TSimplePlayer[] GetLobbySlots()
    {
        LocalSaveDatabase db = Load();
        TSimplePlayer[] slots = new TSimplePlayer[5];

        foreach (var ch in db.characters)
        {
            if (ch == null || ch.slotIndex < 0 || ch.slotIndex >= 5) continue;

            slots[ch.slotIndex] = new TSimplePlayer
            {
                dwID = ch.charId,
                szName = ch.charName,
                byJob = ch.job,
                byLevel = ch.level,
                byST = 5,
                byHT = 5,
                byDX = 5,
                byIQ = 5
            };
        }

        return slots;
    }

    public static LocalCharacterData GetCharacter(int slotIndex)
    {
        LocalSaveDatabase db = Load();
        for (int i = 0; i < db.characters.Count; i++)
        {
            if (db.characters[i] != null && db.characters[i].slotIndex == slotIndex)
            {
                if (db.characters[i].inventory == null)
                    db.characters[i].inventory = new List<LocalItemEntry>();
                return db.characters[i];
            }
        }
        return null;
    }

    public static LocalCharacterData CreateCharacter(int slotIndex, string charName, byte job)
    {
        LocalSaveDatabase db = Load();
        db.characters.RemoveAll(c => c == null || c.slotIndex == slotIndex);

        uint nextId = (uint)(1000 + slotIndex + 1);
        var created = new LocalCharacterData
        {
            slotIndex = slotIndex,
            charId = nextId,
            charName = string.IsNullOrWhiteSpace(charName) ? $"Oyuncu{slotIndex + 1}" : charName.Trim(),
            job = job,
            level = 1,
            yang = 10000,
            ep = 0,
            moveSpeedPoint = 100,
            hasSavedPos = false,
            inventory = new List<LocalItemEntry>
            {
                new LocalItemEntry { vnum = 27003, itemName = GetItemName(27003), count = 50 },
                new LocalItemEntry { vnum = 27006, itemName = GetItemName(27006), count = 50 }
            }
        };

        db.characters.Add(created);
        Save();
        return created;
    }

    public static void UpdatePosition(int slotIndex, Vector3 pos)
    {
        var ch = GetCharacter(slotIndex);
        if (ch == null) return;

        ch.hasSavedPos = true;
        ch.posX = pos.x;
        ch.posY = pos.y;
        ch.posZ = pos.z;
        Save();
    }

    public static void AddYang(int slotIndex, long amount)
    {
        var ch = GetCharacter(slotIndex);
        if (ch == null) return;

        ch.yang = Math.Max(0, ch.yang + amount);
        Save();
    }

    public static void AddEP(int slotIndex, long amount)
    {
        var ch = GetCharacter(slotIndex);
        if (ch == null) return;

        ch.ep = Math.Max(0, ch.ep + amount);
        Save();
    }

    public static void SetLevel(int slotIndex, int level)
    {
        var ch = GetCharacter(slotIndex);
        if (ch == null) return;

        ch.level = (byte)Mathf.Clamp(level, 1, 120);
        Save();
    }

    public static void SetMoveSpeed(int slotIndex, int speedPoint)
    {
        var ch = GetCharacter(slotIndex);
        if (ch == null) return;

        ch.moveSpeedPoint = Mathf.Clamp(speedPoint, 50, 400);
        Save();
    }

    public static LocalItemEntry AddItem(int slotIndex, uint vnum, int count = 1, string customName = null)
    {
        var ch = GetCharacter(slotIndex);
        if (ch == null) return null;

        count = Mathf.Clamp(count, 1, 999);
        string resolvedName = string.IsNullOrEmpty(customName) ? GetItemName(vnum) : customName;

        for (int i = 0; i < ch.inventory.Count; i++)
        {
            if (ch.inventory[i].vnum == vnum)
            {
                ch.inventory[i].count += count;
                Save();
                return ch.inventory[i];
            }
        }

        var entry = new LocalItemEntry
        {
            vnum = vnum,
            itemName = resolvedName,
            count = count
        };
        ch.inventory.Add(entry);
        Save();
        return entry;
    }

    public static void RemoveItem(int slotIndex, uint vnum, int count = 1)
    {
        var ch = GetCharacter(slotIndex);
        if (ch == null) return;

        for (int i = 0; i < ch.inventory.Count; i++)
        {
            if (ch.inventory[i].vnum == vnum)
            {
                ch.inventory[i].count -= count;
                if (ch.inventory[i].count <= 0)
                {
                    ch.inventory.RemoveAt(i);
                }
                Save();
                return;
            }
        }
    }

    public static string GetItemName(uint vnum)
    {
        if (ItemCatalog.TryGetValue(vnum, out string name))
        {
            return name;
        }
        return $"Item #{vnum}";
    }

    public static void SaveLastHost(string ip, int port)
    {
        LocalSaveDatabase db = Load();
        if (!string.IsNullOrWhiteSpace(ip)) db.lastHostIP = ip.Trim();
        if (port > 0) db.lastLanPort = port;
        Save();
    }
}
