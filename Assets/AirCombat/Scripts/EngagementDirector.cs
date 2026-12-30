using System.Collections.Generic;
using UnityEngine;

public sealed class EngagementDirector : MonoBehaviour
{
    const float ReinforcementInterval = 8f;
    const float LostLockReleaseDelay = 3f;
    const float DisengagementCooldown = 6f;

    sealed class TargetPressure
    {
        public HealthSystem Target;
        public readonly List<WeaponController> Attackers = new List<WeaponController>();
        public readonly Dictionary<WeaponController, float> LostLockTimes =
            new Dictionary<WeaponController, float>();
        public readonly Dictionary<WeaponController, float> UnavailableUntil =
            new Dictionary<WeaponController, float>();
        public float LockedPressureTime;
        public float DisengagedAt = -1f;
        public float WarningAt = -1f;
        public float ReplacementAvailableAt;
        public int AttackSlots = 1;
    }

    readonly List<WeaponController> aircraft = new List<WeaponController>();
    readonly List<TargetPressure> targetPressures = new List<TargetPressure>();
    readonly Dictionary<WeaponController, TargetPressure> assignments =
        new Dictionary<WeaponController, TargetPressure>();

    public int AttackSlots => targetPressures.Count > 0 ? targetPressures[0].AttackSlots : 0;
    public float ReinforcementWarningRemaining
    {
        get
        {
            float remaining = 0;
            foreach (TargetPressure pressure in targetPressures)
            {
                if (pressure.WarningAt < 0) continue;
                float candidate = Mathf.Max(0, pressure.WarningAt - Time.time);
                if (remaining <= 0 || candidate < remaining) remaining = candidate;
            }
            return remaining;
        }
    }

    public void Configure(IEnumerable<WeaponController> opponents,
        IEnumerable<HealthSystem> targets = null)
    {
        aircraft.Clear();
        targetPressures.Clear();
        assignments.Clear();
        if (opponents != null)
            foreach (WeaponController weapon in opponents)
                if (weapon)
                {
                    aircraft.Add(weapon);
                    weapon.target = null;
                }

        if (targets == null && GameManager.I && GameManager.I.Player)
            targets = new[] { GameManager.I.Player.GetComponent<HealthSystem>() };
        if (targets != null)
            foreach (HealthSystem target in targets)
                if (target)
                {
                    var pressure = new TargetPressure { Target = target };
                    foreach (WeaponController weapon in aircraft)
                        pressure.LostLockTimes[weapon] = 0;
                    targetPressures.Add(pressure);
                }
        FillSlots();
    }

    public bool IsAttacking(WeaponController weapon)
    {
        return weapon && assignments.ContainsKey(weapon);
    }

    public HealthSystem TargetFor(WeaponController weapon)
    {
        return weapon && assignments.TryGetValue(weapon, out TargetPressure pressure)
            ? pressure.Target : null;
    }

    void Update()
    {
        GameManager game = GameManager.I;
        if (!game || !game.CanFight ||
            (game.IsNetworkBattle && (!NetworkSession.I || !NetworkSession.I.IsHost)))
        {
            ClearAssignments();
            return;
        }

        foreach (TargetPressure pressure in targetPressures)
        {
            if (!pressure.Target || pressure.Target.Dead)
            {
                ReleaseTargetAssignments(pressure);
                continue;
            }

            bool anyLocked = false;
            for (int i = pressure.Attackers.Count - 1; i >= 0; i--)
            {
                WeaponController weapon = pressure.Attackers[i];
                HealthSystem health = weapon ? weapon.GetComponent<HealthSystem>() : null;
                if (!weapon || !health || health.Dead)
                {
                    if (weapon) pressure.ReplacementAvailableAt =
                        Mathf.Max(pressure.ReplacementAvailableAt, Time.time + 3f);
                    ReleaseAttacker(pressure, weapon);
                    continue;
                }

                weapon.target = pressure.Target;
                if (weapon.Locked)
                {
                    pressure.LostLockTimes[weapon] = 0;
                    anyLocked = true;
                }
                else
                {
                    float lost = pressure.LostLockTimes.TryGetValue(weapon, out float value)
                        ? value + Time.deltaTime : Time.deltaTime;
                    pressure.LostLockTimes[weapon] = lost;
                    if (lost >= LostLockReleaseDelay && pressure.Attackers.Count > 1)
                    {
                        ReleaseAttacker(pressure, weapon);
                        pressure.UnavailableUntil[weapon] = Time.time + DisengagementCooldown;
                        pressure.AttackSlots = Mathf.Max(1, pressure.AttackSlots - 1);
                    }
                }
            }

            bool cooldownActive = pressure.DisengagedAt >= 0 &&
                Time.time - pressure.DisengagedAt < DisengagementCooldown;
            if (anyLocked)
            {
                if (cooldownActive)
                {
                    pressure.LockedPressureTime = 0;
                    pressure.WarningAt = -1;
                }
                else
                {
                    pressure.DisengagedAt = -1;
                    pressure.LockedPressureTime += Time.deltaTime;
                    if (pressure.WarningAt < 0 &&
                        pressure.LockedPressureTime >= ReinforcementInterval - 2f)
                        pressure.WarningAt = Time.time + 2f;
                    if (pressure.LockedPressureTime >= ReinforcementInterval)
                    {
                        pressure.AttackSlots = Mathf.Min(game.AliveEnemyCount,
                            pressure.AttackSlots + 1);
                        pressure.LockedPressureTime = 0;
                        pressure.WarningAt = -1;
                    }
                }
            }
            else
            {
                pressure.LockedPressureTime = 0;
                pressure.WarningAt = -1;
                if (pressure.DisengagedAt < 0) pressure.DisengagedAt = Time.time;
            }
        }
        FillSlots();
    }

    void FillSlots()
    {
        GameManager game = GameManager.I;
        if (!game) return;
        assignments.Clear();
        foreach (TargetPressure pressure in targetPressures)
        {
            if (!pressure.Target || pressure.Target.Dead) continue;
            for (int i = pressure.Attackers.Count - 1; i >= 0; i--)
            {
                WeaponController attacker = pressure.Attackers[i];
                if (!attacker || !attacker.GetComponent<HealthSystem>() ||
                    attacker.GetComponent<HealthSystem>().Dead)
                {
                    ReleaseAttacker(pressure, attacker);
                    continue;
                }
                assignments[attacker] = pressure;
                attacker.target = pressure.Target;
            }
        }

        foreach (TargetPressure pressure in targetPressures)
        {
            if (!pressure.Target || pressure.Target.Dead ||
                Time.time < pressure.ReplacementAvailableAt)
                continue;
            while (pressure.Attackers.Count < pressure.AttackSlots)
            {
                WeaponController best = null;
                float bestScore = float.MaxValue;
                foreach (WeaponController candidate in aircraft)
                {
                    if (!candidate || assignments.ContainsKey(candidate)) continue;
                    HealthSystem health = candidate.GetComponent<HealthSystem>();
                    if (!health || health.Dead) continue;
                    if (pressure.UnavailableUntil.TryGetValue(candidate, out float until) &&
                        Time.time < until)
                        continue;

                    Vector3 toTarget = pressure.Target.transform.position - candidate.transform.position;
                    float score = Vector3.Angle(candidate.transform.forward, toTarget) * 20f +
                        toTarget.magnitude;
                    if (score >= bestScore) continue;
                    best = candidate;
                    bestScore = score;
                }
                if (!best) break;
                pressure.Attackers.Add(best);
                pressure.LostLockTimes[best] = 0;
                pressure.UnavailableUntil.Remove(best);
                assignments[best] = pressure;
                best.target = pressure.Target;
            }
        }

        foreach (WeaponController support in aircraft)
            if (support && !assignments.ContainsKey(support)) support.target = null;
    }

    void ReleaseTargetAssignments(TargetPressure pressure)
    {
        foreach (WeaponController weapon in pressure.Attackers)
        {
            assignments.Remove(weapon);
            if (weapon) weapon.target = null;
        }
        pressure.Attackers.Clear();
    }

    void ReleaseAttacker(TargetPressure pressure, WeaponController weapon)
    {
        pressure.Attackers.Remove(weapon);
        pressure.LostLockTimes.Remove(weapon);
        assignments.Remove(weapon);
        if (weapon) weapon.target = null;
    }

    void ClearAssignments()
    {
        assignments.Clear();
        foreach (WeaponController weapon in aircraft)
            if (weapon) weapon.target = null;
    }
}
