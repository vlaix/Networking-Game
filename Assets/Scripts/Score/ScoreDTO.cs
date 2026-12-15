using System;

[Serializable]
public class SaveScoreRequest
{
    public int userId;
    public int score;
    public string levelName;
    public int playerCount;
}

[Serializable]
public class SaveScoreResponse
{
    public string status;
    public string message;
    public int scoreId;
    public string levelName;
    public int playerCount;
}

[Serializable]
public class HighScoreResponse
{
    public string status;
    public int userId;
    public string levelName;
    public int highScore;
}
