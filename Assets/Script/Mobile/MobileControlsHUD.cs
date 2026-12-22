using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class MobileControlsHUD : MonoBehaviour
{
    public static MobileControlsHUD Instance { get; private set; }
    public static Vector2 MoveInput { get; private set; }
    public static bool IsEditingHud { get; private set; }

    private static readonly HashSet<int> _uiPointerIds = new HashSet<int>();
    private static Font _cachedFont;

    private Canvas _canvas;
    private Text _topInfoText;
    private GameObject _editBanner;
    private GameObject _gmButtonObj;

    private readonly List<DraggableHudItem> _draggableItems = new List<DraggableHudItem>();
    private VirtualJoystickWidget _joystick;
    private GMPanelUI _gmPanel;

    private float _infoRefreshTimer;

    public static bool IsPointerBlockingCamera(int fingerId)
    {
        if (IsEditingHud) return true;
        if (_uiPointerIds.Contains(fingerId)) return true;
        if (GMPanelUI.IsAnyModalOpen) return true;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(fingerId)) return true;
        return false;
    }

    public static void RegisterUiPointer(int id) => _uiPointerIds.Add(id);
    public static void UnregisterUiPointer(int id) => _uiPointerIds.Remove(id);

    public static Font GetSafeFont()
    {
        if (_cachedFont != null) return _cachedFont;
        try { _cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
        if (_cachedFont == null)
        {
            try { _cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
        }
        if (_cachedFont == null)
        {
            _cachedFont = Font.CreateDynamicFontFromOSFont("Arial", 24);
        }
        return _cachedFont;
    }

    public static void EnsureInScene()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("MobileControlsHUD");
        go.AddComponent<MobileControlsHUD>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        IsEditingHud = false;
        MoveInput = Vector2.zero;
        _uiPointerIds.Clear();

        EnsureEventSystem();
        BuildHud();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            MoveInput = Vector2.zero;
            IsEditingHud = false;
            _uiPointerIds.Clear();
        }
    }

    private void Update()
    {
        MoveInput = (_joystick != null && !IsEditingHud && !GMPanelUI.IsAnyModalOpen)
            ? _joystick.Direction
            : Vector2.zero;

        _infoRefreshTimer += Time.deltaTime;
        if (_infoRefreshTimer >= 0.5f)
        {
            _infoRefreshTimer = 0f;
            RefreshTopInfo();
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

    private void BuildHud()
    {
        Font font = GetSafeFont();

        GameObject canvasObj = new GameObject("MobileHudCanvas");
        canvasObj.transform.SetParent(transform, false);
        _canvas = canvasObj.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        // 1. Top-Left Info Strip (Name, Level, Yang, EP, LAN IP)
        GameObject infoBg = CreatePanel(canvasObj.transform, "TopInfoBar", new Color(0.05f, 0.07f, 0.1f, 0.72f));
        RectTransform infoRt = infoBg.GetComponent<RectTransform>();
        infoRt.anchorMin = new Vector2(0f, 1f);
        infoRt.anchorMax = new Vector2(0f, 1f);
        infoRt.pivot = new Vector2(0f, 1f);
        infoRt.anchoredPosition = new Vector2(20, -20);
        infoRt.sizeDelta = new Vector2(820, 90);

        _topInfoText = CreateText(infoBg.transform, "InfoText", "Yukleniyor...", font, 22, Color.white,
            new Vector2(14, 0), new Vector2(790, 82), TextAnchor.MiddleLeft);

        // 2. Top-Right HUD Edit Toggle Button
        GameObject editBtnObj = CreateActionButton(canvasObj.transform, "BtnHudEdit", "DUZENLE", font, 20,
            new Color(0.22f, 0.26f, 0.34f, 0.85f), new Vector2(-20, -20), new Vector2(150, 64),
            new Vector2(1f, 1f), ToggleEditMode);
        editBtnObj.GetComponent<RectTransform>().pivot = new Vector2(1f, 1f);

        // 3. Edit Mode Top Banner (Save / Reset)
        _editBanner = CreatePanel(canvasObj.transform, "EditBanner", new Color(0.85f, 0.45f, 0.08f, 0.94f));
        RectTransform ebRt = _editBanner.GetComponent<RectTransform>();
        ebRt.anchorMin = new Vector2(0.5f, 1f);
        ebRt.anchorMax = new Vector2(0.5f, 1f);
        ebRt.pivot = new Vector2(0.5f, 1f);
        ebRt.anchoredPosition = new Vector2(0, -18);
        ebRt.sizeDelta = new Vector2(760, 76);

        CreateText(_editBanner.transform, "EditHint", "Butonlari surukleyip yerini degistir:", font, 22, Color.white,
            new Vector2(-150, 0), new Vector2(420, 60), TextAnchor.MiddleLeft);

        CreateActionButton(_editBanner.transform, "SaveHudBtn", "KAYDET", font, 20,
            new Color(0.14f, 0.58f, 0.28f, 1f), new Vector2(165, 0), new Vector2(130, 52),
            new Vector2(0.5f, 0.5f), SaveAndCloseEditMode);

        CreateActionButton(_editBanner.transform, "ResetHudBtn", "SIFIRLA", font, 20,
            new Color(0.68f, 0.2f, 0.2f, 1f), new Vector2(305, 0), new Vector2(130, 52),
            new Vector2(0.5f, 0.5f), ResetAllPositions);

        _editBanner.SetActive(false);

        // 4. Movable Virtual Joystick (Bottom-Left)
        GameObject joyBase = CreatePanel(canvasObj.transform, "HUD_Joystick", new Color(1f, 1f, 1f, 0.22f));
        RectTransform joyRt = joyBase.GetComponent<RectTransform>();
        joyRt.anchorMin = new Vector2(0.5f, 0.5f);
        joyRt.anchorMax = new Vector2(0.5f, 0.5f);
        joyRt.pivot = new Vector2(0.5f, 0.5f);
        joyRt.sizeDelta = new Vector2(260, 260);
        Vector2 defaultJoyPos = new Vector2(-720, -330);
        joyRt.anchoredPosition = defaultJoyPos;

        GameObject joyHandle = CreatePanel(joyBase.transform, "Handle", new Color(0.9f, 0.95f, 1f, 0.72f));
        RectTransform handleRt = joyHandle.GetComponent<RectTransform>();
        handleRt.sizeDelta = new Vector2(110, 110);
        handleRt.anchoredPosition = Vector2.zero;

        _joystick = joyBase.AddComponent<VirtualJoystickWidget>();
        _joystick.Init(joyRt, handleRt, 95f);
        RegisterDraggable(joyBase, "HUD_Joystick", defaultJoyPos);

        // 5. Movable Attack Button (Bottom-Right)
        Vector2 defaultAtkPos = new Vector2(740, -330);
        GameObject atkObj = CreateActionButton(canvasObj.transform, "HUD_Attack", "SALDIR", font, 30,
            new Color(0.78f, 0.18f, 0.18f, 0.88f), defaultAtkPos, new Vector2(190, 190),
            new Vector2(0.5f, 0.5f), OnAttackClicked);
        RegisterDraggable(atkObj, "HUD_Attack", defaultAtkPos);

        // 6. Movable Inventory Button
        Vector2 defaultInvPos = new Vector2(530, -390);
        GameObject invObj = CreateActionButton(canvasObj.transform, "HUD_Inventory", "CANTA", font, 24,
            new Color(0.22f, 0.45f, 0.75f, 0.88f), defaultInvPos, new Vector2(145, 110),
            new Vector2(0.5f, 0.5f), OnInventoryClicked);
        RegisterDraggable(invObj, "HUD_Inventory", defaultInvPos);

        // 7. Movable GM Button (Visible when Host / GM)
        Vector2 defaultGmPos = new Vector2(740, -145);
        _gmButtonObj = CreateActionButton(canvasObj.transform, "HUD_GM", "GM", font, 28,
            new Color(0.85f, 0.62f, 0.12f, 0.92f), defaultGmPos, new Vector2(130, 100),
            new Vector2(0.5f, 0.5f), OnGmClicked);
        RegisterDraggable(_gmButtonObj, "HUD_GM", defaultGmPos);

        bool showGm = GameNetworkManager.Instance == null || GameNetworkManager.Instance.IsGM;
        _gmButtonObj.SetActive(showGm);

        // 8. GM & Inventory Panel Controller
        _gmPanel = canvasObj.AddComponent<GMPanelUI>();
        _gmPanel.Init(canvasObj.transform, font);

        RefreshTopInfo();
    }

    private void RegisterDraggable(GameObject go, string prefKey, Vector2 defaultPos)
    {
        DraggableHudItem drag = go.AddComponent<DraggableHudItem>();
        drag.Init(prefKey, defaultPos);
        drag.LoadSavedPosition();
        _draggableItems.Add(drag);
    }

    private void ToggleEditMode()
    {
        IsEditingHud = !IsEditingHud;
        if (_editBanner != null) _editBanner.SetActive(IsEditingHud);
        foreach (var item in _draggableItems)
        {
            item.SetEditVisual(IsEditingHud);
        }
    }

    private void SaveAndCloseEditMode()
    {
        foreach (var item in _draggableItems)
        {
            item.SavePosition();
            item.SetEditVisual(false);
        }
        PlayerPrefs.Save();
        IsEditingHud = false;
        if (_editBanner != null) _editBanner.SetActive(false);
    }

    private void ResetAllPositions()
    {
        foreach (var item in _draggableItems)
        {
            item.ResetToDefault();
        }
        PlayerPrefs.Save();
    }

    private void OnAttackClicked()
    {
        if (IsEditingHud) return;
        PlayerMovement pm = FindFirstObjectByType<PlayerMovement>();
        if (pm != null)
        {
            pm.TriggerAttack();
        }
    }

    private void OnInventoryClicked()
    {
        if (IsEditingHud) return;
        if (_gmPanel != null) _gmPanel.ToggleInventory();
    }

    private void OnGmClicked()
    {
        if (IsEditingHud) return;
        if (_gmPanel != null) _gmPanel.ToggleGmPanel();
    }

    public void RefreshTopInfo()
    {
        if (_topInfoText == null) return;

        string charLine = "Karakter";
        if (GameNetworkManager.Instance != null && GameNetworkManager.Instance.IsLocalOrLanMode)
        {
            var ch = LocalSaveManager.GetCharacter(GameNetworkManager.Instance.ActiveLocalSlot);
            if (ch != null)
            {
                string gmTag = GameNetworkManager.Instance.IsGM ? "[GM] " : "";
                charLine = $"{gmTag}{ch.charName} (Lv.{ch.level}) | Yang: {ch.yang:N0} | EP: {ch.ep:N0}";
            }
        }

        string netLine = "Offline";
        if (LanWorldHostClient.Instance != null && !string.IsNullOrEmpty(LanWorldHostClient.Instance.StatusMessage))
        {
            netLine = LanWorldHostClient.Instance.StatusMessage;
        }

        _topInfoText.text = $"{charLine}\n{netLine}";
    }

    public static GameObject CreatePanel(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        return go;
    }

    public static Text CreateText(Transform parent, string name, string content, Font font, int size, Color color,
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

    public static GameObject CreateActionButton(Transform parent, string name, string label, Font font, int size,
        Color bgColor, Vector2 pos, Vector2 dims, Vector2 anchor, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = CreatePanel(parent, name, bgColor);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = dims;

        Button btn = go.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        CreateText(go.transform, "Label", label, font, size, Color.white, Vector2.zero, dims, TextAnchor.MiddleCenter);
        return go;
    }
}

public class VirtualJoystickWidget : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public Vector2 Direction { get; private set; }

    private RectTransform _bg;
    private RectTransform _handle;
    private float _radius = 95f;
    private int _activePointerId = -999;

    public void Init(RectTransform bg, RectTransform handle, float radius)
    {
        _bg = bg;
        _handle = handle;
        _radius = radius;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (MobileControlsHUD.IsEditingHud) return;
        _activePointerId = eventData.pointerId;
        MobileControlsHUD.RegisterUiPointer(eventData.pointerId);
        OnDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (MobileControlsHUD.IsEditingHud) return;
        if (_activePointerId != eventData.pointerId) return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_bg, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
        {
            Vector2 clamped = Vector2.ClampMagnitude(localPoint, _radius);
            _handle.anchoredPosition = clamped;
            Direction = clamped / _radius;
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (_activePointerId == eventData.pointerId)
        {
            _activePointerId = -999;
            MobileControlsHUD.UnregisterUiPointer(eventData.pointerId);
            Direction = Vector2.zero;
            if (_handle != null) _handle.anchoredPosition = Vector2.zero;
        }
    }
}

public class DraggableHudItem : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    private string _prefKey;
    private Vector2 _defaultPos;
    private RectTransform _rt;
    private Outline _outline;
    private Vector2 _dragOffset;
    private Canvas _rootCanvas;

    public void Init(string prefKey, Vector2 defaultPos)
    {
        _prefKey = prefKey;
        _defaultPos = defaultPos;
        _rt = GetComponent<RectTransform>();
        _rootCanvas = GetComponentInParent<Canvas>();
        _outline = gameObject.AddComponent<Outline>();
        _outline.effectColor = new Color(1f, 0.85f, 0.1f, 0.95f);
        _outline.effectDistance = new Vector2(4, -4);
        _outline.enabled = false;
    }

    public void SetEditVisual(bool editing)
    {
        if (_outline != null) _outline.enabled = editing;
    }

    public void LoadSavedPosition()
    {
        if (PlayerPrefs.HasKey(_prefKey + "_X") && PlayerPrefs.HasKey(_prefKey + "_Y"))
        {
            float x = PlayerPrefs.GetFloat(_prefKey + "_X");
            float y = PlayerPrefs.GetFloat(_prefKey + "_Y");
            _rt.anchoredPosition = new Vector2(x, y);
        }
        else
        {
            _rt.anchoredPosition = _defaultPos;
        }
    }

    public void SavePosition()
    {
        PlayerPrefs.SetFloat(_prefKey + "_X", _rt.anchoredPosition.x);
        PlayerPrefs.SetFloat(_prefKey + "_Y", _rt.anchoredPosition.y);
    }

    public void ResetToDefault()
    {
        PlayerPrefs.DeleteKey(_prefKey + "_X");
        PlayerPrefs.DeleteKey(_prefKey + "_Y");
        _rt.anchoredPosition = _defaultPos;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!MobileControlsHUD.IsEditingHud) return;
        MobileControlsHUD.RegisterUiPointer(eventData.pointerId);
        RectTransform parentRt = _rt.parent as RectTransform;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, eventData.position, eventData.pressEventCamera, out Vector2 localPt))
        {
            _dragOffset = _rt.anchoredPosition - localPt;
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!MobileControlsHUD.IsEditingHud) return;
        RectTransform parentRt = _rt.parent as RectTransform;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, eventData.position, eventData.pressEventCamera, out Vector2 localPt))
        {
            Vector2 next = localPt + _dragOffset;
            next.x = Mathf.Clamp(next.x, -900f, 900f);
            next.y = Mathf.Clamp(next.y, -480f, 440f);
            _rt.anchoredPosition = next;
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        MobileControlsHUD.UnregisterUiPointer(eventData.pointerId);
    }
}
