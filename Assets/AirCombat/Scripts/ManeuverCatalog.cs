using System;
using System.Collections.Generic;

public static class ManeuverCatalog
{
    public sealed class ManeuverInfo
    {
        public readonly string Id;
        public readonly string Name;
        public readonly int Key;
        public readonly float Cooldown;
        public readonly bool HasTuning;
        public readonly string Description;

        public ManeuverInfo(string id, string name, int key, string description)
        {
            Id = id;
            Name = name;
            Key = key;
            ManeuverTuning tuning = ManeuverTuning.Current;
            ManeuverProfile profile = tuning != null ? tuning.Find(id) : null;
            HasTuning = profile != null && profile.IsValid;
            Cooldown = HasTuning ? profile.cooldown : 0f;
            Description = description;
        }
    }

    static readonly ManeuverInfo[] maneuvers =
    {
        new ManeuverInfo("cobra", "眼鏡蛇", 1, "急減速誘使追擊者超前，再俯衝改出。"),
        new ManeuverInfo("pendulum", "鐘擺", 2, "垂直掉頭，快速反轉追擊方向。"),
        new ManeuverInfo("jturn", "J 型急轉", 3, "保留高度完成 180° 快速掉頭。"),
        new ManeuverInfo("kulbit", "庫爾比特", 4, "原地俯仰翻轉 360°，急減速迫使追擊者超前。"),
        new ManeuverInfo("highg_roll", "高 G 桶滾", 5, "沿原航向滾轉並小幅側移，打亂瞄準。")
    };

    static readonly Dictionary<string, ManeuverInfo> byId = CreateLookup();

    public static IReadOnlyList<ManeuverInfo> All => maneuvers;

    public static ManeuverInfo Find(string id)
    {
        ManeuverInfo result;
        return id != null && byId.TryGetValue(id, out result) ? result : null;
    }

    public static string DisplayText(FighterData fighter)
    {
        if (!fighter) return "—";
        return DisplayText(fighter.Maneuvers, fighter.Afterburner);
    }

    public static string DisplayText(string[] supportedManeuvers, bool afterburner)
    {
        if (afterburner) return "加力燃燒室（1～5 鍵）";

        var supported = new List<string>();
        if (supportedManeuvers != null)
        {
            foreach (string id in supportedManeuvers)
            {
                ManeuverInfo info = Find(id);
                if (info != null) supported.Add(info.Name + "[" + info.Key + "]");
            }
        }
        return supported.Count == 0 ? "—" : string.Join("、", supported);
    }

    public static string TooltipText(FighterData fighter)
    {
        if (!fighter) return "";
        return TooltipText(fighter.Maneuvers, fighter.Afterburner);
    }

    public static string TooltipText(string[] supportedManeuvers, bool afterburner)
    {
        if (afterburner)
        {
            ManeuverTuning tuning = ManeuverTuning.Current;
            if (tuning == null || tuning.afterburner == null) return "加力燃燒室：調校資料缺失。";
            return "加力燃燒室：持續 " + tuning.afterburner.duration.ToString("0.#") +
                " 秒，冷卻 " + tuning.afterburner.cooldown.ToString("0.#") +
                " 秒；按 1～5 任一鍵啟動。";
        }

        var lines = new List<string>();
        if (supportedManeuvers != null)
        {
            foreach (string id in supportedManeuvers)
            {
                ManeuverInfo info = Find(id);
                if (info != null)
                    lines.Add(info.HasTuning
                        ? info.Name + "：" + info.Description + " 冷卻 " +
                            info.Cooldown.ToString("0.#") + " 秒。"
                        : info.Name + "：調校資料缺失。");
            }
        }
        return string.Join("\n", lines);
    }

    static Dictionary<string, ManeuverInfo> CreateLookup()
    {
        var result = new Dictionary<string, ManeuverInfo>(StringComparer.Ordinal);
        foreach (ManeuverInfo info in maneuvers) result.Add(info.Id, info);
        return result;
    }
}
