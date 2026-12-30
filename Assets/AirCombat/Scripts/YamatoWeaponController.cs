using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(110)]
public sealed class YamatoWeaponController : MonoBehaviour
{
    const float PrimaryDamage = 50f;
    const float FlakDamage = 5f;
    const float FinalDamage = 676767f;
    const float PrimaryCooldown = 5f;
    const float PrimaryChargeDuration = 1f;
    const float FinalCooldown = 15f;
    const float BowChargeDuration = 2f;
    const float BeamRange = 3000f;
    const float BowHitRadius = 12f;
    const float PrimaryBeamBaseWidth = 3.2f;
    const float PrimaryEffectScale = 10.5f;
    const float PrimaryBeamWidth = PrimaryBeamBaseWidth * PrimaryEffectScale;
    const float PrimaryHitRadius = PrimaryBeamBaseWidth * .5f * PrimaryEffectScale;
    const float PrimaryImpactBaseSize = 18f;
    const float PrimaryMuzzleFlashBaseSize = 10f;
    const float PrimaryChargeEffectSize = 42f;
    const int FlakGunCount = 24;
    const int PrimaryTurretCount = 3;
    const int BarrelsPerPrimaryTurret = 3;
    const int PrimaryGunCount = PrimaryTurretCount * BarrelsPerPrimaryTurret;

    sealed class PooledBeam
    {
        public GameObject Root;
        public LineRenderer Line;
        public float StartedAt;
        public float Lifetime;
    }

    sealed class PooledSprite
    {
        public GameObject Root;
        public SpriteRenderer Renderer;
        public float StartedAt;
        public float Lifetime;
        public float WorldSize;
        public bool Billboard;
    }

    readonly Transform[] primaryMuzzles = new Transform[PrimaryGunCount];
    readonly Transform[] flakMuzzles = new Transform[FlakGunCount];
    readonly Stack<PooledBeam> freeBeams = new Stack<PooledBeam>();
    readonly List<PooledBeam> activeBeams = new List<PooledBeam>();
    readonly Stack<PooledSprite> freeSprites = new Stack<PooledSprite>();
    readonly List<PooledSprite> activeSprites = new List<PooledSprite>();
    readonly Stack<ProjectileController> freeProjectiles = new Stack<ProjectileController>();
    readonly Dictionary<Texture2D, Sprite> sprites = new Dictionary<Texture2D, Sprite>();
    readonly Dictionary<Texture2D, Material> beamMaterials = new Dictionary<Texture2D, Material>();
    readonly HashSet<string> missingResourcesReported = new HashSet<string>();

    WeaponController weapons;
    Transform bowMuzzle;
    GameObject poolRoot;
    Material additiveMaterial;
    Material bulletMaterial;
    Texture2D mainBeamTexture;
    Texture2D bowBeamTexture;
    Texture2D muzzleFlashTexture;
    Texture2D chargeOrbTexture;
    Texture2D impactRingTexture;
    PooledSprite chargeOrb;
    PooledSprite primaryChargeEffect;
    Coroutine chargeRoutine;
    Coroutine primaryChargeRoutine;
    float nextPrimary;
    float nextFlakVolley;
    float nextFinal;
    float primaryChargeUntil;
    float bowChargeUntil;
    Vector3 primaryChargeAimPoint;
    bool missingGunSpecReported;
    public Vector3 AimPoint { get; private set; }
    public bool HasAimPoint { get; private set; }

    [HideInInspector] public string MountConfigHash;
    public bool FlakEnabled { get; private set; }
    public float LockTime => 1.5f;
    public float PrimaryCooldownRemaining => Mathf.Max(0, nextPrimary - Time.time);
    public float PrimaryChargeRemaining => Mathf.Max(0, primaryChargeUntil - Time.time);
    public float FinalCooldownRemaining => Mathf.Max(0, nextFinal - Time.time);
    public float BowChargeRemaining => Mathf.Max(0, bowChargeUntil - Time.time);

    void Awake()
    {
        weapons = GetComponent<WeaponController>();
        CacheMountPoints();
        mainBeamTexture = LoadTexture("main_beam");
        bowBeamTexture = LoadTexture("bow_beam");
        muzzleFlashTexture = LoadTexture("muzzle_flash");
        chargeOrbTexture = LoadTexture("charge_orb");
        impactRingTexture = LoadTexture("impact_ring");
    }

    void OnDestroy()
    {
        if (chargeRoutine != null) StopCoroutine(chargeRoutine);
        if (primaryChargeRoutine != null) StopCoroutine(primaryChargeRoutine);
        if (poolRoot) Destroy(poolRoot);
        foreach (Sprite sprite in sprites.Values)
            if (sprite) Destroy(sprite);
        foreach (Material material in beamMaterials.Values)
            if (material) Destroy(material);
        if (additiveMaterial) Destroy(additiveMaterial);
        if (bulletMaterial) Destroy(bulletMaterial);
    }

    void OnDisable()
    {
        if (primaryChargeRoutine != null) StopCoroutine(primaryChargeRoutine);
        primaryChargeRoutine = null;
        primaryChargeUntil = 0;
        if (primaryChargeEffect != null)
        {
            ReleaseSprite(primaryChargeEffect);
            primaryChargeEffect = null;
        }
    }

    void Update()
    {
        UpdatePooledVisuals();

        if (primaryChargeEffect != null && PrimaryChargeRemaining > 0)
        {
            primaryChargeEffect.Root.transform.position = primaryChargeAimPoint;
            primaryChargeEffect.WorldSize = PrimaryChargeEffectSize *
                (1f + .08f * Mathf.Sin(Time.time * 8f));
            primaryChargeEffect.Root.transform.localScale =
                Vector3.one * (primaryChargeEffect.WorldSize / 10f);
        }
        else if (primaryChargeEffect != null)
        {
            ReleaseSprite(primaryChargeEffect);
            primaryChargeEffect = null;
        }

        if (chargeOrb != null && BowChargeRemaining > 0)
        {
            chargeOrb.Root.transform.position = BowMuzzlePosition();
            chargeOrb.WorldSize = 42f * (1f + .08f * Mathf.Sin(Time.time * 8f));
            chargeOrb.Root.transform.localScale = Vector3.one * (chargeOrb.WorldSize / 10f);
        }
        else if (chargeOrb != null)
        {
            ReleaseSprite(chargeOrb);
            chargeOrb = null;
        }

        if (!FlakEnabled || !CanFight() || Time.time < nextFlakVolley) return;
        if (GameManager.I.IsNetworkBattle && (!NetworkSession.I || !NetworkSession.I.IsHost)) return;
        if (!weapons || weapons.Gun.Speed <= 0 || weapons.gunRange <= 0 ||
            weapons.fireInterval <= 0)
        {
            if (!missingGunSpecReported)
            {
                Debug.LogError("Yamato anti-air fire requires a configured aircraft gun specification.", this);
                missingGunSpecReported = true;
            }
            return;
        }

        nextFlakVolley = Time.time + Mathf.Max(.01f, weapons.fireInterval);
        FireFlakVolley(CanApplyDamage());
    }

    void LateUpdate()
    {
        Camera camera = Camera.main;
        if (!camera)
        {
            HasAimPoint = false;
            return;
        }

        CameraController cameraController = camera.GetComponent<CameraController>();
        Ray ray = cameraController && cameraController.HasCenterAimRay
            ? cameraController.CenterAimRay
            : camera.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
        AimPoint = ray.origin + ray.direction * BeamRange;
        RaycastHit[] hits = Physics.RaycastAll(ray, BeamRange, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        Array.Sort(hits, CompareHits);
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform)) continue;
            AimPoint = hit.point;
            break;
        }
        HasAimPoint = true;
    }

    public bool FirePrimary(bool applyDamage = true)
    {
        return HasAimPoint && BeginPrimaryCharge(AimPoint, applyDamage);
    }

    public bool FirePrimaryAt(Vector3 aimPoint)
    {
        if (!IsFinitePoint(aimPoint) ||
            (aimPoint - transform.position).sqrMagnitude > (BeamRange + 1000f) * (BeamRange + 1000f))
            return false;
        AimPoint = aimPoint;
        HasAimPoint = true;
        return BeginPrimaryCharge(aimPoint, true);
    }

    bool BeginPrimaryCharge(Vector3 aimPoint, bool applyDamage)
    {
        if (!CanFight() || !weapons || !IsFinitePoint(aimPoint) ||
            Time.time < nextPrimary || primaryChargeRoutine != null ||
            (applyDamage && !CanApplyDamage()))
            return false;

        primaryChargeAimPoint = aimPoint;
        primaryChargeUntil = Time.time + PrimaryChargeDuration;
        ShowPrimaryCharge();
        PlayYamatoSound("yamato_bow_charge", transform.position, PrimaryChargeDuration);
        primaryChargeRoutine = StartCoroutine(FirePrimaryAfterCharge(applyDamage));
        return true;
    }

    IEnumerator FirePrimaryAfterCharge(bool applyDamage)
    {
        yield return new WaitForSeconds(PrimaryChargeDuration);
        primaryChargeRoutine = null;
        primaryChargeUntil = 0;
        if (primaryChargeEffect != null)
        {
            ReleaseSprite(primaryChargeEffect);
            primaryChargeEffect = null;
        }

        if (!CanFight() || !weapons || !IsFinitePoint(primaryChargeAimPoint) ||
            (applyDamage && !CanApplyDamage()))
            yield break;

        AimPoint = primaryChargeAimPoint;
        HasAimPoint = true;
        nextPrimary = Time.time + PrimaryCooldown;
        if (applyDamage) GameManager.I.RecordGunShot(weapons);
        bool hit = TracePrimaryVolley(applyDamage);
        PlayYamatoSound("yamato_main_gun", transform.position);
        ShakeForLocalFire(.4f, .4f);
        if (applyDamage && hit) GameManager.I.RecordGunHit(weapons);
        if (applyDamage) BroadcastPrimaryFire(AimPoint);
    }

    public bool FireFinalWeapon(bool applyDamage = true, bool requireLock = true)
    {
        if (!CanFight() || !weapons || Time.time < nextFinal || BowChargeRemaining > 0 ||
            (applyDamage && !CanApplyDamage()) ||
            (requireLock && (!weapons.target || weapons.target.Dead || !weapons.Locked)))
            return false;

        nextFinal = Time.time + FinalCooldown;
        bowChargeUntil = Time.time + BowChargeDuration;
        if (applyDamage) GameManager.I.RecordMissileShot(weapons);
        ShowBowCharge();
        chargeRoutine = StartCoroutine(FireBowAfterCharge(applyDamage));
        return true;
    }

    public bool ToggleFlak()
    {
        if (!CanFight()) return false;
        SetFlakEnabled(!FlakEnabled);
        return true;
    }

    public void SetFlakEnabled(bool enabled)
    {
        bool changed = FlakEnabled != enabled;
        FlakEnabled = enabled;
        if (changed && enabled) nextFlakVolley = Time.time;
        if (AudioManager.I && weapons)
            AudioManager.I.SetGunFiring(weapons, enabled);
    }

    public void ApplyNetworkState(NetworkCombatState state)
    {
        if (state == null) return;
        SetFlakEnabled(state.yamatoFlakEnabled);
        nextPrimary = Time.time + Mathf.Max(0, state.yamatoPrimaryCooldown);
        primaryChargeUntil = Time.time + Mathf.Max(0, state.yamatoPrimaryChargeRemaining);
        nextFinal = Time.time + Mathf.Max(0, state.yamatoFinalCooldown);
        bowChargeUntil = Time.time + Mathf.Max(0, state.yamatoChargeRemaining);
    }

    public void PlayPrimaryVisual(Vector3 aimPoint)
    {
        if (!IsFinitePoint(aimPoint)) return;
        AimPoint = aimPoint;
        HasAimPoint = true;
        primaryChargeUntil = 0;
        if (primaryChargeEffect != null)
        {
            ReleaseSprite(primaryChargeEffect);
            primaryChargeEffect = null;
        }
        nextPrimary = Mathf.Max(nextPrimary, Time.time + PrimaryCooldown);
        TracePrimaryVolley(false);
        PlayYamatoSound("yamato_main_gun", transform.position);
        ShakeForLocalFire(.4f, .4f);
    }

    public void PlayPrimaryChargeVisual(Vector3 aimPoint)
    {
        if (!IsFinitePoint(aimPoint)) return;
        primaryChargeAimPoint = aimPoint;
        primaryChargeUntil = Time.time + PrimaryChargeDuration;
        ShowPrimaryCharge();
        PlayYamatoSound("yamato_bow_charge", transform.position, PrimaryChargeDuration);
    }

    public void PlayFinalVisual()
    {
        nextFinal = Mathf.Max(nextFinal, Time.time + FinalCooldown);
        PlayBowFireVisual(BowMuzzlePosition(), transform.forward);
    }

    public void PlayBowChargeVisual()
    {
        nextFinal = Mathf.Max(nextFinal, Time.time + FinalCooldown);
        bowChargeUntil = Time.time + BowChargeDuration;
        ShowBowCharge();
    }

    public void PlayBowFireVisual(Vector3 origin, Vector3 direction)
    {
        nextFinal = Mathf.Max(nextFinal, Time.time + FinalCooldown);
        bowChargeUntil = 0;
        if (direction.sqrMagnitude < .0001f) direction = transform.forward;
        if (origin == Vector3.zero) origin = BowMuzzlePosition();
        TraceBowLine(origin, direction.normalized, false);
        PlayYamatoSound("yamato_bow_fire", origin);
        ShakeForLocalFire(1f, 2f);
    }

    public void PlayFlakVolleyVisual(Vector3[] directions)
    {
        FireFlakVolley(false, directions);
    }

    IEnumerator FireBowAfterCharge(bool applyDamage)
    {
        yield return new WaitForSeconds(BowChargeDuration);
        chargeRoutine = null;
        bowChargeUntil = 0;
        if (chargeOrb != null)
        {
            ReleaseSprite(chargeOrb);
            chargeOrb = null;
        }
        if (!CanFight()) yield break;

        Vector3 direction = transform.forward;
        Vector3 origin = BowMuzzlePosition();
        TraceBowLine(origin, direction, applyDamage);
        PlayYamatoSound("yamato_bow_fire", origin);
        ShakeForLocalFire(1f, 2f);
        if (applyDamage) BroadcastBowFire(origin, direction);
    }

    void ShakeForLocalFire(float strength, float duration)
    {
        if (!GameManager.I || !weapons || GameManager.I.Player != weapons) return;
        Camera camera = Camera.main;
        CameraController cameraController = camera ? camera.GetComponent<CameraController>() : null;
        if (cameraController) cameraController.AddShake(strength, duration);
    }

    void ShowBowCharge()
    {
        Vector3 position = BowMuzzlePosition();
        chargeOrb = SpawnSprite(chargeOrbTexture, position, 42f, BowChargeDuration + .5f, true);
        PlayYamatoSound("yamato_bow_charge", position);
    }

    void PlayYamatoSound(string resourceName, Vector3 position, float maxDuration = 0f)
    {
        if (!AudioManager.I)
        {
            ReportMissing("AudioManager");
            return;
        }

        AudioClip clip = AudioManager.Load(resourceName);
        if (!clip)
        {
            ReportMissing("Resources/Audio/" + resourceName + ".wav");
            return;
        }

        bool locallyOwned = GameManager.I && weapons && GameManager.I.Player == weapons;
        AudioManager.I.PlayYamatoOneShot(clip, position, locallyOwned, maxDuration);
    }

    void ShowPrimaryCharge()
    {
        if (primaryChargeEffect != null)
            ReleaseSprite(primaryChargeEffect);
        primaryChargeEffect = SpawnSprite(chargeOrbTexture, primaryChargeAimPoint,
            PrimaryChargeEffectSize, PrimaryChargeDuration, true);
    }

    void BroadcastPrimaryFire(Vector3 aimPoint)
    {
        if (!GameManager.I || !GameManager.I.IsNetworkBattle ||
            !NetworkSession.I || !NetworkSession.I.IsHost)
            return;

        NetworkAircraft network = GetComponent<NetworkAircraft>();
        if (!network) return;
        NetworkSession.I.SendToRemote(NetworkMessageType.PlayerAction, new NetworkActionState
        {
            ownerId = network.OwnerId,
            action = (int)NetworkActionKind.YamatoPrimary,
            aimPoint = aimPoint,
            hasAimPoint = true
        });
    }

    bool TracePrimaryVolley(bool applyDamage)
    {
        bool hitAny = false;
        bool damageApplied = false;
        var targets = new HashSet<HealthSystem>();
        HealthSystem ownHealth = GetComponent<HealthSystem>();
        for (int i = 0; i < primaryMuzzles.Length; i++)
        {
            Transform muzzle = primaryMuzzles[i];
            Vector3 origin = muzzle ? muzzle.position :
                transform.position + transform.forward * 12f + transform.right * ((i - 4) * 2f);
            Vector3 toAimPoint = AimPoint - origin;
            float distance = toAimPoint.magnitude;
            Vector3 direction = toAimPoint.sqrMagnitude > .0001f
                ? toAimPoint.normalized
                : transform.forward;
            Vector3 end = origin + direction * distance;
            RaycastHit[] hits = Physics.SphereCastAll(origin, PrimaryHitRadius, direction, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, CompareHits);
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                end = hit.point;
                HealthSystem target = hit.collider.GetComponentInParent<HealthSystem>();
                if (target && target != ownHealth && !target.Dead)
                {
                    if (targets.Add(target))
                    {
                        hitAny = true;
                        if (applyDamage && !damageApplied)
                        {
                            target.Damage(PrimaryDamage);
                            damageApplied = true;
                        }
                        SpawnImpactRing(hit.point, PrimaryImpactBaseSize * PrimaryEffectScale);
                        PlayYamatoSound("yamato_impact", hit.point);
                    }
                }
                break;
            }
            SpawnBeam(origin, end, PrimaryBeamWidth, .22f, mainBeamTexture);
            SpawnSprite(muzzleFlashTexture, origin,
                PrimaryMuzzleFlashBaseSize * PrimaryEffectScale, .12f, true);
        }
        SpawnImpactRing(AimPoint, PrimaryImpactBaseSize * PrimaryEffectScale);
        return hitAny;
    }

    bool TraceBowLine(Vector3 origin, Vector3 direction, bool applyDamage)
    {
        RaycastHit[] hits = Physics.SphereCastAll(origin, BowHitRadius, direction, BeamRange,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, CompareHits);
        HealthSystem ownHealth = GetComponent<HealthSystem>();
        var targets = new HashSet<HealthSystem>();
        bool hitAny = false;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform)) continue;
            HealthSystem target = hit.collider.GetComponentInParent<HealthSystem>();
            if (!target || target == ownHealth || target.Dead || !targets.Add(target)) continue;
            hitAny = true;
            if (applyDamage) target.Damage(FinalDamage);
            SpawnImpactRing(hit.point, 30f);
            PlayYamatoSound("yamato_impact", hit.point);
        }

        SpawnBeam(origin, origin + direction * BeamRange, 30f, 2f, bowBeamTexture);
        if (applyDamage && hitAny) GameManager.I.RecordMissileHit(weapons);
        return hitAny;
    }

    bool FireFlakVolley(bool applyDamage, Vector3[] replicatedDirections = null)
    {
        if (!weapons || weapons.Gun.Speed <= 0 || weapons.gunRange <= 0) return false;
        bool hasReplicatedDirections = replicatedDirections != null &&
            replicatedDirections.Length == FlakGunCount;
        var directions = new Vector3[FlakGunCount];
        for (int i = 0; i < FlakGunCount; i++)
        {
            Transform muzzle = flakMuzzles[i];
            Vector3 origin = muzzle ? muzzle.position : transform.position;
            Vector3 direction = hasReplicatedDirections ? replicatedDirections[i] : Vector3.zero;
            if (!IsFiniteDirection(direction) || direction.sqrMagnitude < .0001f)
                direction = UnityEngine.Random.onUnitSphere;
            else
                direction.Normalize();
            directions[i] = direction;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.DrawRay(origin, direction * 80f,
                direction.y >= 0 ? Color.cyan : Color.magenta, 1.25f, false);
#endif
            ProjectileController projectile = GetProjectile();
            projectile.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));
            projectile.transform.localScale = new Vector3(.35f, .35f, 12f);
            projectile.gameObject.SetActive(true);
            if (applyDamage)
            {
                projectile.InitPooledBallistic(weapons, weapons.Gun.Speed, FlakDamage,
                    weapons.gunRange, ReleaseProjectile, SpawnFlakImpact);
                GameManager.I.RecordGunShot(weapons);
            }
            else
                projectile.InitVisualPooled(weapons.Gun.Speed, weapons.gunRange, ReleaseProjectile);
        }
        if (applyDamage) BroadcastFlakVolley(directions);
        return true;
    }

    Vector3 BowMuzzlePosition() => bowMuzzle
        ? bowMuzzle.position
        : transform.position + transform.forward * 150f;

    void CacheMountPoints()
    {
        for (int i = 0; i < primaryMuzzles.Length; i++)
            primaryMuzzles[i] = transform.Find($"WeaponPoints/Yamato/MainGunMuzzle_{i}");
        for (int i = 0; i < flakMuzzles.Length; i++)
            flakMuzzles[i] = transform.Find($"WeaponPoints/Yamato/AAMuzzle_{i}");
        bowMuzzle = transform.Find("WeaponPoints/Yamato/BowMuzzle");

        int missingPrimary = Array.FindAll(primaryMuzzles, point => !point).Length;
        int missingFlak = Array.FindAll(flakMuzzles, point => !point).Length;
        if (missingPrimary > 0 || missingFlak > 0 || !bowMuzzle)
            Debug.LogError($"Yamato prefab is missing configured weapon mounts " +
                $"(main {PrimaryGunCount - missingPrimary}/{PrimaryGunCount}, " +
                $"anti-air {FlakGunCount - missingFlak}/{FlakGunCount}, bow {(bowMuzzle ? "ok" : "missing")}).", this);
    }

    void BroadcastFlakVolley(Vector3[] directions)
    {
        if (!GameManager.I.IsNetworkBattle || !NetworkSession.I || !NetworkSession.I.IsHost) return;
        NetworkAircraft network = GetComponent<NetworkAircraft>();
        if (!network) return;
        NetworkSession.I.SendToRemote(NetworkMessageType.PlayerAction, new NetworkActionState
        {
            ownerId = network.OwnerId,
            action = (int)NetworkActionKind.YamatoFlakVolley,
            projectileDirections = directions
        });
    }

    void BroadcastBowFire(Vector3 origin, Vector3 direction)
    {
        if (!GameManager.I.IsNetworkBattle || !NetworkSession.I || !NetworkSession.I.IsHost) return;
        NetworkAircraft network = GetComponent<NetworkAircraft>();
        if (!network) return;
        NetworkSession.I.SendToRemote(NetworkMessageType.PlayerAction, new NetworkActionState
        {
            ownerId = network.OwnerId,
            action = (int)NetworkActionKind.YamatoBowFire,
            startPosition = origin,
            flightDirection = direction
        });
    }

    void SpawnImpactRing(Vector3 position, float size)
    {
        SpawnSprite(impactRingTexture, position, size, .7f, true);
    }

    void SpawnFlakImpact(Vector3 position)
    {
        SpawnImpactRing(position, 4f);
    }

    void SpawnBeam(Vector3 start, Vector3 end, float width, float duration, Texture2D texture)
    {
        if (!texture)
        {
            ReportMissing("beam texture");
            return;
        }
        Material material = GetBeamMaterial(texture);
        if (!material) return;
        PooledBeam pooled = GetBeam();
        pooled.Line.sharedMaterial = material;
        pooled.Line.positionCount = 2;
        pooled.Line.SetPosition(0, start);
        pooled.Line.SetPosition(1, end);
        pooled.Line.startWidth = width;
        pooled.Line.endWidth = width * .45f;
        pooled.Line.startColor = Color.white;
        pooled.Line.endColor = new Color(1f, 1f, 1f, .6f);
        pooled.Line.textureMode = LineTextureMode.Stretch;
        pooled.Line.alignment = LineAlignment.View;
        pooled.Line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pooled.Line.receiveShadows = false;
        pooled.Line.enabled = true;
        pooled.StartedAt = Time.time;
        pooled.Lifetime = duration;
        activeBeams.Add(pooled);
    }

    PooledBeam GetBeam()
    {
        PooledBeam pooled = freeBeams.Count > 0 ? freeBeams.Pop() : CreateBeam();
        pooled.Root.SetActive(true);
        return pooled;
    }

    PooledBeam CreateBeam()
    {
        GameObject root = new GameObject("Yamato Pooled Beam");
        root.transform.SetParent(EnsurePoolRoot().transform, false);
        LineRenderer line = root.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.numCapVertices = 2;
        root.SetActive(false);
        return new PooledBeam { Root = root, Line = line };
    }

    void ReleaseBeam(PooledBeam pooled)
    {
        activeBeams.Remove(pooled);
        pooled.Line.enabled = false;
        pooled.Root.SetActive(false);
        freeBeams.Push(pooled);
    }

    PooledSprite SpawnSprite(Texture2D texture, Vector3 position, float worldSize,
        float duration, bool billboard)
    {
        if (!texture)
        {
            ReportMissing("effect texture");
            return null;
        }

        PooledSprite pooled = freeSprites.Count > 0 ? freeSprites.Pop() : CreateSprite();
        Sprite sprite;
        if (!sprites.TryGetValue(texture, out sprite) || !sprite)
        {
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), Mathf.Max(1f, texture.height / 10f));
            sprites[texture] = sprite;
        }

        pooled.Renderer.sprite = sprite;
        pooled.Renderer.color = Color.white;
        pooled.Root.transform.SetPositionAndRotation(position, Camera.main
            ? Camera.main.transform.rotation : transform.rotation);
        pooled.WorldSize = worldSize;
        pooled.Root.transform.localScale = Vector3.one * (worldSize / 10f);
        pooled.StartedAt = Time.time;
        pooled.Lifetime = duration;
        pooled.Billboard = billboard;
        pooled.Root.SetActive(true);
        activeSprites.Add(pooled);
        return pooled;
    }

    PooledSprite CreateSprite()
    {
        GameObject root = new GameObject("Yamato Pooled Sprite");
        root.transform.SetParent(EnsurePoolRoot().transform, false);
        SpriteRenderer renderer = root.AddComponent<SpriteRenderer>();
        renderer.sharedMaterial = GetAdditiveMaterial();
        renderer.sortingOrder = 20;
        root.SetActive(false);
        return new PooledSprite { Root = root, Renderer = renderer };
    }

    void ReleaseSprite(PooledSprite pooled)
    {
        if (pooled == null) return;
        activeSprites.Remove(pooled);
        pooled.Root.SetActive(false);
        pooled.Renderer.sprite = null;
        if (chargeOrb == pooled) chargeOrb = null;
        freeSprites.Push(pooled);
    }

    Material GetBeamMaterial(Texture2D texture)
    {
        Material material;
        if (beamMaterials.TryGetValue(texture, out material) && material) return material;
        Shader shader = AdditiveShader();
        if (!shader)
        {
            ReportMissing("additive shader");
            return null;
        }
        material = new Material(shader) { mainTexture = texture, hideFlags = HideFlags.DontSave };
        beamMaterials[texture] = material;
        return material;
    }

    Material GetAdditiveMaterial()
    {
        if (additiveMaterial) return additiveMaterial;
        Shader shader = AdditiveShader();
        if (!shader)
        {
            ReportMissing("additive shader");
            return null;
        }
        additiveMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
        return additiveMaterial;
    }

    Shader AdditiveShader()
    {
        Shader shader = Shader.Find("Legacy Shaders/Particles/Additive");
        return shader ? shader : Shader.Find("Sprites/Default");
    }

    ProjectileController GetProjectile()
    {
        EnsurePoolRoot();
        if (freeProjectiles.Count > 0) return freeProjectiles.Pop();

        GameObject bullet = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bullet.name = "Yamato Pooled Anti-Air Projectile";
        bullet.transform.SetParent(poolRoot.transform, false);
        Collider collider = bullet.GetComponent<Collider>();
        if (collider) Destroy(collider);
        Renderer renderer = bullet.GetComponent<Renderer>();
        if (renderer) renderer.sharedMaterial = GetBulletMaterial();
        ProjectileController projectile = bullet.AddComponent<ProjectileController>();
        bullet.SetActive(false);
        return projectile;
    }

    Material GetBulletMaterial()
    {
        if (bulletMaterial) return bulletMaterial;
        Shader shader = Shader.Find("Unlit/Color");
        if (!shader) shader = Shader.Find("Standard");
        if (!shader)
        {
            ReportMissing("gun projectile shader");
            return null;
        }
        bulletMaterial = new Material(shader) { color = Color.yellow, hideFlags = HideFlags.DontSave };
        return bulletMaterial;
    }

    void ReleaseProjectile(GameObject bullet)
    {
        if (!bullet || !poolRoot) return;
        bullet.SetActive(false);
        bullet.transform.SetParent(poolRoot.transform, false);
        bullet.transform.localPosition = Vector3.zero;
        bullet.transform.localRotation = Quaternion.identity;
        bullet.transform.localScale = new Vector3(.35f, .35f, 12f);
        ProjectileController projectile = bullet.GetComponent<ProjectileController>();
        if (projectile) freeProjectiles.Push(projectile);
    }

    void UpdatePooledVisuals()
    {
        for (int i = activeBeams.Count - 1; i >= 0; i--)
        {
            PooledBeam beam = activeBeams[i];
            float progress = Mathf.Clamp01((Time.time - beam.StartedAt) / Mathf.Max(beam.Lifetime, .001f));
            beam.Line.startColor = new Color(1, 1, 1, 1f - progress);
            beam.Line.endColor = new Color(1, 1, 1, .6f * (1f - progress));
            if (progress >= 1f) ReleaseBeam(beam);
        }

        for (int i = activeSprites.Count - 1; i >= 0; i--)
        {
            PooledSprite pooled = activeSprites[i];
            float progress = Mathf.Clamp01((Time.time - pooled.StartedAt) / Mathf.Max(pooled.Lifetime, .001f));
            Color color = Color.white;
            color.a = 1f - progress;
            pooled.Renderer.color = color;
            if (pooled.Billboard && Camera.main)
                pooled.Root.transform.rotation = Camera.main.transform.rotation;
            if (progress >= 1f) ReleaseSprite(pooled);
        }
    }

    GameObject EnsurePoolRoot()
    {
        if (poolRoot) return poolRoot;
        poolRoot = new GameObject("Yamato Pooled Effects " + GetInstanceID());
        return poolRoot;
    }

    Texture2D LoadTexture(string name)
    {
        Texture2D texture = Resources.Load<Texture2D>("VFX/Yamato/" + name);
        if (!texture) ReportMissing("Resources/VFX/Yamato/" + name + ".png");
        return texture;
    }

    void ReportMissing(string resource)
    {
        if (!missingResourcesReported.Add(resource)) return;
        Debug.LogError("Yamato cannot load required visual resource: " + resource, this);
    }

    static int CompareHits(RaycastHit left, RaycastHit right) =>
        left.distance.CompareTo(right.distance);

    bool CanFight() => GameManager.I && GameManager.I.CanFight;

    bool CanApplyDamage() => !GameManager.I.IsNetworkBattle ||
        (NetworkSession.I && NetworkSession.I.IsHost);

    static bool IsFiniteDirection(Vector3 direction) =>
        !float.IsNaN(direction.x) && !float.IsInfinity(direction.x) &&
        !float.IsNaN(direction.y) && !float.IsInfinity(direction.y) &&
        !float.IsNaN(direction.z) && !float.IsInfinity(direction.z);

    static bool IsFinitePoint(Vector3 point) => IsFiniteDirection(point);

    void OnDrawGizmosSelected()
    {
        Transform mounts = transform.Find("WeaponPoints/Yamato");
        if (!mounts) return;
        DrawMounts(mounts, "MainGunMuzzle_", PrimaryGunCount, Color.cyan, 30f);
        DrawMounts(mounts, "AAMuzzle_", FlakGunCount, new Color(1f, .7f, .1f), 12f);
        Transform bow = mounts.Find("BowMuzzle");
        if (bow)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawSphere(bow.position, 4f);
            Gizmos.DrawLine(bow.position, bow.position + bow.forward * 60f);
        }
    }

    static void DrawMounts(Transform root, string prefix, int count, Color color, float directionLength)
    {
        Gizmos.color = color;
        for (int i = 0; i < count; i++)
        {
            Transform mount = root.Find(prefix + i);
            if (!mount) continue;
            Gizmos.DrawSphere(mount.position, 2f);
            Gizmos.DrawLine(mount.position, mount.position + mount.forward * directionLength);
        }
    }
}
