using System.Collections;
using Mirror;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class GameOverUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject leaderboardPanel;
    [SerializeField] private TextMeshProUGUI winnerText;
    [SerializeField] private TextMeshProUGUI matchScoreText;
    [SerializeField] private TextMeshProUGUI highScoreText;

    [Header("Button References")]
    [SerializeField] private Button restartButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private Button viewLeaderboardButton;
    [SerializeField] private Button nextLevelButton;
    [SerializeField] private TextMeshProUGUI nextLevelButtonText;

    private bool isTransitioningScene;

    private void Start()
    {
        // Pastikan kedua panel nonaktif saat permainan dimulai
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }

        if (leaderboardPanel != null)
        {
            leaderboardPanel.SetActive(false);
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameOver += HandleGameOver;
        }

        if (restartButton != null)
        {
            restartButton.onClick.AddListener(OnRestartButtonClicked);
        }

        if (quitButton != null)
        {
            quitButton.onClick.AddListener(OnQuitButtonClicked);
        }

        if (viewLeaderboardButton != null)
        {
            viewLeaderboardButton.onClick.AddListener(OnViewLeaderboardClicked);
        }

        if (nextLevelButton != null)
        {
            nextLevelButton.onClick.AddListener(OnNextLevelButtonClicked);
        }
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameOver -= HandleGameOver;
        }

        if (nextLevelButton != null)
        {
            nextLevelButton.onClick.RemoveListener(OnNextLevelButtonClicked);
        }
    }

    // Menerima status kemenangan tim dan waktu akhir bersama (ms)
    public void HandleGameOver(bool isTeamWin, int teamFinalTimeMs)
    {
        isTransitioningScene = false;
        string levelName = ScoreManager.GetCurrentLevelDisplayName();
        int playerCount = GameManager.Instance != null ? GameManager.Instance.LastClearPlayerCount : 2;

        // 1. Tampilkan GameOverPanel di depan agar tombol Lanjut Level langsung terlihat oleh Host & Client
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            gameOverPanel.transform.SetAsLastSibling();
        }

        // 2. Pastikan LeaderboardPanel tidak menutupi GameOverPanel (bisa dibuka lewat tombol Leaderboard)
        if (leaderboardPanel != null)
        {
            leaderboardPanel.SetActive(false);
        }

        // 3. Pastikan kursor mouse terbuka dan bisa digerakkan
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        // 4. Perbarui status teks kemenangan tim & tombol Next Level
        if (winnerText != null)
        {
            if (isTeamWin)
            {
                winnerText.text = $"STAGE CLEAR! ({levelName})";
                winnerText.color = Color.green;
            }
            else
            {
                winnerText.text = "GAME OVER!";
                winnerText.color = Color.red;
            }
        }

        if (nextLevelButton != null)
        {
            nextLevelButton.gameObject.SetActive(isTeamWin);
            nextLevelButton.interactable = true;
            if (isTeamWin && nextLevelButtonText != null)
            {
                string nextScene = GetNextSceneName(SceneManager.GetActiveScene().name);
                nextLevelButtonText.text = nextScene == "Level2"
                    ? "LANJUT LEVEL 2"
                    : (nextScene == "Level3" ? "LANJUT LEVEL 3" : "MAIN LAGI (LV 1)");
            }
        }

        // 5. Tampilkan dan simpan waktu akhir tim per level ke Backend SQLite
        float finalTimeSeconds = teamFinalTimeMs / 1000f;
        if (matchScoreText != null)
        {
            matchScoreText.text = "Waktu Tim: " + PlayerController.FormatTime(finalTimeSeconds);
        }

        if (NetworkClient.localPlayer != null)
        {
            PlayerController localPlayer = NetworkClient.localPlayer.GetComponent<PlayerController>();
            if (localPlayer != null)
            {
                localPlayer.StopTimerAndMovement(teamFinalTimeMs);
            }
        }

        if (ScoreManager.Instance != null)
        {
            if (isTeamWin && teamFinalTimeMs > 0)
            {
                // Host & Client masing-masing menyimpan rekor atas userId akun yang sedang login
                ScoreManager.Instance.SaveCurrentScore(teamFinalTimeMs, levelName, playerCount, () =>
                {
                    RefreshHighScoreText(levelName);
                });
            }
            else
            {
                RefreshHighScoreText(levelName);
            }
        }
    }

    private IEnumerator FetchClientHighScoreDelayed(string levelName)
    {
        yield return new WaitForSeconds(0.35f);
        RefreshHighScoreText(levelName);
    }

    private void RefreshHighScoreText(string levelName)
    {
        if (ScoreManager.Instance == null) return;

        ScoreManager.Instance.GetPersonalHighScore(levelName, (bestTimeMs) =>
        {
            if (highScoreText != null)
            {
                highScoreText.text = bestTimeMs > 0
                    ? $"Best {levelName}: " + PlayerController.FormatTime(bestTimeMs / 1000f)
                    : $"Best {levelName}: --:--.--";
            }
        });
    }

    private void OnRestartButtonClicked()
    {
        if (isTransitioningScene) return;
        isTransitioningScene = true;
        Debug.Log("[GameOverUI] Tombol Restart diklik. Memulai ulang permainan...");

        if (NetworkServer.active)
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (GameManager.Instance != null) GameManager.Instance.ServerLoadNextScene(sceneName);
            else NetworkManager.singleton.ServerChangeScene(sceneName);
        }
        else if (NetworkClient.localPlayer != null)
        {
            PlayerController pc = NetworkClient.localPlayer.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.CmdRequestRestart();
            }
        }
        else
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    private void OnQuitButtonClicked()
    {
        Debug.Log("[GameOverUI] Tombol Quit diklik. Kembali ke menu utama...");

        if (NetworkServer.active && NetworkClient.isConnected)
        {
            NetworkManager.singleton.StopHost();
        }
        else if (NetworkClient.isConnected)
        {
            NetworkManager.singleton.StopClient();
        }

        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void OnViewLeaderboardClicked()
    {
        if (leaderboardPanel != null)
        {
            leaderboardPanel.SetActive(true);
            leaderboardPanel.transform.SetAsLastSibling();
            leaderboardPanel.GetComponent<LeaderboardManager>()?.FetchLeaderboard();
        }
    }

    private void OnNextLevelButtonClicked()
    {
        if (isTransitioningScene) return;
        isTransitioningScene = true;

        if (nextLevelButton != null) nextLevelButton.interactable = false;
        if (nextLevelButtonText != null) nextLevelButtonText.text = "MEMUAT LEVEL...";

        string nextScene = GetNextSceneName(SceneManager.GetActiveScene().name);

        if (NetworkServer.active)
        {
            if (GameManager.Instance != null) GameManager.Instance.ServerLoadNextScene(nextScene);
            else NetworkManager.singleton.ServerChangeScene(nextScene);
        }
        else if (NetworkClient.localPlayer != null)
        {
            PlayerController pc = NetworkClient.localPlayer.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.CmdRequestChangeScene(nextScene);
            }
        }
        else
        {
            SceneManager.LoadScene(nextScene);
        }
    }

    private static string GetNextSceneName(string currentSceneName)
    {
        if (currentSceneName == "SampleScene") return "Level2";
        if (currentSceneName == "Level2") return "Level3";
        return "SampleScene";
    }
}
