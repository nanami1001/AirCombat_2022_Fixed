using UnityEngine;

[CreateAssetMenu(menuName = "空戰/戰鬥機資料", fileName = "FighterData")]
public sealed class FighterData : ScriptableObject
{
    public string Id;
    public string DisplayName;
    public GameObject ModelPrefab;
    public string PrefabPath;
    public string Faction;
    public string Country;
    public string Generation;
    public string Role;
    public int Speed;
    public int Agility;
    public int Durability;
    public float MinSpeed = 50;
    public bool CanHover;
    public bool InvertCameraVertical;
    public bool IsYamato;
    public int Radar;
    public int LockDistanceKm;
    public int LockTargets;
    public string[] Missiles;
    public string[] Maneuvers = new string[0];
    public bool Afterburner;
    public string GunName;
    public Vector3 ModelForward = Vector3.forward;
    public Vector3 ModelUp = Vector3.up;
    public float MaxHP = 100;
    public float MaxSpeed = 160;
    public float RollSpeed = 120;
    public float PitchSpeed = 70;
    public float PayloadLimit = 1800;
    [Min(0)] public int CountermeasureCount = 4;
    [Tooltip("Visual-only correction for models whose forward axis differs from +Z.")]
    public float ModelForwardYaw;

    [Header("第一人稱駕駛艙 / HUD")]
    [Tooltip("駕駛艙錨點相對於 FighterRoot 的位置。優先使用場景中的 CockpitAnchor；沒有時由程式自動建立。")]
    public Vector3 CockpitLocalPosition = new Vector3(0f, 1.65f, 0.75f);
    [Tooltip("駕駛艙錨點相對於 FighterRoot 的旋轉。一般保持 0,0,0。")]
    public Vector3 CockpitLocalEuler = Vector3.zero;
    [Tooltip("第一人稱駕駛艙模型的區域位置微調。")]
    public Vector3 CockpitModelLocalPosition = Vector3.zero;
    [Tooltip("第一人稱駕駛艙模型的區域旋轉微調。")]
    public Vector3 CockpitModelLocalEuler = Vector3.zero;
    [Tooltip("第一人稱駕駛艙模型縮放。WaspInterdictor 預設約 0.1。")]
    [Min(0.001f)] public float CockpitModelScale = 0.1f;

    [TextArea] public string Description;
    public int SortOrder;

    public bool HasCatalogData => !string.IsNullOrEmpty(Faction);

    public Quaternion ModelCorrection => HasCatalogData
        ? Quaternion.Euler(0, ModelForwardYaw, 0) *
            Quaternion.Inverse(Quaternion.LookRotation(ModelForward, ModelUp))
        : AircraftSpecs.ModelRotation(Id);
}
