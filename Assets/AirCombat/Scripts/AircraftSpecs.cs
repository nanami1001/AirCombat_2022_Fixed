using UnityEngine;

// 依機型代號（FighterData.Id）查詢的設定
public static class AircraftSpecs
{
    public const float ModelSize = 10f;
    public const float YamatoModelSize = 333f;

    public static float ModelSizeFor(FighterData fighter) =>
        fighter && fighter.IsYamato ? YamatoModelSize : ModelSize;

    // 機頭方向到目標的最大夾角（半角）。遊戲平衡值，不是真實性能。
    public static float LockAngle(string id) => id switch
    {
        "F4_PhantomII" => 10f,
        "F14_Tomcat" => 16f,
        "F15_Eagle" => 17f,
        "F16_FightingFalcon" => 14f,
        "F22_Raptor" => 20f,
        "FA18" => 15f,
        "Su27_Flanker" => 14f,
        "Su30_FlankerC" => 16f,
        "SU33" => 14f,
        "Su35_FlankerE" => 18f,
        "Eurofighter_Typhoon" => 17f,
        _ => 15f
    };

    public static float LockAngle(FighterData fighter)
    {
        if (!fighter || !fighter.HasCatalogData) return LockAngle(fighter ? fighter.Id : null);
        return Mathf.Lerp(10f, 20f, (fighter.Agility + fighter.Radar) / 200f);
    }

    // 模型軸向修正：讓機頭朝 +Z、機背朝 +Y
    public static Quaternion ModelRotation(string id) => id switch
    {
        "F4_PhantomII" => Quaternion.Euler(0, 180, 0),
        "F14_Tomcat" => Quaternion.Euler(-90, 90, 0),
        "Su27_Flanker" => Quaternion.Euler(0, 90, 90),
        "F22_Raptor" => Quaternion.Euler(0, -90, 0),
        _ => Quaternion.Euler(0, 90, 0)
    };
}
