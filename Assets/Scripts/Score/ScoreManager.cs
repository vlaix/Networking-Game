using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance { get; private set; }

    private static readonly string[] OrderedLevels = { "Level 1", "Level 2", "Level 3" };

    [SerializeField] private string baseURL = "http://localhost:5000/api";

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    public static string GetCurrentLevelDisplayName()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName == "SampleScene") return "Level 1";
        if (sceneName == "Level2") return "Level 2";
        if (sceneName == "Level3") return "Level 3";
        return string.IsNullOrEmpty(sceneName) ? "Level 1" : sceneName;
    }

    public void SaveCurrentScore(int finalScore, Action onComplete = null)
    {
        SaveCurrentScore(finalScore, GetCurrentLevelDisplayName(), 2, onComplete);
    }

    public static int GetActiveUserId()
    {
        if (AuthManager.CurrentUserId > 0)
        {
            return AuthManager.CurrentUserId;
        }
        return PlayerPrefs.GetInt("ACTIVE_USER_ID", 1);
    }

    public void SaveCurrentScore(int finalScore, string levelName, int playerCount, Action onComplete = null)
    {
        string safeLevel = string.IsNullOrWhiteSpace(levelName) ? GetCurrentLevelDisplayName() : levelName.Trim();
        int safePlayers = Mathf.Max(1, playerCount);

        SaveLocalBestTime(safeLevel, finalScore, safePlayers);

        int activeUserId = GetActiveUserId();
        StartCoroutine(SendScoreRequest(activeUserId, finalScore, safeLevel, safePlayers, onComplete));
    }

    private IEnumerator SendScoreRequest(int userId, int score, string levelName, int playerCount, Action onComplete)
    {
        SaveScoreRequest reqData = new SaveScoreRequest
        {
            userId = userId,
            score = score,
            levelName = levelName,
            playerCount = playerCount
        };
        string jsonPayload = JsonUtility.ToJson(reqData);

        using (UnityWebRequest request = new UnityWebRequest(baseURL + "/score/save", "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonPayload);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                Debug.Log($"[ScoreManager] Skor {levelName} ({playerCount}P) disimpan ke Backend!");
            }
            else
            {
                Debug.LogWarning($"[ScoreManager] Backend offline, skor {levelName} disimpan lokal: {request.error}");
            }
            onComplete?.Invoke();
        }
    }

    public void GetPersonalHighScore(Action<int> onCallback)
    {
        GetPersonalHighScore(GetCurrentLevelDisplayName(), onCallback);
    }

    public void GetPersonalHighScore(string levelName, Action<int> onCallback)
    {
        string safeLevel = string.IsNullOrWhiteSpace(levelName) ? GetCurrentLevelDisplayName() : levelName.Trim();
        int activeUserId = GetActiveUserId();
        StartCoroutine(FetchHighScoreRequest(activeUserId, safeLevel, onCallback));
    }

    private IEnumerator FetchHighScoreRequest(int userId, string levelName, Action<int> onCallback)
    {
        string url = $"{baseURL}/score/highscore/{userId}?level={UnityWebRequest.EscapeURL(levelName)}";
        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            yield return request.SendWebRequest();

            int localBest = GetLocalBestTime(levelName);
            if (request.result == UnityWebRequest.Result.Success)
            {
                HighScoreResponse resp = JsonUtility.FromJson<HighScoreResponse>(request.downloadHandler.text);
                int serverBest = resp != null ? resp.highScore : 0;
                int mergedBest = MergeBestTimes(serverBest, localBest);
                Debug.Log($"[ScoreManager] High Score {levelName}: {mergedBest}");
                onCallback?.Invoke(mergedBest);
            }
            else
            {
                Debug.LogWarning($"[ScoreManager] Backend offline saat ambil High Score {levelName}, memakai cache lokal: {request.error}");
                onCallback?.Invoke(localBest);
            }
        }
    }

    public static void SaveLocalBestTime(string levelName, int timeMs, int playerCount)
    {
        if (timeMs <= 0 || string.IsNullOrWhiteSpace(levelName)) return;

        string key = GetLocalBestKey(levelName);
        int existing = PlayerPrefs.GetInt(key, 0);
        if (existing <= 0 || timeMs < existing)
        {
            PlayerPrefs.SetInt(key, timeMs);
            PlayerPrefs.SetInt(GetLocalPlayersKey(levelName), Mathf.Max(1, playerCount));
            PlayerPrefs.Save();
        }
    }

    public static int GetLocalBestTime(string levelName)
    {
        if (string.IsNullOrWhiteSpace(levelName)) return 0;
        return PlayerPrefs.GetInt(GetLocalBestKey(levelName), 0);
    }

    public static List<LeaderboardEntry> GetLocalPerLevelLeaderboard()
    {
        List<LeaderboardEntry> list = new List<LeaderboardEntry>(OrderedLevels.Length);
        for (int i = 0; i < OrderedLevels.Length; i++)
        {
            string lvl = OrderedLevels[i];
            int bestMs = GetLocalBestTime(lvl);
            int players = PlayerPrefs.GetInt(GetLocalPlayersKey(lvl), 0);
            string localOwnerName = AuthManager.IsLoggedIn ? AuthManager.CurrentUsername : "Tim Kelompok 8";
            list.Add(new LeaderboardEntry
            {
                levelName = lvl,
                username = bestMs > 0 ? localOwnerName : "Belum Selesai",
                highScore = bestMs,
                playerCount = bestMs > 0 ? Mathf.Max(1, players) : 0
            });
        }
        return list;
    }

    private static int MergeBestTimes(int a, int b)
    {
        if (a <= 0) return b;
        if (b <= 0) return a;
        return Mathf.Min(a, b);
    }

    private static string GetLocalBestKey(string levelName)
    {
        return "BEST_TIME_" + levelName.Trim().ToUpperInvariant().Replace(" ", "_");
    }

    private static string GetLocalPlayersKey(string levelName)
    {
        return "BEST_PLAYERS_" + levelName.Trim().ToUpperInvariant().Replace(" ", "_");
    }
}
