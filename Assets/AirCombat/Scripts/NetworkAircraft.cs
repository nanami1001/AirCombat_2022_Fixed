using Unity.Netcode;
using UnityEngine;

[DefaultExecutionOrder(120)]
public sealed class NetworkAircraft : MonoBehaviour
{
    const float PoseInterval = 1f / 30f;
    const float InterpolationRate = 16f;

    AircraftController aircraft;
    WeaponController weapons;
    NetworkPoseState targetPose;
    float nextPoseTime;
    float nextGunRequestTime;
    float nextMissileRequestTime;
    float nextYamatoPrimaryRequestTime;

    public long OwnerId { get; private set; }
    public bool IsLocallyOwned { get; private set; }

    public void Configure(long ownerId, bool locallyOwned)
    {
        OwnerId = ownerId;
        IsLocallyOwned = locallyOwned;
        aircraft = GetComponent<AircraftController>();
        weapons = GetComponent<WeaponController>();
        if (aircraft) aircraft.enabled = locallyOwned;
        if (NetworkSession.I)
        {
            NetworkSession.I.MessageReceived -= HandleMessage;
            NetworkSession.I.MessageReceived += HandleMessage;
        }
    }

    void OnDestroy()
    {
        if (NetworkSession.I) NetworkSession.I.MessageReceived -= HandleMessage;
    }

    void Update()
    {
        if (!GameManager.I || !GameManager.I.IsNetworkBattle ||
            GameManager.I.Current == GameManager.State.Ending ||
            GameManager.I.Current == GameManager.State.Over ||
            !NetworkSession.I || !NetworkSession.I.IsRunning) return;

        if (IsLocallyOwned)
        {
            HealthSystem health = GetComponent<HealthSystem>();
            if (health && health.Dead)
            {
                if (aircraft) aircraft.enabled = false;
                PlayerPilot pilot = GetComponent<PlayerPilot>();
                if (pilot) pilot.enabled = false;
                if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, false);
                return;
            }
            if (Time.unscaledTime < nextPoseTime) return;
            nextPoseTime = Time.unscaledTime + PoseInterval;
            SendPose();
            return;
        }
        if (targetPose == null) return;

        float blend = 1f - Mathf.Exp(-InterpolationRate * Time.unscaledDeltaTime);
        transform.position = Vector3.Lerp(transform.position, targetPose.position, blend);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetPose.rotation, blend);
        if (aircraft)
            aircraft.ApplyNetworkState(targetPose.flightDirection, targetPose.speed,
                targetPose.afterburner, targetPose.wingsSwept);
    }

    public void RequestAction(NetworkActionKind action, int key = 0, int rollDirection = 1,
        Vector3? aimPoint = null)
    {
        if (!IsLocallyOwned || !GameManager.I || !GameManager.I.IsNetworkBattle) return;
        if (action == NetworkActionKind.YamatoPrimary && !aimPoint.HasValue) return;
        if (action == NetworkActionKind.Gun)
        {
            float interval = weapons ? Mathf.Max(.03f, weapons.fireInterval) : .08f;
            if (Time.unscaledTime < nextGunRequestTime) return;
            nextGunRequestTime = Time.unscaledTime + interval;
        }
        else if (action == NetworkActionKind.Missile)
        {
            if (Time.unscaledTime < nextMissileRequestTime) return;
            nextMissileRequestTime = Time.unscaledTime + .2f;
        }
        else if (action == NetworkActionKind.YamatoPrimary)
        {
            if (Time.unscaledTime < nextYamatoPrimaryRequestTime) return;
            nextYamatoPrimaryRequestTime = Time.unscaledTime + 1.1f;
        }
        var request = new NetworkActionState
        {
            ownerId = OwnerId,
            action = (int)action,
            key = key,
            rollDirection = rollDirection,
            hasAimPoint = aimPoint.HasValue,
            aimPoint = aimPoint.GetValueOrDefault()
        };
        if (weapons && weapons.target)
        {
            NetworkAircraft targetAircraft = weapons.target.GetComponent<NetworkAircraft>();
            if (targetAircraft) request.targetOwnerId = targetAircraft.OwnerId;
        }
        if (action == NetworkActionKind.Maneuver && aircraft)
        {
            ManeuverController maneuvers = GetComponent<ManeuverController>();
            F14WingSweep sweep = GetComponent<F14WingSweep>();
            request.startTime = NetworkSession.I.NetworkTime;
            request.startPosition = transform.position;
            request.startRotation = transform.rotation;
            request.flightDirection = aircraft.FlightDirection;
            request.speed = aircraft.Speed;
            request.afterburner = maneuvers && maneuvers.AfterburnerActive;
            request.wingsSwept = sweep && sweep.IsSwept;
        }
        if (NetworkSession.I.IsHost)
            GameManager.I.ProcessNetworkAction(NetworkSession.I.LocalClientId, request);
        else
            NetworkSession.I.SendToServer(NetworkMessageType.PlayerAction, request);
    }

    void SendPose()
    {
        if (!aircraft) return;
        ManeuverController maneuvers = GetComponent<ManeuverController>();
        F14WingSweep sweep = GetComponent<F14WingSweep>();
        var pose = new NetworkPoseState
        {
            ownerId = OwnerId,
            position = transform.position,
            rotation = transform.rotation,
            flightDirection = aircraft.FlightDirection,
            speed = aircraft.Speed,
            afterburner = maneuvers && maneuvers.AfterburnerActive,
            wingsSwept = sweep && sweep.IsSwept
        };
        if (NetworkSession.I.IsHost)
            NetworkSession.I.SendToRemote(NetworkMessageType.AircraftPose, pose,
                NetworkDelivery.UnreliableSequenced);
        else
            NetworkSession.I.SendToServer(NetworkMessageType.AircraftPose, pose,
                NetworkDelivery.UnreliableSequenced);
    }

    void HandleMessage(ulong senderId, NetworkMessageType type, string payload)
    {
        if (!GameManager.I || !GameManager.I.IsNetworkBattle) return;
        if (type == NetworkMessageType.AircraftPose)
        {
            if (IsLocallyOwned) return;
            if (NetworkSession.I.IsHost && senderId != (ulong)OwnerId) return;
            if (!NetworkSession.I.IsHost && senderId != NetworkManager.ServerClientId) return;
            NetworkPoseState pose = JsonUtility.FromJson<NetworkPoseState>(payload);
            if (pose == null || pose.ownerId != OwnerId) return;
            if (!IsFinite(pose.position.x) || !IsFinite(pose.position.y) ||
                !IsFinite(pose.position.z) || !IsFinite(pose.speed) ||
                !IsFinite(pose.flightDirection.x) || !IsFinite(pose.flightDirection.y) ||
                !IsFinite(pose.flightDirection.z) || !IsValidRotation(pose.rotation) ||
                pose.position.y < -100 || pose.position.y > 3000 ||
                pose.position.sqrMagnitude > GameManager.ArenaRadius * GameManager.ArenaRadius * 9f)
                return;
            pose.speed = Mathf.Clamp(pose.speed, 0, 400);
            pose.rotation = pose.rotation.normalized;
            targetPose = pose;
            return;
        }

        if (type == NetworkMessageType.PlayerAction)
        {
            NetworkActionState action = JsonUtility.FromJson<NetworkActionState>(payload);
            if (action == null || action.ownerId != OwnerId) return;
            if (NetworkSession.I.IsHost)
            {
                if (!IsLocallyOwned && senderId == (ulong)OwnerId)
                    GameManager.I.ProcessNetworkAction(senderId, action);
            }
            else if (senderId == NetworkManager.ServerClientId &&
                action.ownerId == OwnerId && IsLocallyOwned)
            {
                NetworkActionKind kind = (NetworkActionKind)action.action;
                if (kind == NetworkActionKind.Countermeasure)
                {
                    Effect.CountermeasureFlare(transform.position - transform.forward * 4);
                    Sfx.PlayAt("countermeasure_release", transform.position);
                }
                else if (kind == NetworkActionKind.YamatoPrimary ||
                    kind == NetworkActionKind.YamatoPrimaryCharge ||
                    kind == NetworkActionKind.YamatoFinal ||
                    kind == NetworkActionKind.YamatoFlakToggle ||
                    kind == NetworkActionKind.YamatoFlakVolley ||
                    kind == NetworkActionKind.YamatoBowCharge ||
                    kind == NetworkActionKind.YamatoBowFire)
                    PlayRemoteAction(action);
            }
            else if (!IsLocallyOwned && senderId == NetworkManager.ServerClientId)
            {
                PlayRemoteAction(action);
            }
            return;
        }

        if (type == NetworkMessageType.ShotFired &&
            !NetworkSession.I.IsHost && senderId == NetworkManager.ServerClientId)
        {
            NetworkShotState shot = JsonUtility.FromJson<NetworkShotState>(payload);
            if (shot != null) SpawnVisualShot(shot);
        }

        if (type == NetworkMessageType.CombatSnapshot &&
            !NetworkSession.I.IsHost && senderId == NetworkManager.ServerClientId)
        {
            NetworkCombatState state = JsonUtility.FromJson<NetworkCombatState>(payload);
            if (state != null && state.ownerId == OwnerId)
            {
                HealthSystem health = GetComponent<HealthSystem>();
                if (health) health.ApplyNetworkState(state.hp, state.maxHp, state.leakActive);
                if (weapons) weapons.ApplyNetworkState(state);
                YamatoWeaponController yamato = GetComponent<YamatoWeaponController>();
                if (yamato) yamato.ApplyNetworkState(state);
                CountermeasureController countermeasures = GetComponent<CountermeasureController>();
                if (countermeasures)
                    countermeasures.ApplyNetworkState(state.countermeasures, state.countermeasureBoost);
            }
        }
    }

    void PlayRemoteAction(NetworkActionState action)
    {
        switch ((NetworkActionKind)action.action)
        {
            case NetworkActionKind.Maneuver:
                ManeuverController maneuver = GetComponent<ManeuverController>();
                if (maneuver)
                {
                    if (aircraft && IsValidRotation(action.startRotation) &&
                        IsFinite(action.startPosition.x) && IsFinite(action.startPosition.y) &&
                        IsFinite(action.startPosition.z) && IsFinite(action.speed) &&
                        IsFinite(action.flightDirection.x) && IsFinite(action.flightDirection.y) &&
                        IsFinite(action.flightDirection.z))
                    {
                        transform.SetPositionAndRotation(action.startPosition, action.startRotation.normalized);
                        aircraft.ApplyNetworkState(action.flightDirection, action.speed,
                            action.afterburner, action.wingsSwept);
                    }
                    maneuver.TryActivate(action.key, action.rollDirection);
                }
                break;
            case NetworkActionKind.Countermeasure:
                Effect.CountermeasureFlare(transform.position - transform.forward * 4);
                Sfx.PlayAt("countermeasure_release", transform.position);
                break;
            case NetworkActionKind.WeaponMode:
                if (weapons) weapons.missileSelected = action.key != 0;
                break;
            case NetworkActionKind.YamatoPrimary:
                YamatoWeaponController primary = GetComponent<YamatoWeaponController>();
                if (primary && action.hasAimPoint) primary.PlayPrimaryVisual(action.aimPoint);
                break;
            case NetworkActionKind.YamatoPrimaryCharge:
                YamatoWeaponController chargingPrimary = GetComponent<YamatoWeaponController>();
                if (chargingPrimary && action.hasAimPoint)
                    chargingPrimary.PlayPrimaryChargeVisual(action.aimPoint);
                break;
            case NetworkActionKind.YamatoFinal:
                YamatoWeaponController finalWeapon = GetComponent<YamatoWeaponController>();
                if (finalWeapon) finalWeapon.PlayFinalVisual();
                break;
            case NetworkActionKind.YamatoBowCharge:
                YamatoWeaponController chargingWeapon = GetComponent<YamatoWeaponController>();
                if (chargingWeapon) chargingWeapon.PlayBowChargeVisual();
                break;
            case NetworkActionKind.YamatoBowFire:
                YamatoWeaponController firedWeapon = GetComponent<YamatoWeaponController>();
                if (firedWeapon) firedWeapon.PlayBowFireVisual(action.startPosition, action.flightDirection);
                break;
            case NetworkActionKind.YamatoFlakToggle:
                YamatoWeaponController flak = GetComponent<YamatoWeaponController>();
                if (flak) flak.SetFlakEnabled(action.key != 0);
                break;
            case NetworkActionKind.YamatoFlakVolley:
                YamatoWeaponController firingFlak = GetComponent<YamatoWeaponController>();
                if (firingFlak) firingFlak.PlayFlakVolleyVisual(action.projectileDirections);
                break;
        }
    }

    void SpawnVisualShot(NetworkShotState shot)
    {
        if (shot.ownerId != OwnerId) return;
        if (shot.missile)
        {
            long targetOwner = OwnerId == (long)NetworkSession.I.LocalClientId
                ? (long)NetworkSession.I.RemoteClientId : (long)NetworkSession.I.LocalClientId;
            NetworkAircraft target = GameManager.I.GetNetworkAircraft(targetOwner);
            HealthSystem targetHealth = target ? target.GetComponent<HealthSystem>() : null;
            MissileController.LaunchVisual(shot, targetHealth);
            return;
        }

        GameObject bullet = GameManager.Shape(PrimitiveType.Cube, null, shot.position,
            new Vector3(.35f, .35f, 12f), Color.yellow);
        bullet.name = "Remote Gun Projectile";
        bullet.transform.rotation = shot.rotation;
        bullet.AddComponent<ProjectileController>().InitVisual(shot.speed, shot.range);
    }

    static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    static bool IsValidRotation(Quaternion value)
    {
        float magnitudeSquared = value.x * value.x + value.y * value.y +
            value.z * value.z + value.w * value.w;
        return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z) &&
            IsFinite(value.w) && magnitudeSquared > .5f && magnitudeSquared < 1.5f;
    }
}
