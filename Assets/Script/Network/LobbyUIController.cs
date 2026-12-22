using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Metin2Unity;

public class LobbyUIController : MonoBehaviour
{
    [Header("Panels")]
    public GameObject loginPanel;
    public GameObject selectPanel;
    public GameObject createPanel;

    [Header("Login Fields")]
    public TMP_InputField usernameInput;
    public TMP_InputField passwordInput;
    public TMP_Text loginStatusText;

    [Header("Character Selection Panel Slots")]
    public GameObject[] slotContainers; // 5 slot GameObjects
    public TMP_Text[] slotNameTexts;        // 5 Text fields for names
    public TMP_Text[] slotDetailsTexts;     // 5 Text fields for Level/Job
    public Button[] slotSelectButtons;  // 5 select buttons
    public Button[] slotCreateButtons;  // 5 create buttons
    public Button enterGameButton;

    [Header("Character Creation Fields")]
    public TMP_InputField charNameInput;
    public TMP_Dropdown classDropdown; // Warrior=0, Assassin=1, Sura=2, Mage=3
    public TMP_Text createStatusText;

    private TSimplePlayer[] _characterSlots = new TSimplePlayer[5];
    private int _selectedSlot = -1;
    private byte _currentCreationSlot = 0;

    private void Start()
    {
        // Show only Login Panel on start
        ShowPanel(loginPanel);

        // Register to GameNetworkManager events
        if (GameNetworkManager.Instance != null)
        {
            GameNetworkManager.Instance.OnLoginSuccessEvent += OnLoginSuccess;
            GameNetworkManager.Instance.OnLoginFailureEvent += OnLoginFailure;
            GameNetworkManager.Instance.OnCharacterCreateSuccessEvent += OnCharacterCreateSuccess;
            GameNetworkManager.Instance.OnCharacterCreateFailureEvent += OnCharacterCreateFailure;
        }
    }

    private void OnDestroy()
    {
        // Unregister events
        if (GameNetworkManager.Instance != null)
        {
            GameNetworkManager.Instance.OnLoginSuccessEvent -= OnLoginSuccess;
            GameNetworkManager.Instance.OnLoginFailureEvent -= OnLoginFailure;
            GameNetworkManager.Instance.OnCharacterCreateSuccessEvent -= OnCharacterCreateSuccess;
            GameNetworkManager.Instance.OnCharacterCreateFailureEvent -= OnCharacterCreateFailure;
        }
    }

    private void ShowPanel(GameObject panelToShow)
    {
        if (loginPanel != null) loginPanel.SetActive(loginPanel == panelToShow);
        if (selectPanel != null) selectPanel.SetActive(selectPanel == panelToShow);
        if (createPanel != null) createPanel.SetActive(createPanel == panelToShow);
    }

    // Call this from "Login" Button OnClick
    public void OnLoginButtonClicked()
    {
        if (GameNetworkManager.Instance == null) return;

        if (usernameInput != null && !string.IsNullOrEmpty(usernameInput.text))
        {
            GameNetworkManager.Instance.username = usernameInput.text;
        }
        if (passwordInput != null && !string.IsNullOrEmpty(passwordInput.text))
        {
            GameNetworkManager.Instance.password = passwordInput.text;
        }

        if (loginStatusText != null) loginStatusText.text = "Connecting to Server...";
        GameNetworkManager.Instance.ConnectAndLogin();
    }

    private void OnLoginSuccess(TSimplePlayer[] players)
    {
        _characterSlots = players;
        _selectedSlot = -1;
        if (enterGameButton != null) enterGameButton.interactable = false;

        if (loginStatusText != null) loginStatusText.text = "Login Success!";
        ShowPanel(selectPanel);
        UpdateCharacterSlotsUI();
    }

    private void OnLoginFailure(string reason)
    {
        if (loginStatusText != null) loginStatusText.text = $"Login Failed: {reason}";
    }

    private void UpdateCharacterSlotsUI()
    {
        for (int i = 0; i < 5; i++)
        {
            if (i >= _characterSlots.Length) break;
            
            TSimplePlayer player = _characterSlots[i];
            bool hasChar = player.dwID != 0;

            if (slotContainers != null && slotContainers.Length > i && slotContainers[i] != null)
            {
                slotContainers[i].SetActive(true);
            }

            if (slotNameTexts != null && slotNameTexts.Length > i && slotNameTexts[i] != null)
            {
                slotNameTexts[i].text = hasChar ? player.szName : "Empty Slot";
            }

            if (slotDetailsTexts != null && slotDetailsTexts.Length > i && slotDetailsTexts[i] != null)
            {
                slotDetailsTexts[i].text = hasChar ? $"Lv {player.byLevel} {GetClassName(player.byJob)}" : "";
            }

            if (slotSelectButtons != null && slotSelectButtons.Length > i && slotSelectButtons[i] != null)
            {
                slotSelectButtons[i].gameObject.SetActive(hasChar);
            }

            if (slotCreateButtons != null && slotCreateButtons.Length > i && slotCreateButtons[i] != null)
            {
                slotCreateButtons[i].gameObject.SetActive(!hasChar);
            }
        }
    }

    // Call this when clicking "Select" button on a character slot
    public void OnSelectSlotClicked(int slotIndex)
    {
        _selectedSlot = slotIndex;
        Debug.Log($"[UI] Selected character slot: {slotIndex}");

        // Enable enter game button
        if (enterGameButton != null) enterGameButton.interactable = true;
    }

    // Call this when clicking "Create" button on an empty slot
    public void OnCreateSlotClicked(int slotIndex)
    {
        _currentCreationSlot = (byte)slotIndex;
        if (createStatusText != null) createStatusText.text = "";
        if (charNameInput != null) charNameInput.text = "";
        ShowPanel(createPanel);
    }

    // Call this from "Submit Create" Button inside Creation Panel
    public void OnSubmitCreationClicked()
    {
        if (charNameInput == null) return;
        
        string charName = charNameInput.text.Trim();
        if (string.IsNullOrEmpty(charName))
        {
            if (createStatusText != null) createStatusText.text = "Name cannot be empty!";
            return;
        }

        ushort job = 0;
        if (classDropdown != null)
        {
            job = (ushort)classDropdown.value; // Warrior=0, Assassin=1, Sura=2, Mage=3
        }

        if (createStatusText != null) createStatusText.text = "Creating character...";
        GameNetworkManager.Instance.SendCharacterCreate(_currentCreationSlot, charName, job);
    }

    // Call this from "Cancel" Button inside Creation Panel
    public void OnCancelCreationClicked()
    {
        ShowPanel(selectPanel);
    }

    private void OnCharacterCreateSuccess(byte slotIndex, TSimplePlayer player)
    {
        if (createStatusText != null) createStatusText.text = "Character Created successfully!";
        
        if (slotIndex < _characterSlots.Length)
        {
            _characterSlots[slotIndex] = player;
        }
        
        UpdateCharacterSlotsUI();
        ShowPanel(selectPanel);
    }

    private void OnCharacterCreateFailure(byte errorType)
    {
        if (createStatusText != null) createStatusText.text = $"Creation failed! Error code: {errorType}";
    }

    // Call this from "Enter Game" Button
    public void OnEnterGameClicked()
    {
        if (_selectedSlot == -1) return;

        // Send character select request, the network manager will automatically send enter game when the server transitions to Phase_Loading
        GameNetworkManager.Instance.SendCharacterSelect((byte)_selectedSlot);
    }

    private string GetClassName(byte job)
    {
        switch (job)
        {
            case 0: return "Warrior";
            case 1: return "Assassin";
            case 2: return "Sura";
            case 3: return "Mage";
            default: return "Unknown";
        }
    }
}
