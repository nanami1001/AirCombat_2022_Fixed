using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-100)]
public sealed class ManeuverController : MonoBehaviour
{
    enum FlightState { Idle, Maneuver, Recovery }

    AircraftController aircraft;
    FighterData fighter;
    F14WingSweep wingSweep;
    CameraController cameraController;
    ManeuverVfxController effects;
    ManeuverTuning tuning;
    FlightState state;
    ManeuverProfile activeProfile;
    int phase;
    float phaseElapsed, statusUntil, afterburnerElapsed, afterburnerCooldownUntil;
    float initialSpeed, initialEffectiveMaxSpeed;
    Vector3 initialDirection, initialRight, initialForward;
    Quaternion initialRotation;
    bool afterburnerActive, restoreWingSweep;
    float rollDirectionSign = 1f;
    readonly Dictionary<string, float> cooldownEnds = new Dictionary<string, float>();

    public bool AfterburnerActive => afterburnerActive;
    public bool InputLocked => state != FlightState.Idle;

    // 機動中的閃避率：機砲＝子彈擦過的機率；飛彈＝命中率降低的比例
    public float GunEvadeChance => Evasion(.6f, .4f, .35f, .3f, .3f);
    public float MissileEvadeChance => Evasion(.4f, .4f, .3f, .3f, .2f);

    float Evasion(float highGRoll, float cobra, float pendulum, float kulbit, float jturn)
    {
        if (state == FlightState.Idle || activeProfile == null) return 0;
        switch (activeProfile.id)
        {
            case "highg_roll": return highGRoll;
            case "cobra": return cobra;
            case "pendulum": return pendulum;
            case "kulbit": return kulbit;
            case "jturn": return jturn;
            default: return 0;
        }
    }
    float scriptedTime, nextVapor;

    // 目前機動完成比例 0..1，供鏡頭使用
    public float ManeuverProgress
    {
        get
        {
            if (state == FlightState.Idle || activeProfile == null) return 0;
            if (ManeuverPaths.Has(activeProfile.id))
                return Mathf.Clamp01(scriptedTime / ManeuverPaths.Duration(activeProfile.id));
            float total = 0, elapsed = phaseElapsed;
            for (int i = 0; i < activeProfile.phaseDurations.Length; i++)
            {
                total += activeProfile.phaseDurations[i];
                if (i < phase) elapsed += activeProfile.phaseDurations[i];
            }
            return total > 0 ? Mathf.Clamp01(elapsed / total) : 0;
        }
    }
    public string CurrentManeuverName => activeProfile == null
        ? string.Empty
        : ManeuverCatalog.Find(activeProfile.id)?.Name ?? activeProfile.id;
    public string StatusMessage { get; private set; }

    public void Configure(FighterData spec)
    {
        fighter = spec;
        tuning = ManeuverTuning.Current;
        aircraft = GetComponent<AircraftController>();
        wingSweep = GetComponent<F14WingSweep>();
        if (!aircraft || !fighter)
        {
            Debug.LogError("ManeuverController requires FighterData and AircraftController.", this);
            return;
        }
        effects = GetComponent<ManeuverVfxController>();
        if (!effects) effects = gameObject.AddComponent<ManeuverVfxController>();
        effects.Configure(aircraft, tuning != null ? tuning.afterburner : null);
    }

    void Awake()
    {
        aircraft = GetComponent<AircraftController>();
        wingSweep = GetComponent<F14WingSweep>();
        tuning = ManeuverTuning.Current;
    }

    void Update()
    {
        GameManager game = GameManager.I;
        if (!game) return;
        if (game.BattlePaused) return;
        if (!game.CanFight)
        {
            AbortBattle();
            return;
        }

        if (StatusMessage != null && Time.time >= statusUntil) StatusMessage = null;
        if (aircraft.OutOfBounds)
        {
            AbortBattle();
            return;
        }

        if (afterburnerActive)
        {
            afterburnerElapsed += Time.deltaTime;
            if (afterburnerElapsed >= tuning.afterburner.duration) EndAfterburner();
        }
        if (state != FlightState.Idle) UpdateManeuver();
    }

    public bool TryActivate(int key, int rollDirection)
    {
        if (state != FlightState.Idle || afterburnerActive || !GameManager.I ||
            !GameManager.I.CanFight || !aircraft || !fighter) return false;
        if (tuning == null)
        {
            Debug.LogError("Maneuver tuning is unavailable; refusing to activate.", this);
            ShowStatus("機動調校資料缺失");
            return false;
        }

        if (fighter.Afterburner)
        {
            TryStartAfterburner();
            return true;
        }

        ManeuverCatalog.ManeuverInfo info = null;
        foreach (ManeuverCatalog.ManeuverInfo candidate in ManeuverCatalog.All)
            if (candidate.Key == key) { info = candidate; break; }
        if (info == null) return false;
        if (!Supports(info.Id))
        {
            ShowStatus("此機型無此機動");
            return false;
        }
        ManeuverProfile profile = tuning.Find(info.Id);
        if (profile == null || !profile.IsValid)
        {
            Debug.LogError("Missing or invalid tuning profile for maneuver '" + info.Id + "'.", this);
            ShowStatus("機動資料錯誤");
            return false;
        }

        float cooldownUntil;
        if (cooldownEnds.TryGetValue(info.Id, out cooldownUntil) && Time.time < cooldownUntil)
        {
            ShowStatus("冷卻中");
            return false;
        }
        string failedCondition = ValidateStart(profile);
        if (failedCondition != null)
        {
            ShowStatus(failedCondition);
            return false;
        }

        activeProfile = profile;
        state = FlightState.Maneuver;
        phase = 0;
        phaseElapsed = 0;
        scriptedTime = 0;
        nextVapor = 0;
        cooldownEnds[profile.id] = Time.time + profile.cooldown;
        initialDirection = aircraft.FlightDirection.normalized;
        initialRotation = transform.rotation;
        initialRight = initialRotation * Vector3.right;
        initialForward = initialRotation * Vector3.forward;
        initialSpeed = aircraft.Speed;
        initialEffectiveMaxSpeed = aircraft.EffectiveMaxSpeed;
        StatusMessage = null;
        effects.BeginManeuver(profile.id);
        effects.SetManeuverPhase(profile.id, 0);
        if (profile.id == "highg_roll" && rollDirection < 0)
            rollDirectionSign = -1f;
        else
            rollDirectionSign = 1f;
        return true;
    }

    bool Supports(string id)
    {
        if (fighter.Maneuvers == null) return false;
        foreach (string supported in fighter.Maneuvers)
            if (supported == id) return true;
        return false;
    }

    string ValidateStart(ManeuverProfile profile)
    {
        float speedRatio = aircraft.Speed / Mathf.Max(aircraft.EffectiveMaxSpeed, 1f);
        if (speedRatio < profile.minSpeedRatio || speedRatio > profile.maxSpeedRatio)
            return "速度不符";
        float height = transform.position.y;
        if (height < profile.minAltitude || height > profile.maxAltitude)
            return height < profile.minAltitude ? "高度不足" : "高度超出範圍";

        float margin = tuning.boundaryMargin;
        Vector3 flat = new Vector3(transform.position.x, 0, transform.position.z);
        if (flat.magnitude >= GameManager.ArenaRadius - margin ||
            height <= 60f + margin || height >= 1200f - margin)
            return "接近戰區邊界";
        // 鐘擺與眼鏡蛇會向前移動一段，預留距離
        if (ManeuverPaths.Has(profile.id))
        {
            Vector3 heading = aircraft.FlightDirection;
            Vector3 glideEnd = flat + new Vector3(heading.x, 0, heading.z).normalized * aircraft.Speed * (profile.id == "cobra" ? 3.9f : 3f);
            if (glideEnd.magnitude >= GameManager.ArenaRadius - 40f) return "接近戰區邊界";
        }
        return null;
    }

    void UpdateScripted()
    {
        scriptedTime += Time.deltaTime;
        ManeuverPaths.Pose pose = ManeuverPaths.Evaluate(activeProfile.id, scriptedTime, initialRotation,
            initialDirection, initialSpeed, initialEffectiveMaxSpeed);
        if (pose.phase != phase)
        {
            phase = pose.phase;
            effects.SetManeuverPhase(activeProfile.id, phase);
        }
        aircraft.ApplyManeuverPose(pose.direction, pose.body, pose.speed, Vector3.zero);
        if (pose.vapor && scriptedTime >= nextVapor)
        {
            nextVapor = scriptedTime + .25f;
            effects.Vapor();
        }
        if (!pose.done) return;

        transform.rotation = pose.body;
        aircraft.ClearManeuverPose();
        if (activeProfile.id == "pendulum")
            aircraft.RecoverSpeed(initialSpeed, ManeuverPaths.PendulumRecoverySeconds);
        effects.EndManeuver();
        state = FlightState.Idle;
        activeProfile = null;
    }

    void UpdateManeuver()
    {
        if (ManeuverPaths.Has(activeProfile.id))
        {
            UpdateScripted();
            return;
        }
        float duration = activeProfile.phaseDurations[phase];
        phaseElapsed += Time.deltaTime;
        if (duration <= 0)
        {
            Debug.LogError("Maneuver phase duration must be greater than zero: " + activeProfile.id, this);
            AbortBattle();
            return;
        }
        while (phaseElapsed >= duration)
        {
            phaseElapsed -= duration;
            phase++;
            if (phase >= activeProfile.phaseDurations.Length)
            {
                FinishManeuver();
                return;
            }
            duration = activeProfile.phaseDurations[phase];
            if (duration <= 0)
            {
                Debug.LogError("Maneuver phase duration must be greater than zero: " + activeProfile.id, this);
                AbortBattle();
                return;
            }
            effects.SetManeuverPhase(activeProfile.id, phase);
        }

        if (phase == activeProfile.phaseDurations.Length - 1) state = FlightState.Recovery;
        float progress = Mathf.Clamp01(phaseElapsed / duration);
        // 所有階段串成一條連續曲線，避免在階段交界處頓挫
        int count = activeProfile.phaseDurations.Length;
        var times = new float[count + 1];
        var pitches = new float[count + 1];
        var rolls = new float[count + 1];
        var headings = new float[count + 1];
        var paths = new float[count + 1];
        var speeds = new float[count + 1];
        speeds[0] = initialSpeed / Mathf.Max(initialEffectiveMaxSpeed, 1f);
        float rollSign = activeProfile.id == "highg_roll" ? rollDirectionSign : 1f;
        float now = phaseElapsed;
        for (int i = 0; i < count; i++)
        {
            times[i + 1] = times[i] + activeProfile.phaseDurations[i];
            if (i < phase) now += activeProfile.phaseDurations[i];
            pitches[i + 1] = activeProfile.bodyPitch[i];
            rolls[i + 1] = activeProfile.bodyRoll[i] * rollSign;
            headings[i + 1] = headings[i] + Mathf.DeltaAngle(headings[i], activeProfile.heading[i]);
            paths[i + 1] = activeProfile.flightPitch[i];
            speeds[i + 1] = SpeedRatioAtPhase(i);
        }
        float pitch = ManeuverPaths.Curve(times, pitches, now);
        float roll = ManeuverPaths.Curve(times, rolls, now);
        float heading = ManeuverPaths.Curve(times, headings, now);
        float flightPitch = ManeuverPaths.Curve(times, paths, now);
        float speedRatio = ManeuverPaths.Curve(times, speeds, now);

        Quaternion body = Quaternion.AngleAxis(heading, Vector3.up) *
            Quaternion.AngleAxis(pitch, initialRight) *
            Quaternion.AngleAxis(roll, initialForward) * initialRotation;
        Vector3 direction = Quaternion.AngleAxis(heading, Vector3.up) *
            Quaternion.AngleAxis(flightPitch, initialRight) * initialDirection;
        Vector3 lateralVelocity = Vector3.zero;
        if (activeProfile.lateralOffset != 0 && phase == 1)
            // 側移速度由零漸增再漸減，總位移不變
            lateralVelocity = initialRotation * Vector3.right *
                (activeProfile.lateralOffset / activeProfile.phaseDurations[phase] *
                 (1 - Mathf.Cos(progress * 2 * Mathf.PI)));
        float speed = Mathf.Max(0, speedRatio) * initialEffectiveMaxSpeed;
        aircraft.ApplyManeuverPose(direction, body, speed, lateralVelocity);
    }

    float SpeedRatioAtPhase(int phaseIndex)
    {
        float basis = activeProfile.speedUsesMinimum[phaseIndex]
            ? aircraft.minSpeed : initialEffectiveMaxSpeed;
        return activeProfile.speedRatio[phaseIndex] * basis / Mathf.Max(initialEffectiveMaxSpeed, 1f);
    }

    void FinishManeuver()
    {
        bool reverseHeading = activeProfile.id == "pendulum" || activeProfile.id == "jturn";
        transform.rotation = reverseHeading
            ? Quaternion.AngleAxis(180f, Vector3.up) * initialRotation : initialRotation;
        aircraft.ApplyManeuverPose(reverseHeading ? -initialDirection : initialDirection,
            transform.rotation, Mathf.Min(aircraft.Speed, aircraft.EffectiveMaxSpeed), Vector3.zero);
        aircraft.ClearManeuverPose();
        effects.EndManeuver();
        state = FlightState.Idle;
        activeProfile = null;
    }

    void TryStartAfterburner()
    {
        if (Time.time < afterburnerCooldownUntil)
        {
            ShowStatus("冷卻中");
            return;
        }
        AfterburnerProfile profile = tuning.afterburner;
        if (profile == null || !profile.IsValid)
        {
            Debug.LogError("Afterburner tuning is missing or invalid.", this);
            ShowStatus("加力燃燒室調校資料缺失");
            return;
        }
        StatusMessage = null;
        afterburnerActive = true;
        afterburnerElapsed = 0;
        if (wingSweep)
        {
            restoreWingSweep = wingSweep.IsSwept;
            wingSweep.SetSwept(true);
        }
        aircraft.SetAfterburner(true, profile);
        NetworkAircraft networkAircraft = GetComponent<NetworkAircraft>();
        cameraController = Camera.main && (!GameManager.I || !GameManager.I.IsNetworkBattle ||
            !networkAircraft || networkAircraft.IsLocallyOwned)
            ? Camera.main.GetComponent<CameraController>() : null;
        if (cameraController) cameraController.FieldOfViewOffset = profile.fieldOfViewOffset;
        if (effects) effects.SetAfterburnerActive(true);
        float aftOffset = aircraft.VisualBounds.extents.z * .8f;
        Effect.AfterburnerBurst(transform.position - transform.forward * Mathf.Max(aftOffset, 1f),
            profile.flashDuration);
    }

    void EndAfterburner()
    {
        if (!afterburnerActive) return;
        afterburnerActive = false;
        aircraft.SetAfterburner(false, tuning.afterburner);
        afterburnerCooldownUntil = Time.time + tuning.afterburner.cooldown;
        if (wingSweep) wingSweep.SetSwept(restoreWingSweep);
        if (cameraController) cameraController.FieldOfViewOffset = 0;
        if (effects) effects.SetAfterburnerActive(false);
        cameraController = null;
    }

    void ShowStatus(string message)
    {
        StatusMessage = message;
        statusUntil = Time.time + 1f;
    }

    public float CooldownRemaining(string id)
    {
        float until;
        return cooldownEnds.TryGetValue(id, out until) ? Mathf.Max(0, until - Time.time) : 0;
    }

    public float AfterburnerCooldownRemaining =>
        Mathf.Max(0, afterburnerCooldownUntil - Time.time);

    public void AbortBattle()
    {
        if (state != FlightState.Idle && aircraft) aircraft.ClearManeuverPose();
        if (effects) effects.EndManeuver();
        state = FlightState.Idle;
        activeProfile = null;
        StatusMessage = null;
        if (afterburnerActive && aircraft) EndAfterburner();
        if (cameraController) cameraController.FieldOfViewOffset = 0;
    }

    void OnDisable() => AbortBattle();
    void OnDestroy() => AbortBattle();
}
