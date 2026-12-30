using UnityEngine;
using System.Collections.Generic;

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
    int simultaneousTargetLimit = 1;
    HealthSystem manualTarget;
    readonly List<HealthSystem> trackedTargets = new List<HealthSystem>();
    readonly Dictionary<HealthSystem, float> targetLockProgress =
        new Dictionary<HealthSystem, float>();

    public IReadOnlyList<HealthSystem> TrackedTargets => trackedTargets;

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

    public void SetSimultaneousTargetLimit(int count)
    {
        simultaneousTargetLimit = Mathf.Max(1, count);
    }

    public int TargetPriority(HealthSystem candidate) => trackedTargets.IndexOf(candidate) + 1;

    public bool SelectTargetSlot(int slot)
    {
        if (!GameManager.I || slot < 0) return false;

        var candidates = new List<HealthSystem>();
        foreach (HealthSystem candidate in GameManager.I.GetOpposingTargets(this))
            if (candidate && !candidate.Dead) candidates.Add(candidate);
        if (slot >= candidates.Count) return false;

        manualTarget = candidates[slot];
        target = manualTarget;
        if (!targetLockProgress.ContainsKey(target))
            targetLockProgress[target] = 0;
        targetLockProgress[target] = 0;
        Lock = 0;
        return true;
    }

    public bool CycleTarget()
    {
        // 目標切換不能只依賴「目前已進入鎖定範圍」的 trackedTargets。
        // 一對多模式中，第二、第三架敵機可能尚未進入鎖定角度，
        // 但玩家仍應可以先切換到它，再轉向追擊並重新建立鎖定。
        if (!GameManager.I) return false;

        var candidates = new List<HealthSystem>();
        foreach (HealthSystem candidate in GameManager.I.GetOpposingTargets(this))
            if (candidate && !candidate.Dead) candidates.Add(candidate);

        if (candidates.Count == 0)
        {
            manualTarget = null;
            target = null;
            Lock = 0;
            return false;
        }

        int index = target ? candidates.IndexOf(target) : -1;
        int nextIndex = (index + 1 + candidates.Count) % candidates.Count;
        manualTarget = candidates[nextIndex];
        target = manualTarget;

        if (!targetLockProgress.ContainsKey(target))
            targetLockProgress[target] = 0;

        targetLockProgress[target] = 0;
        Lock = 0;
        return true;
    }

    public void HandleTargetDestroyed(HealthSystem destroyed)
    {
        if (!destroyed) return;
        if (manualTarget == destroyed) manualTarget = null;
        if (target == destroyed) target = null;
        targetLockProgress.Remove(destroyed);

        if (!GameManager.I || !GameManager.I.CanFight)
        {
            Lock = 0;
            return;
        }

        // 立即尋找下一個仍存活的敵方目標，不必等待下一幀。
        foreach (HealthSystem candidate in GameManager.I.GetOpposingTargets(this))
        {
            if (!candidate || candidate.Dead) continue;
            manualTarget = candidate;
            target = candidate;
            targetLockProgress.TryAdd(candidate, 0);
            Lock = 0;
            return;
        }

        Lock = 0;
    }

    public float LockProgressFor(HealthSystem candidate)
    {
        return candidate && targetLockProgress.TryGetValue(candidate, out float progress)
            ? progress : 0;
    }

    public void ApplyEnemyCountCompensation(int enemyCount, int gunClass, int missileClass)
    {
        if (gunEnabled)
            MaximumAmmo = Ammo = GameRules.GunAmmoCompensationForEnemyCount(gunClass, enemyCount);
        missiles = GameRules.MissileCompensationForEnemyCount(missileClass, enemyCount);
    }

    void Update()
    {
        Heat = Mathf.Max(0, Heat - .35f * Time.deltaTime);
        if (Heat < .3f) Overheated = false;
        Reload = Mathf.Max(0, Reload - Time.deltaTime);

        if (GameManager.I && GameManager.I.Player == this && !GetComponent<YamatoWeaponController>())
        {
            RefreshMultiTargetLocks();
            return;
        }

        bool inSight = false;
        if (target && !target.Dead && GameManager.I.CanFight)
        {
            Vector3 to = target.transform.position - transform.position;
            YamatoWeaponController yamato = GetComponent<YamatoWeaponController>();
            float requiredLock = (yamato ? yamato.LockTime : missileSelected ? Missile.LockTime : Gun.LockTime) *
                LockTimeMultiplier;
            inSight = to.magnitude < lockRange && Vector3.Angle(transform.forward, to) < EffectiveLockAngle;
            lockTime = requiredLock;
        }
        Lock = Mathf.Clamp01(Lock + Time.deltaTime * (inSight ? 1 / lockTime : -2));
    }

    void RefreshMultiTargetLocks()
    {
        GameManager game = GameManager.I;
        if (!game) return;
        var allOpponents = new List<HealthSystem>();
        foreach (HealthSystem candidate in game.GetOpposingTargets(this))
            if (candidate && !candidate.Dead) allOpponents.Add(candidate);

        // trackedTargets 代表「目前符合鎖定範圍／角度、可同時追蹤」的目標。
        // 它不能拿來限制 manualTarget，否則切換到遠方或側後方敵機時會立即失去目標。
        var candidates = new List<HealthSystem>();
        foreach (HealthSystem candidate in allOpponents)
        {
            Vector3 to = candidate.transform.position - transform.position;
            if (to.sqrMagnitude > lockRange * lockRange ||
                Vector3.Angle(transform.forward, to) > EffectiveLockAngle) continue;
            candidates.Add(candidate);
        }
        candidates.Sort((left, right) =>
        {
            float leftHealth = left.HP / Mathf.Max(left.Max, 1f);
            float rightHealth = right.HP / Mathf.Max(right.Max, 1f);
            int healthOrder = leftHealth.CompareTo(rightHealth);
            if (healthOrder != 0) return healthOrder;
            return (left.transform.position - transform.position).sqrMagnitude.CompareTo(
                (right.transform.position - transform.position).sqrMagnitude);
        });
        if (candidates.Count > simultaneousTargetLimit)
            candidates.RemoveRange(simultaneousTargetLimit, candidates.Count - simultaneousTargetLimit);

        for (int i = trackedTargets.Count - 1; i >= 0; i--)
        {
            HealthSystem previous = trackedTargets[i];
            if (candidates.Contains(previous)) continue;
            trackedTargets.RemoveAt(i);
            targetLockProgress.Remove(previous);
        }
        foreach (HealthSystem candidate in candidates)
        {
            if (!targetLockProgress.ContainsKey(candidate))
                targetLockProgress[candidate] = 0;
            float requiredLock = (missileSelected ? Missile.LockTime : Gun.LockTime) *
                LockTimeMultiplier;
            bool inSight = Vector3.Angle(transform.forward,
                candidate.transform.position - transform.position) <= EffectiveLockAngle;
            targetLockProgress[candidate] = Mathf.Clamp01(targetLockProgress[candidate] +
                Time.deltaTime * (inSight ? 1 / Mathf.Max(requiredLock, .01f) : -2));
        }
        trackedTargets.Clear();
        trackedTargets.AddRange(candidates);
        if (manualTarget && (!allOpponents.Contains(manualTarget) || manualTarget.Dead))
            manualTarget = null;

        if (manualTarget)
        {
            target = manualTarget;
            if (!targetLockProgress.ContainsKey(target))
                targetLockProgress[target] = 0;

            Vector3 toManualTarget = target.transform.position - transform.position;
            bool manualInSight = toManualTarget.sqrMagnitude <= lockRange * lockRange &&
                Vector3.Angle(transform.forward, toManualTarget) <= EffectiveLockAngle;
            float requiredLock = (missileSelected ? Missile.LockTime : Gun.LockTime) *
                LockTimeMultiplier;
            targetLockProgress[target] = Mathf.Clamp01(
                targetLockProgress[target] +
                Time.deltaTime * (manualInSight ? 1f / Mathf.Max(requiredLock, .01f) : -2f));
            Lock = targetLockProgress[target];
            lockTime = requiredLock;
        }
        else if (trackedTargets.Count > 0)
        {
            target = trackedTargets[0];
            Lock = LockProgressFor(target);
        }
        else
        {
            target = allOpponents.Count > 0 ? allOpponents[0] : null;
            Lock = target ? LockProgressFor(target) : 0;
        }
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
        float shotDamage = gunDamage * DamageScale;
        projectile.Init(this, target, Gun.Speed, shotDamage, gunRange);
        GameManager.I.RecordGunShot(this);
        if (GameManager.I.IsNetworkBattle && NetworkSession.I && NetworkSession.I.IsHost)
            NetworkSession.I.SendToRemote(NetworkMessageType.ShotFired, new NetworkShotState
            {
                ownerId = GetComponent<NetworkAircraft>().OwnerId,
                position = origin,
                rotation = Quaternion.LookRotation(dir),
                speed = Gun.Speed,
                damage = shotDamage,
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
