using UnityEngine;

public sealed class CountermeasureController : MonoBehaviour
{
    public const float BoostDuration = 8f;
    const float HitChanceBonus = .25f;

    public int Capacity { get; private set; } = 3;
    int remaining = 3;
    float boostUntil;

    public int Remaining => remaining;
    public bool BoostActive => Time.time < boostUntil;
    public float BoostTimeRemaining => Mathf.Max(0, boostUntil - Time.time);

    public static int CapacityFor(FighterData fighter)
    {
        int durability = fighter ? fighter.Durability : 0;
        if (durability <= 0 && fighter) durability = Mathf.RoundToInt(fighter.MaxHP);

        return durability >= 85 ? 6 :
            durability >= 75 ? 5 :
            durability >= 65 ? 4 : 3;
    }

    public void Configure(FighterData fighter)
    {
        Capacity = CapacityFor(fighter);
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
        boostUntil = Mathf.Max(boostUntil, Time.time) + BoostDuration;
        weapons.ApplyMissileHitChanceBoost(HitChanceBonus, boostUntil);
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
