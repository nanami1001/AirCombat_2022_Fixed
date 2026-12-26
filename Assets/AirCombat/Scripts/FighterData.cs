using UnityEngine;

[CreateAssetMenu(menuName = "空戰/戰鬥機資料", fileName = "FighterData")]
public sealed class FighterData : ScriptableObject
{
    public string Id;
    public string DisplayName;
    public GameObject ModelPrefab;
    public float MaxHP = 100;
    public float MaxSpeed = 160;
    public float RollSpeed = 120;
    public float PitchSpeed = 70;
    public float PayloadLimit = 1800;
    [Tooltip("Visual-only correction for models whose forward axis differs from +Z.")]
    public float ModelForwardYaw;
    [TextArea] public string Description;
    public int SortOrder;
}
