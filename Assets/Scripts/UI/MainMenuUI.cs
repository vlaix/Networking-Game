using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Controls the Main Menu, Host/Join numeric PIN room login panels, and compact in-game Room HUD.
/// </summary>
public class MainMenuUI : MonoBehaviour
{
    private static readonly Color InfoBannerColor = new Color(0.118f, 0.227f, 0.373f, 0.95f);
    private static readonly Color ErrorBannerColor = new Color(0.498f, 0.114f, 0.114f, 0.95f);
    private static readonly Color SuccessBannerColor = new Color(0.067f, 0.353f, 0.231f, 0.95f);
    private static readonly Color InfoTextColor = new Color(0.749f, 0.859f, 0.996f, 1f);
    private static readonly Color ErrorTextColor = new Color(0.996f, 0.886f, 0.886f, 1f);
    private static readonly Color SuccessTextColor = new Color(0.655f, 0.953f, 0.816f, 1f);
    private static readonly Color HostFeedbackColor = new Color(0.431f, 0.906f, 0.718f, 1f);

    [Header("Panels")]
    [SerializeField] private GameObject menuBackdrop;
    [SerializeField] private GameObject authPanel;
    [SerializeField] private GameObject homePanel;
    [SerializeField] private GameObject hostPanel;
    [SerializeField] private GameObject joinPanel;
    [SerializeField] private GameObject roomHudPanel;
    [SerializeField] private GameObject leaderboardPanel;

    [Header("Auth Controls")]
    [SerializeField] private TMP_InputField authUsernameInput;
    [SerializeField] private TMP_InputField authPasswordInput;
    [SerializeField] private UnityEngine.UI.Button loginButton;
    [SerializeField] private UnityEngine.UI.Button registerButton;
    [SerializeField] private TextMeshProUGUI authFeedbackText;
    [SerializeField] private UnityEngine.UI.Image authFeedbackBanner;

    [Header("Account Status (Home)")]
    [SerializeField] private TextMeshProUGUI homeAccountText;
    [SerializeField] private UnityEngine.UI.Button logoutButton;

    [Header("Home Controls")]
    [SerializeField] private UnityEngine.UI.Button openHostButton;
    [SerializeField] private UnityEngine.UI.Button openJoinButton;
    [SerializeField] private UnityEngine.UI.Button openLeaderboardButton;
    [SerializeField] private UnityEngine.UI.Button quitAppButton;

    [Header("Host Controls")]
    [SerializeField] private TMP_InputField hostPinInput;
    [SerializeField] private UnityEngine.UI.Button generatePinButton;
    [SerializeField] private UnityEngine.UI.Button startHostButton;
    [SerializeField] private UnityEngine.UI.Button hostBackButton;
    [SerializeField] private TextMeshProUGUI hostFeedbackText;

    [Header("Join Controls")]
    [SerializeField] private TMP_InputField joinIpInput;
    [SerializeField] private TMP_InputField joinPinInput;
    [SerializeField] private UnityEngine.UI.Button startJoinButton;
    [SerializeField] private UnityEngine.UI.Button joinBackButton;
    [SerializeField] private TextMeshProUGUI joinFeedbackText;
    [SerializeField] private UnityEngine.UI.Image joinFeedbackBanner;

    [Header("In-Game Room HUD")]
    [SerializeField] private TextMeshProUGUI roomHudText;
    [SerializeField] private UnityEngine.UI.Button leaveRoomButton;

    [Header("Optional Audio Hooks")]
    [SerializeField] private AudioSource uiAudioSource;
    [SerializeField] private AudioClip buttonClickClip;

    private RoomPinAuthenticator cachedAuthenticator;
    private bool isConnectingAsClient;
    private bool authRejectedThisAttempt;
    private bool isLeavingRoom;

    private void Awake()
    {
        ConfigurePinInput(hostPinInput);
        ConfigurePinInput(joinPinInput);

        if (loginButton != null) loginButton.onClick.AddListener(OnLoginClicked);
        if (registerButton != null) registerButton.onClick.AddListener(OnRegisterClicked);
        if (logoutButton != null) logoutButton.onClick.AddListener(OnLogoutClicked);

        if (openHostButton != null) openHostButton.onClick.AddListener(OnOpenHostClicked);
        if (openJoinButton != null) openJoinButton.onClick.AddListener(OnOpenJoinClicked);
        if (openLeaderboardButton != null) openLeaderboardButton.onClick.AddListener(OnOpenLeaderboardClicked);
        if (quitAppButton != null) quitAppButton.onClick.AddListener(OnQuitAppClicked);

        if (generatePinButton != null) generatePinButton.onClick.AddListener(OnGeneratePinClicked);
        if (startHostButton != null) startHostButton.onClick.AddListener(OnStartHostClicked);
        if (hostBackButton != null) hostBackButton.onClick.AddListener(OnBackToHomeClicked);

        if (startJoinButton != null) startJoinButton.onClick.AddListener(OnStartJoinClicked);
        if (joinBackButton != null) joinBackButton.onClick.AddListener(OnBackToHomeClicked);

        if (leaveRoomButton != null) leaveRoomButton.onClick.AddListener(OnLeaveRoomClicked);
    }

    private void Start()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        SubscribeNetworkEvents();

        RoomPinAuthenticator auth = GetAuthenticator();
        if (NetworkServer.active || NetworkClient.isConnected)
        {
            string activePin = auth != null
                ? (NetworkServer.active ? auth.serverRoomPin : auth.clientRoomPin)
                : string.Empty;
            ShowInGameHud(NetworkServer.active, activePin);
        }
        else if (authPanel != null && !AuthManager.IsLoggedIn)
        {
            ShowAuthScreen();
        }
        else
        {
            ShowHomeScreen();
        }
    }

    private void OnDestroy()
    {
        if (loginButton != null) loginButton.onClick.RemoveListener(OnLoginClicked);
        if (registerButton != null) registerButton.onClick.RemoveListener(OnRegisterClicked);
        if (logoutButton != null) logoutButton.onClick.RemoveListener(OnLogoutClicked);

        if (openHostButton != null) openHostButton.onClick.RemoveListener(OnOpenHostClicked);
        if (openJoinButton != null) openJoinButton.onClick.RemoveListener(OnOpenJoinClicked);
        if (openLeaderboardButton != null) openLeaderboardButton.onClick.RemoveListener(OnOpenLeaderboardClicked);
        if (quitAppButton != null) quitAppButton.onClick.RemoveListener(OnQuitAppClicked);

        if (generatePinButton != null) generatePinButton.onClick.RemoveListener(OnGeneratePinClicked);
        if (startHostButton != null) startHostButton.onClick.RemoveListener(OnStartHostClicked);
        if (hostBackButton != null) hostBackButton.onClick.RemoveListener(OnBackToHomeClicked);

        if (startJoinButton != null) startJoinButton.onClick.RemoveListener(OnStartJoinClicked);
        if (joinBackButton != null) joinBackButton.onClick.RemoveListener(OnBackToHomeClicked);

        if (leaveRoomButton != null) leaveRoomButton.onClick.RemoveListener(OnLeaveRoomClicked);

        UnsubscribeNetworkEvents();
    }

    public void ShowAuthScreen()
    {
        isConnectingAsClient = false;
        authRejectedThisAttempt = false;
        SetAuthControlsInteractable(true);

        if (menuBackdrop != null) menuBackdrop.SetActive(true);
        if (authPanel != null) authPanel.SetActive(true);
        if (homePanel != null) homePanel.SetActive(false);
        if (hostPanel != null) hostPanel.SetActive(false);
        if (joinPanel != null) joinPanel.SetActive(false);
        if (roomHudPanel != null) roomHudPanel.SetActive(false);

        ClearAuthFeedback();
    }

    public void ShowHomeScreen()
    {
        isConnectingAsClient = false;
        authRejectedThisAttempt = false;
        SetJoinControlsInteractable(true);

        if (menuBackdrop != null) menuBackdrop.SetActive(true);
        if (authPanel != null) authPanel.SetActive(false);
        if (homePanel != null) homePanel.SetActive(true);
        if (hostPanel != null) hostPanel.SetActive(false);
        if (joinPanel != null) joinPanel.SetActive(false);
        if (roomHudPanel != null) roomHudPanel.SetActive(false);

        UpdateHomeAccountLabel();
    }

    public void ShowHostPanel()
    {
        if (menuBackdrop != null) menuBackdrop.SetActive(true);
        if (authPanel != null) authPanel.SetActive(false);
        if (homePanel != null) homePanel.SetActive(false);
        if (hostPanel != null) hostPanel.SetActive(true);
        if (joinPanel != null) joinPanel.SetActive(false);
        if (roomHudPanel != null) roomHudPanel.SetActive(false);

        if (hostPinInput != null && string.IsNullOrWhiteSpace(hostPinInput.text))
        {
            hostPinInput.text = RoomPinAuthenticator.GenerateRandomPin();
        }

        if (hostFeedbackText != null)
        {
            hostFeedbackText.text = string.Empty;
        }
    }

    public void ShowJoinPanel()
    {
        isConnectingAsClient = false;
        authRejectedThisAttempt = false;
        SetJoinControlsInteractable(true);

        if (menuBackdrop != null) menuBackdrop.SetActive(true);
        if (authPanel != null) authPanel.SetActive(false);
        if (homePanel != null) homePanel.SetActive(false);
        if (hostPanel != null) hostPanel.SetActive(false);
        if (joinPanel != null) joinPanel.SetActive(true);
        if (roomHudPanel != null) roomHudPanel.SetActive(false);

        if (joinIpInput != null && string.IsNullOrWhiteSpace(joinIpInput.text))
        {
            joinIpInput.text = "localhost";
        }

        ClearJoinFeedback();
    }

    public void ShowInGameHud(bool isHost, string roomPin)
    {
        if (menuBackdrop != null) menuBackdrop.SetActive(false);
        if (authPanel != null) authPanel.SetActive(false);
        if (homePanel != null) homePanel.SetActive(false);
        if (hostPanel != null) hostPanel.SetActive(false);
        if (joinPanel != null) joinPanel.SetActive(false);
        if (roomHudPanel != null) roomHudPanel.SetActive(true);

        if (roomHudText != null)
        {
            string roleLabel = isHost ? "HOST" : "CLIENT";
            string sceneName = SceneManager.GetActiveScene().name;
            string levelTag = sceneName == "Level2" ? "L2" : (sceneName == "Level3" ? "L3" : "L1");
            string safePin = string.IsNullOrEmpty(roomPin) ? "------" : roomPin;
            string userPrefix = AuthManager.IsLoggedIn ? $"{AuthManager.CurrentUsername} • " : string.Empty;
            roomHudText.text = $"{userPrefix}{roleLabel} • {levelTag} • PIN: <color=#F59E0B>{safePin}</color>";
        }
    }

    public void ShowJoinError(string message)
    {
        if (menuBackdrop != null) menuBackdrop.SetActive(true);
        if (authPanel != null) authPanel.SetActive(false);
        if (homePanel != null) homePanel.SetActive(false);
        if (hostPanel != null) hostPanel.SetActive(false);
        if (joinPanel != null) joinPanel.SetActive(true);
        if (roomHudPanel != null) roomHudPanel.SetActive(false);

        SetJoinControlsInteractable(true);
        SetJoinBanner(message, isError: true);
    }

    public void ShowJoinStatus(string message)
    {
        SetJoinBanner(message, isError: false);
    }

    public void StartHostWithPin(string pin)
    {
        string trimmedPin = pin != null ? pin.Trim() : string.Empty;
        if (!RoomPinAuthenticator.IsValidPin(trimmedPin))
        {
            if (hostFeedbackText != null)
            {
                hostFeedbackText.color = ErrorTextColor;
                hostFeedbackText.text = "Password room harus 4 sampai 6 angka.";
            }
            return;
        }

        if (NetworkManager.singleton == null)
        {
            if (hostFeedbackText != null)
            {
                hostFeedbackText.color = ErrorTextColor;
                hostFeedbackText.text = "NetworkManager tidak ditemukan di scene.";
            }
            return;
        }

        RoomPinAuthenticator auth = GetAuthenticator();
        if (auth != null)
        {
            auth.serverRoomPin = trimmedPin;
            auth.clientRoomPin = trimmedPin;
        }

        if (hostPinInput != null)
        {
            hostPinInput.text = trimmedPin;
        }

        isLeavingRoom = false;
        NetworkManager.singleton.StartHost();
        ShowInGameHud(true, trimmedPin);
    }

    private void OnOpenHostClicked()
    {
        PlayClickSound();
        ShowHostPanel();
    }

    private void OnOpenJoinClicked()
    {
        PlayClickSound();
        ShowJoinPanel();
    }

    private void OnBackToHomeClicked()
    {
        PlayClickSound();
        if (NetworkClient.isConnected || NetworkClient.active)
        {
            NetworkManager.singleton?.StopClient();
        }
        ShowHomeScreen();
    }

    private void OnGeneratePinClicked()
    {
        PlayClickSound();
        string newPin = RoomPinAuthenticator.GenerateRandomPin();
        if (hostPinInput != null)
        {
            hostPinInput.text = newPin;
        }

        if (hostFeedbackText != null)
        {
            hostFeedbackText.color = HostFeedbackColor;
            hostFeedbackText.text = $"PIN baru dibuat: {newPin}";
        }
    }

    private void OnStartHostClicked()
    {
        PlayClickSound();
        string pin = hostPinInput != null ? hostPinInput.text : string.Empty;
        StartHostWithPin(pin);
    }

    private void OnStartJoinClicked()
    {
        PlayClickSound();

        string ip = joinIpInput != null ? joinIpInput.text.Trim() : string.Empty;
        if (string.IsNullOrEmpty(ip))
        {
            ip = "localhost";
            if (joinIpInput != null) joinIpInput.text = ip;
        }

        string pin = joinPinInput != null ? joinPinInput.text.Trim() : string.Empty;
        if (!RoomPinAuthenticator.IsValidPin(pin))
        {
            ShowJoinError("Masukkan password angka 4 sampai 6 digit dari Host.");
            return;
        }

        if (NetworkManager.singleton == null)
        {
            ShowJoinError("NetworkManager tidak ditemukan di scene.");
            return;
        }

        RoomPinAuthenticator auth = GetAuthenticator();
        if (auth != null)
        {
            auth.clientRoomPin = pin;
        }

        NetworkManager.singleton.networkAddress = ip;
        isConnectingAsClient = true;
        authRejectedThisAttempt = false;
        isLeavingRoom = false;

        SetJoinControlsInteractable(false);
        ShowJoinStatus("Menghubungkan & memverifikasi PIN...");
        NetworkManager.singleton.StartClient();
    }

    private void OnOpenLeaderboardClicked()
    {
        PlayClickSound();
        if (leaderboardPanel == null) return;

        leaderboardPanel.SetActive(true);
        leaderboardPanel.transform.SetAsLastSibling();
        leaderboardPanel.GetComponent<LeaderboardManager>()?.FetchLeaderboard();
    }

    private void OnLeaveRoomClicked()
    {
        PlayClickSound();
        isLeavingRoom = true;
        isConnectingAsClient = false;

        if (NetworkManager.singleton != null)
        {
            if (NetworkServer.active && NetworkClient.isConnected)
            {
                NetworkManager.singleton.StopHost();
            }
            else if (NetworkClient.isConnected || NetworkClient.active)
            {
                NetworkManager.singleton.StopClient();
            }
            else if (NetworkServer.active)
            {
                NetworkManager.singleton.StopServer();
            }
        }

        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void OnQuitAppClicked()
    {
        PlayClickSound();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void HandleClientAuthSuccess()
    {
        isConnectingAsClient = false;
        authRejectedThisAttempt = false;
        SetJoinControlsInteractable(true);

        RoomPinAuthenticator auth = GetAuthenticator();
        string activePin = auth != null
            ? (NetworkServer.active ? auth.serverRoomPin : auth.clientRoomPin)
            : string.Empty;
        ShowInGameHud(NetworkServer.active, activePin);
    }

    private void HandleClientAuthFailed(string reason)
    {
        isConnectingAsClient = false;
        authRejectedThisAttempt = true;
        ShowJoinError(reason);
    }

    private void HandleClientDisconnected()
    {
        if (isLeavingRoom) return;

        if (authRejectedThisAttempt)
        {
            authRejectedThisAttempt = false;
            return;
        }

        if (isConnectingAsClient)
        {
            isConnectingAsClient = false;
            ShowJoinError("Gagal terhubung ke Host. Pastikan Host aktif dan alamat IP benar.");
            return;
        }

        if (!NetworkServer.active)
        {
            ShowHomeScreen();
        }
    }

    private void SubscribeNetworkEvents()
    {
        RoomPinAuthenticator auth = GetAuthenticator();
        if (auth != null)
        {
            auth.OnClientAuthSuccess -= HandleClientAuthSuccess;
            auth.OnClientAuthFailed -= HandleClientAuthFailed;
            auth.OnClientAuthSuccess += HandleClientAuthSuccess;
            auth.OnClientAuthFailed += HandleClientAuthFailed;
        }

        NetworkClient.OnDisconnectedEvent -= HandleClientDisconnected;
        NetworkClient.OnDisconnectedEvent += HandleClientDisconnected;
    }

    private void UnsubscribeNetworkEvents()
    {
        if (cachedAuthenticator != null)
        {
            cachedAuthenticator.OnClientAuthSuccess -= HandleClientAuthSuccess;
            cachedAuthenticator.OnClientAuthFailed -= HandleClientAuthFailed;
        }

        NetworkClient.OnDisconnectedEvent -= HandleClientDisconnected;
    }

    private RoomPinAuthenticator GetAuthenticator()
    {
        if (cachedAuthenticator == null && NetworkManager.singleton != null)
        {
            cachedAuthenticator = NetworkManager.singleton.authenticator as RoomPinAuthenticator;
        }

        if (cachedAuthenticator == null)
        {
            cachedAuthenticator = FindAnyObjectByType<RoomPinAuthenticator>();
        }

        return cachedAuthenticator;
    }

    private static void ConfigurePinInput(TMP_InputField inputField)
    {
        if (inputField == null) return;
        inputField.contentType = TMP_InputField.ContentType.IntegerNumber;
        inputField.characterLimit = 6;
    }

    private void OnLoginClicked()
    {
        PlayClickSound();
        string username = authUsernameInput != null ? authUsernameInput.text.Trim() : string.Empty;
        string password = authPasswordInput != null ? authPasswordInput.text : string.Empty;

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            SetAuthBanner("Username dan password wajib diisi!", isError: true, isSuccess: false);
            return;
        }

        AuthManager authMgr = AuthManager.Instance != null ? AuthManager.Instance : FindAnyObjectByType<AuthManager>();
        if (authMgr == null)
        {
            SetAuthBanner("AuthManager tidak ditemukan di scene.", isError: true, isSuccess: false);
            return;
        }

        SetAuthControlsInteractable(false);
        SetAuthBanner("Memverifikasi login ke server...", isError: false, isSuccess: false);

        authMgr.Login(username, password, (success, msg) =>
        {
            SetAuthControlsInteractable(true);
            if (success)
            {
                ShowHomeScreen();
            }
            else
            {
                SetAuthBanner(msg, isError: true, isSuccess: false);
            }
        });
    }

    private void OnRegisterClicked()
    {
        PlayClickSound();
        string username = authUsernameInput != null ? authUsernameInput.text.Trim() : string.Empty;
        string password = authPasswordInput != null ? authPasswordInput.text : string.Empty;

        if (username.Length < 3 || password.Length < 4)
        {
            SetAuthBanner("Username min. 3 karakter dan password min. 4 karakter!", isError: true, isSuccess: false);
            return;
        }

        AuthManager authMgr = AuthManager.Instance != null ? AuthManager.Instance : FindAnyObjectByType<AuthManager>();
        if (authMgr == null)
        {
            SetAuthBanner("AuthManager tidak ditemukan di scene.", isError: true, isSuccess: false);
            return;
        }

        SetAuthControlsInteractable(false);
        SetAuthBanner("Mendaftarkan akun baru...", isError: false, isSuccess: false);

        authMgr.Register(username, password, (success, msg) =>
        {
            SetAuthControlsInteractable(true);
            SetAuthBanner(msg, isError: !success, isSuccess: success);
        });
    }

    private void OnLogoutClicked()
    {
        PlayClickSound();
        AuthManager authMgr = AuthManager.Instance != null ? AuthManager.Instance : FindAnyObjectByType<AuthManager>();
        if (authMgr != null)
        {
            authMgr.Logout();
        }
        if (authPasswordInput != null) authPasswordInput.text = string.Empty;
        ShowAuthScreen();
    }

    private void UpdateHomeAccountLabel()
    {
        if (homeAccountText != null)
        {
            homeAccountText.text = AuthManager.IsLoggedIn
                ? $"Akun: <color=#38BDF8>{AuthManager.CurrentUsername}</color>"
                : "Akun: Guest";
        }
        if (logoutButton != null)
        {
            logoutButton.gameObject.SetActive(AuthManager.IsLoggedIn);
        }
    }

    private void SetAuthControlsInteractable(bool interactable)
    {
        if (loginButton != null) loginButton.interactable = interactable;
        if (registerButton != null) registerButton.interactable = interactable;
        if (authUsernameInput != null) authUsernameInput.interactable = interactable;
        if (authPasswordInput != null) authPasswordInput.interactable = interactable;
    }

    private void ClearAuthFeedback()
    {
        if (authFeedbackText != null) authFeedbackText.text = string.Empty;
        if (authFeedbackBanner != null) authFeedbackBanner.gameObject.SetActive(false);
    }

    private void SetAuthBanner(string message, bool isError, bool isSuccess)
    {
        if (authFeedbackBanner != null)
        {
            authFeedbackBanner.gameObject.SetActive(true);
            authFeedbackBanner.color = isError
                ? ErrorBannerColor
                : (isSuccess ? SuccessBannerColor : InfoBannerColor);
        }

        if (authFeedbackText != null)
        {
            authFeedbackText.color = isError
                ? ErrorTextColor
                : (isSuccess ? SuccessTextColor : InfoTextColor);
            authFeedbackText.text = message;
        }
    }

    private void SetJoinControlsInteractable(bool interactable)
    {
        if (startJoinButton != null) startJoinButton.interactable = interactable;
        if (joinIpInput != null) joinIpInput.interactable = interactable;
        if (joinPinInput != null) joinPinInput.interactable = interactable;
    }

    private void ClearJoinFeedback()
    {
        if (joinFeedbackText != null) joinFeedbackText.text = string.Empty;
        if (joinFeedbackBanner != null) joinFeedbackBanner.gameObject.SetActive(false);
    }

    private void SetJoinBanner(string message, bool isError)
    {
        if (joinFeedbackBanner != null)
        {
            joinFeedbackBanner.gameObject.SetActive(true);
            joinFeedbackBanner.color = isError ? ErrorBannerColor : InfoBannerColor;
        }

        if (joinFeedbackText != null)
        {
            joinFeedbackText.color = isError ? ErrorTextColor : InfoTextColor;
            joinFeedbackText.text = message;
        }
    }

    private void PlayClickSound()
    {
        if (uiAudioSource != null && buttonClickClip != null)
        {
            uiAudioSource.PlayOneShot(buttonClickClip);
        }
    }
}
