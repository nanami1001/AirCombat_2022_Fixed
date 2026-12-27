using UnityEditor;
using UnityEngine;
using System;
using System.IO;
using System.Linq;

public static class AircraftMaterialTools
{
    [Serializable] public class Entry
    {
        public string name;
        public string @base;
        public string normal;
        public float metal;
        public float rough;
    }
    [Serializable] public class Entries { public Entry[] items; }
    public static Entry[] Read(string path)
    {
        string json = File.ReadAllText(path);
        return JsonUtility.FromJson<Entries>("{\"items\":" + json + "}").items;
    }
    [MenuItem("Tools/Aircraft/Build and Remap Materials")]
    public static void BuildAll()
    {
        var maps = AssetDatabase.FindAssets("materials t:TextAsset")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith("/materials.json") && File.Exists(p)).ToArray();
        foreach (string map in maps)
        {
            string dir = Path.GetDirectoryName(map).Replace('\\','/');
            string materialDir = dir + "/Materials";
            if (!AssetDatabase.IsValidFolder(materialDir)) AssetDatabase.CreateFolder(dir, "Materials");
            Entry[] entries = Read(map);
            foreach (Entry e in entries)
            {
                string basePath = dir + "/Textures/" + e.@base;
                string normalPath = dir + "/Textures/" + e.normal;
                if (!string.IsNullOrEmpty(e.normal))
                {
                    var ni = AssetImporter.GetAtPath(normalPath) as TextureImporter;
                    if (ni != null && ni.textureType != TextureImporterType.NormalMap)
                    {
                        ni.textureType = TextureImporterType.NormalMap;
                        ni.SaveAndReimport();
                    }
                }
                string matPath = materialDir + "/" + e.name + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(Shader.Find("Standard"));
                    mat.name = e.name;
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
                mat.SetFloat("_Metallic", Mathf.Clamp01(e.metal));
                mat.SetFloat("_Glossiness", 1f - Mathf.Clamp01(e.rough));
                if (!string.IsNullOrEmpty(e.normal))
                {
                    mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
                    mat.EnableKeyword("_NORMALMAP");
                }
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
            string modelPath = dir + "/" + Path.GetFileName(dir) + ".fbx";
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null) continue;
            importer.importAnimation = false;
            foreach (Entry e in entries)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(materialDir + "/" + e.name + ".mat");
                if (mat != null)
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), e.name), mat);
            }
            importer.SaveAndReimport();
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Aircraft materials built and remapped: " + maps.Length);
    }
}

public class AircraftImportDefaults : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        string dir = Path.GetDirectoryName(assetPath).Replace('\\','/');
        string map = dir + "/materials.json";
        if (!File.Exists(map) || !assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) return;
        var importer = (ModelImporter)assetImporter;
        importer.importAnimation = false;
        foreach (var e in AircraftMaterialTools.Read(map))
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(dir + "/Materials/" + e.name + ".mat");
            if (mat != null)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), e.name), mat);
        }
    }
}
