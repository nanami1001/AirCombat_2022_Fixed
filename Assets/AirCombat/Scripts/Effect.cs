using UnityEngine;
using System.Collections.Generic;

public class Effect : MonoBehaviour
{
    static readonly List<ParticleSystem> particleSystems = new List<ParticleSystem>();
    static readonly ParticleSystem.Particle[] particleTrimBuffer = new ParticleSystem.Particle[2000];
    Vector3 velocity, grow;
    float life;
    Material ownedMaterial;
    static int reservationFrame = -1;
    static int particlesReservedThisFrame;

    public static void Tracer(Vector3 pos, Vector3 dir)
    {
        var g = GameManager.Shape(PrimitiveType.Cube, null, pos, new Vector3(.15f, .15f, 5), Color.yellow);
        g.transform.forward = dir;
        var e = g.AddComponent<Effect>(); e.velocity = dir * 900; e.life = .65f;
    }

    public static void Burst(Vector3 pos, float size)
    {
        var g = GameManager.Shape(PrimitiveType.Sphere, null, pos, Vector3.one, new Color(1, .5f, .05f));
        var e = g.AddComponent<Effect>(); e.grow = Vector3.one * size / .3f; e.life = .3f;
    }

    public static void SmallExplosion(Vector3 position, float size)
    {
        PlayVfx("explosion_4x4", position, 4, .32f, 8, size,
            new Color(1f, .56f, .2f, .95f));
    }

    public static void CountermeasureFlare(Vector3 position)
    {
        PlayVfx("flash", position, 1, .9f, 1, 5.5f,
            new Color(1f, .62f, .08f, .85f));
        PlayVfx("flash", position, 1, .85f, 1, 2f, Color.white);
    }

    public static void AfterburnerBurst(Vector3 position, float duration)
    {
        if (PlayerPrefs.GetInt("AfterburnerFx", 1) == 0) return;
        PlayVfx("flash", position, 1, duration, 1, 4f, new Color(.45f, .7f, 1f, .9f));
    }

    public static int ParticleLimit(int quality)
    {
        int[] limits = { 300, 800, 2000 };
        return limits[Mathf.Clamp(quality, 0, limits.Length - 1)];
    }

    public static void RegisterParticleSystem(ParticleSystem particles)
    {
        if (particles && !particleSystems.Contains(particles))
            particleSystems.Add(particles);
    }

    public static void UnregisterParticleSystem(ParticleSystem particles)
    {
        particleSystems.Remove(particles);
    }

    public static Material CreateVfxMaterial(string textureName)
    {
        Material source = Resources.Load<Material>("VFX/Materials/" + textureName);
        return source ? new Material(source) : null;
    }

    public static void ClearTransientEffects()
    {
        for (int i = particleSystems.Count - 1; i >= 0; i--)
        {
            ParticleSystem particles = particleSystems[i];
            if (particles) Destroy(particles.gameObject);
        }
        particleSystems.Clear();
        foreach (Effect effect in FindObjectsOfType<Effect>())
            if (effect && !effect.GetComponent<ParticleSystem>())
                Destroy(effect.gameObject);
    }

    public static void EnforceParticleLimit()
    {
        PruneParticleSystems();
        int quality = Mathf.Clamp(PlayerPrefs.GetInt("SmokeQuality", 1), 0, 2);
        int limit = ParticleLimit(quality);
        int active = ActiveParticleCount();
        for (int i = particleSystems.Count - 1; i >= 0 && active > limit; i--)
        {
            ParticleSystem particles = particleSystems[i];
            int count = particles.GetParticles(particleTrimBuffer);
            int remove = Mathf.Min(count, active - limit);
            if (remove <= 0) continue;
            int keep = count - remove;
            particles.SetParticles(particleTrimBuffer, keep);
            active -= remove;
        }
    }

    public static void PlayVfx(string textureName, Vector3 position, int tiles, float duration,
        int particleCount, float size, Color tint)
    {
        int quality = Mathf.Clamp(PlayerPrefs.GetInt("SmokeQuality", 1), 0, 2);
        if (quality == 0 && textureName == "vapor_cloud") return;
        if (quality < 2 && textureName == "heat_distortion") return;
        if (reservationFrame != Time.frameCount)
        {
            reservationFrame = Time.frameCount;
            particlesReservedThisFrame = 0;
        }
        int available = ParticleLimit(quality) - ActiveParticleCount() - particlesReservedThisFrame;
        if (available < 1) return;
        particleCount = Mathf.Clamp(particleCount, 1, available);
        Texture2D texture = Resources.Load<Texture2D>("VFX/" + textureName);
        Material material = CreateVfxMaterial(textureName);
        if (!texture || !material)
        {
            if (material) Destroy(material);
            Debug.LogError("Cannot play VFX '" + textureName +
                "': texture or Resources/VFX/Materials material is missing.");
            return;
        }
        material.mainTexture = texture;
        particlesReservedThisFrame += particleCount;

        var root = new GameObject("VFX " + textureName);
        root.transform.position = position;
        ParticleSystem particles = root.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.duration = duration;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = duration;
        main.startSpeed = size * .15f;
        main.startSize = size;
        main.startColor = tint;
        main.maxParticles = particleCount;
        var emission = particles.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)Mathf.Clamp(particleCount, 1, short.MaxValue)) });
        var colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(tint, 0), new GradientColorKey(tint, 1) },
            new[] { new GradientAlphaKey(tint.a, 0), new GradientAlphaKey(0, 1) });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fade);
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = size * .15f;

        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = material;
        if (PlayerPrefs.GetInt("DynamicLights", 1) != 0 &&
            (textureName == "flash" || textureName == "explosion_4x4"))
        {
            Light light = root.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = tint;
            light.intensity = textureName == "flash" ? 5 : 2;
            light.range = size * 4;
        }

        var effect = root.AddComponent<Effect>();
        effect.ownedMaterial = material;
        effect.life = duration + .25f;
        RegisterParticleSystem(particles);

        if (tiles > 1)
        {
            var sheet = particles.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = tiles;
            sheet.numTilesY = tiles;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.cycleCount = 1;
        }
        particles.Play();
    }

    static int ActiveParticleCount()
    {
        int count = 0;
        foreach (ParticleSystem particles in particleSystems)
            if (particles) count += particles.particleCount;
        return count;
    }

    static void PruneParticleSystems()
    {
        for (int i = particleSystems.Count - 1; i >= 0; i--)
            if (!particleSystems[i]) particleSystems.RemoveAt(i);
    }

    void Update()
    {
        transform.position += velocity * Time.deltaTime;
        transform.localScale += grow * Time.deltaTime;
        if ((life -= Time.deltaTime) <= 0) Destroy(gameObject);
    }

    void OnDestroy()
    {
        ParticleSystem particles = GetComponent<ParticleSystem>();
        if (particles) UnregisterParticleSystem(particles);
        if (ownedMaterial) Destroy(ownedMaterial);
    }
}
