using UnityEngine;
using System.Collections.Generic;

public class AudioManager : MonoBehaviour
{
    public static AudioManager I { get; private set; }

    AudioSource music;
    AudioSource oneShot2D;
    AudioSource engine;
    AudioSource afterburner;
    AudioSource enemyEngine;
    AudioSource warning;
    AudioSource lockTone;
    Transform aircraft;
    Transform enemyAircraft;
    readonly List<AudioSource> effects = new List<AudioSource>();
    readonly Dictionary<AudioSource, float> effectVolumeScales = new Dictionary<AudioSource, float>();
    readonly Dictionary<string, AudioClip> generatedCues = new Dictionary<string, AudioClip>();
    float masterVolume = 1, musicVolume = 1, sfxVolume = 1;
    bool previousMissileReady;

    void Awake()
    {
        I = this;
        masterVolume = PlayerPrefs.GetFloat("MasterVolume", 1);
        musicVolume = PlayerPrefs.GetFloat("MusicVolume", 1);
        sfxVolume = PlayerPrefs.GetFloat("SfxVolume", 1);
        music = gameObject.AddComponent<AudioSource>();
        music.clip = Load("bgm_battle");
        music.loop = true;
        music.spatialBlend = 0;
        music.volume = musicVolume * masterVolume;
        oneShot2D = gameObject.AddComponent<AudioSource>();
        oneShot2D.spatialBlend = 0;
        oneShot2D.volume = sfxVolume * masterVolume;
        AddSweepCue("missile_launch", 260, 820, .28f);
        AddSweepCue("countermeasure_release", 760, 420, .24f);
        AddSweepCue("lock_complete", 620, 990, .25f);
        AddSweepCue("leak_warning", 450, 310, .45f);
        AddSweepCue("return_to_battle", 420, 650, .32f);
        AddSweepCue("return_complete", 650, 420, .24f);
        AddSweepCue("button_hover", 520, 720, .12f);
        AddSweepCue("button_click", 760, 520, .16f);
        warning = Create2DLoop("warn_missile");
        lockTone = Create2DLoop("lock_searching");
    }

    void AddSweepCue(string cueName, float startFrequency, float endFrequency, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        float phase = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            float progress = i / (float)sampleCount;
            float frequency = Mathf.Lerp(startFrequency, endFrequency, progress);
            float envelope = Mathf.Sin(progress * Mathf.PI) * Mathf.Min(1, progress * 12);
            phase += 2 * Mathf.PI * frequency / sampleRate;
            samples[i] = Mathf.Sin(phase) * envelope * .2f;
        }

        AudioClip clip = AudioClip.Create(cueName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        generatedCues.Add(cueName, clip);
    }

    AudioClip ResolveClip(string name)
    {
        AudioClip clip = Load(name);
        if (clip) return clip;
        generatedCues.TryGetValue(name, out clip);
        return clip;
    }

    public static AudioClip Load(string name)
    {
        AudioClip clip = Resources.Load<AudioClip>("Audio/" + name);
        return clip ? clip : Resources.Load<AudioClip>(name);
    }

    AudioSource Create2DLoop(string clipName)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.clip = Load(clipName);
        source.loop = true;
        source.spatialBlend = 0;
        source.volume = sfxVolume * masterVolume;
        return source;
    }

    public void StartBattle(Transform player, Transform enemy)
    {
        aircraft = player;
        enemyAircraft = enemy;
        previousMissileReady = false;
        if (music.clip) music.Play();
        engine = AddLoop(player.gameObject, "engine_loop", 1);
        afterburner = AddLoop(player.gameObject, "afterburner_loop", .65f);
        afterburner.enabled = false;
        enemyEngine = AddLoop(enemy.gameObject, "engine_loop", .5f);
    }

    AudioSource AddLoop(GameObject target, string clipName, float volume)
    {
        AudioSource source = target.AddComponent<AudioSource>();
        source.clip = Load(clipName);
        source.loop = true;
        source.spatialBlend = 1;
        source.minDistance = 25;
        source.maxDistance = 1200;
        source.volume = volume * sfxVolume * masterVolume;
        effects.Add(source);
        effectVolumeScales[source] = volume;
        if (source.clip) source.Play();
        return source;
    }

    public void SetGunFiring(WeaponController weapon, bool firing)
    {
        if (!weapon) return;
        AudioSource source = weapon.GunAudio;
        if (!source && firing)
        {
            source = weapon.gameObject.AddComponent<AudioSource>();
            weapon.GunAudio = source;
            source.clip = Load("gun_fire");
            source.loop = true;
            source.spatialBlend = 1;
            source.minDistance = 20;
            source.maxDistance = 1000;
            source.volume = sfxVolume * masterVolume;
            effects.Add(source);
            effectVolumeScales[source] = 1;
        }
        if (!source) return;
        if (firing && source.clip && !source.isPlaying) source.Play();
        else if (!firing && source.isPlaying) source.Stop();
    }

    public void Play2D(string name)
    {
        AudioClip clip = ResolveClip(name);
        if (clip && oneShot2D) oneShot2D.PlayOneShot(clip);
    }

    public void PlayAt(string name, Vector3 position)
    {
        AudioClip clip = ResolveClip(name);
        if (clip) AudioSource.PlayClipAtPoint(clip, position, sfxVolume * masterVolume);
    }

    public void PlayResult(bool won)
    {
        StopBattle();
        Play2D(won ? "jingle_win" : "jingle_lose");
    }

    public void SetVolumes(float musicLevel, float sfxLevel)
    {
        musicVolume = Mathf.Clamp01(musicLevel);
        sfxVolume = Mathf.Clamp01(sfxLevel);
        if (music) music.volume = musicVolume * masterVolume;
        if (oneShot2D) oneShot2D.volume = sfxVolume * masterVolume;
        if (warning) warning.volume = sfxVolume * masterVolume;
        if (lockTone) lockTone.volume = sfxVolume * masterVolume;
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            if (!effects[i])
            {
                effectVolumeScales.Remove(effects[i]);
                effects.RemoveAt(i);
            }
            else effects[i].volume = sfxVolume * masterVolume * effectVolumeScales[effects[i]];
        }
    }

    public void SetMasterVolume(float level)
    {
        masterVolume = Mathf.Clamp01(level);
        SetVolumes(musicVolume, sfxVolume);
    }

    public void StopBattle()
    {
        if (music && music.isPlaying) music.Stop();
        aircraft = null;
        enemyAircraft = null;
        if (engine && engine.isPlaying) engine.Stop();
        if (enemyEngine && enemyEngine.isPlaying) enemyEngine.Stop();
        if (afterburner && afterburner.isPlaying) afterburner.Stop();
        if (warning && warning.isPlaying) warning.Stop();
        if (lockTone && lockTone.isPlaying) lockTone.Stop();
        previousMissileReady = false;
    }

    void Update()
    {
        if (!aircraft || !engine) return;
        AircraftController craft = aircraft.GetComponent<AircraftController>();
        if (!craft) return;
        engine.pitch = Mathf.Lerp(.75f, 1.35f, craft.Speed / Mathf.Max(craft.maxSpeed, 1));
        if (afterburner)
        {
            ManeuverController maneuvers = aircraft.GetComponent<ManeuverController>();
            bool active = maneuvers && maneuvers.AfterburnerActive;
            afterburner.enabled = active;
            if (active && afterburner.clip && !afterburner.isPlaying) afterburner.Play();
            else if (!active && afterburner.isPlaying) afterburner.Stop();
        }
        if (enemyAircraft && enemyEngine)
        {
            AircraftController enemyCraft = enemyAircraft.GetComponent<AircraftController>();
            if (enemyCraft) enemyEngine.pitch = Mathf.Lerp(.75f, 1.35f, enemyCraft.Speed / Mathf.Max(enemyCraft.maxSpeed, 1));
        }
        GameManager game = GameManager.I;
        if (!game || !game.CanFight || !game.Player)
        {
            if (warning && warning.isPlaying) warning.Stop();
            if (lockTone && lockTone.isPlaying) lockTone.Stop();
            previousMissileReady = false;
            return;
        }
        HealthSystem playerHealth = game.Player.GetComponent<HealthSystem>();
        bool missileIncoming = false;
        foreach (MissileController missile in MissileController.Active)
        {
            if (!missile || missile.Target != playerHealth) continue;
            Vector3 toPlayer = aircraft.position - missile.transform.position;
            if (toPlayer.sqrMagnitude <= 700 * 700 &&
                Vector3.Dot(missile.transform.forward, toPlayer.normalized) > .25f)
            {
                missileIncoming = true;
                break;
            }
        }
        SetLoop(warning, missileIncoming);
        SetLoop(lockTone, !missileIncoming && game.Player.missileSelected &&
            game.Player.Lock > 0 && !game.Player.Locked);
        bool missileReady = game.Player.CanFireMissile;
        if (missileReady && !previousMissileReady) Play2D("lock_complete");
        previousMissileReady = missileReady;
    }

    static void SetLoop(AudioSource source, bool shouldPlay)
    {
        if (!source || !source.clip) return;
        if (shouldPlay && !source.isPlaying) source.Play();
        else if (!shouldPlay && source.isPlaying) source.Stop();
    }

    void OnDestroy()
    {
        foreach (AudioClip clip in generatedCues.Values)
            if (clip) Destroy(clip);
    }
}
