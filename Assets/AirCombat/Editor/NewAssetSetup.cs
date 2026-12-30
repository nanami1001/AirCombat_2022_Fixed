using System.IO;
using UnityEditor;
using UnityEngine;

// 匯入新素材時自動設定類型；另提供建立特效材質的選單（Built-in 渲染管線）
public sealed class NewAssetSetup : AssetPostprocessor
{
    const string VfxDir = "Assets/AirCombat/Resources/VFX";
    static readonly string[] Sliced = { "dropdown_bg", "input_field", "focus_outline", "panel_vs_blue", "panel_vs_red", "scrollbar_track", "scrollbar_handle" };
    static readonly string[] NewSprites = { "toggle_", "checkbox_", "vs_emblem", "ic_search", "ic_star", "ic_recent", "ic_compare",
        "ic_sort", "ic_loadout", "ic_reset", "ic_apply", "ic_fullscreen", "ic_keyboard" };

    [InitializeOnLoadMethod]
    static void EnsureExistingVfxTexturesImported()
    {
        EditorApplication.delayCall += () =>
        {
            if (!AssetDatabase.IsValidFolder(VfxDir)) return;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { VfxDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                TextureImporterType type = name == "heat_distortion_normal"
                    ? TextureImporterType.NormalMap
                    : TextureImporterType.Default;
                TextureWrapMode wrap = name == "contrail_tile"
                    ? TextureWrapMode.Repeat
                    : TextureWrapMode.Clamp;
                if (importer.textureType == type && importer.alphaIsTransparency &&
                    importer.maxTextureSize == 2048 && importer.wrapMode == wrap)
                    continue;
                importer.textureType = type;
                importer.alphaIsTransparency = true;
                importer.maxTextureSize = 2048;
                importer.wrapMode = wrap;
                importer.SaveAndReimport();
            }
        };
    }

    void OnPreprocessTexture()
    {
        var importer = (TextureImporter)assetImporter;
        string name = Path.GetFileNameWithoutExtension(assetPath);

        if (assetPath.StartsWith(VfxDir))
        {
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;
            importer.wrapMode = name == "contrail_tile" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (name == "heat_distortion_normal") importer.textureType = TextureImporterType.NormalMap;
            return;
        }

        if (!assetPath.StartsWith("Assets/JetFighterUI/Resources/JetFighterUI/")) return;
        bool sliced = System.Array.IndexOf(Sliced, name) >= 0;
        if (!sliced && !System.Array.Exists(NewSprites, prefix => name.StartsWith(prefix))) return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        if (sliced)
        {
            float b = name.StartsWith("scrollbar") ? 10 : 24;
            importer.spriteBorder = new Vector4(b, b, b, b);
        }
    }

    [MenuItem("空戰/建立特效材質")]
    public static void CreateMaterials()
    {
        Shader blend = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        Shader add = Shader.Find("Legacy Shaders/Particles/Additive");
        if (!blend || !add) { Debug.LogError("找不到粒子 Shader，請確認渲染管線是否為 Built-in。"); return; }

        if (!AssetDatabase.IsValidFolder(VfxDir + "/Materials")) AssetDatabase.CreateFolder(VfxDir, "Materials");
        string[] names = { "smoke_puff_4x4", "fire_loop_4x4", "explosion_4x4", "flash", "afterburner_flame",
            "contrail_tile", "wingtip_vortex", "vapor_cloud", "debris_2x2" };
        foreach (string name in names)
        {
            string path = VfxDir + "/Materials/" + name + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path)) continue;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(VfxDir + "/" + name + ".png");
            if (!texture)
            {
                Debug.LogError("Cannot create VFX material: texture is missing at " +
                    VfxDir + "/" + name + ".png");
                continue;
            }
            bool glow = name == "fire_loop_4x4" || name == "flash" || name == "afterburner_flame";
            var material = new Material(glow ? add : blend) { mainTexture = texture };
            AssetDatabase.CreateAsset(material, path);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("特效材質已建立：" + VfxDir + "/Materials");
    }
}
