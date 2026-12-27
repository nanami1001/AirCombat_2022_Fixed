using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FighterSelect
{
    /// <summary>依 fighters.json 產生遊戲用 Prefab：機頭朝 +Z、上方 +Y、實際機長（公尺）、置中並附 BoxCollider。</summary>
    public static class FighterPrefabBuilder
    {
        const string ModelRoot = "Assets/AirCombat/Models/Fighters";
        const string JsonPath = "Assets/AirCombat/Resources/Fighters/Data/fighters.json";
        const string OutDir = "Assets/AirCombat/Prefabs/Fighters";

        // 約略機長（公尺）
        static readonly Dictionary<string, float> Length = new Dictionary<string, float>
        {
            {"F4",19.2f},{"F14",19.1f},{"F15",19.4f},{"F16",15.0f},{"FA18E",18.3f},{"F22",18.9f},{"F35",15.7f},
            {"J10",16.9f},{"J20",20.4f},{"J11",21.9f},{"J16",21.9f},{"J35",17.3f},
            {"SU27",21.9f},{"MIG29",17.3f},{"MIG31",22.7f},{"SU57",20.1f},{"SU34",23.3f},
            {"TYPHOON",16.0f},{"RAFALE",15.3f},{"GRIPEN",14.1f},{"M2000",14.4f}
        };

        [MenuItem("空戰/產生戰機 Prefab")]
        static void Build()
        {
            var data = AssetDatabase.LoadAssetAtPath<TextAsset>(JsonPath);
            if (!data) { Debug.LogError("找不到 " + JsonPath); return; }
            Directory.CreateDirectory(OutDir);
            AssetDatabase.Refresh();

            int made = 0;
            foreach (var f in JsonUtility.FromJson<FighterList>(data.text).fighters)
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelRoot + "/" + f.model);
                if (!source) { Debug.LogWarning("找不到模型：" + f.name + " (" + f.model + ")"); continue; }

                var root = new GameObject(f.id);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
                var holder = new GameObject("Visual").transform;
                holder.SetParent(root.transform, false);
                model.transform.SetParent(holder, false);
                holder.localRotation = Quaternion.Inverse(Quaternion.LookRotation(V(f.nose), V(f.up)));

                var b = BoundsOf(root);
                float length;
                if (b.size.z > 0f && Length.TryGetValue(f.id, out length))
                    holder.localScale = Vector3.one * (length / b.size.z);
                holder.localPosition = -BoundsOf(root).center;

                var final = BoundsOf(root);
                var box = root.AddComponent<BoxCollider>();
                box.center = final.center;
                box.size = final.size;

                if (f.id == "F14") model.AddComponent<F14WingSweep>();

                PrefabUtility.SaveAsPrefabAsset(root, OutDir + "/" + f.id + ".prefab");
                Object.DestroyImmediate(root);
                made++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("已產生 " + made + " 個戰機 Prefab：" + OutDir);
        }

        static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds();
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        static Vector3 V(float[] a) { return new Vector3(a[0], a[1], a[2]); }
    }
}
