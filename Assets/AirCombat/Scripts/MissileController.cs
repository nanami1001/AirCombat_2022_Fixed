using System.Collections.Generic;
using UnityEngine;

public class MissileController : MonoBehaviour
{
    public static readonly List<MissileController> Active = new List<MissileController>();
    public float speed = 220, turnRate = 65, life = 7, damage = 40, fuseRadius = 7;
    public HealthSystem Target { get; private set; }
    static GameObject aim9Prefab;
    static Material trailMaterial;
    static Material smokeMaterial;
    WeaponController owner;
    float hitChance = .7f;
    bool authoritative = true;

    static Material GetTrailMaterial()
    {
        if (!trailMaterial)
        {
            trailMaterial = Effect.CreateVfxMaterial("contrail_tile");
            if (!trailMaterial)
                Debug.LogError("Missile trail material is missing at Resources/VFX/Materials/contrail_tile.");
        }
        return trailMaterial;
    }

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
        Texture2D contrail = Resources.Load<Texture2D>("VFX/contrail_tile");
        if (contrail) trail.textureMode = LineTextureMode.Tile;
        Material trailMat = GetTrailMaterial();
        if (trailMat)
        {
            if (contrail) trailMat.mainTexture = contrail;
            trail.sharedMaterial = trailMat;
        }
        trail.startColor = Color.white;
        trail.endColor = new Color(1, 1, 1, 0);
        AttachSmoke(trailObject.transform);
        var m = root.AddComponent<MissileController>();
        m.owner = from;
        m.Target = from.target;
        m.speed = spec.Speed;
        m.turnRate = spec.TurnRate;
        m.damage = spec.Damage * damageScale;
        m.hitChance = chance;
    }

    public static void LaunchVisual(NetworkShotState shot, HealthSystem target)
    {
        var root = new GameObject("Remote Missile");
        root.transform.SetPositionAndRotation(shot.position, shot.rotation);
        GameObject prefab = Resources.Load<GameObject>("Weapons/AIM9");
        if (prefab)
            ModelLoader.Attach(root.transform, prefab, new Vector3(90, 0, 0), 4f);
        else
            GameManager.Shape(PrimitiveType.Capsule, root.transform, Vector3.zero,
                new Vector3(.35f, .35f, 1.8f), new Color(.75f, .78f, .82f));

        var trailObject = new GameObject("Remote Missile Trail");
        trailObject.transform.SetParent(root.transform, false);
        trailObject.transform.localPosition = new Vector3(0, 0, -2f);
        var trail = trailObject.AddComponent<TrailRenderer>();
        trail.time = 1.2f;
        trail.startWidth = 1.2f;
        trail.endWidth = .1f;
        trail.minVertexDistance = .5f;
        Texture2D contrail = Resources.Load<Texture2D>("VFX/contrail_tile");
        if (contrail) trail.textureMode = LineTextureMode.Tile;
        Material trailMat = GetTrailMaterial();
        if (trailMat)
        {
            if (contrail) trailMat.mainTexture = contrail;
            trail.sharedMaterial = trailMat;
        }
        trail.startColor = Color.white;
        trail.endColor = new Color(1, 1, 1, 0);
        AttachSmoke(trailObject.transform);

        MissileController missile = root.AddComponent<MissileController>();
        missile.Target = target;
        missile.speed = Mathf.Max(1, shot.speed);
        missile.turnRate = Mathf.Max(1, shot.turnRate);
        missile.damage = shot.damage;
        missile.life = Mathf.Max(.1f, shot.life);
        missile.fuseRadius = Mathf.Max(.1f, shot.fuseRadius);
        missile.authoritative = false;
    }

    static void AttachSmoke(Transform anchor)
    {
        if (PlayerPrefs.GetInt("VaporFx", 1) == 0) return;
        Texture2D texture = Resources.Load<Texture2D>("VFX/smoke_puff_4x4");
        if (!texture)
        {
            Debug.LogError("Missile smoke is unavailable: VFX/smoke_puff_4x4 is missing.");
            return;
        }
        if (!smokeMaterial)
        {
            smokeMaterial = Effect.CreateVfxMaterial("smoke_puff_4x4");
            if (!smokeMaterial)
            {
                Debug.LogError("Missile smoke material is missing at Resources/VFX/Materials/smoke_puff_4x4.");
                return;
            }
            smokeMaterial.mainTexture = texture;
        }
        var smokeObject = new GameObject("Missile Smoke");
        smokeObject.transform.SetParent(anchor, false);
        smokeObject.transform.localRotation = Quaternion.Euler(-90, 0, 0);
        ParticleSystem particles = smokeObject.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = 1.2f;
        main.startSpeed = 1.5f;
        main.startSize = 1.6f;
        main.startColor = new Color(.72f, .74f, .76f, .65f);
        main.maxParticles = Mathf.Max(1, Effect.ParticleLimit(
            Mathf.Clamp(PlayerPrefs.GetInt("SmokeQuality", 1), 0, 2)) / 4);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = particles.emission;
        emission.rateOverTime = 6 + Mathf.Clamp(PlayerPrefs.GetInt("SmokeQuality", 1), 0, 2) * 8;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = .15f;
        shape.angle = 12;
        var sheet = particles.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.numTilesX = 4;
        sheet.numTilesY = 4;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = smokeMaterial;
        particles.Play();
        Effect.RegisterParticleSystem(particles);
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
        if (!GameManager.I)
        {
            Destroy(gameObject);
            return;
        }
        if (GameManager.I.Current == GameManager.State.Over || (life -= Time.deltaTime) <= 0)
        {
            if (!authoritative)
            {
                Destroy(gameObject);
                return;
            }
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
            Vector3 impactPosition = Target.transform.position;
            Effect.SmallExplosion(impactPosition, 4f);
            Sfx.PlayAt("explosion_small", impactPosition);
            if (!authoritative)
            {
                Destroy(gameObject);
                return;
            }
            float chance = hitChance;
            EnemyAI evasiveTarget = Target.GetComponent<EnemyAI>();
            if (evasiveTarget && evasiveTarget.IsEvading) chance = Mathf.Max(0, chance - .2f);
            ManeuverController maneuvering = Target.GetComponent<ManeuverController>();
            if (maneuvering) chance *= 1 - maneuvering.MissileEvadeChance;
            if (Random.value <= chance)
            {
                Target.Damage(damage);
                GameManager.I.RecordMissileHit(owner);
            }
            Destroy(gameObject);
        }
    }
}
