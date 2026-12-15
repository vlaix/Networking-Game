using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    // Event mengirim bool isTeamWin dan int finalTimeMs
    public event Action<bool, int> OnGameOver;

    public int LastClearPlayerCount { get; private set; } = 1;

    // Catatan netId pemain yang sudah berada di finish line
    private readonly HashSet<uint> playersAtFinish = new HashSet<uint>();
    private bool isChangingScene;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // Dipanggil di Server saat pemain menyentuh garis finis
    public void PlayerReachedFinish(uint playerNetId, int playerTimeMs)
    {
        if (!isServer) return;

        playersAtFinish.Add(playerNetId);

        // Hitung total pemain yang terhubung
        int totalPlayers = NetworkServer.connections.Count;
        if (totalPlayers <= 0) totalPlayers = 1;

        Debug.Log($"[GameManager] Pemain {playerNetId} mencapai finish ({playersAtFinish.Count}/{totalPlayers})");

        // Jika seluruh anggota tim sudah masuk finis
        if (playersAtFinish.Count >= totalPlayers)
        {
            TriggerGameOver(true, playerTimeMs);
        }
        else
        {
            RpcNotifyPlayerWaiting(playerNetId);
        }
    }

    public void TriggerGameOver(bool isTeamWin, int finalTimeMs = 0)
    {
        if (!isServer) return;
        int totalPlayers = Mathf.Max(1, NetworkServer.connections.Count);
        RpcNotifyGameOver(isTeamWin, finalTimeMs, totalPlayers);
    }

    public void ServerLoadNextScene(string sceneName)
    {
        if (!isServer || isChangingScene || string.IsNullOrEmpty(sceneName)) return;

        isChangingScene = true;
        playersAtFinish.Clear();
        NetworkManager.singleton.ServerChangeScene(sceneName);
    }

    [ClientRpc]
    private void RpcNotifyPlayerWaiting(uint playerNetId)
    {
        if (NetworkClient.localPlayer != null && NetworkClient.localPlayer.netId == playerNetId)
        {
            PlayerController pc = NetworkClient.localPlayer.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.SetWaitingForTeammate();
            }
        }
    }

    [ClientRpc]
    private void RpcNotifyGameOver(bool isTeamWin, int finalTimeMs, int playerCount)
    {
        LastClearPlayerCount = Mathf.Max(1, playerCount);
        OnGameOver?.Invoke(isTeamWin, finalTimeMs);
    }
}
