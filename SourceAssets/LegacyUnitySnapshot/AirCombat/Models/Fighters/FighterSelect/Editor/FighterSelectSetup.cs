using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FighterSelect
{
    public static class FighterSelectSetup
    {
        [MenuItem("空戰/建立選機模型展示測試場景")]
        static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            const string jsonPath = "Assets/AirCombat/Resources/Fighters/Data/fighters.json";
            const string root = "Assets/AirCombat/Models/Fighters";
            var data = AssetDatabase.LoadAssetAtPath<TextAsset>(jsonPath);
            if (!data) { Debug.LogError("找不到 " + jsonPath); return; }
            var models = new List<FighterModel>();
            int missing = 0;
            foreach (var f in JsonUtility.FromJson<FighterList>(data.text).fighters)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(root + "/" + f.model);
                if (prefab == null) { missing++; Debug.LogWarning("找不到模型：" + f.name + " (" + root + "/" + f.model + ")"); }
                models.Add(new FighterModel { id = f.id, prefab = prefab });
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // 主攝影機只負責清畫面
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = 0;
            var menu = new GameObject("FighterSelectMenu").AddComponent<FighterSelectMenu>();
            menu.dataFile = data;
            menu.models = models;
            Selection.activeGameObject = menu.gameObject;
            Debug.Log("戰機選擇場景已建立，缺少模型 " + missing + " 架。請存檔後按 Play。");
        }
    }
}
