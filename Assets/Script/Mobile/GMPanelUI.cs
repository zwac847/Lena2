using System;
using UnityEngine;
using UnityEngine.UI;

public class GMPanelUI : MonoBehaviour
{
    public static bool IsAnyModalOpen { get; private set; }

    private GameObject _gmPanel;
    private GameObject _invPanel;
    private InputField _vnumInput;
    private InputField _countInput;
    private InputField _cmdInput;
    private Text _gmFeedback;
    private Text _invListText;
    private Font _font;

    public void Init(Transform canvasRoot, Font font)
    {
        _font = font;
        IsAnyModalOpen = false;
        BuildGmPanel(canvasRoot);
        BuildInventoryPanel(canvasRoot);
    }

    public void ToggleGmPanel()
    {
        if (_invPanel != null) _invPanel.SetActive(false);
        if (_gmPanel != null)
        {
            _gmPanel.SetActive(!_gmPanel.activeSelf);
            IsAnyModalOpen = _gmPanel.activeSelf;
        }
    }

    public void ToggleInventory()
    {
        if (_gmPanel != null) _gmPanel.SetActive(false);
        if (_invPanel != null)
        {
            _invPanel.SetActive(!_invPanel.activeSelf);
            IsAnyModalOpen = _invPanel.activeSelf;
            if (_invPanel.activeSelf) RefreshInventoryView();
        }
    }

    private void CloseAll()
    {
        if (_gmPanel != null) _gmPanel.SetActive(false);
        if (_invPanel != null) _invPanel.SetActive(false);
        IsAnyModalOpen = false;
    }

    private void BuildGmPanel(Transform root)
    {
        _gmPanel = MobileControlsHUD.CreatePanel(root, "GMPanel", new Color(0.07f, 0.09f, 0.13f, 0.95f));
        RectTransform rt = _gmPanel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1060, 740);
        rt.anchoredPosition = Vector2.zero;

        MobileControlsHUD.CreateText(_gmPanel.transform, "Title", "GM PANELI (SUNUCU SAHIBI)", _font, 30,
            new Color(1f, 0.82f, 0.25f), new Vector2(-40, 325), new Vector2(800, 48), TextAnchor.MiddleLeft);

        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "CloseGm", "X", _font, 26,
            new Color(0.75f, 0.18f, 0.18f, 1f), new Vector2(485, 325), new Vector2(60, 52),
            new Vector2(0.5f, 0.5f), CloseAll);

        // --- YANG & EP ---
        MobileControlsHUD.CreateText(_gmPanel.transform, "LblMoney", "Yang & EP Ekle:", _font, 22, Color.white,
            new Vector2(-320, 260), new Vector2(360, 36), TextAnchor.MiddleLeft);

        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "Y1", "+1M Yang", _font, 20, new Color(0.72f, 0.54f, 0.1f, 1f),
            new Vector2(-400, 205), new Vector2(180, 56), new Vector2(0.5f, 0.5f), () => AddYang(1000000));
        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "Y2", "+10M Yang", _font, 20, new Color(0.72f, 0.54f, 0.1f, 1f),
            new Vector2(-205, 205), new Vector2(180, 56), new Vector2(0.5f, 0.5f), () => AddYang(10000000));
        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "Y3", "+100M Yang", _font, 20, new Color(0.72f, 0.54f, 0.1f, 1f),
            new Vector2(-10, 205), new Vector2(180, 56), new Vector2(0.5f, 0.5f), () => AddYang(100000000));

        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "EP1", "+1.000 EP", _font, 20, new Color(0.45f, 0.22f, 0.72f, 1f),
            new Vector2(195, 205), new Vector2(180, 56), new Vector2(0.5f, 0.5f), () => AddEP(1000));
        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "EP2", "+10.000 EP", _font, 20, new Color(0.45f, 0.22f, 0.72f, 1f),
            new Vector2(390, 205), new Vector2(180, 56), new Vector2(0.5f, 0.5f), () => AddEP(10000));

        // --- LEVEL & SPEED ---
        MobileControlsHUD.CreateText(_gmPanel.transform, "LblStats", "Level & Kosu Hizi:", _font, 22, Color.white,
            new Vector2(-320, 138), new Vector2(360, 36), TextAnchor.MiddleLeft);

        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "Lv1", "+1 Level", _font, 20, new Color(0.18f, 0.52f, 0.35f, 1f),
            new Vector2(-400, 82), new Vector2(180, 56), new Vector2(0.5f, 0.5f), () => AddLevel(1));
        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "Lv10", "+10 Level", _font, 20, new Color(0.18f, 0.52f, 0.35f, 1f),
            new Vector2(-205, 82), new Vector2(180, 56), new Vector2(0.5f, 0.5f), () => AddLevel(10));
        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "Spd100", "Hiz 100", _font, 20, new Color(0.2f, 0.42f, 0.65f, 1f),
            new Vector2(-10, 82), new Vector2(180, 56), new Vector2(0.5f, 0.5f), () => SetSpeed(100));
        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "Spd200", "Hiz 200", _font, 20, new Color(0.2f, 0.42f, 0.65f, 1f),
            new Vector2(195, 82), new Vector2(180, 56), new Vector2(0.5f, 0.5f), () => SetSpeed(200));
        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "Spd300", "Hiz 300", _font, 20, new Color(0.2f, 0.42f, 0.65f, 1f),
            new Vector2(390, 82), new Vector2(180, 56), new Vector2(0.5f, 0.5f), () => SetSpeed(300));

        // --- ITEM SPAWN ---
        MobileControlsHUD.CreateText(_gmPanel.transform, "LblItem", "Hizli Item Cek:", _font, 22, Color.white,
            new Vector2(-320, 15), new Vector2(360, 36), TextAnchor.MiddleLeft);

        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "It1", "Dolunay (299)", _font, 19, new Color(0.25f, 0.32f, 0.44f, 1f),
            new Vector2(-400, -40), new Vector2(185, 56), new Vector2(0.5f, 0.5f), () => SpawnItem(299, 1));
        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "It2", "KDP (3219)", _font, 19, new Color(0.25f, 0.32f, 0.44f, 1f),
            new Vector2(-202, -40), new Vector2(185, 56), new Vector2(0.5f, 0.5f), () => SpawnItem(3219, 1));
        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "It3", "S. Celik (11299)", _font, 19, new Color(0.25f, 0.32f, 0.44f, 1f),
            new Vector2(-4, -40), new Vector2(185, 56), new Vector2(0.5f, 0.5f), () => SpawnItem(11299, 1));
        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "It4", "Sahin (13069)", _font, 19, new Color(0.25f, 0.32f, 0.44f, 1f),
            new Vector2(194, -40), new Vector2(185, 56), new Vector2(0.5f, 0.5f), () => SpawnItem(13069, 1));
        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "It5", "Iksir x200", _font, 19, new Color(0.65f, 0.22f, 0.26f, 1f),
            new Vector2(392, -40), new Vector2(185, 56), new Vector2(0.5f, 0.5f), () => SpawnItem(27003, 200));

        // Custom VNUM + Count
        _vnumInput = CreateInput(_gmPanel.transform, "VnumIn", "299", "Item Kodu (VNUM)", new Vector2(-320, -125), new Vector2(340, 56));
        _countInput = CreateInput(_gmPanel.transform, "CntIn", "1", "Adet", new Vector2(-40, -125), new Vector2(170, 56));
        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "SpawnCustomBtn", "KODLA ITEM CEK", _font, 20,
            new Color(0.16f, 0.58f, 0.32f, 1f), new Vector2(215, -125), new Vector2(280, 56),
            new Vector2(0.5f, 0.5f), OnCustomItemClicked);

        // Classic GM Command Bar
        _cmdInput = CreateInput(_gmPanel.transform, "CmdIn", "", "Komut: /i 149 1 | /yang 5000000 | /ep 5000 | /level 99 | /speed 250",
            new Vector2(-115, -210), new Vector2(750, 56));
        MobileControlsHUD.CreateActionButton(_gmPanel.transform, "RunCmdBtn", "CALISTIR", _font, 20,
            new Color(0.82f, 0.52f, 0.1f, 1f), new Vector2(380, -210), new Vector2(200, 56),
            new Vector2(0.5f, 0.5f), OnRunCommandClicked);

        _gmFeedback = MobileControlsHUD.CreateText(_gmPanel.transform, "Feedback", "GM komutlari yerel kayit dosyasina aninda islenir.",
            _font, 21, new Color(0.55f, 0.95f, 0.65f), new Vector2(0, -295), new Vector2(960, 50), TextAnchor.MiddleCenter);

        _gmPanel.SetActive(false);
    }

    private void BuildInventoryPanel(Transform root)
    {
        _invPanel = MobileControlsHUD.CreatePanel(root, "InventoryPanel", new Color(0.07f, 0.09f, 0.13f, 0.95f));
        RectTransform rt = _invPanel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(820, 620);
        rt.anchoredPosition = Vector2.zero;

        MobileControlsHUD.CreateText(_invPanel.transform, "Title", "YEREL ENVANTER", _font, 30,
            Color.white, new Vector2(-40, 265), new Vector2(640, 48), TextAnchor.MiddleLeft);

        MobileControlsHUD.CreateActionButton(_invPanel.transform, "CloseInv", "X", _font, 26,
            new Color(0.75f, 0.18f, 0.18f, 1f), new Vector2(365, 265), new Vector2(60, 52),
            new Vector2(0.5f, 0.5f), CloseAll);

        _invListText = MobileControlsHUD.CreateText(_invPanel.transform, "InvText", "Envanter bos.", _font, 23,
            new Color(0.92f, 0.94f, 0.98f), new Vector2(0, -20), new Vector2(740, 480), TextAnchor.UpperLeft);

        _invPanel.SetActive(false);
    }

    private void RefreshInventoryView()
    {
        if (_invListText == null) return;
        int slot = GetActiveSlot();
        var ch = LocalSaveManager.GetCharacter(slot);
        if (ch == null)
        {
            _invListText.text = "Aktif yerel karakter bulunamadi.";
            return;
        }

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine($"Karakter: {ch.charName} (Lv.{ch.level})");
        sb.AppendLine($"Yang: {ch.yang:N0}   |   EP: {ch.ep:N0}");
        sb.AppendLine("----------------------------------------");

        if (ch.inventory == null || ch.inventory.Count == 0)
        {
            sb.AppendLine("Envanterde henuz item yok.");
        }
        else
        {
            for (int i = 0; i < ch.inventory.Count; i++)
            {
                var item = ch.inventory[i];
                sb.AppendLine($"{i + 1}. {item.itemName}  [VNUM: {item.vnum}]  x{item.count}");
            }
        }

        _invListText.text = sb.ToString();
    }

    private int GetActiveSlot()
    {
        return GameNetworkManager.Instance != null ? GameNetworkManager.Instance.ActiveLocalSlot : 0;
    }

    private void AddYang(long amount)
    {
        LocalSaveManager.AddYang(GetActiveSlot(), amount);
        SetFeedback($"+{amount:N0} Yang eklendi!");
    }

    private void AddEP(long amount)
    {
        LocalSaveManager.AddEP(GetActiveSlot(), amount);
        SetFeedback($"+{amount:N0} EP eklendi!");
    }

    private void AddLevel(int delta)
    {
        int slot = GetActiveSlot();
        var ch = LocalSaveManager.GetCharacter(slot);
        if (ch == null) return;
        LocalSaveManager.SetLevel(slot, ch.level + delta);
        SetFeedback($"Seviye {ch.level} oldu!");
    }

    private void SetSpeed(int speed)
    {
        int slot = GetActiveSlot();
        LocalSaveManager.SetMoveSpeed(slot, speed);
        if (GameNetworkManager.Instance != null)
        {
            GameNetworkManager.Instance.movingSpeedPoint = speed;
        }
        SetFeedback($"Kosu hizi {speed} yapildi!");
    }

    private void SpawnItem(uint vnum, int count)
    {
        var entry = LocalSaveManager.AddItem(GetActiveSlot(), vnum, count);
        if (entry != null)
        {
            SetFeedback($"Envantere eklendi: {entry.itemName} x{count} (VNUM {vnum})");
        }
    }

    private void OnCustomItemClicked()
    {
        if (!uint.TryParse(_vnumInput.text.Trim(), out uint vnum))
        {
            SetFeedback("Gecerli bir item kodu (VNUM) gir!");
            return;
        }
        int.TryParse(_countInput.text.Trim(), out int count);
        if (count <= 0) count = 1;
        SpawnItem(vnum, count);
    }

    private void OnRunCommandClicked()
    {
        string raw = _cmdInput != null ? _cmdInput.text.Trim() : "";
        if (string.IsNullOrEmpty(raw)) return;

        string[] parts = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return;

        string cmd = parts[0].ToLowerInvariant();
        if ((cmd == "/i" || cmd == "/item") && parts.Length >= 2 && uint.TryParse(parts[1], out uint vnum))
        {
            int cnt = (parts.Length >= 3 && int.TryParse(parts[2], out int c)) ? c : 1;
            SpawnItem(vnum, cnt);
        }
        else if ((cmd == "/yang" || cmd == "/m" || cmd == "/gold") && parts.Length >= 2 && long.TryParse(parts[1], out long yang))
        {
            AddYang(yang);
        }
        else if (cmd == "/ep" && parts.Length >= 2 && long.TryParse(parts[1], out long ep))
        {
            AddEP(ep);
        }
        else if ((cmd == "/level" || cmd == "/lvl" || cmd == "/l") && parts.Length >= 2 && int.TryParse(parts[1], out int lvl))
        {
            LocalSaveManager.SetLevel(GetActiveSlot(), lvl);
            SetFeedback($"Seviye {lvl} yapildi!");
        }
        else if ((cmd == "/speed" || cmd == "/hiz") && parts.Length >= 2 && int.TryParse(parts[1], out int spd))
        {
            SetSpeed(spd);
        }
        else
        {
            SetFeedback("Bilinmeyen komut. Ornek: /i 299 1, /yang 1000000, /ep 5000, /level 99, /speed 200");
        }

        _cmdInput.text = "";
    }

    private void SetFeedback(string msg)
    {
        if (_gmFeedback != null) _gmFeedback.text = msg;
        if (MobileControlsHUD.Instance != null) MobileControlsHUD.Instance.RefreshTopInfo();
    }

    private InputField CreateInput(Transform parent, string name, string initialValue, string placeholder, Vector2 pos, Vector2 dims)
    {
        GameObject go = MobileControlsHUD.CreatePanel(parent, name, new Color(0.16f, 0.2f, 0.27f, 1f));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = dims;

        Text textComp = MobileControlsHUD.CreateText(go.transform, "Text", initialValue, _font, 21, Color.white,
            Vector2.zero, new Vector2(dims.x - 20, dims.y - 8), TextAnchor.MiddleLeft);
        textComp.supportRichText = false;

        Text phComp = MobileControlsHUD.CreateText(go.transform, "Placeholder", placeholder, _font, 18,
            new Color(0.62f, 0.68f, 0.76f, 0.78f), Vector2.zero, new Vector2(dims.x - 20, dims.y - 8), TextAnchor.MiddleLeft);

        InputField input = go.AddComponent<InputField>();
        input.textComponent = textComp;
        input.placeholder = phComp;
        input.text = initialValue;
        return input;
    }
}
