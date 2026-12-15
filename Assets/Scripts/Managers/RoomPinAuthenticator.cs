using System;
using System.Collections;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

/// <summary>
/// Authenticates Mirror clients using a 4-6 digit numeric room password (PIN) set by the Host.
/// </summary>
public class RoomPinAuthenticator : NetworkAuthenticator
{
    [Header("Room PIN Settings")]
    public string serverRoomPin = "123456";
    public string clientRoomPin = "";

    public string LastAuthError { get; private set; }

    public event Action OnClientAuthSuccess;
    public event Action<string> OnClientAuthFailed;

    private readonly HashSet<NetworkConnectionToClient> connectionsPendingDisconnect = new HashSet<NetworkConnectionToClient>();

    #region Messages

    public struct RoomAuthRequestMessage : NetworkMessage
    {
        public string roomPin;
    }

    public struct RoomAuthResponseMessage : NetworkMessage
    {
        public byte code;
        public string message;
    }

    #endregion

    #region Server

    public override void OnStartServer()
    {
        connectionsPendingDisconnect.Clear();
        NetworkServer.RegisterHandler<RoomAuthRequestMessage>(OnAuthRequestMessage, false);
    }

    public override void OnStopServer()
    {
        NetworkServer.UnregisterHandler<RoomAuthRequestMessage>();
        connectionsPendingDisconnect.Clear();
    }

    public override void OnServerAuthenticate(NetworkConnectionToClient conn)
    {
        // Wait for RoomAuthRequestMessage from client.
    }

    public void OnAuthRequestMessage(NetworkConnectionToClient conn, RoomAuthRequestMessage msg)
    {
        if (connectionsPendingDisconnect.Contains(conn)) return;

        string expectedPin = serverRoomPin != null ? serverRoomPin.Trim() : string.Empty;
        string providedPin = msg.roomPin != null ? msg.roomPin.Trim() : string.Empty;

        if (!string.IsNullOrEmpty(expectedPin) && string.Equals(providedPin, expectedPin, StringComparison.Ordinal))
        {
            conn.Send(new RoomAuthResponseMessage
            {
                code = 100,
                message = "Berhasil masuk room!"
            });

            ServerAccept(conn);
        }
        else
        {
            connectionsPendingDisconnect.Add(conn);

            conn.Send(new RoomAuthResponseMessage
            {
                code = 200,
                message = "Password angka salah! Periksa PIN dari Host."
            });

            conn.isAuthenticated = false;
            StartCoroutine(DelayedDisconnect(conn, 0.4f));
        }
    }

    private IEnumerator DelayedDisconnect(NetworkConnectionToClient conn, float waitTime)
    {
        yield return new WaitForSeconds(waitTime);

        if (conn != null)
        {
            ServerReject(conn);
        }

        yield return null;
        connectionsPendingDisconnect.Remove(conn);
    }

    #endregion

    #region Client

    public override void OnStartClient()
    {
        LastAuthError = string.Empty;
        NetworkClient.RegisterHandler<RoomAuthResponseMessage>(OnAuthResponseMessage, false);
    }

    public override void OnStopClient()
    {
        NetworkClient.UnregisterHandler<RoomAuthResponseMessage>();
    }

    public override void OnClientAuthenticate()
    {
        NetworkClient.Send(new RoomAuthRequestMessage
        {
            roomPin = clientRoomPin ?? string.Empty
        });
    }

    public void OnAuthResponseMessage(RoomAuthResponseMessage msg)
    {
        if (msg.code == 100)
        {
            LastAuthError = string.Empty;
            OnClientAuthSuccess?.Invoke();
            ClientAccept();
        }
        else
        {
            LastAuthError = string.IsNullOrEmpty(msg.message)
                ? "Autentikasi ditolak oleh Host."
                : msg.message;
            OnClientAuthFailed?.Invoke(LastAuthError);
            ClientReject();
        }
    }

    #endregion

    #region Helpers

    /// <summary>
    /// Generates a random 6-digit numeric room PIN.
    /// </summary>
    public static string GenerateRandomPin()
    {
        return UnityEngine.Random.Range(100000, 1000000).ToString();
    }

    /// <summary>
    /// Validates that the room PIN is 4 to 6 ASCII digits.
    /// </summary>
    public static bool IsValidPin(string pin)
    {
        if (string.IsNullOrWhiteSpace(pin)) return false;

        string trimmed = pin.Trim();
        if (trimmed.Length < 4 || trimmed.Length > 6) return false;

        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            if (c < '0' || c > '9') return false;
        }

        return true;
    }

    #endregion
}
