using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Manages HTTP Register/Login authentication against the Node.js/SQLite backend.
/// Keeps CurrentUserId & CurrentUsername in per-process static memory so Host and Client
/// instances running on the same machine do not overwrite each other's PlayerPrefs session.
/// </summary>
public class AuthManager : MonoBehaviour
{
    public static AuthManager Instance { get; private set; }

    public static int CurrentUserId { get; private set; }
    public static string CurrentUsername { get; private set; } = string.Empty;
    public static bool IsLoggedIn => CurrentUserId > 0 && !string.IsNullOrEmpty(CurrentUsername);

    public event Action<int, string> OnLoginSuccess;
    public event Action OnLogout;

    [Header("API Configuration")]
    [SerializeField] private string baseURL = "http://localhost:5000/api";

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
    }

    public void Register(string username, string password, Action<bool, string> onComplete)
    {
        StartCoroutine(SendAuthRequest("/register", username, password, isLogin: false, onComplete));
    }

    public void Login(string username, string password, Action<bool, string> onComplete)
    {
        StartCoroutine(SendAuthRequest("/login", username, password, isLogin: true, onComplete));
    }

    public void Logout()
    {
        CurrentUserId = 0;
        CurrentUsername = string.Empty;
        OnLogout?.Invoke();
    }

    private IEnumerator SendAuthRequest(string endpoint, string username, string password, bool isLogin, Action<bool, string> onComplete)
    {
        AuthRequest payloadObj = new AuthRequest
        {
            username = username != null ? username.Trim() : string.Empty,
            password = password ?? string.Empty
        };

        string jsonPayload = JsonUtility.ToJson(payloadObj);

        using (UnityWebRequest request = new UnityWebRequest(baseURL + endpoint, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonPayload);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 8;

            yield return request.SendWebRequest();

            string rawBody = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
            AuthResponse parsed = TryParseResponse(rawBody);

            if (request.result == UnityWebRequest.Result.Success && parsed != null && parsed.status == "success")
            {
                if (isLogin && parsed.userId > 0)
                {
                    CurrentUserId = parsed.userId;
                    CurrentUsername = string.IsNullOrEmpty(parsed.username) ? payloadObj.username : parsed.username;
                    PlayerPrefs.SetInt("ACTIVE_USER_ID", CurrentUserId);
                    PlayerPrefs.Save();
                    OnLoginSuccess?.Invoke(CurrentUserId, CurrentUsername);
                }

                string okMsg = !string.IsNullOrEmpty(parsed.message)
                    ? parsed.message
                    : (isLogin ? "Login berhasil!" : "Registrasi berhasil!");
                onComplete?.Invoke(true, okMsg);
                yield break;
            }

            string errorMessage;
            if (parsed != null && !string.IsNullOrEmpty(parsed.message))
            {
                errorMessage = parsed.message;
            }
            else if (request.result == UnityWebRequest.Result.ConnectionError)
            {
                errorMessage = "Tidak dapat terhubung ke server backend (http://localhost:5000). Pastikan server menyala.";
            }
            else
            {
                errorMessage = $"Gagal terhubung ({request.responseCode}): {request.error}";
            }

            onComplete?.Invoke(false, errorMessage);
        }
    }

    private static AuthResponse TryParseResponse(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson)) return null;
        try
        {
            return JsonUtility.FromJson<AuthResponse>(rawJson);
        }
        catch
        {
            return null;
        }
    }
}
