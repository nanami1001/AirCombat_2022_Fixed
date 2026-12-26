using System.Collections.Generic;
using UnityEngine;

public class MissileController : MonoBehaviour
{
    public static readonly List<MissileController> Active = new List<MissileController>();
    public float speed = 220, turnRate = 65, life = 7, damage = 40, fuseRadius = 7;
    public HealthSystem Target { get; private set; }
    static GameObject aim9Prefab;
    static Material trailMaterial;
    WeaponController owner;
    float hitChance = .7f;

    public static void Launch(WeaponController from, Vector3 pos, Quaternion rot,
        GameRules.MissileSpec spec, float chance, float damageScale)
    {
        var root = new GameObject("Missile");
        root.transform.SetPositionAndRotation(pos, rot);
        if (!aim9Prefab) aim9Prefab = Resources.Load<GameObject>("Weapons/AIM9");
        // AIM9.fbx 的彈頭朝 +Y，轉 90 度讓它朝 +Z
        ModelLoader.Attach(root.transform, aim9Prefab, new Vector3(90, 0, 0), 4f);

        var trailObject = new GameObject("AIM-9 Trail");
        trailObject.transform.SetParent(root.transform, false);
        trailObject.transform.localPosition = new Vector3(0, 0, -2f);
        var trail = trailObject.AddComponent<TrailRenderer>();
        trail.time = 1.2f;
        trail.startWidth = 1.2f;
        trail.endWidth = .1f;
        trail.minVertexDistance = .5f;
        if (!trailMaterial) trailMaterial = new Material(Shader.Find("Sprites/Default"));
        trail.sharedMaterial = trailMaterial;
        trail.startColor = Color.white;
        trail.endColor = new Color(1, 1, 1, 0);
        var m = root.AddComponent<MissileController>();
        m.owner = from;
        m.Target = from.target;
        m.speed = spec.Speed;
        m.turnRate = spec.TurnRate;
        m.damage = spec.Damage * damageScale;
        m.hitChance = chance;
    }

    static void AlignAIM9Visual(GameObject model)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        float fitScale = 3f / Mathf.Max(bounds.size.magnitude, .01f);
        model.transform.localScale = Vector3.one * fitScale;

        Vector3 center = model.transform.InverseTransformPoint(bounds.center);
        model.transform.localPosition = -center * fitScale;

        Vector3 localSize = bounds.size;
        if (localSize.x > localSize.z && localSize.x >= localSize.y)
            model.transform.localRotation = Quaternion.Euler(0, -90f, 0);
        else if (localSize.y > localSize.z)
            model.transform.localRotation = Quaternion.Euler(-90f, 0, 0);
    }

    void OnEnable() => Active.Add(this);
    void OnDisable() => Active.Remove(this);

    void Update()
    {
        if (GameManager.I.Current == GameManager.State.Over || (life -= Time.deltaTime) <= 0)
        {
            var playerHealth = GameManager.I.Player ? GameManager.I.Player.GetComponent<HealthSystem>() : null;
            var countermeasures = GameManager.I.Player
                ? GameManager.I.Player.GetComponent<CountermeasureController>()
                : null;
            if (owner && owner != GameManager.I.Player && Target == playerHealth && countermeasures && countermeasures.BoostActive)
                GameManager.I.RecordCountermeasureEvade();
            Destroy(gameObject);
            return;
        }
        if (Target && !Target.Dead)
        {
            Vector3 to = Target.transform.position - transform.position;
            if (Vector3.Angle(transform.forward, to) < 70)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), turnRate * Time.deltaTime);
            else Target = null;
        }
        Vector3 start = transform.position;
        Vector3 step = transform.forward * speed * Time.deltaTime;
        transform.position += step;
        if (!Target || Target.Dead) return;

        // 檢查整段移動路徑，避免高速穿過目標
        float t = Mathf.Clamp01(Vector3.Dot(Target.transform.position - start, step) / Mathf.Max(step.sqrMagnitude, .0001f));
        if (Vector3.Distance(start + step * t, Target.transform.position) < fuseRadius)
        {
            Effect.Burst(Target.transform.position, 14);
            float chance = hitChance;
            EnemyAI evasiveTarget = Target.GetComponent<EnemyAI>();
            if (evasiveTarget && evasiveTarget.IsEvading) chance = Mathf.Max(0, chance - .2f);
            if (Random.value <= chance)
            {
                Target.Damage(damage);
                GameManager.I.RecordMissileHit(owner);
                Sfx.PlayAt("explosion_small", Target.transform.position);
            }
            Destroy(gameObject);
        }
    }
}
