using UnityEngine;

// 玩家與敵機共用的街機式飛行模型
public class AircraftController : MonoBehaviour
{
    public float minSpeed = 50, maxSpeed = 160, acceleration = 45;
    public float pitchRate = 70, rollRate = 120, yawRate = 30, bankTurnRate = 35, autoLevel = 1.5f;
    public float ManeuverabilityMultiplier { get; set; } = 1;
    public float Speed { get; private set; } = 90;
    public bool OutOfBounds { get; private set; }
    public float LoadRatio { get; private set; }
    public Vector3 Velocity => transform.forward * Speed;
    bool wasOutOfBounds;

    [HideInInspector] public float pitch, roll, yaw, throttle; // -1..1
    [HideInInspector] public Vector3? steer;                    // AI 用
    Transform modelRoot;
    Bounds visualBounds;

    public Bounds VisualBounds => visualBounds;

    public void Configure(FighterData spec)
    {
        maxSpeed = spec.MaxSpeed;
        rollRate = spec.RollSpeed;
        pitchRate = spec.PitchSpeed;
        Speed = Mathf.Min(90, maxSpeed);
        ConfigureVisuals(spec);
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
            AircraftSpecs.ModelRotation(spec.Id), AircraftSpecs.ModelSize);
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
        float agility = Mathf.Max(.1f, 1 - .35f * LoadRatio);
        float accelerationScale = Mathf.Max(.1f, 1 - .25f * LoadRatio);
        float speedScale = Mathf.Max(.1f, 1 - .15f * LoadRatio);
        float effectiveMaxSpeed = maxSpeed * speedScale;
        Speed = Mathf.Clamp(Speed + throttle * acceleration * accelerationScale * dt, minSpeed, effectiveMaxSpeed);

        Vector3 flat = new Vector3(transform.position.x, 0, transform.position.z);
        OutOfBounds = flat.magnitude > GameManager.ArenaRadius || transform.position.y < 60 || transform.position.y > 1200;
        if (OutOfBounds != wasOutOfBounds && GameManager.I && GameManager.I.Player &&
            GameManager.I.Player.gameObject == gameObject)
            Sfx.Play2D(OutOfBounds ? "return_to_battle" : "return_complete");
        wasOutOfBounds = OutOfBounds;

        if (OutOfBounds) Turn(new Vector3(0, 500, 0) - transform.position, 60);
        else if (steer.HasValue) Turn(steer.Value, 55 * agility * ManeuverabilityMultiplier);
        else
        {
            transform.Rotate(-pitch * pitchRate * agility * dt, yaw * yawRate * agility * dt,
                roll * rollRate * agility * dt, Space.Self);
            if (Mathf.Abs(transform.forward.y) < .9f)
            {
                float bank = Vector3.SignedAngle(Vector3.ProjectOnPlane(Vector3.up, transform.forward), transform.up, transform.forward);
                transform.Rotate(0, -Mathf.Sin(bank * Mathf.Deg2Rad) * bankTurnRate * dt, 0, Space.World);
                if (roll == 0 && pitch == 0) transform.Rotate(0, 0, -bank * autoLevel * dt, Space.Self);
            }
        }
        transform.position += transform.forward * Speed * dt;
    }

    void Turn(Vector3 dir, float rate) =>
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), rate * Time.deltaTime);
}
