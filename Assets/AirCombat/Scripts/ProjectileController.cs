using System.Collections.Generic;
using UnityEngine;

public class ProjectileController : MonoBehaviour
{
    public static readonly List<ProjectileController> Active = new List<ProjectileController>();
    public float Speed { get; private set; }
    public float Damage { get; private set; }
    public float Range { get; private set; }
    public HealthSystem Target { get; private set; }

    float travelled;
    WeaponController owner;
    bool authoritative = true;

    void OnEnable() => Active.Add(this);
    void OnDisable() => Active.Remove(this);

    public void Init(WeaponController source, HealthSystem target, float speed, float damage, float range)
    {
        owner = source;
        Target = target;
        Speed = speed;
        Damage = damage;
        Range = range;
        authoritative = true;
    }

    public void InitVisual(float speed, float range)
    {
        owner = null;
        Target = null;
        Speed = speed;
        Damage = 0;
        Range = range;
        authoritative = false;
    }

    void Update()
    {
        float distance = Speed * Time.deltaTime;
        Vector3 start = transform.position;
        Vector3 step = transform.forward * distance;
        transform.position += step;
        travelled += distance;

        if (authoritative && Target && !Target.Dead)
        {
            Vector3 targetPosition = Target.transform.position;
            float t = Mathf.Clamp01(Vector3.Dot(targetPosition - start, step) / Mathf.Max(step.sqrMagnitude, .0001f));
            if (Vector3.Distance(start + step * t, targetPosition) <= 6)
            {
                ManeuverController evading = Target.GetComponent<ManeuverController>();
                if (evading && Random.value < evading.GunEvadeChance)
                {
                    Target = null; // 這發子彈擦過，繼續飛行
                    return;
                }
                Target.Damage(Damage);
                GameManager.I.RecordGunHit(owner);
                Sfx.GunHit(targetPosition);
                Effect.SmallExplosion(targetPosition, 2f);
                Destroy(gameObject);
                return;
            }
        }

        if (travelled >= Range) Destroy(gameObject);
    }
}
