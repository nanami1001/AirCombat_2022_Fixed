using UnityEngine;

public sealed class CountermeasureController : MonoBehaviour
{
    public int Capacity { get; private set; } = 4;
    int remaining = 4;
    float boostUntil;

    public int Remaining => remaining;
    public bool BoostActive => Time.time < boostUntil;
    public float BoostTimeRemaining => Mathf.Max(0, boostUntil - Time.time);

    public static int CapacityFor(FighterData fighter, int enemyCount = 1)
    {
        int baseCount = fighter && fighter.CountermeasureCount > 0
            ? fighter.CountermeasureCount
            : 4;
        float compensation = GameRules.CountermeasureCompensationForEnemyCount(enemyCount);
        return Mathf.CeilToInt(baseCount * compensation);
    }

    public void Configure(FighterData fighter, int enemyCount = 1)
    {
        Capacity = CapacityFor(fighter, enemyCount);
        remaining = Capacity;
    }

    public void ApplyCombatCompensation(int enemyCount)
    {
        Capacity = Mathf.CeilToInt(4f *
            GameRules.CountermeasureCompensationForEnemyCount(enemyCount));
        remaining = Capacity;
    }

    public bool TryDeploy()
    {
        if (GameManager.I && GameManager.I.IsNetworkBattle &&
            (!NetworkSession.I || !NetworkSession.I.IsHost)) return false;
        if (!GameManager.I || !GameManager.I.CanFight || remaining <= 0) return false;

        WeaponController weapons = GetComponent<WeaponController>();
        if (!weapons)
        {
            Debug.LogError("Cannot deploy countermeasures because the aircraft has no WeaponController.", this);
            return false;
        }

        remaining--;
        GameRules.DifficultySpec difficulty = GameManager.I.DifficultySettings;
        boostUntil = Mathf.Max(boostUntil, Time.time) + difficulty.CountermeasureDuration;
        weapons.ApplyMissileHitChanceBoost(difficulty.CountermeasureHitChanceBonus, boostUntil);
        Effect.CountermeasureFlare(transform.position - transform.forward * 4);
        Sfx.PlayAt("countermeasure_release", transform.position);
        NetworkAircraft networkAircraft = GetComponent<NetworkAircraft>();
        if (GameManager.I.IsNetworkBattle && NetworkSession.I && NetworkSession.I.IsHost &&
            networkAircraft && GameManager.I.Player == weapons)
            NetworkSession.I.SendToRemote(NetworkMessageType.PlayerAction, new NetworkActionState
            {
                ownerId = networkAircraft.OwnerId,
                action = (int)NetworkActionKind.Countermeasure
            });
        return true;
    }

    public void ApplyNetworkState(int count, float boostRemaining)
    {
        remaining = Mathf.Clamp(count, 0, Capacity);
        boostUntil = boostRemaining > 0 ? Time.time + boostRemaining : 0;
    }
}
