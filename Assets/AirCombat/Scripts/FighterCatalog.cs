using System;
using System.Collections.Generic;
using UnityEngine;

// fighters.json 的資料格式，以及「沒有模型資源時」的戰機清單
public static class FighterCatalog
{
    public const string ResourcePath = "Fighters/Data/fighters";

    [Serializable]
    public sealed class Entry
    {
        public string id, name, faction, country, generation, role, gun, model;
        public int speed, agility, durability, radar, lockKm, lockTargets, payloadKg;
        public string[] missiles, maneuvers;
        public bool afterburner;
        public float[] nose, up;
    }

    [Serializable]
    public sealed class File { public Entry[] fighters; }

    // 依 JSON 順序回傳。已建立好的 FighterData 資產優先；其餘只帶資料、ModelPrefab 為空。
    public static FighterData[] Load(FighterData[] assets)
    {
        TextAsset json = Resources.Load<TextAsset>(ResourcePath);
        if (!json) return new FighterData[0];
        File file = JsonUtility.FromJson<File>(json.text);
        if (file == null || file.fighters == null) return new FighterData[0];

        var result = new List<FighterData>();
        for (int i = 0; i < file.fighters.Length; i++)
        {
            Entry e = file.fighters[i];
            FighterData data = Array.Find(assets, a => a.HasCatalogData && a.Id == e.id);
            if (!data) data = Create(e, i);
            result.Add(data);
        }
        return result.ToArray();
    }

    static FighterData Create(Entry e, int order)
    {
        FighterData d = ScriptableObject.CreateInstance<FighterData>();
        d.name = d.Id = e.id;
        d.DisplayName = e.name;
        d.PrefabPath = $"Assets/AirCombat/Resources/Fighters/Prefabs/{e.id}.prefab";
        d.Faction = e.faction;
        d.Country = e.country;
        d.Generation = e.generation;
        d.Role = e.role;
        d.Speed = e.speed;
        d.Agility = e.agility;
        d.Durability = e.durability;
        d.Radar = e.radar;
        d.LockDistanceKm = e.lockKm;
        d.LockTargets = e.lockTargets;
        d.Missiles = e.missiles;
        d.Maneuvers = e.maneuvers ?? new string[0];
        d.Afterburner = e.afterburner;
        d.GunName = e.gun;
        d.PayloadLimit = e.payloadKg;
        d.SortOrder = order;
        return d;
    }
}
