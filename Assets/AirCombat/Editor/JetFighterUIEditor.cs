using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

public static class JetFighterUIEditor
{
    const string NotoSansTcSourcePath = "Assets/JetFighterUI/Fonts/NotoSansTC.ttf";
    const string NotoSansTcOutputPath = "Assets/JetFighterUI/Resources/JetFighterUI/Fonts/NotoSansTC SDF Runtime.asset";
    const string SpriteRoot = "Assets/JetFighterUI/Resources/JetFighterUI";

    [InitializeOnLoadMethod]
    static void EnsureNotoSansTcFont()
    {
        EditorApplication.delayCall += () =>
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            if (!File.Exists(Path.Combine(projectRoot, NotoSansTcOutputPath)))
                CreateNotoSansTcFont();
        };
        EditorApplication.delayCall += EnsureUiSpritesImported;
    }

    static void EnsureUiSpritesImported()
    {
        if (!AssetDatabase.IsValidFolder(SpriteRoot)) return;
        string[] slicedNames =
        {
            "dropdown_bg", "input_field", "focus_outline", "panel_vs_blue",
            "panel_vs_red", "scrollbar_track", "scrollbar_handle"
        };
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SpriteRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var texture = AssetImporter.GetAtPath(path) as TextureImporter;
            if (texture == null) continue;
            string name = Path.GetFileNameWithoutExtension(path);
            Vector4 border = ArrayContains(slicedNames, name)
                ? Vector4.one * (name.StartsWith("scrollbar") ? 10 : 24)
                : Vector4.zero;
            if (texture.textureType != TextureImporterType.Sprite ||
                texture.spriteImportMode != SpriteImportMode.Single ||
                !texture.alphaIsTransparency || texture.mipmapEnabled || texture.spriteBorder != border)
            {
                ImportAssets();
                return;
            }
        }
    }

    [MenuItem("Tools/JetFighter UI/匯入素材設定")]
    public static void ImportAssets()
    {
        if (!AssetDatabase.IsValidFolder(SpriteRoot))
        {
            Debug.LogError("找不到 JetFighterUI 資源資料夾：" + SpriteRoot);
            return;
        }

        string[] slicedNames =
        {
            "dropdown_bg", "input_field", "focus_outline", "panel_vs_blue",
            "panel_vs_red", "scrollbar_track", "scrollbar_handle"
        };
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SpriteRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var texture = AssetImporter.GetAtPath(path) as TextureImporter;
            if (texture == null)
            {
                Debug.LogError("無法設定 UI 素材匯入器：" + path);
                continue;
            }
            bool changed = texture.textureType != TextureImporterType.Sprite ||
                texture.spriteImportMode != SpriteImportMode.Single ||
                texture.spritePixelsPerUnit != 100 || !texture.alphaIsTransparency ||
                texture.mipmapEnabled;
            string name = Path.GetFileNameWithoutExtension(path);
            Vector4 border = System.Array.IndexOf(slicedNames, name) >= 0
                ? Vector4.one * (name.StartsWith("scrollbar") ? 10 : 24)
                : Vector4.zero;
            changed |= texture.spriteBorder != border;
            if (!changed) continue;
            texture.textureType = TextureImporterType.Sprite;
            texture.spriteImportMode = SpriteImportMode.Single;
            texture.spritePixelsPerUnit = 100;
            texture.alphaIsTransparency = true;
            texture.mipmapEnabled = false;
            texture.spriteBorder = border;
            texture.SaveAndReimport();
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("JetFighterUI 圖片已設為 Sprite，九宮格素材已設定切片邊界。");
    }

    static bool ArrayContains(string[] values, string value) =>
        System.Array.IndexOf(values, value) >= 0;

    [MenuItem("Tools/JetFighter UI/建立 Noto Sans TC TMP 字型")]
    public static void CreateNotoSansTcFont()
    {
        var sourceFont = AssetDatabase.LoadAssetAtPath<Font>(NotoSansTcSourcePath);
        if (sourceFont == null)
        {
            Debug.LogError("找不到 Assets/JetFighterUI/Fonts/NotoSansTC.ttf");
            return;
        }

        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        if (File.Exists(Path.Combine(projectRoot, NotoSansTcOutputPath)))
        {
            Debug.Log("字型資產已存在，未覆寫：" + NotoSansTcOutputPath);
            return;
        }

        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(sourceFont, 90, 9,
            UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024,
            AtlasPopulationMode.Dynamic);
        if (fontAsset == null || fontAsset.material == null ||
            fontAsset.atlasTextures == null || fontAsset.atlasTextures.Length == 0 ||
            fontAsset.atlasTextures[0] == null)
        {
            Debug.LogError("無法建立完整的 Noto Sans TC TMP 字型資產。");
            return;
        }

        fontAsset.name = "NotoSansTC SDF";
        Directory.CreateDirectory("Assets/JetFighterUI/Resources/JetFighterUI/Fonts");
        AssetDatabase.CreateAsset(fontAsset, NotoSansTcOutputPath);
        foreach (var atlasTexture in fontAsset.atlasTextures)
        {
            if (atlasTexture != null)
                AssetDatabase.AddObjectToAsset(atlasTexture, fontAsset);
        }
        AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("已建立 Noto Sans TC TMP 字型：" + NotoSansTcOutputPath);
    }

}
