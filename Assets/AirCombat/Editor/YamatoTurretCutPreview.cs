using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class YamatoTurretCutPreview
{
    const string PrefabPath = "Assets/AirCombat/Resources/Fighters/Prefabs/YAMATO.prefab";
    const string ConfigPath = "Assets/AirCombat/Models/Fighters/OT/YAMATO/PackV2/yamato_config.json";
    static readonly string[] TurretNames = { "A", "B", "C_aft" };
    static readonly float[] TurretCenterZ = { 66f, 36f, -79f };
    static readonly Color[] TurretColors =
    {
        new Color(0.2f, 1f, 0.35f, 1f),
        new Color(1f, 0.72f, 0.15f, 1f),
        new Color(0.25f, 0.72f, 1f, 1f)
    };

    [Serializable]
    sealed class YamatoConfig
    {
        public Mounts mounts;
    }

    [Serializable]
    sealed class Mounts
    {
        public MainGunMuzzle[] main_gun_muzzles;
    }

    [Serializable]
    sealed class MainGunMuzzle
    {
        public string turret;
        public float[] pos;
    }

    static YamatoTurretCutPreview()
    {
        SceneView.duringSceneGui -= DrawCutPreview;
        SceneView.duringSceneGui += DrawCutPreview;
    }

    static void DrawCutPreview(SceneView sceneView)
    {
        GameObject root = null;
        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage && stage.assetPath == PrefabPath)
            root = stage.prefabContentsRoot;
        else if (Selection.activeGameObject)
            root = Selection.activeGameObject.GetComponentInParent<YamatoWeaponController>()?.gameObject;

        YamatoWeaponController yamato = root
            ? root.GetComponent<YamatoWeaponController>()
            : null;
        if (!yamato) return;

        TextAsset configAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(ConfigPath);
        if (!configAsset) return;
        YamatoConfig config = JsonUtility.FromJson<YamatoConfig>(configAsset.text);
        if (config == null || config.mounts == null || config.mounts.main_gun_muzzles == null)
            return;

        Matrix4x4 previousMatrix = Handles.matrix;
        Handles.matrix = yamato.transform.localToWorldMatrix;
        for (int turretIndex = 0; turretIndex < TurretNames.Length; turretIndex++)
            DrawTurretRange(config.mounts.main_gun_muzzles, turretIndex);
        Handles.matrix = previousMatrix;

        Handles.BeginGUI();
        GUI.Label(new Rect(12f, 12f, 520f, 24f),
            "Yamato turret cut preview only — no mesh or Prefab changes");
        Handles.EndGUI();
    }

    static void DrawTurretRange(MainGunMuzzle[] muzzles, int turretIndex)
    {
        float minZ = TurretCenterZ[turretIndex];
        float maxZ = TurretCenterZ[turretIndex];
        float averageY = 0f;
        int muzzleCount = 0;
        foreach (MainGunMuzzle muzzle in muzzles)
        {
            if (muzzle == null || muzzle.turret != TurretNames[turretIndex] ||
                muzzle.pos == null || muzzle.pos.Length < 3)
                continue;
            minZ = Mathf.Min(minZ, muzzle.pos[2]);
            maxZ = Mathf.Max(maxZ, muzzle.pos[2]);
            averageY += muzzle.pos[1];
            muzzleCount++;
        }
        if (muzzleCount == 0) return;

        averageY /= muzzleCount;
        float pivotY = averageY - 6f;
        float lowerZ = minZ - 8f;
        float upperZ = maxZ + 8f;
        Vector3 boxCenter = new Vector3(0f, (pivotY + averageY) * .5f,
            (lowerZ + upperZ) * .5f);
        Vector3 boxSize = new Vector3(24f, Mathf.Abs(averageY - pivotY) + 20f,
            upperZ - lowerZ);

        Handles.color = TurretColors[turretIndex];
        Handles.DrawWireCube(boxCenter, boxSize);
        Handles.SphereHandleCap(0, new Vector3(0f, pivotY, TurretCenterZ[turretIndex]),
            Quaternion.identity, 5f, EventType.Repaint);
        Handles.Label(new Vector3(0f, averageY + 8f, TurretCenterZ[turretIndex]),
            $"{TurretNames[turretIndex]} cut range");

        foreach (MainGunMuzzle muzzle in muzzles)
        {
            if (muzzle == null || muzzle.turret != TurretNames[turretIndex] ||
                muzzle.pos == null || muzzle.pos.Length < 3)
                continue;
            Vector3 position = new Vector3(muzzle.pos[0], muzzle.pos[1], muzzle.pos[2]);
            Handles.DrawLine(new Vector3(0f, pivotY, TurretCenterZ[turretIndex]), position);
            Handles.DotHandleCap(0, position, Quaternion.identity, 2f, EventType.Repaint);
        }
    }
}
