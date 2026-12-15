using System.Collections;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class PlayerController : NetworkBehaviour
{
    [Header("Platformer Movement Settings")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpForce = 7f;
    [SerializeField] private float rotationSpeed = 720f;

    [Header("UI References")]
    [SerializeField] private Slider healthSlider;
    [SerializeField] private TextMeshProUGUI scoreText; // Digunakan sebagai Teks Timer di layar

    [Header("Character Visuals & Animation")]
    [SerializeField] private GameObject blueModelRoot;
    [SerializeField] private GameObject pinkModelRoot;
    [SerializeField] private Animator blueAnimator;
    [SerializeField] private Animator pinkAnimator;
    [SerializeField] private Material blueMaterial;
    [SerializeField] private Material pinkMaterial;
    [SerializeField] private Transform overheadCanvas;

    [Header("Network Sync Variables")]
    [SyncVar(hook = nameof(OnHealthChanged))]
    public int health = 100;

    // Menyimpan skor/waktu dalam satuan milidetik (integer) agar mudah dikirim ke Backend
    [SyncVar(hook = nameof(OnScoreChanged))]
    public int score = 0;

    [SyncVar(hook = nameof(OnCharacterVariantChanged))]
    public int characterVariant = -1;

    [SyncVar]
    private bool syncedIsWalking = false;

    [SyncVar]
    private bool syncedIsJumping = false;

    [Header("Timer Settings")]
    private float elapsedTime = 0f;
    private bool isTimerRunning = false;
    private bool hasReachedFinish = false;

    private Rigidbody rb;
    private Transform currentCarrier;
    private Vector3 lastCarrierPosition;
    private bool localInitialized;
    private bool isResettingForScene;
    private Animator activeAnimator;
    private bool lastSentWalking;
    private bool lastSentJumping;
    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
    private static readonly int IsJumpingHash = Animator.StringToHash("IsJumping");

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (scoreText != null) scoreText.gameObject.SetActive(false);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    public override void OnStartServer()
    {
        bool isHostPlayer = connectionToClient != null &&
                            (connectionToClient == NetworkServer.localConnection || connectionToClient.connectionId == 0);
        characterVariant = isHostPlayer ? 0 : 1;
        ApplyCharacterVisual(characterVariant);
    }

    public override void OnStartClient()
    {
        ApplyCharacterVisual(ResolveCharacterVariant());
    }

    public override void OnStartLocalPlayer()
    {
        InitializeLocalPlayer();
    }

    private void Start()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (scoreText != null) scoreText.gameObject.SetActive(false);

        ApplyCharacterVisual(ResolveCharacterVariant());

        if (isLocalPlayer)
        {
            InitializeLocalPlayer();
        }

        UpdateHealthUI(health, health);
        UpdateScoreUI(score, score);

        if (!SharedCamera.activePlayers.Contains(transform))
        {
            SharedCamera.activePlayers.Add(transform);
        }
    }

    private void InitializeLocalPlayer()
    {
        if (localInitialized) return;
        localInitialized = true;

        TeleportToSpawn();

        // Gunakan akun hasil login AuthManager; hanya fallback ke User ID 1 jika belum login
        if (!AuthManager.IsLoggedIn && PlayerPrefs.GetInt("ACTIVE_USER_ID", 0) <= 0)
        {
            PlayerPrefs.SetInt("ACTIVE_USER_ID", 1);
        }

        // Mulai timer saat pemain lokal spawn
        ResetAndStartTimer();
        RebindGameOverEvent();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SharedCamera.activePlayers.Remove(transform);

        if (isLocalPlayer && GameManager.Instance != null)
        {
            GameManager.Instance.OnGameOver -= HandleGameOver;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!SharedCamera.activePlayers.Contains(transform))
        {
            SharedCamera.activePlayers.Add(transform);
        }

        ApplyCharacterVisual(ResolveCharacterVariant());

        if (!isLocalPlayer) return;

        isResettingForScene = true;
        currentCarrier = null;
        hasReachedFinish = false;
        isTimerRunning = false;
        TeleportToSpawn();
        StartCoroutine(ResetAfterSceneLoadRoutine());
    }

    private IEnumerator ResetAfterSceneLoadRoutine()
    {
        yield return null;

        TeleportToSpawn();
        currentCarrier = null;
        score = 0;
        if (NetworkClient.active)
        {
            CmdSetScore(0);
            CmdResetHealth();
        }

        ResetAndStartTimer();
        RebindGameOverEvent();
        isResettingForScene = false;
    }

    private void TeleportToSpawn()
    {
        transform.position = GetSpawnPosition();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }

    private void RebindGameOverEvent()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameOver -= HandleGameOver;
            GameManager.Instance.OnGameOver += HandleGameOver;
        }
    }

    private void Update()
    {
        if (!isLocalPlayer)
        {
            SetAnimatorWalking(syncedIsWalking);
            SetAnimatorJumping(syncedIsJumping);
            return;
        }

        // Jalankan Timer dan izinkan bergerak HANYA jika pemain belum mencapai finis
        if (isTimerRunning && !hasReachedFinish)
        {
            elapsedTime += Time.deltaTime;
            UpdateTimerDisplay(elapsedTime);

            bool isGrounded = CheckGrounded(out Transform carrier);
            if (carrier != null)
            {
                if (carrier == currentCarrier)
                {
                    Vector3 delta = carrier.position - lastCarrierPosition;
                    if (delta.sqrMagnitude < 4f)
                    {
                        transform.position += new Vector3(delta.x, Mathf.Max(0f, delta.y), delta.z);
                    }
                }
                currentCarrier = carrier;
                lastCarrierPosition = carrier.position;
            }
            else
            {
                currentCarrier = null;
            }

            bool isMoving = HandleMovement();
            bool jumpedThisFrame = HandleJump(isGrounded);
            bool isJumping = jumpedThisFrame || !isGrounded;
            UpdateLocalWalkingState(isMoving);
            UpdateLocalJumpingState(isJumping);
        }
        else
        {
            UpdateLocalWalkingState(false);
            UpdateLocalJumpingState(false);
        }

        // Kematian karena jatuh
        if (!isResettingForScene && transform.position.y < -10f)
        {
            CmdTakeDamage(100);
        }
    }

    private void LateUpdate()
    {
        if (overheadCanvas != null && Camera.main != null)
        {
            overheadCanvas.rotation = Camera.main.transform.rotation;
        }
    }

    private void ResetAndStartTimer()
    {
        elapsedTime = 0f;
        isTimerRunning = true;
        hasReachedFinish = false;
    }

    private void UpdateTimerDisplay(float timeInSeconds)
    {
        // Timer tetap berjalan secara internal untuk leaderboard & layar finish, tidak ditampilkan di atas kepala.
    }

    // Helper static untuk memformat detik ke string "00:00.00"
    public static string FormatTime(float timeInSeconds)
    {
        int minutes = Mathf.FloorToInt(timeInSeconds / 60f);
        int seconds = Mathf.FloorToInt(timeInSeconds % 60f);
        int milliseconds = Mathf.FloorToInt((timeInSeconds * 100f) % 100f);
        return string.Format("{0:00}:{1:00}.{2:00}", minutes, seconds, milliseconds);
    }

    // Dipanggil saat player menyentuh objek FinishLine
    public void PicuKondisiMenang()
    {
        if (hasReachedFinish) return; // Mencegah pemicuan ganda

        hasReachedFinish = true;
        isTimerRunning = false;
        UpdateLocalWalkingState(false);
        UpdateLocalJumpingState(false);

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
        }

        int myTimeMs = Mathf.RoundToInt(elapsedTime * 1000f);
        CmdReportReachedFinish(netId, myTimeMs);
    }

    // Menampilkan status jika sedang menunggu rekan satu tim
    public void SetWaitingForTeammate()
    {
        // Teks di atas kepala dinonaktifkan sesuai permintaan.
    }

    private void HandleGameOver(bool isTeamWin, int teamFinalTimeMs)
    {
        if (isLocalPlayer)
        {
            StopTimerAndMovement(teamFinalTimeMs);
        }
    }

    public void StopTimerAndMovement(int finalTeamTimeMs = 0)
    {
        isTimerRunning = false;
        hasReachedFinish = true;
        UpdateLocalWalkingState(false);
        UpdateLocalJumpingState(false);

        if (finalTeamTimeMs > 0)
        {
            score = finalTeamTimeMs;
            CmdSetScore(finalTeamTimeMs);
        }
        else if (score <= 0)
        {
            score = Mathf.RoundToInt(elapsedTime * 1000f);
            CmdSetScore(score);
        }

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
        }
    }

    private bool HandleMovement()
    {
        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");
        Vector3 moveDirection = new Vector3(horizontal, 0f, vertical).normalized;

        if (moveDirection.magnitude >= 0.1f)
        {
            transform.Translate(moveDirection * moveSpeed * Time.deltaTime, Space.World);
            Quaternion targetRotation = Quaternion.LookRotation(moveDirection, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
            return true;
        }

        return false;
    }

    private int ResolveCharacterVariant()
    {
        if (characterVariant >= 0) return characterVariant;
        if (!isServer && isLocalPlayer) return 1;
        return 0;
    }

    private void OnCharacterVariantChanged(int oldVariant, int newVariant)
    {
        ApplyCharacterVisual(newVariant);
    }

    public void ApplyCharacterVisual(int variant)
    {
        bool usePink = (Mathf.Abs(variant) % 2) != 0;

        if (blueModelRoot != null)
        {
            blueModelRoot.SetActive(!usePink);
            if (blueMaterial != null)
            {
                SkinnedMeshRenderer smr = blueModelRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (smr != null) smr.sharedMaterial = blueMaterial;
            }
        }

        if (pinkModelRoot != null)
        {
            pinkModelRoot.SetActive(usePink);
            if (pinkMaterial != null)
            {
                SkinnedMeshRenderer smr = pinkModelRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (smr != null) smr.sharedMaterial = pinkMaterial;
            }
        }

        activeAnimator = usePink ? pinkAnimator : blueAnimator;
        bool walking = Application.isPlaying && (isLocalPlayer ? lastSentWalking : syncedIsWalking);
        bool jumping = Application.isPlaying && (isLocalPlayer ? lastSentJumping : syncedIsJumping);
        SetAnimatorWalking(walking);
        SetAnimatorJumping(jumping);
    }

    private void UpdateLocalWalkingState(bool isMoving)
    {
        SetAnimatorWalking(isMoving);

        if (isMoving != lastSentWalking)
        {
            lastSentWalking = isMoving;
            if (NetworkClient.active)
            {
                CmdSetWalking(isMoving);
            }
        }
    }

    private void SetAnimatorWalking(bool walking)
    {
        if (activeAnimator != null && activeAnimator.gameObject.activeInHierarchy)
        {
            activeAnimator.SetBool(IsWalkingHash, walking);
        }
    }

    [Command]
    private void CmdSetWalking(bool walking)
    {
        syncedIsWalking = walking;
    }

    private void UpdateLocalJumpingState(bool isJumping)
    {
        SetAnimatorJumping(isJumping);

        if (isJumping != lastSentJumping)
        {
            lastSentJumping = isJumping;
            if (NetworkClient.active)
            {
                CmdSetJumping(isJumping);
            }
        }
    }

    private void SetAnimatorJumping(bool jumping)
    {
        if (activeAnimator != null && activeAnimator.gameObject.activeInHierarchy)
        {
            activeAnimator.SetBool(IsJumpingHash, jumping);
        }
    }

    [Command]
    private void CmdSetJumping(bool jumping)
    {
        syncedIsJumping = jumping;
    }

    private bool HandleJump(bool isGrounded)
    {
        if (Input.GetButtonDown("Jump") && isGrounded && rb != null && rb.linearVelocity.y <= 0.25f)
        {
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
            return true;
        }
        return false;
    }

    private bool CheckGrounded(out Transform standingCarrier)
    {
        standingCarrier = null;
        RaycastHit[] hits = Physics.BoxCastAll(
            transform.position + Vector3.up * 0.175f,
            new Vector3(0.34f, 0.05f, 0.34f),
            Vector3.down,
            Quaternion.identity,
            0.735f);

        bool grounded = false;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null || col.isTrigger || col.gameObject == gameObject) continue;

            grounded = true;
            if (col.GetComponent<PlayerController>() != null || col.GetComponent<CoopMovingPlatform>() != null)
            {
                standingCarrier = col.transform;
            }
        }

        return grounded;
    }

    private Vector3 GetSpawnPosition()
    {
        if (NetworkManager.startPositions != null && NetworkManager.startPositions.Count > 0)
        {
            int idx = (int)(netId % (uint)NetworkManager.startPositions.Count);
            Transform startTf = NetworkManager.startPositions[idx];
            if (startTf != null)
            {
                return startTf.position;
            }
        }

        float offsetX = (netId % 4) * 1.4f;
        return new Vector3(-9.5f + offsetX, 2.2f, 0f);
    }

    private void OnHealthChanged(int oldHealth, int newHealth)
    {
        UpdateHealthUI(oldHealth, newHealth);

        if (isLocalPlayer && newHealth <= 0)
        {
            // Jika mati, reset timer dan balikkan ke posisi awal
            UpdateLocalWalkingState(false);
            UpdateLocalJumpingState(false);
            currentCarrier = null;
            transform.position = GetSpawnPosition();
            rb.linearVelocity = Vector3.zero;
            CmdResetHealth();
            ResetAndStartTimer();
        }
    }

    [Command]
    private void CmdReportReachedFinish(uint playerNetId, int myTimeMs)
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.PlayerReachedFinish(playerNetId, myTimeMs);
        }
    }

    [Command]
    public void CmdRequestRestart()
    {
        if (!NetworkServer.active) return;

        string activeSceneName = SceneManager.GetActiveScene().name;
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ServerLoadNextScene(activeSceneName);
        }
        else
        {
            NetworkManager.singleton.ServerChangeScene(activeSceneName);
        }
    }

    [Command]
    public void CmdRequestChangeScene(string sceneName)
    {
        if (!NetworkServer.active || string.IsNullOrEmpty(sceneName)) return;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ServerLoadNextScene(sceneName);
        }
        else
        {
            NetworkManager.singleton.ServerChangeScene(sceneName);
        }
    }

    [Command]
    public void CmdSetScore(int newScore) { score = newScore; }

    [Command]
    public void CmdResetHealth() { health = 100; }

    private void OnScoreChanged(int oldScore, int newScore) { UpdateScoreUI(oldScore, newScore); }
    private void UpdateHealthUI(int oldVal, int newVal) { if (healthSlider != null) healthSlider.value = newVal; }

    private void UpdateScoreUI(int oldVal, int newVal)
    {
        // Teks timer di atas kepala disembunyikan.
    }

    [Command]
    public void CmdTakeDamage(int damageAmount) { health = Mathf.Max(0, health - damageAmount); }
}
