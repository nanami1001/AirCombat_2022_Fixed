using UnityEngine;

// 玩家與敵機共用的街機式飛行模型
[DefaultExecutionOrder(100)]
public class AircraftController : MonoBehaviour
{
    public float minSpeed = 50, maxSpeed = 160, acceleration = 45;
    public float pitchRate = 70, rollRate = 120, yawRate = 30, bankTurnRate = 35, autoLevel = 1.5f;
    bool hoverCapable;
    bool yamato;
    public FighterData Data { get; private set; }
    public float ManeuverabilityMultiplier { get; set; } = 1;
    public bool CanHover => hoverCapable;
    public bool IsYamato => yamato;
    public bool InvertCameraVertical { get; private set; }
    public float Speed { get; private set; } = 90;
    public float TargetSpeed { get; private set; } = 90;
    public Vector3 FlightDirection => flightDirection;
    public float EffectiveMaxSpeed
    {
        get
        {
            float minimum;
            float maximum;
            GetSpeedEnvelope(out minimum, out maximum);
            return maximum;
        }
    }
    public float NominalEffectiveMaxSpeed =>
        EffectiveMaxSpeed / Mathf.Max(afterburnerSpeedMultiplier, .01f);
    public bool OutOfBounds { get; private set; }
    public float LoadRatio { get; private set; }
    public Vector3 Velocity => flightDirection * Speed;
    bool wasOutOfBounds;

    [HideInInspector] public float pitch, roll, yaw, throttle; // -1..1
    [HideInInspector] public Vector3? steer;                    // AI 用
    Transform modelRoot;
    F14WingSweep wingSweep;
    Bounds visualBounds;
    Vector3 flightDirection = Vector3.forward;
    Vector3 maneuverLateralVelocity;
    Quaternion maneuverRotation;
    bool maneuverMotionActive, afterburnerActive;
    float afterburnerSpeedMultiplier = 1f, afterburnerAccelerationMultiplier = 1f;
    float afterburnerPitchRateMultiplier = 1f;
    float speedRecoveryDuration, speedRecoveryElapsed, speedRecoveryStart;

    public Bounds VisualBounds => visualBounds;

    public void Configure(FighterData spec, float maxSpeedMultiplier = 1f)
    {
        Data = spec;
        yamato = spec.IsYamato;
        minSpeed = Mathf.Max(0, spec.MinSpeed);
        maxSpeed = yamato ? spec.MaxSpeed : spec.MaxSpeed * Mathf.Clamp(maxSpeedMultiplier, .1f, 2f);
        minSpeed = Mathf.Min(minSpeed, maxSpeed);
        hoverCapable = spec.CanHover;
        InvertCameraVertical = spec.InvertCameraVertical;
        rollRate = spec.RollSpeed;
        pitchRate = spec.PitchSpeed;
        Speed = Mathf.Min(90, maxSpeed);
        TargetSpeed = Speed;
        flightDirection = transform.forward;
        ConfigureVisuals(spec);
        wingSweep = GetComponent<F14WingSweep>();
        if (spec.Id == "F14" && !wingSweep)
            wingSweep = gameObject.AddComponent<F14WingSweep>();
    }

    public void SetAfterburner(bool active, AfterburnerProfile tuning)
    {
        if (afterburnerActive == active) return;
        afterburnerActive = active;
        afterburnerSpeedMultiplier = active ? tuning.speedMultiplier : 1f;
        afterburnerAccelerationMultiplier = active ? tuning.accelerationMultiplier : 1f;
        afterburnerPitchRateMultiplier = active ? tuning.pitchRateMultiplier : 1f;
        if (active)
        {
            speedRecoveryDuration = 0;
            TargetSpeed = EffectiveMaxSpeed;
        }
        else
        {
            float minimum;
            float maximum;
            GetSpeedEnvelope(out minimum, out maximum);
            TargetSpeed = Mathf.Clamp(TargetSpeed, minimum, maximum);
            speedRecoveryStart = Mathf.Max(Speed, TargetSpeed);
            speedRecoveryDuration = Mathf.Max(0, tuning.recoveryDuration);
            speedRecoveryElapsed = 0;
        }
    }

    public void ApplyManeuverPose(Vector3 direction, Quaternion rotation, float speed,
        Vector3 lateralVelocity)
    {
        maneuverMotionActive = true;
        flightDirection = direction.sqrMagnitude > .0001f ? direction.normalized : transform.forward;
        maneuverRotation = rotation;
        maneuverLateralVelocity = lateralVelocity;
        Speed = Mathf.Max(0, speed);
        TargetSpeed = Speed;
    }

    // 由目前速度在指定秒數內緩慢回到目標速度
    public void RecoverSpeed(float target, float duration)
    {
        TargetSpeed = target;
        speedRecoveryStart = Speed;
        speedRecoveryDuration = duration;
        speedRecoveryElapsed = 0;
    }

    public void ClearManeuverPose()
    {
        maneuverMotionActive = false;
        maneuverLateralVelocity = Vector3.zero;
        flightDirection = transform.forward;
    }

    public void ApplyNetworkState(Vector3 direction, float speed, bool afterburner, bool wingsSwept)
    {
        flightDirection = direction.sqrMagnitude > .0001f ? direction.normalized : transform.forward;
        Speed = Mathf.Max(0, speed);
        TargetSpeed = Speed;
        if (afterburner != afterburnerActive)
        {
            AfterburnerProfile profile = ManeuverTuning.Current != null
                ? ManeuverTuning.Current.afterburner : null;
            if (profile != null) SetAfterburner(afterburner, profile);
        }
        if (wingSweep) wingSweep.SetSwept(wingsSwept);
    }

    public void AdjustSpeed(float direction)
    {
        if (Mathf.Approximately(direction, 0)) return;
        float increment = Mathf.Max(maxSpeed * .05f, 4f);
        float effectiveMinSpeed, effectiveMaxSpeed;
        GetSpeedEnvelope(out effectiveMinSpeed, out effectiveMaxSpeed);
        TargetSpeed = Mathf.Clamp(TargetSpeed + Mathf.Sign(direction) * increment,
            effectiveMinSpeed, effectiveMaxSpeed);
    }

    void GetSpeedEnvelope(out float effectiveMinSpeed, out float effectiveMaxSpeed)
    {
        if (yamato)
        {
            effectiveMinSpeed = Mathf.Min(minSpeed, maxSpeed);
            effectiveMaxSpeed = maxSpeed;
            return;
        }

        float normalizedLoad = Mathf.Clamp01(LoadRatio);
        float loadSpeedScale = 1 - .25f * normalizedLoad;
        float sweep = wingSweep ? wingSweep.SweepRatio : 1f;
        float wingSpeedScale = wingSweep ? Mathf.Lerp(.85f, 1.12f, sweep) : 1f;
        float wingMinSpeedScale = wingSweep ? Mathf.Lerp(.7f, 1f, sweep) : 1f;
        effectiveMaxSpeed = maxSpeed * loadSpeedScale * wingSpeedScale * afterburnerSpeedMultiplier;
        effectiveMinSpeed = Mathf.Min(minSpeed * wingMinSpeedScale, effectiveMaxSpeed);
    }

    void ConfigureVisuals(FighterData spec)
    {
        modelRoot = transform.Find("ModelRoot");
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            renderer.enabled = true;
            renderer.gameObject.layer = 0;
        }
        if (!modelRoot)
        {
            Debug.LogError(name + " 缺少 ModelRoot", this);
            return;
        }

        visualBounds = ModelLoader.Fit(transform, modelRoot,
            spec.ModelCorrection, AircraftSpecs.ModelSizeFor(spec));
        PlaceWeaponPoints(visualBounds.extents);
    }

    // 模型縮放後，槍口與掛架跟著新的外框擺放
    void PlaceWeaponPoints(Vector3 e)
    {
        Place("GunMuzzle", new Vector3(0, 0, e.z + .2f));
        Place("Missile_L_01", new Vector3(-e.x * .28f, -.1f, e.z * .25f));
        Place("Missile_R_01", new Vector3(e.x * .28f, -.1f, e.z * .25f));
        Place("Missile_L_02", new Vector3(-e.x * .55f, -.1f, 0));
        Place("Missile_R_02", new Vector3(e.x * .55f, -.1f, 0));
    }

    void Place(string pointName, Vector3 position)
    {
        Transform point = transform.Find("WeaponPoints/" + pointName);
        if (point) point.localPosition = position;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        WeaponController weapons = GetComponent<WeaponController>();
        LoadRatio = weapons ? weapons.LoadRatio : 0;
        float normalizedLoad = Mathf.Clamp01(LoadRatio);
        float agility = 1 - .35f * normalizedLoad;
        float accelerationScale = (1 - .25f * normalizedLoad) * afterburnerAccelerationMultiplier;
        float sweep = wingSweep ? wingSweep.SweepRatio : 1f;
        float wingHandlingScale = wingSweep ? Mathf.Lerp(1.25f, .8f, sweep) : 1f;
        float hoverHandlingScale = HoverTurnScale();
        float effectiveMinSpeed, effectiveMaxSpeed;
        GetSpeedEnvelope(out effectiveMinSpeed, out effectiveMaxSpeed);
        TargetSpeed = Mathf.Clamp(TargetSpeed + throttle * acceleration * accelerationScale * dt,
            effectiveMinSpeed, effectiveMaxSpeed);
        if (speedRecoveryDuration > 0)
        {
            speedRecoveryElapsed += dt;
            float recovery = Mathf.Clamp01(speedRecoveryElapsed / speedRecoveryDuration);
            Speed = Mathf.Lerp(speedRecoveryStart, Mathf.Clamp(TargetSpeed, effectiveMinSpeed, effectiveMaxSpeed), recovery);
            if (recovery >= 1) speedRecoveryDuration = 0;
        }
        else
            Speed = Mathf.MoveTowards(Speed, TargetSpeed, acceleration * accelerationScale * dt);

        Vector3 flat = new Vector3(transform.position.x, 0, transform.position.z);
        OutOfBounds = flat.magnitude > GameManager.ArenaRadius || transform.position.y < 60 || transform.position.y > 1200;
        if (OutOfBounds != wasOutOfBounds && GameManager.I && GameManager.I.Player &&
            GameManager.I.Player.gameObject == gameObject)
            Sfx.Play2D(OutOfBounds ? "return_to_battle" : "return_complete");
        wasOutOfBounds = OutOfBounds;

        if (OutOfBounds)
        {
            maneuverMotionActive = false;
            Turn(new Vector3(0, 500, 0) - transform.position, 60);
            flightDirection = transform.forward;
        }
        else if (maneuverMotionActive)
        {
            transform.rotation = maneuverRotation;
            transform.position += (flightDirection * Speed + maneuverLateralVelocity) * dt;
            return;
        }
        else if (steer.HasValue)
        {
            Turn(steer.Value, 55 * agility * ManeuverabilityMultiplier * wingHandlingScale * hoverHandlingScale);
            flightDirection = transform.forward;
        }
        else
        {
            transform.Rotate(-pitch * pitchRate * agility * wingHandlingScale * hoverHandlingScale *
                    afterburnerPitchRateMultiplier * dt,
                yaw * yawRate * agility * wingHandlingScale * hoverHandlingScale * dt,
                roll * rollRate * agility * wingHandlingScale * hoverHandlingScale * dt, Space.Self);
            if (Mathf.Abs(transform.forward.y) < .9f)
            {
                float bank = Vector3.SignedAngle(Vector3.ProjectOnPlane(Vector3.up, transform.forward), transform.up, transform.forward);
                transform.Rotate(0, -Mathf.Sin(bank * Mathf.Deg2Rad) * bankTurnRate * dt, 0, Space.World);
                if (roll == 0 && pitch == 0) transform.Rotate(0, 0, -bank * autoLevel * dt, Space.Self);
            }
            flightDirection = transform.forward;
        }
        transform.position += flightDirection * Speed * dt;
    }

    void Turn(Vector3 dir, float rate) =>
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), rate * Time.deltaTime);

    float HoverTurnScale() =>
        hoverCapable && Speed <= Mathf.Max(1f, maxSpeed * .05f) ? .25f : 1f;
}
