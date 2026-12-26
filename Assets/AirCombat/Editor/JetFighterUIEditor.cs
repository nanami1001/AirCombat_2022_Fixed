using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

public static class JetFighterUIEditor
{
    const string NotoSansTcSourcePath = "Assets/JetFighterUI/Fonts/NotoSansTC.ttf";
    const string NotoSansTcOutputPath = "Assets/JetFighterUI/Resources/JetFighterUI/Fonts/NotoSansTC SDF Runtime.asset";

    [InitializeOnLoadMethod]
    static void EnsureNotoSansTcFont()
    {
        EditorApplication.delayCall += () =>
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            if (!File.Exists(Path.Combine(projectRoot, NotoSansTcOutputPath)))
                CreateNotoSansTcFont();
        };
    }

    [MenuItem("Tools/JetFighter UI/匯入素材設定")]
    public static void ImportAssets()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string csvPath = Path.Combine(projectRoot, "..", "JetFighter_UI_Kit", "asset_list.csv");

        if (File.Exists(csvPath))
        {
            var borders = ReadBorders(csvPath);
            foreach (var entry in borders)
            {
                string[] folders = { "ui", "status", "icons", "decor", "fx", "backgrounds" };
                foreach (string folder in folders)
                {
                    string assetPath = $"Assets/JetFighterUI/{folder}/png/{entry.Key}.png";
                    var texture = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (texture == null) continue;

                    texture.textureType = TextureImporterType.Sprite;
                    texture.spriteImportMode = SpriteImportMode.Single;
                    texture.spritePixelsPerUnit = 100;
                    texture.alphaIsTransparency = true;
                    texture.SaveAndReimport();

                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                    if (sprite != null)
                    {
                        SerializedObject serialized = new SerializedObject(sprite);
                        SerializedProperty border = serialized.FindProperty("m_RD.m_Border");
                        if (border != null)
                        {
                            border.vector4Value = entry.Value;
                            serialized.ApplyModifiedPropertiesWithoutUndo();
                            EditorUtility.SetDirty(sprite);
                        }
                    }
                }
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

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

    static Dictionary<string, Vector4> ReadBorders(string csvPath)
    {
        var result = new Dictionary<string, Vector4>();
        foreach (string line in File.ReadAllLines(csvPath))
        {
            if (line.StartsWith("\"ui\"") || line.StartsWith("\"status\"") ||
                line.StartsWith("\"icons\"") || line.StartsWith("\"decor\"") ||
                line.StartsWith("\"fx\"") || line.StartsWith("\"backgrounds\""))
            {
                var fields = SplitCsvLine(line);
                if (fields.Count < 6) continue;
                string borderText = fields[5].Trim().Trim('"');
                if (borderText.Length == 0) continue;

                Vector4 border = Vector4.zero;
                if (borderText.StartsWith("left"))
                {
                    border.x = ParseCsvNumber(borderText.Substring(4, borderText.IndexOf(',', 4) - 4));
                    border.z = ParseCsvNumber(borderText.Substring(borderText.LastIndexOf(',') + 1).Replace("right", ""));
                }
                else if (borderText.Contains(","))
                {
                    string[] parts = borderText.Split(',');
                    border = new Vector4(
                        float.Parse(parts[0].Trim(), CultureInfo.InvariantCulture),
                        float.Parse(parts[0].Trim(), CultureInfo.InvariantCulture),
                        float.Parse(parts[0].Trim(), CultureInfo.InvariantCulture),
                        float.Parse(parts[0].Trim(), CultureInfo.InvariantCulture));
                }
                else
                {
                    float value = ParseCsvNumber(borderText);
                    border = new Vector4(value, value, value, value);
                }
                result[fields[1].Trim().Trim('"')] = border;
            }
        }
        return result;
    }

    static float ParseCsvNumber(string value)
    {
        value = value.Trim().Trim('"').TrimStart('l', 'r', 'i', 'g', 'h', 't');
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed);
        return parsed;
    }

    static List<string> SplitCsvLine(string line)
    {
        var fields = new List<string>();
        bool quoted = false;
        var current = new System.Text.StringBuilder();
        foreach (char c in line)
        {
            if (c == '"' && (current.Length == 0 || current[current.Length - 1] != '\\'))
                quoted = !quoted;
            else if (c == ',' && !quoted)
            {
                fields.Add(current.ToString());
                current.Length = 0;
            }
            else current.Append(c);
        }
        fields.Add(current.ToString());
        return fields;
    }
}
