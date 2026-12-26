using UnityEngine;

public class HealthSystem : MonoBehaviour
{
    const float LeakChance = .02f;
    const float LeakHealthThreshold = .4f;
    const float LeakDuration = 8f;
    const float LeakDamagePerSecond = .0025f;

    public float Max { get; private set; }
    public float HP { get; private set; }
    public bool Dead => HP <= 0;
    public bool LeakActive => Time.time < leakUntil;
    public float LastDamaged { get; private set; } = -9;
    float leakUntil;
    bool leakTriggered;

    public void Init(float max) { Max = HP = max; }

    void Update()
    {
        if (!LeakActive || !GameManager.I || !GameManager.I.CanFight) return;
        HP = Mathf.Max(0, HP - Max * LeakDamagePerSecond * Time.deltaTime);
        if (Dead) HandleDeath();
    }

    public void Damage(float amount)
    {
        if (Dead || !GameManager.I.CanFight) return;
        HP = Mathf.Max(0, HP - amount);
        LastDamaged = Time.time;

        bool isPlayer = gameObject == GameManager.I.Player.gameObject;
        bool leakStarted = false;
        if (isPlayer && !Dead && !leakTriggered && HP <= Max * LeakHealthThreshold && Random.value < LeakChance)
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
        Effect.Burst(transform.position, 30);
        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        GetComponent<AircraftController>().enabled = false;
        GameManager.I.Destroyed(this);
    }
}
