using UnityEngine;

public sealed class CountermeasureController : MonoBehaviour
{
    public const int Capacity = 3;
    public const float BoostDuration = 8f;
    const float HitChanceBonus = .25f;

    int remaining = Capacity;
    float boostUntil;

    public int Remaining => remaining;
    public bool BoostActive => Time.time < boostUntil;
    public float BoostTimeRemaining => Mathf.Max(0, boostUntil - Time.time);

    public bool TryDeploy()
    {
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
        return true;
    }
}
