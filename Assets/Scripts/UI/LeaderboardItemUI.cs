using UnityEngine;
using TMPro;

public class LeaderboardItemUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI rankText;
    [SerializeField] private TextMeshProUGUI usernameText;
    [SerializeField] private TextMeshProUGUI scoreText;

    public void Setup(int rank, string username, int scoreMs)
    {
        if (rankText != null)
        {
            rankText.text = $"#{rank}";
        }

        if (usernameText != null)
        {
            usernameText.text = username;
        }

        if (scoreText != null)
        {
            scoreText.text = scoreMs > 0
                ? PlayerController.FormatTime(scoreMs / 1000f)
                : "--:--.--";
        }
    }

    public void Setup(int rank, LeaderboardEntry entry)
    {
        if (entry == null) return;

        string levelLabel = string.IsNullOrWhiteSpace(entry.levelName) ? $"Level {rank}" : entry.levelName.Trim();
        string badgeText = GetCompactLevelBadge(levelLabel, rank);
        string playerLabel = string.IsNullOrWhiteSpace(entry.username) ? "Tim Kelompok 8" : entry.username.Trim();
        string titleText = entry.highScore > 0
            ? $"{playerLabel} • {levelLabel} ({Mathf.Max(1, entry.playerCount)}P)"
            : $"{levelLabel} (Belum)";

        if (rankText != null)
        {
            rankText.text = badgeText;
        }

        if (usernameText != null)
        {
            usernameText.text = titleText;
        }

        if (scoreText != null)
        {
            scoreText.text = entry.highScore > 0
                ? PlayerController.FormatTime(entry.highScore / 1000f)
                : "--:--.--";
        }
    }

    private static string GetCompactLevelBadge(string levelName, int rank)
    {
        if (levelName == "Level 1") return "L1";
        if (levelName == "Level 2") return "L2";
        if (levelName == "Level 3") return "L3";
        return $"#{rank}";
    }
}
