using UnityEngine;

public class ProjectileController : MonoBehaviour
{
    public float Speed { get; private set; }
    public float Damage { get; private set; }
    public float Range { get; private set; }
    public HealthSystem Target { get; private set; }

    float travelled;
    WeaponController owner;

    public void Init(WeaponController source, HealthSystem target, float speed, float damage, float range)
    {
        owner = source;
        Target = target;
        Speed = speed;
        Damage = damage;
        Range = range;
    }

    void Update()
    {
        float distance = Speed * Time.deltaTime;
        Vector3 start = transform.position;
        Vector3 step = transform.forward * distance;
        transform.position += step;
        travelled += distance;

        if (Target && !Target.Dead)
        {
            Vector3 targetPosition = Target.transform.position;
            float t = Mathf.Clamp01(Vector3.Dot(targetPosition - start, step) / Mathf.Max(step.sqrMagnitude, .0001f));
            if (Vector3.Distance(start + step * t, targetPosition) <= 6)
            {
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
