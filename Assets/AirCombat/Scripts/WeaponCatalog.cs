using System;
using System.Collections.Generic;
using UnityEngine;

public static class WeaponCatalog
{
    [Serializable]
    sealed class CatalogFile
    {
        public GunEntry[] guns;
        public MissileEntry[] missiles;
        public CompatibilityEntry[] compatibility;
    }

    [Serializable]
    sealed class GunEntry
    {
        public string id, name;
        public float projectileSpeed, fireRate, damage, range, lockTime, lockAngle, overheatSeconds, weightKg;
        public int ammo;
    }

    [Serializable]
    sealed class MissileEntry
    {
        public string id, name;
        public float hitChance, damage, speed, turnRate, lockTime, weightKg;
        public int maxCount;
    }

    [Serializable]
    sealed class CompatibilityEntry
    {
        public string fighterId, gun;
        public string[] alternateGuns;
        public string[] missiles;
    }

    static readonly Dictionary<string, CompatibilityEntry> ByFighter =
        new Dictionary<string, CompatibilityEntry>();
    static string[] gunIds = Array.Empty<string>();
    static string[] missileIds = Array.Empty<string>();
    static bool loaded;

    public static bool Load()
    {
        TextAsset json = Resources.Load<TextAsset>("Data/weapons");
        if (!json)
        {
            Debug.LogError("Missing Resources/Data/weapons.json; weapon compatibility cannot be loaded.");
            return false;
        }

        CatalogFile file;
        try
        {
            file = JsonUtility.FromJson<CatalogFile>(json.text);
        }
        catch (ArgumentException exception)
        {
            Debug.LogError("Invalid Resources/Data/weapons.json: " + exception.Message);
            return false;
        }

        if (file == null || file.guns == null || file.missiles == null || file.compatibility == null ||
            file.guns.Length != GameRules.Guns.Length || file.missiles.Length != GameRules.Missiles.Length)
        {
            Debug.LogError("Resources/Data/weapons.json has an invalid or incomplete weapon catalog.");
            return false;
        }

        var newGunIds = new string[file.guns.Length];
        for (int i = 0; i < file.guns.Length; i++)
        {
            GunEntry gun = file.guns[i];
            if (gun == null || string.IsNullOrEmpty(gun.id) || gun.fireRate <= 0 ||
                gun.overheatSeconds <= 0 || gun.ammo < 0)
            {
                Debug.LogError("Resources/Data/weapons.json contains an invalid gun entry.");
                return false;
            }
            newGunIds[i] = gun.id;
            GameRules.Guns[i] = new GameRules.GunSpec(gun.name, gun.projectileSpeed, gun.fireRate,
                gun.damage, gun.range, gun.lockTime, gun.lockAngle, gun.overheatSeconds,
                gun.weightKg, gun.ammo);
        }

        var newMissileIds = new string[file.missiles.Length];
        for (int i = 0; i < file.missiles.Length; i++)
        {
            MissileEntry missile = file.missiles[i];
            if (missile == null || string.IsNullOrEmpty(missile.id) || missile.maxCount < 0)
            {
                Debug.LogError("Resources/Data/weapons.json contains an invalid missile entry.");
                return false;
            }
            newMissileIds[i] = missile.id;
            GameRules.Missiles[i] = new GameRules.MissileSpec(missile.name, missile.hitChance,
                missile.damage, missile.speed, missile.turnRate, missile.lockTime, missile.maxCount,
                missile.weightKg);
        }

        ByFighter.Clear();
        foreach (CompatibilityEntry entry in file.compatibility)
        {
            if (entry == null || string.IsNullOrEmpty(entry.fighterId) ||
                ByFighter.ContainsKey(entry.fighterId))
            {
                Debug.LogError("Resources/Data/weapons.json contains an invalid or duplicate compatibility entry.");
                ByFighter.Clear();
                return false;
            }
            if (!string.IsNullOrEmpty(entry.gun) && FindId(newGunIds, entry.gun) < 0)
            {
                Debug.LogError("Resources/Data/weapons.json references an unknown gun for " +
                    entry.fighterId + ".");
                ByFighter.Clear();
                return false;
            }
            if (entry.alternateGuns != null)
            {
                for (int i = 0; i < entry.alternateGuns.Length; i++)
                {
                    if (FindId(newGunIds, entry.alternateGuns[i]) >= 0 &&
                        !string.Equals(entry.gun, entry.alternateGuns[i], StringComparison.Ordinal))
                        continue;
                    Debug.LogError("Resources/Data/weapons.json contains an invalid alternate gun for " +
                        entry.fighterId + ".");
                    ByFighter.Clear();
                    return false;
                }
            }
            ByFighter.Add(entry.fighterId, entry);
        }
        gunIds = newGunIds;
        missileIds = newMissileIds;
        loaded = true;
        return true;
    }

    public static bool IsLoaded => loaded;

    public static int DefaultGun(string fighterId)
    {
        CompatibilityEntry entry = Find(fighterId);
        return entry == null ? -1 : FindId(gunIds, entry.gun);
    }

    public static int DefaultMissile(string fighterId)
    {
        CompatibilityEntry entry = Find(fighterId);
        if (entry == null || entry.missiles == null) return -1;
        for (int i = 0; i < entry.missiles.Length; i++)
        {
            int index = FindId(missileIds, entry.missiles[i]);
            if (index >= 0) return index;
        }
        return -1;
    }

    public static bool IsGunCompatible(string fighterId, int index)
    {
        CompatibilityEntry entry = Find(fighterId);
        if (entry == null || index < 0 || index >= gunIds.Length) return false;
        string id = gunIds[index];
        if (string.Equals(entry.gun, id, StringComparison.Ordinal)) return true;
        if (entry.alternateGuns == null) return false;
        for (int i = 0; i < entry.alternateGuns.Length; i++)
            if (string.Equals(entry.alternateGuns[i], id, StringComparison.Ordinal)) return true;
        return false;
    }

    public static bool CanChangeGun(string fighterId)
    {
        CompatibilityEntry entry = Find(fighterId);
        return entry != null && !string.IsNullOrEmpty(entry.gun) &&
            entry.alternateGuns != null && entry.alternateGuns.Length > 0;
    }

    public static bool IsMissileCompatible(string fighterId, int index)
    {
        CompatibilityEntry entry = Find(fighterId);
        if (entry == null || entry.missiles == null || index < 0 || index >= missileIds.Length)
            return false;
        for (int i = 0; i < entry.missiles.Length; i++)
            if (string.Equals(entry.missiles[i], missileIds[index], StringComparison.Ordinal))
                return true;
        return false;
    }

    public static int NextGun(string fighterId, int current, int direction)
    {
        for (int step = 1; step <= GameRules.Guns.Length; step++)
        {
            int candidate = (current + direction * step + GameRules.Guns.Length * 2) %
                GameRules.Guns.Length;
            if (IsGunCompatible(fighterId, candidate)) return candidate;
        }
        return -1;
    }

    public static int NextMissile(string fighterId, int current, int direction)
    {
        int length = GameRules.Missiles.Length;
        for (int step = 1; step <= length; step++)
        {
            int candidate = (current + direction * step + length * 2) % length;
            if (IsMissileCompatible(fighterId, candidate)) return candidate;
        }
        return -1;
    }

    public static string GunId(int index) =>
        index >= 0 && index < gunIds.Length ? gunIds[index] : null;

    public static string MissileId(int index) =>
        index >= 0 && index < missileIds.Length ? missileIds[index] : null;

    public static int GunIndex(string id) => FindId(gunIds, id);

    public static int MissileIndex(string id) => FindId(missileIds, id);

    static CompatibilityEntry Find(string fighterId)
    {
        CompatibilityEntry entry;
        return loaded && fighterId != null && ByFighter.TryGetValue(fighterId, out entry)
            ? entry
            : null;
    }

    static int FindId(string[] ids, string id)
    {
        if (string.IsNullOrEmpty(id)) return -1;
        for (int i = 0; i < ids.Length; i++)
            if (string.Equals(ids[i], id, StringComparison.Ordinal)) return i;
        return -1;
    }
}
