using System;
using System.Collections.Generic;

[Serializable]
public class LeaderboardEntry
{
    public string levelName;
    public string username;
    public int highScore;
    public int playerCount;
}

[Serializable]
public class LeaderboardResponse
{
    public string status;
    public List<LeaderboardEntry> data;
}
