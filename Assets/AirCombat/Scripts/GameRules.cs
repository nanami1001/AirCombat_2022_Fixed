using UnityEngine;

public static class GameRules
{
    public enum Difficulty { Easy, Normal, Hard }
    public const float GameplayPayloadLimit = 1000f;

    public struct GunSpec
    {
        public string Name;
        public float Speed, Damage, Range, LockTime, LockAngle, OverheatSeconds, Weight, FireRate;
        public int Ammo;

        public GunSpec(string name, float speed, float fireRate, float damage, float range,
            float lockTime, float lockAngle, float overheatSeconds, float weight, int ammo)
        {
            Name = name;
            Speed = speed;
            FireRate = fireRate;
            Damage = damage;
            Range = range;
            LockTime = lockTime;
            LockAngle = lockAngle;
            OverheatSeconds = overheatSeconds;
            Weight = weight;
            Ammo = ammo;
        }
    }

    public struct MissileSpec
    {
        public string Name;
        public float HitChance, Damage, Speed, TurnRate, LockTime, Weight;
        public int Maximum;

        public MissileSpec(string name, float hitChance, float damage, float speed,
            float turnRate, float lockTime, int maximum, float weight)
        {
            Name = name;
            HitChance = hitChance;
            Damage = damage;
            Speed = speed;
            TurnRate = turnRate;
            LockTime = lockTime;
            Maximum = maximum;
            Weight = weight;
        }
    }

    public struct DifficultySpec
    {
        public string Name;
        public float EnemyDamage, EnemyAccuracy, LockTime, MissileInterval, EvadeChance, AimSpread;
        public float AIReaction, AIManeuverability, AttackAggression, PlayerLockTolerance;

        public DifficultySpec(string name, float enemyDamage, float enemyAccuracy, float lockTime,
            float missileInterval, float evadeChance, float aimSpread, float aiReaction,
            float aiManeuverability, float attackAggression, float playerLockTolerance)
        {
            Name = name;
            EnemyDamage = enemyDamage;
            EnemyAccuracy = enemyAccuracy;
            LockTime = lockTime;
            MissileInterval = missileInterval;
            EvadeChance = evadeChance;
            AimSpread = aimSpread;
            AIReaction = aiReaction;
            AIManeuverability = aiManeuverability;
            AttackAggression = attackAggression;
            PlayerLockTolerance = playerLockTolerance;
        }
    }

    public static readonly GunSpec[] Guns =
    {
        new GunSpec("疾風 20mm", 1000, 20, 2.5f, 550, .5f, 12, 3, 250, 240),
        new GunSpec("制式 25mm", 900, 12, 4, 650, .8f, 9, 4, 350, 180),
        new GunSpec("破甲 30mm", 750, 6, 9, 700, 1.2f, 6, 4, 500, 120)
    };

    public static readonly MissileSpec[] Missiles =
    {
        new MissileSpec("蜂刺 S", .85f, 25, 240, 90, 1, 8, 90),
        new MissileSpec("長矛 M", .70f, 40, 260, 65, 1.5f, 6, 160),
        new MissileSpec("重錘 H", .55f, 70, 200, 45, 2.5f, 3, 400)
    };

    public static readonly DifficultySpec[] Difficulties =
    {
        new DifficultySpec("簡單", .30f, .45f, 1.25f, 22, .04f, .30f, 2.5f, .45f, .45f, 1.5f),
        new DifficultySpec("普通", .55f, .65f, 1.1f, 16, .12f, .45f, 1.6f, .68f, .62f, 1.25f),
        new DifficultySpec("困難", .78f, .82f, 1f, 11, .25f, .7f, 1f, .88f, .82f, 1.1f)
    };

    public static float LoadoutWeight(int gun, int missile, int count)
    {
        float gunWeight = gun >= 0 && gun < Guns.Length ? Guns[gun].Weight : 0;
        if (missile < 0 || missile >= Missiles.Length) return gunWeight;
        return gunWeight + Missiles[missile].Weight * count;
    }
}
