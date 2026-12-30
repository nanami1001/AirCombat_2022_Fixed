using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class F2MaterialSetup
{
    const string FighterFolder = "Assets/AirCombat/Models/Fighters/OT/F2";
    const string TextureFolder = FighterFolder + "/textures";
    const string MaterialFolder = FighterFolder + "/Materials";
    const string MetallicGlossPath = TextureFolder + "/F-2_MetallicGloss.png";

    public static void Apply(GameObject model)
    {
        Texture2D color = LoadTexture("F-2_Color.png");
        Texture2D normal = LoadTexture("F-2_Normal.png");
        Texture2D metallic = LoadTexture("F-2_Metallic.png");
        Texture2D roughness = LoadTexture("F-2_Roughness.png");
        Texture2D metallicGloss = BuildMetallicGloss(metallic, roughness);
        Shader standard = Shader.Find("Standard");
        if (!standard) throw new InvalidOperationException("Unity Standard shader is unavailable for the F-2.");

        Directory.CreateDirectory(FullPath(MaterialFolder));
        Material airframe = LoadOrCreateMaterial(MaterialFolder + "/F2_Airframe.mat", standard);
        airframe.shader = standard;
        airframe.color = Color.white;
        airframe.SetTexture("_MainTex", color);
        airframe.SetTexture("_BumpMap", normal);
        airframe.SetTexture("_MetallicGlossMap", metallicGloss);
        airframe.SetFloat("_Metallic", 1f);
        airframe.SetFloat("_Glossiness", 1f);
        airframe.EnableKeyword("_NORMALMAP");
        airframe.EnableKeyword("_METALLICGLOSSMAP");
        EditorUtility.SetDirty(airframe);

        Material glass = LoadOrCreateMaterial(MaterialFolder + "/F2_Glass.mat", standard);
        glass.shader = standard;
        SetTransparent(glass);

        bool assignedAirframe = false;
        bool assignedGlass = false;
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] sourceMaterials = renderer.sharedMaterials;
            for (int i = 0; i < sourceMaterials.Length; i++)
            {
                string sourceName = sourceMaterials[i] ? sourceMaterials[i].name : string.Empty;
                if (sourceName.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (sourceMaterials[i])
                    {
                        Color glassColor = sourceMaterials[i].color;
                        glass.color = new Color(glassColor.r, glassColor.g, glassColor.b, .25f);
                        if (sourceMaterials[i].HasProperty("_Glossiness"))
                            glass.SetFloat("_Glossiness", sourceMaterials[i].GetFloat("_Glossiness"));
                    }
                    sourceMaterials[i] = glass;
                    assignedGlass = true;
                }
                else if (sourceName.IndexOf("hud", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }
                else
                {
                    sourceMaterials[i] = airframe;
                    assignedAirframe = true;
                }
            }
            renderer.sharedMaterials = sourceMaterials;
        }

        if (!assignedAirframe || !assignedGlass)
            throw new InvalidOperationException("The F-2 FBX must contain both airframe and Glass material slots.");

        EditorUtility.SetDirty(glass);
        AssetDatabase.SaveAssets();
    }

    static Texture2D LoadTexture(string name)
    {
        string path = TextureFolder + "/" + name;
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (!texture) throw new FileNotFoundException("F-2 material texture is missing or not imported.", path);
        return texture;
    }

    static Texture2D BuildMetallicGloss(Texture2D metallic, Texture2D roughness)
    {
        string outputPath = FullPath(MetallicGlossPath);
        string metallicPath = FullPath(TextureFolder + "/F-2_Metallic.png");
        string roughnessPath = FullPath(TextureFolder + "/F-2_Roughness.png");
        DateTime newestSource = new DateTime(Math.Max(
            File.GetLastWriteTimeUtc(metallicPath).Ticks,
            File.GetLastWriteTimeUtc(roughnessPath).Ticks), DateTimeKind.Utc);

        bool needsBuild = !File.Exists(outputPath) ||
            File.GetLastWriteTimeUtc(outputPath) < newestSource ||
            !AssetDatabase.LoadAssetAtPath<Texture2D>(MetallicGlossPath);
        if (needsBuild)
        {
            if (!metallic.isReadable || !roughness.isReadable)
                throw new InvalidOperationException("F-2 metallic and roughness textures must be readable to build the Standard shader map.");
            if (metallic.width != roughness.width || metallic.height != roughness.height)
                throw new InvalidOperationException("F-2 metallic and roughness texture dimensions do not match.");

            Color32[] metalPixels = metallic.GetPixels32();
            Color32[] roughPixels = roughness.GetPixels32();
            for (int i = 0; i < metalPixels.Length; i++)
                metalPixels[i] = new Color32(metalPixels[i].r, 0, 0, (byte)(255 - roughPixels[i].r));

            Texture2D packed = new Texture2D(metallic.width, metallic.height, TextureFormat.RGBA32, false, true);
            packed.SetPixels32(metalPixels);
            packed.Apply(false, false);
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            File.WriteAllBytes(outputPath, packed.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(packed);

            AssetDatabase.ImportAsset(MetallicGlossPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(MetallicGlossPath) as TextureImporter;
            if (importer && importer.sRGBTexture)
            {
                importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
        }

        Texture2D result = AssetDatabase.LoadAssetAtPath<Texture2D>(MetallicGlossPath);
        if (!result) throw new InvalidOperationException("Could not import the generated F-2 metallic/smoothness map.");
        return result;
    }

    static Material LoadOrCreateMaterial(string path, Shader shader)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;

        material = new Material(shader);
        material.name = Path.GetFileNameWithoutExtension(path);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static void SetTransparent(Material material)
    {
        Color color = material.color;
        color.a = .25f;
        material.color = color;
        material.SetFloat("_Mode", 3f);
        material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.SetOverrideTag("RenderType", "Transparent");
        material.DisableKeyword("_ALPHATEST_ON");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
    }

    static string FullPath(string assetPath) =>
        Path.Combine(Directory.GetParent(Application.dataPath).FullName,
            assetPath.Replace('/', Path.DirectorySeparatorChar));
}
