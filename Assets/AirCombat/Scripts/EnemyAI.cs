using UnityEngine;

public class EnemyAI : MonoBehaviour
{
    AircraftController craft; WeaponController weapons;
    float breakUntil, nextMissile, nextEvadeCheck, evadeChance = .5f, missileInterval = 9;
    float reactionUntil, aiReaction = .9f, attackAggression = .75f;
    Vector3 breakDir;
    bool combatInitialized;
    public bool IsEvading => Time.time < breakUntil;

    void Awake() { craft = GetComponent<AircraftController>(); weapons = GetComponent<WeaponController>(); }

    public void Configure(GameRules.DifficultySpec difficulty)
    {
        evadeChance = difficulty.EvadeChance;
        missileInterval = difficulty.MissileInterval;
        aiReaction = difficulty.AIReaction;
        attackAggression = difficulty.AttackAggression;
        reactionUntil = Time.time + aiReaction;
        craft.ManeuverabilityMultiplier = difficulty.AIManeuverability;
        nextMissile = Time.time + missileInterval;
    }

    void Update()
    {
        craft.steer = null; craft.throttle = 0;
        if (!GameManager.I.CanFight)
        {
            if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, false);
            return;
        }
        if (!combatInitialized)
        {
            combatInitialized = true;
            reactionUntil = Time.time + aiReaction;
            nextMissile = Time.time + missileInterval;
        }

        var player = weapons.target.transform;
        Vector3 to = player.position - transform.position;
        float dist = to.magnitude;

        if (Time.time < reactionUntil)
        {
            craft.throttle = attackAggression < .6f ? -.25f : 0;
            craft.steer = to;
            if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, false);
            return;
        }

        bool threatened = false;
        foreach (var m in MissileController.Active)
            if (m.Target && m.Target.gameObject == gameObject && Vector3.Distance(m.transform.position, transform.position) < 250)
                threatened = true;

        if (Time.time > breakUntil && Time.time >= nextEvadeCheck && (dist < 120 || threatened))
        {
            nextEvadeCheck = Time.time + 3;
            if (Random.value < evadeChance)
            {
                breakUntil = Time.time + 2.5f;
                breakDir = (transform.right * (Random.value < .5f ? -1 : 1) + Vector3.up * Random.Range(-.3f, .5f)).normalized;
            }
        }

        if (Time.time < breakUntil)
        {
            if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, false);
            craft.steer = breakDir; craft.throttle = 1; return;
        }

        // 瞄準玩家前方一小段距離
        craft.steer = to + player.forward * player.GetComponent<AircraftController>().Speed * (dist / 900f);
        float pursuitThreshold = Mathf.Lerp(275f, 500f, 1f - attackAggression);
        craft.throttle = dist > pursuitThreshold ? attackAggression : -attackAggression;

        bool firingGun = GameManager.I.EnemyCanAttack &&
            dist < 450 && Vector3.Angle(transform.forward, to) < 5;
        if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, firingGun);
        if (firingGun) weapons.FireGun();
        if (GameManager.I.EnemyCanAttack && weapons.Locked && Time.time > nextMissile && dist > 200)
        {
            weapons.FireMissile();
            nextMissile = Time.time + missileInterval;
        }
    }
}
