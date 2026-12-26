using UnityEngine;

public static class Sfx
{
    static float nextGunHit;

    public static void GunHit(Vector3 position)
    {
        if (Time.unscaledTime < nextGunHit) return;
        nextGunHit = Time.unscaledTime + .12f;
        PlayAt("bullet_hit", position);
    }

    public static void PlayAt(string name, Vector3 position)
    {
        if (AudioManager.I) AudioManager.I.PlayAt(name, position);
    }

    public static void Play2D(string name)
    {
        if (AudioManager.I) AudioManager.I.Play2D(name);
    }
}
