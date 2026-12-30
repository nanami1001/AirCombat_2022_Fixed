using UnityEngine;

public class EnemyAI : MonoBehaviour
{
    AircraftController craft; WeaponController weapons;
    ManeuverController maneuvers;
    HealthSystem health;
    FighterData fighter;
    float breakUntil, nextMissile, nextEvadeCheck, nextManeuverCheck, evadeChance = .5f, missileInterval = 9;
    float reactionUntil, aiReaction = .9f, attackAggression = .75f;
    Vector3 breakDir;
    bool combatInitialized;
    static readonly string[] MissileEvasionOrder =
        { "jturn", "highg_roll", "pendulum", "cobra", "kulbit" };
    static readonly string[] GunEvasionOrder =
        { "highg_roll", "jturn", "cobra", "pendulum", "kulbit" };
    public bool IsEvading => Time.time < breakUntil;

    void Awake()
    {
        craft = GetComponent<AircraftController>();
        weapons = GetComponent<WeaponController>();
        maneuvers = GetComponent<ManeuverController>();
        health = GetComponent<HealthSystem>();
    }

    public void Configure(GameRules.DifficultySpec difficulty, FighterData aircraftData)
    {
        fighter = aircraftData;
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
        if (health && health.Dead)
        {
            if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, false);
            return;
        }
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

        if (maneuvers && maneuvers.InputLocked)
        {
            if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, false);
            return;
        }

        GameManager game = GameManager.I;
        if (!game.Player)
        {
            if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, false);
            return;
        }
        bool isAttackAircraft = game.CanEnemyAttack(weapons);
        HealthSystem playerHealth = game.GetEnemyTarget(weapons);
        if (!playerHealth)
        {
            if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, false);
            return;
        }
        Transform player = playerHealth.transform;
        AircraftController playerAircraft = playerHealth.GetComponent<AircraftController>();
        weapons.target = isAttackAircraft ? playerHealth : null;
        Vector3 to = player.position - transform.position;
        float dist = to.magnitude;

        bool missileThreat = HasIncomingMissile();
        bool gunThreat = HasIncomingGunfire();
        bool threatened = missileThreat || gunThreat;
        if (threatened && Time.time >= nextManeuverCheck)
        {
            nextManeuverCheck = Time.time + 1f;
            if (Random.value < evadeChance && TryStartEvasiveManeuver(missileThreat))
            {
                if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, false);
                return;
            }
        }

        if (Time.time < reactionUntil)
        {
            craft.throttle = attackAggression < .6f ? -.25f : 0;
            craft.steer = to;
            if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, false);
            return;
        }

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
        Vector3 supportOffset = isAttackAircraft
            ? Vector3.zero
            : player.right * (Mathf.Sign(transform.position.x - player.position.x) * 180f);
        Vector3 separation = Vector3.zero;
        foreach (WeaponController other in game.Enemies)
        {
            if (!other || other == weapons) continue;
            Vector3 away = transform.position - other.transform.position;
            float distance = away.magnitude;
            if (distance > 0.01f && distance < 140f)
                separation += away.normalized * (140f - distance);
        }
        craft.steer = to + supportOffset +
            player.forward * (playerAircraft ? playerAircraft.Speed : 0) * (dist / 900f) +
            separation * 2f;
        float pursuitThreshold = Mathf.Lerp(275f, 500f, 1f - attackAggression);
        craft.throttle = dist > pursuitThreshold ? attackAggression : -attackAggression;

        bool firingGun = isAttackAircraft && GameManager.I.EnemyCanAttack &&
            dist < 450 && Vector3.Angle(transform.forward, to) < 5;
        if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, firingGun);
        if (firingGun) weapons.FireGun();
        if (isAttackAircraft && GameManager.I.EnemyCanAttack &&
            weapons.Locked && Time.time > nextMissile && dist > 200)
        {
            weapons.FireMissile();
            nextMissile = Time.time + missileInterval;
        }
    }

    bool HasIncomingMissile()
    {
        foreach (MissileController missile in MissileController.Active)
        {
            if (!missile || missile.Target != health) continue;
            if ((missile.transform.position - transform.position).sqrMagnitude < 250f * 250f)
                return true;
        }
        return false;
    }

    bool HasIncomingGunfire()
    {
        const float threatWindow = .75f;
        const float missDistance = 12f;
        foreach (ProjectileController projectile in ProjectileController.Active)
        {
            if (!projectile || projectile.Target != health || projectile.Speed <= 0) continue;
            Vector3 relativePosition = transform.position - projectile.transform.position;
            Vector3 relativeVelocity = craft.Velocity -
                projectile.transform.forward * projectile.Speed;
            float relativeSpeedSquared = relativeVelocity.sqrMagnitude;
            if (relativeSpeedSquared < .01f) continue;

            float timeToClosest = -Vector3.Dot(relativePosition, relativeVelocity) /
                relativeSpeedSquared;
            if (timeToClosest <= 0 || timeToClosest > threatWindow) continue;
            Vector3 closestApproach = relativePosition + relativeVelocity * timeToClosest;
            if (closestApproach.sqrMagnitude <= missDistance * missDistance) return true;
        }
        return false;
    }

    bool TryStartEvasiveManeuver(bool missileThreat)
    {
        if (!maneuvers || !fighter) return false;
        int rollDirection = Random.value < .5f ? -1 : 1;
        if (fighter.Afterburner)
        {
            if (maneuvers.AfterburnerActive || maneuvers.AfterburnerCooldownRemaining > 0)
                return false;
            return maneuvers.TryActivate(1, rollDirection);
        }

        string[] order = missileThreat ? MissileEvasionOrder : GunEvasionOrder;
        foreach (string id in order)
        {
            if (!SupportsManeuver(id) || maneuvers.CooldownRemaining(id) > 0) continue;
            ManeuverCatalog.ManeuverInfo info = ManeuverCatalog.Find(id);
            if (info != null && maneuvers.TryActivate(info.Key, rollDirection)) return true;
        }
        return false;
    }

    bool SupportsManeuver(string id)
    {
        if (fighter.Maneuvers == null) return false;
        foreach (string supported in fighter.Maneuvers)
            if (supported == id) return true;
        return false;
    }
}
