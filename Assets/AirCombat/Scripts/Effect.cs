using UnityEngine;

public class Effect : MonoBehaviour
{
    Vector3 velocity, grow;
    float life;
    Material ownedMaterial;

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

    public static void PlayVfx(string textureName, Vector3 position, int tiles, float duration,
        int particleCount, float size, Color tint)
    {
        if (textureName == "smoke_puff_4x4")
        {
            int quality = Mathf.Clamp(PlayerPrefs.GetInt("SmokeQuality", 1), 0, 2);
            particleCount = Mathf.Max(1, Mathf.RoundToInt(particleCount * (quality + 1) / 3f));
        }
        Texture2D texture = Resources.Load<Texture2D>("VFX/" + textureName);
        Shader shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        if (!texture || !shader)
        {
            Debug.LogError("Cannot play VFX '" + textureName + "': texture or Built-in particle shader is missing.");
            return;
        }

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
        main.maxParticles = Mathf.Max(particleCount, 1);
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
        var material = new Material(shader);
        material.mainTexture = texture;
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

    void Update()
    {
        transform.position += velocity * Time.deltaTime;
        transform.localScale += grow * Time.deltaTime;
        if ((life -= Time.deltaTime) <= 0) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (ownedMaterial) Destroy(ownedMaterial);
    }
}
