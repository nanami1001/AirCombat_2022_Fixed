using UnityEngine;

public class WeaponController : MonoBehaviour
{
    public HealthSystem target;
    public float gunDamage = 4, fireInterval = .08f, gunRange = 600, spread = .6f, hitRadius = 5;
    public float lockRange = 900, lockAngle = 15, lockTime = 1.5f, missileCooldown = 3;
    public int missiles = 6;
    [HideInInspector] public bool missileSelected;

    public float Heat { get; private set; }          // 0..1
    public bool Overheated { get; private set; }
    public float Lock { get; private set; }          // 0..1
    public bool Locked => Lock >= 1;
    public float Reload { get; private set; }
    public float LastHit { get; private set; } = -9;
    public int Ammo { get; private set; }
    public int MaximumAmmo { get; private set; }
    public float LoadoutWeight { get; private set; }
    public float LoadoutLimit { get; private set; }
    public float LoadRatio => LoadoutLimit > 0 ? LoadoutWeight / LoadoutLimit : 0;
    public float DamageScale { get; set; } = 1;
    public float LockTimeMultiplier { get; set; } = 1;
    public float LockAngleMultiplier { get; set; } = 1;
    public float EffectiveLockAngle => lockAngle * LockAngleMultiplier;
    public bool CanFireMissile => GameManager.I && GameManager.I.CanFight && target && !target.Dead &&
        Locked && Reload <= 0 && missiles > 0 && IsMissileTargetInEnvelope();
    public GameRules.GunSpec Gun { get; private set; }
    public GameRules.MissileSpec Missile { get; private set; }
    public AudioSource GunAudio { get; set; }
    float missileHitChance = .7f;
    float missileHitChanceBonus;
    float missileHitChanceBoostUntil;
    float aimSpread = 1;
    float heatPerShot = .03f;
    float nextShot;
    int nextMissilePoint;
    bool gunEnabled = true;

    public void Configure(GameRules.GunSpec gun, GameRules.MissileSpec missile, int missileCount,
        float payloadLimit, float hitChance, float spreadMultiplier, bool hasGun = true)
    {
        Gun = gun;
        Missile = missile;
        missiles = missileCount;
        gunEnabled = hasGun;
        LoadoutLimit = payloadLimit;
        missileHitChance = hitChance;
        aimSpread = spreadMultiplier;
        gunDamage = gun.Damage;
        fireInterval = 1f / gun.FireRate;
        gunRange = gun.Range;
        lockTime = missile.LockTime;
        MaximumAmmo = Ammo = hasGun ? gun.Ammo : 0;
        heatPerShot = Mathf.Max(.01f, fireInterval / gun.OverheatSeconds);
        LoadoutWeight = (hasGun ? gun.Weight : 0) + missile.Weight * missiles;
    }

    void Update()
    {
        Heat = Mathf.Max(0, Heat - .35f * Time.deltaTime);
        if (Heat < .3f) Overheated = false;
        Reload = Mathf.Max(0, Reload - Time.deltaTime);

        bool inSight = false;
        if (target && !target.Dead && GameManager.I.CanFight)
        {
            Vector3 to = target.transform.position - transform.position;
            float requiredLock = (missileSelected ? Missile.LockTime : Gun.LockTime) * LockTimeMultiplier;
            inSight = to.magnitude < lockRange && Vector3.Angle(transform.forward, to) < EffectiveLockAngle;
            lockTime = requiredLock;
        }
        Lock = Mathf.Clamp01(Lock + Time.deltaTime * (inSight ? 1 / lockTime : -2));
    }

    public void FireGun()
    {
        if (GameManager.I && GameManager.I.IsNetworkBattle &&
            (!NetworkSession.I || !NetworkSession.I.IsHost)) return;
        if (!gunEnabled || !GameManager.I.CanFight || Overheated || Ammo <= 0 || Time.time < nextShot) return;
        nextShot = Time.time + fireInterval;
        Ammo--;
        if ((Heat += heatPerShot) >= 1) Overheated = true;

        float cone = spread * aimSpread;
        Vector3 dir = Quaternion.Euler(Random.Range(-cone, cone), Random.Range(-cone, cone), 0) * transform.forward;
        Transform muzzle = transform.Find("WeaponPoints/GunMuzzle");
        Vector3 origin = muzzle ? muzzle.position : transform.position + transform.forward * 6;
        Vector3 shotDirection = muzzle ? muzzle.forward : transform.forward;
        GameObject bullet = GameManager.Shape(PrimitiveType.Cube, null, origin,
            new Vector3(.35f, .35f, 12f), Color.yellow);
        bullet.name = "Gun Projectile";
        dir = Quaternion.FromToRotation(transform.forward, shotDirection) * dir;
        bullet.transform.rotation = Quaternion.LookRotation(dir);
        ProjectileController projectile = bullet.AddComponent<ProjectileController>();
        projectile.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(dir));
        projectile.Init(this, target, Gun.Speed, gunDamage, gunRange);
        GameManager.I.RecordGunShot(this);
        if (GameManager.I.IsNetworkBattle && NetworkSession.I && NetworkSession.I.IsHost)
            NetworkSession.I.SendToRemote(NetworkMessageType.ShotFired, new NetworkShotState
            {
                ownerId = GetComponent<NetworkAircraft>().OwnerId,
                position = origin,
                rotation = Quaternion.LookRotation(dir),
                speed = Gun.Speed,
                damage = gunDamage,
                range = gunRange
            }, Unity.Netcode.NetworkDelivery.UnreliableSequenced);
    }

    public void FireMissile()
    {
        if (GameManager.I && GameManager.I.IsNetworkBattle &&
            (!NetworkSession.I || !NetworkSession.I.IsHost)) return;
        if (!CanFireMissile) return;
        missiles--;
        LoadoutWeight -= Missile.Weight;
        Reload = missileCooldown;
        GameManager.I.RecordMissileShot(this);
        Sfx.PlayAt("missile_launch", transform.position);
        string[] pointNames = { "Missile_L_01", "Missile_R_01", "Missile_L_02", "Missile_R_02" };
        Transform point = transform.Find("WeaponPoints/" + pointNames[nextMissilePoint++ % pointNames.Length]);
        Vector3 launchPosition = point ? point.position : transform.position - transform.up * 2;
        Quaternion launchRotation = point ? point.rotation : transform.rotation;
        MissileController.Launch(this, launchPosition, launchRotation,
            Missile, CurrentMissileHitChance, DamageScale);
        if (GameManager.I.IsNetworkBattle && NetworkSession.I && NetworkSession.I.IsHost)
            NetworkSession.I.SendToRemote(NetworkMessageType.ShotFired, new NetworkShotState
            {
                ownerId = GetComponent<NetworkAircraft>().OwnerId,
                missile = true,
                position = launchPosition,
                rotation = launchRotation,
                speed = Missile.Speed,
                damage = Missile.Damage * DamageScale,
                turnRate = Missile.TurnRate,
                life = 7f,
                fuseRadius = 7f
            });
    }

    public void ApplyNetworkState(NetworkCombatState state)
    {
        Ammo = Mathf.Clamp(state.gunAmmo, 0, Mathf.Max(0, state.gunMaxAmmo));
        MaximumAmmo = Mathf.Max(0, state.gunMaxAmmo);
        missiles = Mathf.Max(0, state.missiles);
        Heat = Mathf.Clamp01(state.heat);
        Overheated = state.overheated;
        Reload = Mathf.Max(0, state.reload);
        Lock = Mathf.Clamp01(state.lockProgress);
    }

    public float CurrentMissileHitChance =>
        Mathf.Clamp01(missileHitChance + (Time.time < missileHitChanceBoostUntil ? missileHitChanceBonus : 0));

    public void ApplyMissileHitChanceBoost(float bonus, float until)
    {
        missileHitChanceBonus = Mathf.Max(missileHitChanceBonus, Mathf.Clamp01(bonus));
        missileHitChanceBoostUntil = Mathf.Max(missileHitChanceBoostUntil, until);
    }

    bool IsMissileTargetInEnvelope()
    {
        Vector3 toTarget = target.transform.position - transform.position;
        return toTarget.sqrMagnitude <= lockRange * lockRange &&
            Vector3.Angle(transform.forward, toTarget) <= EffectiveLockAngle;
    }

    public void ReportHit() => LastHit = Time.time;
}
