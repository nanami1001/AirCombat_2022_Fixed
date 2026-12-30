using System;
using UnityEngine;

public enum NetworkMessageType
{
    RoomPlayerUpdate = 1,
    RoomSnapshot = 2,
    StartMatch = 3,
    PlayerAction = 4,
    AircraftPose = 5,
    ShotFired = 6,
    CombatSnapshot = 7,
    MatchResult = 8,
    ReplayVote = 9,
    ReturnToRoom = 10
}

public enum NetworkMatchMode
{
    Versus = 0,
    Cooperative = 1
}

public enum NetworkActionKind
{
    Gun = 1,
    Missile = 2,
    Countermeasure = 3,
    Maneuver = 4,
    Surrender = 5,
    WeaponMode = 6,
    YamatoPrimary = 7,
    YamatoFinal = 8,
    YamatoFlakToggle = 9,
    YamatoFlakVolley = 10,
    YamatoBowCharge = 11,
    YamatoBowFire = 12,
    YamatoPrimaryCharge = 13
}

[Serializable]
public sealed class NetworkEnvelope
{
    public int type;
    public string payload;
}

[Serializable]
public sealed class NetworkPlayerInfo
{
    public long ownerId;
    public string playerName;
    public string fighterId;
    public int gunIndex;
    public int missileIndex;
    public int missileCount;
    public bool ready;
}

[Serializable]
public sealed class NetworkRoomSnapshot
{
    public NetworkPlayerInfo host;
    public NetworkPlayerInfo guest;
    public string hostAddress;
    public bool connected;
    public bool hostReplay;
    public bool guestReplay;
    public float battleStartTime;
    public int matchMode;
    public int enemyCount = 2;
    public int battleSeed;
}

[Serializable]
public sealed class NetworkPoseState
{
    public long ownerId;
    public Vector3 position;
    public Quaternion rotation;
    public Vector3 flightDirection;
    public float speed;
    public bool afterburner;
    public bool wingsSwept;
}

[Serializable]
public sealed class NetworkActionState
{
    public long ownerId;
    public long targetOwnerId;
    public int action;
    public int key;
    public int rollDirection;
    public float startTime;
    public Vector3 startPosition;
    public Quaternion startRotation;
    public Vector3 aimPoint;
    public bool hasAimPoint;
    public Vector3 flightDirection;
    public float speed;
    public bool afterburner;
    public bool wingsSwept;
    public Vector3[] projectileDirections;
}

[Serializable]
public sealed class NetworkShotState
{
    public long ownerId;
    public bool missile;
    public Vector3 position;
    public Quaternion rotation;
    public float speed;
    public float damage;
    public float range;
    public float turnRate;
    public float life;
    public float fuseRadius;
}

[Serializable]
public sealed class NetworkCombatState
{
    public long ownerId;
    public float hp;
    public float maxHp;
    public bool leakActive;
    public int gunAmmo;
    public int gunMaxAmmo;
    public int missiles;
    public float heat;
    public bool overheated;
    public float reload;
    public float lockProgress;
    public int countermeasures;
    public float countermeasureBoost;
    public bool yamatoFlakEnabled;
    public float yamatoPrimaryCooldown;
    public float yamatoPrimaryChargeRemaining;
    public float yamatoFinalCooldown;
    public float yamatoChargeRemaining;
}

[Serializable]
public sealed class NetworkMatchResult
{
    public long winnerOwnerId;
    public float duration;
    public int hostGunShots;
    public int hostGunHits;
    public int hostMissileShots;
    public int hostMissileHits;
    public int guestGunShots;
    public int guestGunHits;
    public int guestMissileShots;
    public int guestMissileHits;
    public int countermeasureEvades;
}

[Serializable]
public sealed class NetworkReplayVote
{
    public long ownerId;
    public bool accepted;
}

[Serializable]
public sealed class NetworkRoomCommand
{
    public long ownerId;
}
