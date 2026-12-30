using System;
using System.Net;
using System.Net.Sockets;
using Unity.Netcode;
using UnityEngine;

public sealed class RoomController : MonoBehaviour
{
    public static RoomController I { get; private set; }

    NetworkSession session;
    NetworkPlayerInfo host;
    NetworkPlayerInfo guest;
    bool connected;
    bool hostReplay;
    bool guestReplay;
    bool networkSelection;
    NetworkMatchMode matchMode;
    int enemyCount = 2;
    int revision;
    string lastError;

    public int Revision => revision;
    public bool IsHost => session && session.IsHost;
    public bool IsConnected => connected;
    public bool IsJoining => session && session.IsClient && !session.IsHost && !connected;
    public bool IsRoomActive => session && session.IsRunning;
    public string LastError => session && !string.IsNullOrEmpty(session.LastError)
        ? session.LastError : lastError;
    public string HostAddress => session ? session.HostAddress : string.Empty;
    public float PingMilliseconds => session ? session.PingMilliseconds : 0;
    public NetworkPlayerInfo HostPlayer => host;
    public NetworkPlayerInfo GuestPlayer => guest;
    public NetworkPlayerInfo LocalPlayer => IsHost ? host : guest;
    public bool CanStart => IsHost && connected && host != null && guest != null &&
        host.ready && guest.ready && IsPlayerInfoValid(host) && IsPlayerInfoValid(guest);
    public bool NetworkSelection => networkSelection;
    public bool ReplayVotePending => IsHost ? hostReplay : guestReplay;
    public string LocalPlayerName { get; private set; }
    public NetworkMatchMode MatchMode => matchMode;
    public int EnemyCount => enemyCount;

    void Awake()
    {
        if (I && I != this)
        {
            Destroy(this);
            return;
        }
        I = this;
        session = GetComponent<NetworkSession>();
        if (!session) session = gameObject.AddComponent<NetworkSession>();
        LocalPlayerName = PlayerPrefs.GetString("NetworkPlayerName", "Player 1");
        session.PeerConnected += HandlePeerConnected;
        session.PeerDisconnected += HandlePeerDisconnected;
        session.MessageReceived += HandleMessage;
    }

    void OnDestroy()
    {
        if (session)
        {
            session.PeerConnected -= HandlePeerConnected;
            session.PeerDisconnected -= HandlePeerDisconnected;
            session.MessageReceived -= HandleMessage;
        }
        if (I == this) I = null;
    }

    public bool CreateRoom(string playerName)
    {
        lastError = string.Empty;
        if (!ValidateName(playerName, out string error))
        {
            SetError(error);
            return false;
        }
        LocalPlayerName = NormalizeName(playerName);
        if (string.IsNullOrEmpty(LocalPlayerName)) LocalPlayerName = "Player 1";
        PlayerPrefs.SetString("NetworkPlayerName", LocalPlayerName);
        host = CreateLocalPlayerInfo();
        host.ownerId = 0;
        guest = null;
        connected = false;
        hostReplay = guestReplay = false;
        matchMode = NetworkMatchMode.Versus;
        enemyCount = 2;
        if (!session.StartHost())
        {
            SetError(session.LastError);
            return false;
        }
        host = CreateLocalPlayerInfo();
        host.ownerId = 0;
        GameManager.I.OpenNetworkRoom();
        Changed();
        return true;
    }

    public bool JoinRoom(string playerName, string address)
    {
        lastError = string.Empty;
        if (!ValidateName(playerName, out string nameError))
        {
            SetError(nameError);
            return false;
        }
        if (!IsValidIPv4Address(address))
        {
            SetError("請輸入有效的 IPv4 位址。");
            return false;
        }
        IPAddress.TryParse(address.Trim(), out IPAddress parsed);
        LocalPlayerName = NormalizeName(playerName);
        if (string.IsNullOrEmpty(LocalPlayerName)) LocalPlayerName = "Player 2";
        PlayerPrefs.SetString("NetworkPlayerName", LocalPlayerName);
        guest = CreateLocalPlayerInfo();
        guest.ownerId = -1;
        host = null;
        connected = false;
        hostReplay = guestReplay = false;
        matchMode = NetworkMatchMode.Versus;
        enemyCount = 2;
        if (!session.StartClient(parsed.ToString()))
        {
            SetError(session.LastError);
            return false;
        }
        GameManager.I.OpenNetworkRoom();
        Changed();
        return true;
    }

    public void SetLocalPlayerName(string playerName)
    {
        if (!ValidateName(playerName, out string error))
        {
            SetError(error);
            return;
        }
        LocalPlayerName = NormalizeName(playerName);
        if (string.IsNullOrEmpty(LocalPlayerName))
            LocalPlayerName = IsHost ? "Player 1" : "Player 2";
        PlayerPrefs.SetString("NetworkPlayerName", LocalPlayerName);
        if (IsHost)
        {
            host.playerName = LocalPlayerName;
            PublishRoom();
        }
        else if (connected)
        {
            guest.playerName = LocalPlayerName;
            SendLocalPlayerUpdate();
        }
        Changed();
    }

    public void SetMatchMode(NetworkMatchMode mode)
    {
        if (!IsHost || (mode != NetworkMatchMode.Versus &&
            mode != NetworkMatchMode.Cooperative) || matchMode == mode)
            return;
        matchMode = mode;
        host.ready = false;
        if (guest != null) guest.ready = false;
        PublishRoom();
    }

    public void SetEnemyCount(int count)
    {
        if (!IsHost || matchMode != NetworkMatchMode.Cooperative) return;
        int next = Mathf.Clamp(count, 2, 4);
        if (enemyCount == next) return;
        enemyCount = next;
        host.ready = false;
        if (guest != null) guest.ready = false;
        PublishRoom();
    }

    public void ClearError()
    {
        lastError = string.Empty;
        if (session) session.ClearError();
        Changed();
    }

    public static bool IsValidIPv4Address(string address)
    {
        return IPAddress.TryParse(address?.Trim(), out IPAddress parsed) &&
            parsed.AddressFamily == AddressFamily.InterNetwork;
    }

    public void BeginFighterSelection()
    {
        if (!IsRoomActive || !GameManager.I) return;
        networkSelection = true;
        GameManager.I.BeginNetworkRoomSelection();
    }

    public void ReturnFromFighterSelection()
    {
        if (!networkSelection || !GameManager.I) return;
        networkSelection = false;
        CaptureLocalLoadout();
        GameManager.I.ReturnToNetworkRoom();
        SendLocalPlayerUpdate();
        Changed();
    }

    public void ReturnFromLoadout()
    {
        if (!networkSelection || !GameManager.I) return;
        networkSelection = false;
        CaptureLocalLoadout();
        GameManager.I.ReturnToNetworkRoom();
        SendLocalPlayerUpdate();
        Changed();
    }

    public void ToggleReady()
    {
        if (!connected || !GameManager.I) return;
        CaptureLocalLoadout(false);
        NetworkPlayerInfo local = LocalPlayer;
        if (local == null) return;
        local.ready = !local.ready;
        if (IsHost) PublishRoom();
        else SendLocalPlayerUpdate();
        Changed();
    }

    public void StartMatch()
    {
        if (!CanStart)
        {
            SetError("雙方都需完成選機並準備，主機才能開始。");
            return;
        }
        NetworkRoomSnapshot snapshot = CreateSnapshot();
        snapshot.battleStartTime = session.NetworkTime +
            GameManager.VersusShowcaseDuration + GameManager.CombatCountdownDuration;
        snapshot.battleSeed = UnityEngine.Random.Range(1, int.MaxValue);
        session.LockRoomForBattle();
        session.SendToRemote(NetworkMessageType.StartMatch, snapshot);
        GameManager.I.StartNetworkBattle(snapshot, true);
    }

    public void VoteReplay()
    {
        if (!IsRoomActive || !connected) return;
        if (IsHost)
        {
            hostReplay = true;
            if (guestReplay) StartReplay();
            else Changed();
        }
        else
        {
            guestReplay = true;
            Changed();
            session.SendToServer(NetworkMessageType.ReplayVote,
                new NetworkReplayVote { ownerId = (long)session.LocalClientId, accepted = true });
        }
    }

    public void ReturnToRoom()
    {
        if (!IsRoomActive || !connected) return;
        if (IsHost)
        {
            CompleteReturnToRoom(true);
            return;
        }

        session.SendToServer(NetworkMessageType.ReturnToRoom,
            new NetworkRoomCommand { ownerId = (long)session.LocalClientId });
    }

    public void LeaveRoom()
    {
        networkSelection = false;
        connected = false;
        host = guest = null;
        session.Stop();
        GameManager.I.ReturnToMenu();
    }

    public void SendSurrender()
    {
        if (!IsRoomActive || !connected) return;
        var action = new NetworkActionState
        {
            ownerId = (long)session.LocalClientId,
            action = (int)NetworkActionKind.Surrender
        };
        if (IsHost) GameManager.I.ResolveNetworkSurrender(session.LocalClientId);
        else session.SendToServer(NetworkMessageType.PlayerAction, action);
    }

    public void PublishCombatState()
    {
        if (!IsHost || !connected || !GameManager.I) return;
        GameManager.I.SendNetworkCombatSnapshot(session);
    }

    public void PublishMatchResult(NetworkMatchResult result)
    {
        if (!IsHost || !connected) return;
        session.SendToRemote(NetworkMessageType.MatchResult, result);
    }

    void HandlePeerConnected(ulong clientId)
    {
        if (!session) return;
        if (session.IsHost)
        {
            if (clientId == session.LocalClientId) return;
            guest = CreateDefaultGuestInfo(clientId);
            connected = true;
            PublishRoom();
        }
        else if (clientId == session.LocalClientId)
        {
            connected = true;
            guest.ownerId = (long)clientId;
            SendLocalPlayerUpdate();
        }
        Changed();
    }

    void HandlePeerDisconnected(ulong clientId, string reason)
    {
        if (!session) return;
        if (session.IsHost && clientId != session.LocalClientId)
        {
            connected = false;
            guest = null;
            GameManager.I.OnNetworkPeerDisconnected(reason);
        }
        else if (!session.IsHost && clientId == session.LocalClientId)
        {
            connected = false;
            lastError = reason;
            GameManager.I.OnNetworkPeerDisconnected(reason);
        }
        Changed();
    }

    void HandleMessage(ulong senderId, NetworkMessageType type, string payload)
    {
        switch (type)
        {
            case NetworkMessageType.RoomPlayerUpdate:
                if (!IsHost || senderId == session.LocalClientId) return;
                NetworkPlayerInfo requested = JsonUtility.FromJson<NetworkPlayerInfo>(payload);
                if (requested == null) return;
                requested.ownerId = (long)senderId;
                requested.ready = requested.ready && IsPlayerInfoValid(requested);
                guest = SanitizePlayerInfo(requested);
                connected = true;
                PublishRoom();
                Changed();
                break;

            case NetworkMessageType.RoomSnapshot:
                if (IsHost) return;
                ApplySnapshot(JsonUtility.FromJson<NetworkRoomSnapshot>(payload));
                break;

            case NetworkMessageType.StartMatch:
                if (IsHost) return;
                NetworkRoomSnapshot start = JsonUtility.FromJson<NetworkRoomSnapshot>(payload);
                ApplySnapshot(start);
                GameManager.I.StartNetworkBattle(start, false);
                break;

            case NetworkMessageType.ReplayVote:
                if (!IsHost) return;
                NetworkReplayVote vote = JsonUtility.FromJson<NetworkReplayVote>(payload);
                if (vote == null || guest == null || vote.ownerId != guest.ownerId || !vote.accepted) return;
                guestReplay = true;
                if (hostReplay) StartReplay();
                else PublishRoom();
                break;

            case NetworkMessageType.ReturnToRoom:
                NetworkRoomCommand command = JsonUtility.FromJson<NetworkRoomCommand>(payload);
                if (IsHost)
                {
                    if (command == null || guest == null ||
                        command.ownerId != guest.ownerId || senderId != (ulong)guest.ownerId)
                        return;
                    CompleteReturnToRoom(true);
                }
                else if (senderId == NetworkManager.ServerClientId)
                {
                    GameManager.I.ReturnToNetworkRoomAfterMatch();
                    Changed();
                }
                break;

            case NetworkMessageType.MatchResult:
                if (IsHost) return;
                GameManager.I.ReceiveNetworkMatchResult(
                    JsonUtility.FromJson<NetworkMatchResult>(payload));
                break;
        }
    }

    void ApplySnapshot(NetworkRoomSnapshot snapshot)
    {
        if (snapshot == null || snapshot.host == null) return;
        host = snapshot.host;
        guest = snapshot.guest;
        connected = snapshot.connected;
        hostReplay = snapshot.hostReplay;
        guestReplay = snapshot.guestReplay;
        matchMode = snapshot.matchMode == (int)NetworkMatchMode.Cooperative
            ? NetworkMatchMode.Cooperative : NetworkMatchMode.Versus;
        enemyCount = Mathf.Clamp(snapshot.enemyCount, 2, 4);
        if (guest != null && session && guest.ownerId < 0)
            guest.ownerId = (long)session.LocalClientId;
        Changed();
    }

    void PublishRoom()
    {
        if (!IsHost) return;
        session.SendToRemote(NetworkMessageType.RoomSnapshot, CreateSnapshot());
        Changed();
    }

    void SendLocalPlayerUpdate()
    {
        if (IsHost)
        {
            PublishRoom();
            return;
        }
        if (!session || !connected || guest == null) return;
        session.SendToServer(NetworkMessageType.RoomPlayerUpdate, guest);
    }

    NetworkRoomSnapshot CreateSnapshot()
    {
        return new NetworkRoomSnapshot
        {
            host = Copy(host),
            guest = Copy(guest),
            hostAddress = session ? session.HostAddress : string.Empty,
            connected = connected,
            hostReplay = hostReplay,
            guestReplay = guestReplay,
            matchMode = (int)matchMode,
            enemyCount = enemyCount
        };
    }

    void StartReplay()
    {
        hostReplay = guestReplay = false;
        if (host != null) host.ready = true;
        if (guest != null) guest.ready = true;
        NetworkRoomSnapshot snapshot = CreateSnapshot();
        snapshot.battleStartTime = session.NetworkTime +
            GameManager.VersusShowcaseDuration + GameManager.CombatCountdownDuration;
        snapshot.battleSeed = UnityEngine.Random.Range(1, int.MaxValue);
        session.LockRoomForBattle();
        session.SendToRemote(NetworkMessageType.StartMatch, snapshot);
        GameManager.I.StartNetworkBattle(snapshot, true);
        Changed();
    }

    void CompleteReturnToRoom(bool notifyRemote)
    {
        hostReplay = guestReplay = false;
        if (host != null) host.ready = false;
        if (guest != null) guest.ready = false;
        PublishRoom();
        if (notifyRemote)
            session.SendToRemote(NetworkMessageType.ReturnToRoom,
                new NetworkRoomCommand { ownerId = (long)session.LocalClientId });
        GameManager.I.ReturnToNetworkRoomAfterMatch();
        Changed();
    }

    void CaptureLocalLoadout(bool resetReady = true)
    {
        GameManager game = GameManager.I;
        NetworkPlayerInfo local = LocalPlayer;
        if (!game || local == null || !game.SelectedFighter) return;
        local.fighterId = game.SelectedFighter.Id;
        local.gunIndex = game.GunIndex;
        local.missileIndex = game.MissileIndex;
        local.missileCount = game.MissileCount;
        local.playerName = LocalPlayerName;
        if (resetReady) local.ready = false;
    }

    NetworkPlayerInfo CreateLocalPlayerInfo()
    {
        var player = new NetworkPlayerInfo
        {
            playerName = LocalPlayerName,
            gunIndex = 0,
            missileIndex = 0,
            missileCount = 0,
            ready = false
        };
        GameManager game = GameManager.I;
        if (game && game.SelectedFighter)
        {
            player.fighterId = game.SelectedFighter.Id;
            player.gunIndex = game.GunIndex;
            player.missileIndex = game.MissileIndex;
            player.missileCount = game.MissileCount;
        }
        return player;
    }

    NetworkPlayerInfo CreateDefaultGuestInfo(ulong ownerId)
    {
        FighterData fighter = GameManager.I ? GameManager.I.SelectedFighter : null;
        return new NetworkPlayerInfo
        {
            ownerId = (long)ownerId,
            playerName = "等待玩家",
            fighterId = fighter ? fighter.Id : string.Empty,
            gunIndex = GameManager.I ? GameManager.I.GunIndex : 0,
            missileIndex = GameManager.I ? GameManager.I.MissileIndex : 0,
            missileCount = GameManager.I ? GameManager.I.MissileCount : 0,
            ready = false
        };
    }

    NetworkPlayerInfo SanitizePlayerInfo(NetworkPlayerInfo player)
    {
        player.playerName = NormalizeName(player.playerName);
        if (string.IsNullOrEmpty(player.playerName)) player.playerName = "Player 2";
        if (player.playerName.Length > 12) player.playerName = player.playerName.Substring(0, 12);
        if (!IsPlayerInfoValid(player))
        {
            FighterData fallback = GameManager.I ? GameManager.I.SelectedFighter : null;
            if (fallback)
            {
                player.fighterId = fallback.Id;
                player.gunIndex = WeaponCatalog.DefaultGun(fallback.Id);
                player.missileIndex = Mathf.Max(0, WeaponCatalog.DefaultMissile(fallback.Id));
                player.missileCount = Mathf.Min(4, GameRules.Missiles[player.missileIndex].Maximum);
            }
            player.ready = false;
        }
        return player;
    }

    bool IsPlayerInfoValid(NetworkPlayerInfo player)
    {
        if (player == null || GameManager.I == null) return false;
        FighterData fighter = Array.Find(GameManager.I.Fighters,
            candidate => candidate && candidate.Id == player.fighterId);
        if (!fighter || !fighter.ModelPrefab) return false;
        int gun = player.gunIndex;
        int missile = player.missileIndex;
        return missile >= 0 && missile < GameRules.Missiles.Length &&
            player.missileCount >= 0 && player.missileCount <= GameRules.Missiles[missile].Maximum &&
            (gun < 0 || (gun < GameRules.Guns.Length &&
                (!WeaponCatalog.IsLoaded || WeaponCatalog.IsGunCompatible(fighter.Id, gun)))) &&
            (!WeaponCatalog.IsLoaded || WeaponCatalog.IsMissileCompatible(fighter.Id, missile));
    }

    static NetworkPlayerInfo Copy(NetworkPlayerInfo info)
    {
        return info == null ? null : JsonUtility.FromJson<NetworkPlayerInfo>(JsonUtility.ToJson(info));
    }

    static bool ValidateName(string playerName, out string error)
    {
        string value = NormalizeName(playerName);
        if (value.Length > 12)
        {
            error = "玩家名稱最多 12 個字元。";
            return false;
        }
        error = string.Empty;
        return true;
    }

    static string NormalizeName(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var clean = new System.Text.StringBuilder(value.Length);
        foreach (char character in value)
            if (!char.IsControl(character) && character != '<' && character != '>')
                clean.Append(character);
        string result = clean.ToString().Trim();
        return result;
    }

    void SetError(string message)
    {
        lastError = message;
        if (string.IsNullOrEmpty(message)) return;
        Debug.LogWarning(message, this);
        Changed();
    }

    void Changed()
    {
        revision++;
    }
}
