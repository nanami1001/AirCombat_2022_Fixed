using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

public sealed class NetworkSession : MonoBehaviour
{
    public const ushort Port = 7777;
    public const string ProtocolVersion = "1.1";
    const string MessageName = "AirCombatLAN";

    public static NetworkSession I { get; private set; }
    public event Action<ulong> PeerConnected;
    public event Action<ulong, string> PeerDisconnected;
    public event Action<ulong, NetworkMessageType, string> MessageReceived;

    NetworkManager manager;
    UnityTransport transport;
    bool intentionalStop;
    bool roomLockedForBattle;
    int pendingApprovals;
    float clientConnectStartedAt;
    bool clientDisconnectNotified;

    public bool IsRunning => manager && manager.IsListening;
    public bool IsHost => manager && manager.IsHost;
    public bool IsServer => manager && manager.IsServer;
    public bool IsClient => manager && manager.IsClient;
    public ulong LocalClientId => manager ? manager.LocalClientId : NetworkManager.ServerClientId;
    public string LastError { get; private set; }
    public string HostAddress { get; private set; }
    public float NetworkTime => manager && manager.IsListening
        ? (float)manager.ServerTime.Time : Time.time;
    public float PingMilliseconds
    {
        get
        {
            if (!manager || !manager.IsListening || !transport) return 0;
            ulong peer = IsServer ? RemoteClientId : NetworkManager.ServerClientId;
            return transport.GetCurrentRtt(peer);
        }
    }

    public ulong RemoteClientId
    {
        get
        {
            if (!manager || !manager.IsListening) return NetworkManager.ServerClientId;
            return manager.ConnectedClientsIds.FirstOrDefault(id => id != manager.LocalClientId);
        }
    }

    void Awake()
    {
        if (I && I != this)
        {
            Destroy(this);
            return;
        }
        I = this;
    }

    public bool StartHost()
    {
        LastError = string.Empty;
        intentionalStop = false;
        roomLockedForBattle = false;
        if (!CreateManager()) return false;
        transport.SetConnectionData("127.0.0.1", Port, "0.0.0.0");
        HostAddress = GetLocalIPv4Address();
        manager.ConnectionApprovalCallback = ApproveConnection;
        manager.OnClientConnectedCallback += HandleClientConnected;
        manager.OnClientDisconnectCallback += HandleClientDisconnected;
        manager.OnTransportFailure += HandleTransportFailure;
        manager.NetworkConfig.ConnectionApproval = true;
        manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(ProtocolVersion);

        if (!manager.StartHost())
        {
            LastError = "無法建立連線主機。";
            Debug.LogError(LastError, this);
            Shutdown();
            return false;
        }
        RegisterMessageHandler();
        return true;
    }

    public void ClearError()
    {
        LastError = string.Empty;
    }

    public void LockRoomForBattle()
    {
        roomLockedForBattle = true;
    }

    public bool StartClient(string ipv4Address)
    {
        LastError = string.Empty;
        intentionalStop = false;
        clientDisconnectNotified = false;
        if (!CreateManager()) return false;
        transport.SetConnectionData(ipv4Address, Port);
        HostAddress = ipv4Address;
        manager.OnClientConnectedCallback += HandleClientConnected;
        manager.OnClientDisconnectCallback += HandleClientDisconnected;
        manager.OnTransportFailure += HandleTransportFailure;
        manager.NetworkConfig.ConnectionApproval = true;
        manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(ProtocolVersion);

        if (!manager.StartClient())
        {
            LastError = "無法開始加入連線。";
            Debug.LogError(LastError, this);
            Shutdown();
            return false;
        }
        clientConnectStartedAt = Time.unscaledTime;
        RegisterMessageHandler();
        return true;
    }

    void Update()
    {
        if (!manager || !manager.IsListening || !manager.IsClient || manager.IsServer ||
            manager.IsConnectedClient || Time.unscaledTime - clientConnectStartedAt < 12f)
            return;

        LastError = "找不到主機，或防火牆封鎖 UDP 7777。";
        Debug.LogWarning(LastError, this);
        ulong localClientId = manager.LocalClientId;
        manager.Shutdown();
        if (!clientDisconnectNotified)
        {
            clientDisconnectNotified = true;
            PeerDisconnected?.Invoke(localClientId, LastError);
        }
    }

    bool CreateManager()
    {
        if (manager && manager.IsListening)
        {
            LastError = "目前已有連線工作階段。";
            return false;
        }

        var networkObject = new GameObject("AirCombat Network Manager");
        DontDestroyOnLoad(networkObject);
        manager = networkObject.AddComponent<NetworkManager>();
        transport = networkObject.AddComponent<UnityTransport>();
        manager.NetworkConfig = new NetworkConfig
        {
            NetworkTransport = transport,
            EnableSceneManagement = false,
            TickRate = 30,
            ClientConnectionBufferTimeout = 8
        };
        manager.NetworkConfig.ConnectionApproval = true;
        return true;
    }

    void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
        NetworkManager.ConnectionApprovalResponse response)
    {
        string version = Encoding.UTF8.GetString(request.Payload ?? Array.Empty<byte>());
        bool isFirstRemote = !roomLockedForBattle &&
            manager.ConnectedClientsIds.Count + pendingApprovals < 2;
        bool versionMatches = version == ProtocolVersion;
        response.Approved = isFirstRemote && versionMatches;
        if (response.Approved && request.ClientNetworkId != NetworkManager.ServerClientId)
            pendingApprovals++;
        response.CreatePlayerObject = false;
        response.Pending = false;
        response.Reason = !versionMatches
            ? "遊戲版本不相同，請使用相同版本。"
            : roomLockedForBattle ? "對戰已開始，不能加入中途的房間。"
            : isFirstRemote ? string.Empty : "房間最多只能有兩位玩家。";
    }

    void RegisterMessageHandler()
    {
        if (manager && manager.CustomMessagingManager != null)
            manager.CustomMessagingManager.RegisterNamedMessageHandler(MessageName, HandleMessage);
    }

    void HandleMessage(ulong senderId, FastBufferReader reader)
    {
        string json;
        reader.ReadValueSafe(out json);
        NetworkEnvelope envelope = JsonUtility.FromJson<NetworkEnvelope>(json);
        if (envelope == null || !Enum.IsDefined(typeof(NetworkMessageType), envelope.type))
        {
            Debug.LogWarning("Ignored an invalid LAN message.", this);
            return;
        }
        MessageReceived?.Invoke(senderId, (NetworkMessageType)envelope.type, envelope.payload);
    }

    void HandleClientConnected(ulong clientId)
    {
        pendingApprovals = Mathf.Max(0, pendingApprovals - 1);
        clientConnectStartedAt = 0;
        LastError = string.Empty;
        PeerConnected?.Invoke(clientId);
    }

    void HandleClientDisconnected(ulong clientId)
    {
        pendingApprovals = Mathf.Max(0, pendingApprovals - 1);
        if (!IsHost && manager && clientId == manager.LocalClientId)
            clientDisconnectNotified = true;
        string reason = manager ? manager.DisconnectReason : string.Empty;
        if (string.IsNullOrEmpty(reason))
            reason = !IsHost && manager && clientId == manager.LocalClientId
                ? (string.IsNullOrEmpty(LastError)
                    ? "找不到主機，或防火牆封鎖 UDP 7777。" : LastError)
                : "連線已中斷。";
        LastError = reason;
        PeerDisconnected?.Invoke(clientId, reason);
    }

    void HandleTransportFailure()
    {
        if (intentionalStop) return;
        LastError = "網路傳輸失敗，請檢查 IP、連接埠與防火牆設定。";
        Debug.LogWarning(LastError, this);
    }

    public void SendToServer<T>(NetworkMessageType type, T payload,
        NetworkDelivery delivery = NetworkDelivery.ReliableSequenced)
    {
        if (!manager || !manager.IsClient || manager.IsServer) return;
        Send(NetworkManager.ServerClientId, type, JsonUtility.ToJson(payload), delivery);
    }

    public void SendToRemote<T>(NetworkMessageType type, T payload,
        NetworkDelivery delivery = NetworkDelivery.ReliableSequenced)
    {
        if (!manager || !manager.IsServer || !manager.IsListening) return;
        ulong remote = RemoteClientId;
        if (remote == manager.LocalClientId) return;
        Send(remote, type, JsonUtility.ToJson(payload), delivery);
    }

    public void SendToPeer<T>(ulong clientId, NetworkMessageType type, T payload,
        NetworkDelivery delivery = NetworkDelivery.ReliableSequenced)
    {
        if (!manager || !manager.IsServer || !manager.IsListening) return;
        Send(clientId, type, JsonUtility.ToJson(payload), delivery);
    }

    void Send(ulong recipient, NetworkMessageType type, string payload, NetworkDelivery delivery)
    {
        NetworkEnvelope envelope = new NetworkEnvelope
        {
            type = (int)type,
            payload = payload
        };
        string json = JsonUtility.ToJson(envelope);
        using (var writer = new FastBufferWriter(Encoding.UTF8.GetByteCount(json) + 32,
            Allocator.Temp, 65536))
        {
            writer.WriteValueSafe(json);
            manager.CustomMessagingManager.SendNamedMessage(MessageName, recipient, writer, delivery);
        }
    }

    public void Stop()
    {
        intentionalStop = true;
        if (manager && manager.IsListening) manager.Shutdown();
        if (manager) Destroy(manager.gameObject);
        manager = null;
        transport = null;
        HostAddress = string.Empty;
    }

    void Shutdown()
    {
        Stop();
    }

    void OnDestroy()
    {
        if (I == this)
        {
            Stop();
            I = null;
        }
    }

    static string GetLocalIPv4Address()
    {
        IPAddress address = Dns.GetHostAddresses(Dns.GetHostName())
            .FirstOrDefault(candidate => candidate.AddressFamily == AddressFamily.InterNetwork &&
                !IPAddress.IsLoopback(candidate));
        return address != null ? address.ToString() : "127.0.0.1";
    }
}
