using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class LoadoutStore
{
    [Serializable]
    public sealed class Entry
    {
        public string fighterId, gun, missile, savedAt;
        public int missileCount;
    }

    [Serializable]
    sealed class SaveFile
    {
        public int version;
        public Entry[] loadouts;
    }

    static readonly Dictionary<string, Entry> ByFighter = new Dictionary<string, Entry>();
    static string SavePath => Path.Combine(Application.persistentDataPath, "loadouts.json");
    static bool loaded;

    public static void Load()
    {
        ByFighter.Clear();
        string text;
        if (File.Exists(SavePath))
        {
            text = File.ReadAllText(SavePath);
        }
        else
        {
            TextAsset defaults = Resources.Load<TextAsset>("Data/loadouts");
            if (!defaults)
            {
                Debug.LogError("Missing Resources/Data/loadouts.json.");
                loaded = false;
                return;
            }
            text = defaults.text;
            Write(text);
        }

        SaveFile file;
        try
        {
            file = JsonUtility.FromJson<SaveFile>(text);
        }
        catch (ArgumentException exception)
        {
            Debug.LogError("Could not parse saved loadouts: " + exception.Message);
            loaded = false;
            return;
        }

        if (file == null || file.loadouts == null)
        {
            Debug.LogError("Saved loadouts are missing the loadouts array.");
            loaded = false;
            return;
        }
        foreach (Entry entry in file.loadouts)
        {
            if (entry == null || string.IsNullOrEmpty(entry.fighterId))
            {
                Debug.LogError("Saved loadouts contain an entry without a fighter ID.");
                continue;
            }
            ByFighter[entry.fighterId] = entry;
        }
        loaded = true;
    }

    public static Entry Find(string fighterId)
    {
        Entry entry;
        return loaded && fighterId != null && ByFighter.TryGetValue(fighterId, out entry)
            ? entry
            : null;
    }

    public static void Save(string fighterId, int gunIndex, int missileIndex, int missileCount)
    {
        if (string.IsNullOrEmpty(fighterId) || !WeaponCatalog.IsLoaded) return;
        Entry entry = new Entry
        {
            fighterId = fighterId,
            gun = WeaponCatalog.GunId(gunIndex),
            missile = WeaponCatalog.MissileId(missileIndex),
            missileCount = missileCount,
            savedAt = DateTime.UtcNow.ToString("o")
        };
        ByFighter[fighterId] = entry;
        var file = new SaveFile
        {
            version = 1,
            loadouts = new List<Entry>(ByFighter.Values).ToArray()
        };
        Write(JsonUtility.ToJson(file, true));
        loaded = true;
    }

    static void Write(string text)
    {
        try
        {
            string directory = Path.GetDirectoryName(SavePath);
            if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(SavePath, text);
        }
        catch (IOException exception)
        {
            Debug.LogError("Could not write saved loadouts: " + exception.Message);
        }
        catch (UnauthorizedAccessException exception)
        {
            Debug.LogError("Could not write saved loadouts: " + exception.Message);
        }
    }
}
