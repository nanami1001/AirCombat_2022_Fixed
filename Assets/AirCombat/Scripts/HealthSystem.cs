using UnityEngine;

public class HealthSystem : MonoBehaviour
{
    const float LeakChance = .02f;
    const float LeakHealthThreshold = .4f;
    const float LeakDuration = 8f;
    const float LeakDamagePerSecond = .0025f;
    const float LeakSmokeInterval = .35f;

    public float Max { get; private set; }
    public float HP { get; private set; }
    public bool Dead => HP <= 0;
    public bool LeakActive => Time.time < leakUntil;
    public float LastDamaged { get; private set; } = -9;
    float leakUntil;
    bool leakTriggered;
    float nextLeakSmokeTime;

    public void Init(float max) { Max = HP = max; }

    public void ApplyNetworkState(float hp, float max, bool leaking)
    {
        Max = Mathf.Max(1f, max);
        HP = Mathf.Clamp(hp, 0, Max);
        leakUntil = leaking ? Time.time + LeakDuration : 0;
    }

    void Update()
    {
        if (GameManager.I && GameManager.I.IsNetworkBattle &&
            (!NetworkSession.I || !NetworkSession.I.IsHost)) return;
        if (!LeakActive || !GameManager.I || !GameManager.I.CanFight) return;
        if (Time.time >= nextLeakSmokeTime)
        {
            nextLeakSmokeTime = Time.time + LeakSmokeInterval;
            AircraftController aircraft = GetComponent<AircraftController>();
            Bounds bounds = aircraft ? aircraft.VisualBounds : new Bounds(Vector3.zero, Vector3.one * 4f);
            Vector3 localOffset = new Vector3(0, bounds.extents.y * .2f,
                -Mathf.Max(bounds.extents.z * .8f, 1f));
            float smokeSize = Mathf.Clamp(bounds.extents.magnitude * .5f, 1.5f, 4f);
            Effect.PlayVfx("smoke_puff_4x4", transform.TransformPoint(localOffset), 4, 1.4f, 5,
                smokeSize, new Color(.22f, .24f, .26f, .72f));
        }
        HP = Mathf.Max(0, HP - Max * LeakDamagePerSecond * Time.deltaTime);
        if (Dead) HandleDeath();
    }

    public void Damage(float amount)
    {
        if (GameManager.I && GameManager.I.IsNetworkBattle &&
            (!NetworkSession.I || !NetworkSession.I.IsHost)) return;
        if (Dead || !GameManager.I.CanFight) return;
        HP = Mathf.Max(0, HP - amount);
        LastDamaged = Time.time;

        bool isPlayer = (GameManager.I.Player && gameObject == GameManager.I.Player.gameObject) ||
            (GameManager.I.IsCooperativeBattle && GameManager.I.Enemy &&
             gameObject == GameManager.I.Enemy.gameObject);
        bool leakStarted = false;
        float leakChanceMultiplier = GameManager.I.DifficultySettings.PlayerOilLeakChanceMultiplier;
        if (isPlayer && !Dead && !leakTriggered && HP <= Max * LeakHealthThreshold &&
            Random.value < Mathf.Clamp01(LeakChance * leakChanceMultiplier))
        {
            leakUntil = Time.time + LeakDuration;
            leakTriggered = true;
            leakStarted = true;
        }
        if (leakStarted) Sfx.Play2D("leak_warning");
        if (Dead) HandleDeath();
    }

    void HandleDeath()
    {
        GameManager.I.Destroyed(this);
    }
}
