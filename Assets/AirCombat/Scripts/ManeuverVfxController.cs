using System.Collections.Generic;
using UnityEngine;

public sealed class ManeuverVfxController : MonoBehaviour
{
    const string ParticleShaderName = "Legacy Shaders/Particles/Alpha Blended";
    readonly List<Material> ownedMaterials = new List<Material>();
    TrailRenderer leftTrail, rightTrail;
    ParticleSystem leftFlame, rightFlame, leftHeat, rightHeat;
    AircraftController aircraft;
    AfterburnerProfile afterburnerTuning;
    bool afterburnerActive, maneuverFlamesActive;
    int currentQuality = -1;
    int lastAfterburnerFx = -1;

    public void Configure(AircraftController flight, AfterburnerProfile tuning)
    {
        aircraft = flight;
        afterburnerTuning = tuning;
        if (!aircraft)
        {
            Debug.LogError("ManeuverVfxController requires AircraftController.", this);
            return;
        }

        Bounds bounds = aircraft.VisualBounds;
        Vector3 extents = bounds.extents;
        float wingX = Mathf.Max(extents.x, 2f);
        float dorsalY = Mathf.Max(extents.y * .65f, .5f);
        float aftZ = -Mathf.Max(extents.z * .7f, 1f);
        leftTrail = CreateTrail("Left Wingtip Contrail", new Vector3(-wingX, 0, 0));
        rightTrail = CreateTrail("Right Wingtip Contrail", new Vector3(wingX, 0, 0));

        float nozzleX = Mathf.Max(wingX * .18f, .45f);
        if (afterburnerTuning == null || !afterburnerTuning.IsValid)
        {
            Debug.LogError("Maneuver VFX requires valid afterburner tuning.", this);
            return;
        }
        leftFlame = CreateEmitter("Left Afterburner Flame", new Vector3(-nozzleX, 0, aftZ),
            "afterburner_flame", new Color(1f, .58f, .18f, .9f), 18f, 1.4f, afterburnerTuning.flameLifetime);
        rightFlame = CreateEmitter("Right Afterburner Flame", new Vector3(nozzleX, 0, aftZ),
            "afterburner_flame", new Color(.35f, .68f, 1f, .85f), 18f, 1.4f, afterburnerTuning.flameLifetime);
        leftHeat = CreateHeatEmitter("Left Heat Distortion", new Vector3(-nozzleX, 0, aftZ));
        rightHeat = CreateHeatEmitter("Right Heat Distortion", new Vector3(nozzleX, 0, aftZ));
        Effect.RegisterParticleSystem(leftFlame);
        Effect.RegisterParticleSystem(rightFlame);
        Effect.RegisterParticleSystem(leftHeat);
        Effect.RegisterParticleSystem(rightHeat);
        ApplyQuality();
    }

    TrailRenderer CreateTrail(string objectName, Vector3 localPosition)
    {
        var anchor = new GameObject(objectName);
        anchor.transform.SetParent(transform, false);
        anchor.transform.localPosition = localPosition;
        TrailRenderer trail = anchor.AddComponent<TrailRenderer>();
        trail.time = 2f;
        trail.minVertexDistance = .3f;
        trail.widthMultiplier = .65f;
        trail.numCapVertices = 2;
        trail.alignment = LineAlignment.View;
        trail.emitting = false;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(.72f, 0), new GradientAlphaKey(0, 1) });
        trail.colorGradient = gradient;
        Texture2D texture = Resources.Load<Texture2D>("VFX/contrail_tile");
        Shader shader = Shader.Find(ParticleShaderName);
        if (!texture || !shader)
        {
            Debug.LogError("Wingtip contrail requires VFX/contrail_tile and the Built-in particle shader.", this);
            return trail;
        }
        Material material = new Material(shader) { mainTexture = texture };
        ownedMaterials.Add(material);
        trail.sharedMaterial = material;
        return trail;
    }

    ParticleSystem CreateEmitter(string objectName, Vector3 localPosition, string textureName,
        Color tint, float emissionRate, float particleSize, float lifetime)
    {
        var emitterObject = new GameObject(objectName);
        emitterObject.transform.SetParent(transform, false);
        emitterObject.transform.localPosition = localPosition;
        emitterObject.transform.localRotation = Quaternion.Euler(0, 180f, 0);
        ParticleSystem particles = emitterObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = lifetime;
        main.startSpeed = emissionRate * .75f;
        main.startSize = particleSize;
        main.startColor = tint;
        main.maxParticles = 1;
        var emission = particles.emission;
        emission.rateOverTime = emissionRate;
        var shape = particles.shape;
        shape.enabled = false;
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        Texture2D texture = Resources.Load<Texture2D>("VFX/" + textureName);
        Shader shader = Shader.Find(ParticleShaderName);
        if (!texture || !shader)
        {
            Debug.LogError("Afterburner flame requires VFX/" + textureName +
                " and the Built-in particle shader.", this);
            return particles;
        }
        Material material = new Material(shader) { mainTexture = texture };
        ownedMaterials.Add(material);
        renderer.sharedMaterial = material;
        ConfigureSpriteSheet(particles, 4);
        return particles;
    }

    ParticleSystem CreateHeatEmitter(string objectName, Vector3 localPosition)
    {
        var emitterObject = new GameObject(objectName);
        emitterObject.transform.SetParent(transform, false);
        emitterObject.transform.localPosition = localPosition;
        emitterObject.transform.localRotation = Quaternion.Euler(0, 180f, 0);
        ParticleSystem particles = emitterObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = .4f;
        main.startSpeed = 14f;
        main.startSize = 1.8f;
        main.startColor = new Color(1f, 1f, 1f, .55f);
        main.maxParticles = 1;
        var emission = particles.emission;
        emission.rateOverTime = 14f;
        var shape = particles.shape;
        shape.enabled = false;
        Shader shader = Resources.Load<Shader>("Shaders/HeatDistortion");
        Texture2D normal = Resources.Load<Texture2D>("VFX/heat_distortion_normal");
        if (!shader || !normal)
        {
            Debug.LogError("High-quality heat distortion requires AirCombat/Heat Distortion and " +
                "VFX/heat_distortion_normal.", this);
            return particles;
        }
        Material material = new Material(shader);
        material.SetTexture("_BumpMap", normal);
        ownedMaterials.Add(material);
        particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        return particles;
    }

    static void ConfigureSpriteSheet(ParticleSystem particles, int tileCount)
    {
        var sheet = particles.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.numTilesX = tileCount;
        sheet.numTilesY = tileCount;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.cycleCount = 1;
    }

    public void BeginManeuver(string id)
    {
        if (leftTrail) leftTrail.emitting = true;
        if (rightTrail) rightTrail.emitting = true;
        maneuverFlamesActive = false;
        ApplyEmitterState();
    }

    public void SetManeuverPhase(string id, int phase)
    {
        Vector3 extents = aircraft ? aircraft.VisualBounds.extents : Vector3.one;
        Vector3 wingRootLeft = new Vector3(-extents.x * .22f, extents.y * .6f, 0);
        Vector3 wingRootRight = new Vector3(extents.x * .22f, extents.y * .6f, 0);
        Vector3 dorsal = new Vector3(0, extents.y * .75f, -extents.z * .12f);
        if (id == "cobra")
        {
            if (phase == 0) Cloud(wingRootLeft, wingRootRight, dorsal, 6, 5f);
            else if (phase == 1) Puff(dorsal, 18, 8f);
            else if (phase == 2) Cloud(wingRootLeft, wingRootRight, dorsal, 4, 4f);
        }
        else if (id == "pendulum")
        {
            if (phase == 0) { if (leftTrail) leftTrail.emitting = true; if (rightTrail) rightTrail.emitting = true; }
            else if (phase == 1) Cloud(wingRootLeft, wingRootRight, dorsal, 5, 4f);
            else if (phase == 2) Cloud(wingRootLeft, wingRootRight, dorsal, 4, 3f);
            else if (phase == 3) maneuverFlamesActive = true; // 重新加速時噴焰
        }
        else if (id == "jturn")
        {
            if (phase == 0) Cloud(wingRootLeft, wingRootRight, dorsal, 5, 4f);
            if (phase == 1) { if (leftTrail) leftTrail.emitting = true; if (rightTrail) rightTrail.emitting = true; }
            if (phase == 2) maneuverFlamesActive = true;
        }
        else if (id == "kulbit")
        {
            if (phase == 0) Cloud(wingRootLeft, wingRootRight, dorsal, 6, 5f);
            if (phase == 1) { if (leftTrail) leftTrail.emitting = true; if (rightTrail) rightTrail.emitting = true; }
            if (phase == 2) maneuverFlamesActive = true;
        }
        else if (id == "highg_roll")
        {
            if (phase == 0 && leftTrail && rightTrail)
            {
                leftTrail.emitting = true;
                rightTrail.emitting = true;
            }
        }
        ApplyEmitterState();
    }

    void Cloud(Vector3 left, Vector3 right, Vector3 dorsal, int count, float size)
    {
        Effect.PlayVfx("wingtip_vortex", transform.TransformPoint(left), 1, 1.1f, count, size * .6f,
            new Color(.92f, .96f, 1f, .7f));
        Effect.PlayVfx("wingtip_vortex", transform.TransformPoint(right), 1, 1.1f, count, size * .6f,
            new Color(.92f, .96f, 1f, .7f));
        Effect.PlayVfx("vapor_cloud", transform.TransformPoint(dorsal), 1, 1.2f,
            Mathf.Max(2, count / 2), size, new Color(.94f, .97f, 1f, .72f));
    }

    void Puff(Vector3 localPosition, int count, float size)
    {
        if (currentQuality == 0) return;
        Effect.PlayVfx("smoke_puff_4x4", transform.TransformPoint(localPosition), 4, 1.5f,
            count, size, new Color(.94f, .97f, 1f, .78f));
    }

    // 自轉時包覆機身的白霧
    public void Vapor()
    {
        if (!aircraft) return;
        Vector3 e = aircraft.VisualBounds.extents;
        Cloud(new Vector3(-e.x * .4f, 0, 0), new Vector3(e.x * .4f, 0, 0),
            new Vector3(0, e.y * .5f, 0), 4, 5f);
    }

    public void EndManeuver()
    {
        if (leftTrail) leftTrail.emitting = false;
        if (rightTrail) rightTrail.emitting = false;
        maneuverFlamesActive = false;
        ApplyEmitterState();
    }

    public void SetAfterburnerActive(bool active)
    {
        afterburnerActive = active;
        if (active)
        {
            if (leftTrail) leftTrail.emitting = true;
            if (rightTrail) rightTrail.emitting = true;
        }
        else
        {
            if (leftTrail) leftTrail.emitting = false;
            if (rightTrail) rightTrail.emitting = false;
        }
        ApplyEmitterState();
    }

    void Update()
    {
        if (aircraft && afterburnerTuning != null && (afterburnerActive || maneuverFlamesActive))
        {
            float flameSpeed = aircraft.Speed * afterburnerTuning.flameSpeedScale;
            if (leftFlame)
            {
                var main = leftFlame.main;
                main.startSpeed = flameSpeed;
            }
            if (rightFlame)
            {
                var main = rightFlame.main;
                main.startSpeed = flameSpeed;
            }
        }
        int quality = Mathf.Clamp(PlayerPrefs.GetInt("SmokeQuality", 1), 0, 2);
        if (quality != currentQuality) ApplyQuality();
        int afterburnerFx = PlayerPrefs.GetInt("AfterburnerFx", 1);
        if (afterburnerFx != lastAfterburnerFx)
        {
            lastAfterburnerFx = afterburnerFx;
            ApplyEmitterState();
        }
    }

    void ApplyQuality()
    {
        currentQuality = Mathf.Clamp(PlayerPrefs.GetInt("SmokeQuality", 1), 0, 2);
        lastAfterburnerFx = PlayerPrefs.GetInt("AfterburnerFx", 1);
        int cap = Effect.ParticleLimit(currentQuality);
        ConfigureLimit(leftFlame, cap / 4);
        ConfigureLimit(rightFlame, cap / 4);
        ConfigureLimit(leftHeat, cap / 4);
        ConfigureLimit(rightHeat, cap / 4);
        bool heatAllowed = currentQuality == 2 && PlayerPrefs.GetInt("AfterburnerFx", 1) != 0;
        if (leftHeat) leftHeat.gameObject.SetActive(heatAllowed);
        if (rightHeat) rightHeat.gameObject.SetActive(heatAllowed);
        ApplyEmitterState();
    }

    static void ConfigureLimit(ParticleSystem particles, int maxParticles)
    {
        if (!particles) return;
        var main = particles.main;
        main.maxParticles = Mathf.Max(1, maxParticles);
    }

    void ApplyEmitterState()
    {
        bool visualFx = PlayerPrefs.GetInt("AfterburnerFx", 1) != 0;
        SetEmission(leftFlame, visualFx && (afterburnerActive || maneuverFlamesActive));
        SetEmission(rightFlame, visualFx && (afterburnerActive || maneuverFlamesActive));
        bool heatActive = visualFx && currentQuality == 2 &&
            (afterburnerActive || maneuverFlamesActive);
        SetEmission(leftHeat, heatActive);
        SetEmission(rightHeat, heatActive);
    }

    static void SetEmission(ParticleSystem particles, bool active)
    {
        if (!particles) return;
        var emission = particles.emission;
        emission.enabled = active;
        if (active && !particles.isPlaying) particles.Play();
        else if (!active && particles.isPlaying) particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void OnDestroy()
    {
        Effect.UnregisterParticleSystem(leftFlame);
        Effect.UnregisterParticleSystem(rightFlame);
        Effect.UnregisterParticleSystem(leftHeat);
        Effect.UnregisterParticleSystem(rightHeat);
        foreach (Material material in ownedMaterials)
            if (material) Destroy(material);
    }
}
