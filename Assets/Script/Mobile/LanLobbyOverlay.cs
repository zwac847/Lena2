using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class LanLobbyOverlay : MonoBehaviour
{
    private GameObject _overlayCanvas;
    private InputField _ipInput;
    private Text _statusText;
    private LobbyUIController _lobby;

    public static void EnsureInScene(LobbyUIController lobby)
    {
        if (FindFirstObjectByType<LanLobbyOverlay>() != null) return;
        GameObject go = new GameObject("LanLobbyOverlay");
        var overlay = go.AddComponent<LanLobbyOverlay>();
        overlay._lobby = lobby;
    }

    private void Start()
    {
        if (_lobby == null) _lobby = FindFirstObjectByType<LobbyUIController>();
        EnsureEventSystem();
        BuildOverlayUI();
    }

    private void Update()
    {
        // Hide overlay automatically once the user advances to Character Select or Create panel
        if (_overlayCanvas != null && _lobby != null)
        {
            bool onLogin = _lobby.loginPanel == null || _lobby.loginPanel.activeSelf;
            if (_overlayCanvas.activeSelf != onLogin)
            {
                _overlayCanvas.SetActive(onLogin);
            }
        }
    }

    private void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
    }

    private void BuildOverlayUI()
    {
        Font font = MobileControlsHUD.GetSafeFont();

        _overlayCanvas = new GameObject("LanLobbyCanvas");
        Canvas canvas = _overlayCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        CanvasScaler scaler = _overlayCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        _overlayCanvas.AddComponent<GraphicRaycaster>();

        // Compact floating card on the right side so original login UI stays intact if needed
        GameObject panel = CreateBox(_overlayCanvas.transform, "LanCard", new Color(0.08f, 0.1f, 0.14f, 0.92f));
        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(680, 520);
        rt.anchoredPosition = Vector2.zero;

        CreateText(panel.transform, "Title", "LENA2 - YEREL / LAN (ZEROTIER)", font, 32, Color.white,
            new Vector2(0, 200), new Vector2(620, 50), TextAnchor.MiddleCenter);

        string myIps = LanWorldHostClient.GetLocalIPv4Summary();
        CreateText(panel.transform, "MyIP", $"Senin IP Adresin: {myIps}", font, 22, new Color(0.6f, 0.95f, 0.7f),
            new Vector2(0, 145), new Vector2(620, 36), TextAnchor.MiddleCenter);

        // Button 1: Host / Offline World (Auto-GM)
        CreateButton(panel.transform, "HostBtn", "DUNYAYI AC (TEK OYUNCU / HOST - GM)", font, 24,
            new Color(0.16f, 0.58f, 0.32f, 1f), new Vector2(0, 70), new Vector2(580, 78), OnHostClicked);

        // IP Input for joining friend's world
        CreateText(panel.transform, "IpLabel", "Arkadasinin LAN / ZeroTier IP Adresi:", font, 22, new Color(0.85f, 0.88f, 0.95f),
            new Vector2(0, -5), new Vector2(580, 34), TextAnchor.MiddleLeft);

        var db = LocalSaveManager.Load();
        _ipInput = CreateInput(panel.transform, "IpInput", db.lastHostIP, "Ornek: 192.168.1.25 veya 10.147.x.x",
            font, 26, new Vector2(0, -58), new Vector2(580, 62));

        // Button 2: Join Friend's World
        CreateButton(panel.transform, "JoinBtn", "IP ILE ARKADASININ DUNYASINA KATIL", font, 24,
            new Color(0.18f, 0.42f, 0.78f, 1f), new Vector2(0, -142), new Vector2(580, 74), OnJoinClicked);

        // Status line
        _statusText = CreateText(panel.transform, "Status", "Ayni Wi-Fi veya ZeroTier agindaysaniz dunya otomatik online olur.",
            font, 20, new Color(0.95f, 0.85f, 0.45f), new Vector2(0, -215), new Vector2(620, 48), TextAnchor.MiddleCenter);
    }

    private void OnHostClicked()
    {
        if (GameNetworkManager.Instance == null)
        {
            if (_statusText != null) _statusText.text = "Hata: GameNetworkManager sahnede bulunamadi!";
            return;
        }

        if (_statusText != null) _statusText.text = "Yerel dunya ve Host sunucusu hazirlaniyor...";
        GameNetworkManager.Instance.StartLocalHostLobby();
    }

    private void OnJoinClicked()
    {
        if (GameNetworkManager.Instance == null) return;

        string targetIp = _ipInput != null ? _ipInput.text.Trim() : "";
        if (string.IsNullOrEmpty(targetIp))
        {
            if (_statusText != null) _statusText.text = "Lutfen arkadasinin IP adresini gir!";
            return;
        }

        LocalSaveManager.SaveLastHost(targetIp, GameNetworkManager.Instance.lanPort);
        if (_statusText != null) _statusText.text = $"{targetIp} adresine katilmak icin karakter sec...";
        GameNetworkManager.Instance.StartLanClientLobby(targetIp, GameNetworkManager.Instance.lanPort);
    }

    private GameObject CreateBox(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        return go;
    }

    private Text CreateText(Transform parent, string name, string content, Font font, int size, Color color,
        Vector2 pos, Vector2 dims, TextAnchor align)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = dims;

        Text t = go.AddComponent<Text>();
        t.font = font;
        t.text = content;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    private Button CreateButton(Transform parent, string name, string label, Font font, int size, Color bgColor,
        Vector2 pos, Vector2 dims, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = CreateBox(parent, name, bgColor);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = dims;

        Button btn = go.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        CreateText(go.transform, "Label", label, font, size, Color.white, Vector2.zero, dims, TextAnchor.MiddleCenter);
        return btn;
    }

    private InputField CreateInput(Transform parent, string name, string initialValue, string placeholder,
        Font font, int size, Vector2 pos, Vector2 dims)
    {
        GameObject go = CreateBox(parent, name, new Color(0.16f, 0.19f, 0.25f, 1f));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = dims;

        Text textComp = CreateText(go.transform, "Text", initialValue, font, size, Color.white,
            Vector2.zero, new Vector2(dims.x - 24, dims.y - 10), TextAnchor.MiddleLeft);
        textComp.supportRichText = false;

        Text phComp = CreateText(go.transform, "Placeholder", placeholder, font, size - 2, new Color(0.6f, 0.65f, 0.72f, 0.75f),
            Vector2.zero, new Vector2(dims.x - 24, dims.y - 10), TextAnchor.MiddleLeft);

        InputField input = go.AddComponent<InputField>();
        input.textComponent = textComp;
        input.placeholder = phComp;
        input.text = initialValue;
        return input;
    }
}
