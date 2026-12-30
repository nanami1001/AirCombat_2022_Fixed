using System;
using System.Collections.Generic;
using UnityEngine;

public class ProjectileController : MonoBehaviour
{
    public static readonly List<ProjectileController> Active = new List<ProjectileController>();
    static readonly RaycastHit[] pooledHitBuffer = new RaycastHit[64];
    public float Speed { get; private set; }
    public float Damage { get; private set; }
    public float Range { get; private set; }
    public HealthSystem Target { get; private set; }

    float travelled;
    WeaponController owner;
    bool authoritative = true;
    bool pooledBallistic;
    Action<GameObject> returnToPool;
    Action<Vector3> pooledHitEffect;

    void OnEnable() => Active.Add(this);
    void OnDisable() => Active.Remove(this);

    public void Init(WeaponController source, HealthSystem target, float speed, float damage, float range)
    {
        travelled = 0;
        owner = source;
        Target = target;
        Speed = speed;
        Damage = damage;
        Range = range;
        authoritative = true;
        pooledBallistic = false;
        returnToPool = null;
        pooledHitEffect = null;
    }

    public void InitPooled(WeaponController source, HealthSystem target, float speed, float damage, float range,
        Action<GameObject> release, Action<Vector3> hitEffect)
    {
        Init(source, target, speed, damage, range);
        returnToPool = release;
        pooledHitEffect = hitEffect;
    }

    public void InitPooledBallistic(WeaponController source, float speed, float damage, float range,
        Action<GameObject> release, Action<Vector3> hitEffect)
    {
        InitPooled(source, null, speed, damage, range, release, hitEffect);
        pooledBallistic = true;
    }

    public void InitVisual(float speed, float range)
    {
        travelled = 0;
        owner = null;
        Target = null;
        Speed = speed;
        Damage = 0;
        Range = range;
        authoritative = false;
        pooledBallistic = false;
        returnToPool = null;
        pooledHitEffect = null;
    }

    public void InitVisualPooled(float speed, float range, Action<GameObject> release)
    {
        InitVisual(speed, range);
        returnToPool = release;
    }

    void Update()
    {
        float distance = Speed * Time.deltaTime;
        Vector3 start = transform.position;
        Vector3 step = transform.forward * distance;
        transform.position += step;
        travelled += distance;

        if (authoritative && pooledBallistic && distance > 0)
        {
            int hitCount = Physics.SphereCastNonAlloc(start, .65f, transform.forward,
                pooledHitBuffer, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            HealthSystem ownHealth = owner ? owner.GetComponent<HealthSystem>() : null;
            HealthSystem hitTarget = null;
            RaycastHit closestHit = default;
            float closestDistance = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = pooledHitBuffer[i];
                if (!hit.collider || hit.distance >= closestDistance ||
                    hit.collider.transform == owner.transform ||
                    hit.collider.transform.IsChildOf(owner.transform)) continue;
                HealthSystem candidate = hit.collider.GetComponentInParent<HealthSystem>();
                if (!candidate || candidate == ownHealth || candidate.Dead) continue;
                closestDistance = hit.distance;
                closestHit = hit;
                hitTarget = candidate;
            }

            if (hitTarget)
            {
                hitTarget.Damage(Damage);
                GameManager.I.RecordGunHit(owner);
                Sfx.GunHit(closestHit.point);
                if (pooledHitEffect != null) pooledHitEffect(closestHit.point);
                else Effect.SmallExplosion(closestHit.point, 2f);
                ReturnOrDestroy();
                return;
            }
        }

        if (authoritative && owner && distance > 0)
        {
            HealthSystem hitTarget = null;
            Vector3 hitPosition = Vector3.zero;
            float closestAlongShot = float.MaxValue;
            foreach (HealthSystem candidate in GameManager.I.GetOpposingTargets(owner))
            {
                if (!candidate || candidate.Dead) continue;
                Vector3 targetPosition = candidate.transform.position;
                float t = Mathf.Clamp01(Vector3.Dot(targetPosition - start, step) /
                    Mathf.Max(step.sqrMagnitude, .0001f));
                float alongShot = t * distance;
                if (alongShot >= closestAlongShot ||
                    Vector3.Distance(start + step * t, targetPosition) > 6) continue;
                hitTarget = candidate;
                hitPosition = targetPosition;
                closestAlongShot = alongShot;
            }
            if (hitTarget)
            {
                ManeuverController evading = hitTarget.GetComponent<ManeuverController>();
                if (evading && UnityEngine.Random.value < evading.GunEvadeChance)
                {
                    Target = null;
                    return;
                }
                hitTarget.Damage(Damage);
                GameManager.I.RecordGunHit(owner);
                Sfx.GunHit(hitPosition);
                if (pooledHitEffect != null) pooledHitEffect(hitPosition);
                else Effect.SmallExplosion(hitPosition, 2f);
                ReturnOrDestroy();
                return;
            }
        }

        if (travelled >= Range) ReturnOrDestroy();
    }

    void ReturnOrDestroy()
    {
        Action<GameObject> release = returnToPool;
        if (release == null)
        {
            Destroy(gameObject);
            return;
        }

        returnToPool = null;
        pooledHitEffect = null;
        owner = null;
        Target = null;
        Speed = Damage = Range = travelled = 0;
        authoritative = false;
        pooledBallistic = false;
        release(gameObject);
    }
}
