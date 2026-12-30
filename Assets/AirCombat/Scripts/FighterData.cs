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
    [Tooltip("Visual-only correction for models whose forward axis differs from +Z.")]
    public float ModelForwardYaw;
    [TextArea] public string Description;
    public int SortOrder;

    public bool HasCatalogData => !string.IsNullOrEmpty(Faction);

    public Quaternion ModelCorrection => HasCatalogData
        ? Quaternion.Euler(0, ModelForwardYaw, 0) *
            Quaternion.Inverse(Quaternion.LookRotation(ModelForward, ModelUp))
        : AircraftSpecs.ModelRotation(Id);
}
