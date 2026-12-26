using System;
using UnityEditor;
using UnityEngine;

public static class FighterAssetBuilder
{
    sealed class FighterDefinition
    {
        public string Id, ModelFile, Name, Description;
        public float Hp, Speed, Roll, Pitch, Payload, ModelYaw;
        public int Order;

        public FighterDefinition(string id, string modelFile, string name, string description, float hp,
            float speed, float roll, float pitch, float payload, float modelYaw, int order)
        {
            Id = id; ModelFile = modelFile; Name = name; Description = description; Hp = hp;
            Speed = speed; Roll = roll; Pitch = pitch; Payload = payload; ModelYaw = modelYaw; Order = order;
        }
    }

    static readonly FighterDefinition[] Definitions =
    {
        new FighterDefinition("F14_Tomcat", "F14_Tomcat.obj", "F-14 Tomcat", "雙引擎艦載戰鬥機，配備可變後掠翼。", 110, 105, 105, 68, 2100, 90, 0),
        new FighterDefinition("F4_PhantomII", "F4_PhantomII.obj", "F-4 Phantom II", "雙座雙發戰鬥機，強調高速與重型掛載。", 125, 99, 90, 60, 2400, 180, 1),
        new FighterDefinition("Eurofighter_Typhoon", "eurofighter-typhoon.fbx", "Eurofighter Typhoon", "具前翼與三角翼構型的高敏捷戰鬥機。", 95, 111, 140, 88, 1800, 90, 2),
        new FighterDefinition("SU33", "Su33_FlankerD/Su33_FlankerD.fbx", "Su-33", "大型艦載雙發戰鬥機，具前翼與折疊翼結構。", 120, 102, 100, 66, 2200, -90, 3),
        new FighterDefinition("FA18", "f-a-18e_super_hornet_usa.fbx", "F/A-18", "雙發艦載多用途戰鬥機，具大型翼根延伸段。", 105, 107, 125, 78, 2000, 90, 4),
        new FighterDefinition("F15_Eagle", "F15_Eagle/F15_Eagle.fbx", "F-15 Eagle", "雙發制空戰鬥機，具高載荷與高速性能。", 115, 110, 118, 76, 2500, -90, 5),
        new FighterDefinition("F16_FightingFalcon", "F16_FightingFalcon/F16_FightingFalcon.fbx", "F-16 Fighting Falcon", "單發多用途戰鬥機，具高敏捷度。", 100, 110, 145, 90, 1800, -90, 6),
        new FighterDefinition("F22_Raptor", "F22_Raptor/F-22_3.obj", "F-22 Raptor", "第五代匿蹤制空戰鬥機。", 110, 111, 130, 88, 2200, 90, 7),
        new FighterDefinition("Su27_Flanker", "Su27_Flanker/69VRQNWW8I5RAT9LMML30Z6X0.obj", "Su-27 Flanker", "雙發重型制空戰鬥機。", 120, 109, 115, 75, 2300, 0, 8),
        new FighterDefinition("Su30_FlankerC", "Su30_FlankerC/Su30_FlankerC.fbx", "Su-30 Flanker-C", "雙座雙發多用途戰鬥機。", 125, 108, 105, 72, 2600, -90, 9),
        new FighterDefinition("Su35_FlankerE", "Su35_FlankerE/Su35_FlankerE.fbx", "Su-35 Flanker-E", "具推力向量控制的高敏捷多用途戰鬥機。", 115, 111, 135, 84, 2400, -90, 10)
    };

    const string ModelDirectory = "Assets/AirCombat/Models/Fighters";
    const string PrefabDirectory = "Assets/AirCombat/Resources/Fighters/Prefabs";
    const string DataDirectory = "Assets/AirCombat/Resources/Fighters/Data";
    const string MaterialDirectory = "Assets/AirCombat/Models/Fighters/Materials";

    [MenuItem("空戰/建立或更新戰鬥機資產")]
    public static void BuildAssets()
    {
        EnsureDirectory(PrefabDirectory);
        EnsureDirectory(DataDirectory);
        EnsureDirectory(MaterialDirectory);
        Material[] materials = CreateMaterials();

        foreach (FighterDefinition definition in Definitions)
        {
            string modelPath = $"{ModelDirectory}/{definition.ModelFile}";
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (!source)
            {
                Debug.LogError($"Missing fighter model: {modelPath}");
                continue;
            }

            string prefabPath = $"{PrefabDirectory}/{definition.Id}.prefab";
            GameObject prefab = CreatePrefab(source, definition, prefabPath, materials);
            string dataPath = $"{DataDirectory}/{definition.Id}.asset";
            FighterData data = AssetDatabase.LoadAssetAtPath<FighterData>(dataPath);
            if (!data)
            {
                data = ScriptableObject.CreateInstance<FighterData>();
                AssetDatabase.CreateAsset(data, dataPath);
            }
            data.Id = definition.Id;
            data.DisplayName = definition.Name;
            data.ModelPrefab = prefab;
            data.MaxHP = definition.Hp;
            data.MaxSpeed = definition.Speed;
            data.RollSpeed = definition.Roll;
            data.PitchSpeed = definition.Pitch;
            data.PayloadLimit = definition.Payload;
            data.ModelForwardYaw = definition.ModelYaw;
            data.Description = definition.Description;
            data.SortOrder = definition.Order;
            EditorUtility.SetDirty(data);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Fighter prefabs and FighterData assets are ready.");
    }

    static GameObject CreatePrefab(GameObject source, FighterDefinition definition, string path, Material[] materials)
    {
        GameObject root = new GameObject(definition.Id);
        root.AddComponent<Rigidbody>().isKinematic = true;
        AircraftController aircraft = root.AddComponent<AircraftController>();
        aircraft.maxSpeed = definition.Speed;
        root.AddComponent<HealthSystem>();
        root.AddComponent<WeaponController>();

        Transform model = Child(root.transform, "ModelRoot");
        model.localRotation = Quaternion.identity;
        GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        modelInstance.name = "FighterMesh";
        modelInstance.transform.SetParent(model, false);
        ApplyMaterials(modelInstance, materials);

        Bounds sourceBounds = GetLocalBounds(modelInstance);
        float fitScale = 18f / Mathf.Max(sourceBounds.size.magnitude, .01f);
        modelInstance.transform.localScale = Vector3.one * fitScale;
        modelInstance.transform.localPosition = -sourceBounds.center * fitScale;
        Bounds bounds = RotateBounds(sourceBounds, model.localRotation);
        bounds.center = Vector3.zero;
        bounds.size *= fitScale;

        Transform weapons = Child(root.transform, "WeaponPoints");
        Transform gun = Point(weapons, "GunMuzzle", new Vector3(0, 0, bounds.max.z + .2f));
        Point(weapons, "Missile_L_01", new Vector3(-bounds.extents.x * .28f, -.15f, bounds.max.z * .25f));
        Point(weapons, "Missile_L_02", new Vector3(-bounds.extents.x * .55f, -.15f, bounds.center.z));
        Point(weapons, "Missile_R_01", new Vector3(bounds.extents.x * .28f, -.15f, bounds.max.z * .25f));
        Point(weapons, "Missile_R_02", new Vector3(bounds.extents.x * .55f, -.15f, bounds.center.z));
        Transform engines = Child(root.transform, "EnginePoints");
        Point(engines, "Engine_L", new Vector3(-bounds.extents.x * .2f, 0, bounds.min.z * .72f));
        Point(engines, "Engine_R", new Vector3(bounds.extents.x * .2f, 0, bounds.min.z * .72f));

        Transform effects = Child(root.transform, "Effects");
        Point(effects, "EngineEffect", new Vector3(0, 0, bounds.min.z));
        Point(effects, "AfterburnerEffect", new Vector3(0, 0, bounds.min.z - .5f));
        Point(effects, "DamageEffect", Vector3.zero);

        Transform animation = Child(root.transform, "AnimationPoints");
        string[] animationNames = { "LandingGear", "Flap_L", "Flap_R", "Aileron_L", "Aileron_R",
            "Elevator_L", "Elevator_R", "Rudder_L", "Rudder_R", "AirBrake" };
        foreach (string name in animationNames) Child(animation, name);
        if (definition.Id == "F14_Tomcat")
        {
            Child(animation, "WingSweep_L");
            Child(animation, "WingSweep_R");
        }
        if (definition.Id == "SU33")
        {
            Child(animation, "WingFold_L");
            Child(animation, "WingFold_R");
            Child(animation, "TailHook");
        }

        Transform colliders = Child(root.transform, "Colliders");
        AddBox(colliders, "Fuselage Collider", new Vector3(0, 0, bounds.center.z),
            new Vector3(Mathf.Max(.8f, bounds.extents.x * .28f), Mathf.Max(.7f, bounds.extents.y * .35f), bounds.size.z * .8f));
        AddBox(colliders, "Wing Collider", new Vector3(0, -.05f, bounds.center.z),
            new Vector3(bounds.size.x * .82f, .35f, bounds.size.z * .42f));
        AddBox(colliders, "Tail Collider", new Vector3(0, 0, bounds.min.z * .62f),
            new Vector3(bounds.size.x * .45f, .65f, bounds.size.z * .2f));

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    static Material[] CreateMaterials()
    {
        string[] names = { "Body", "CockpitGlass", "Engine", "Nozzle", "DarkMetal", "Panel", "WarningMarking", "WeaponMount" };
        Color[] colors =
        {
            new Color(.42f, .45f, .48f), new Color(.025f, .09f, .12f), new Color(.10f, .12f, .14f),
            new Color(.16f, .18f, .20f), new Color(.06f, .07f, .08f), new Color(.30f, .33f, .35f),
            new Color(.12f, .42f, .48f), new Color(.23f, .25f, .26f)
        };
        Material[] materials = new Material[names.Length];
        Shader shader = Shader.Find("Standard");
        if (!shader) throw new InvalidOperationException("Unity Standard shader is unavailable.");
        for (int i = 0; i < names.Length; i++)
        {
            string path = $"{MaterialDirectory}/{names[i]}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = colors[i];
            material.SetFloat("_Metallic", i == 1 ? .35f : .45f);
            material.SetFloat("_Glossiness", i == 1 ? .82f : .42f);
            if (i == 1) material.EnableKeyword("_SPECULARHIGHLIGHTS_ON");
            EditorUtility.SetDirty(material);
            materials[i] = material;
        }
        return materials;
    }

    static void ApplyMaterials(GameObject model, Material[] materials)
    {
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] sourceMaterials = renderer.sharedMaterials;
            if (sourceMaterials.Length == 0)
            {
                renderer.sharedMaterials = new[] { materials[0] };
                continue;
            }

            for (int i = 0; i < sourceMaterials.Length; i++)
            {
                if (!sourceMaterials[i]) sourceMaterials[i] = materials[0];
            }
            renderer.sharedMaterials = sourceMaterials;
        }
    }

    static Bounds GetLocalBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(Vector3.zero, new Vector3(3, 2, 18));
        Bounds bounds = new Bounds(root.transform.InverseTransformPoint(renderers[0].bounds.center),
            renderers[0].bounds.size);
        foreach (Renderer renderer in renderers)
        {
            Bounds localBounds = renderer.bounds;
            bounds.Encapsulate(root.transform.InverseTransformPoint(localBounds.min));
            bounds.Encapsulate(root.transform.InverseTransformPoint(localBounds.max));
        }
        return bounds;
    }

    static Bounds RotateBounds(Bounds bounds, Quaternion rotation)
    {
        Vector3 center = bounds.center;
        Vector3 extents = bounds.extents;
        Bounds rotated = new Bounds(rotation * center, Vector3.zero);
        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            Vector3 corner = center + Vector3.Scale(extents, new Vector3(x, y, z));
            rotated.Encapsulate(rotation * corner);
        }
        return rotated;
    }

    static Transform Child(Transform parent, string name)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent, false);
        return child.transform;
    }

    static Transform Point(Transform parent, string name, Vector3 position)
    {
        Transform point = Child(parent, name);
        point.localPosition = position;
        return point;
    }

    static void AddBox(Transform parent, string name, Vector3 position, Vector3 size)
    {
        Transform box = Point(parent, name, position);
        box.gameObject.AddComponent<BoxCollider>().size = size;
    }

    static void EnsureDirectory(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        string name = System.IO.Path.GetFileName(path);
        EnsureDirectory(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    [InitializeOnLoadMethod]
    static void BuildMissingAssetsAfterImport()
    {
        EditorApplication.projectChanged -= EnsureAssetsCurrent;
        EditorApplication.projectChanged += EnsureAssetsCurrent;
        EditorApplication.delayCall += EnsureAssetsCurrent;
    }

    static void EnsureAssetsCurrent()
    {
        bool needsRebuild = false;
        foreach (FighterDefinition definition in Definitions)
        {
            string modelPath = $"{ModelDirectory}/{definition.ModelFile}";
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(modelPath))
                return;

            string prefabPath = $"{PrefabDirectory}/{definition.Id}.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            FighterData data = AssetDatabase.LoadAssetAtPath<FighterData>(
                $"{DataDirectory}/{definition.Id}.asset");
            Transform modelRoot = prefab ? prefab.transform.Find("ModelRoot") : null;
            AircraftController aircraft = prefab ? prefab.GetComponent<AircraftController>() : null;
            bool wrongModelSetup = !modelRoot || !modelRoot.Find("FighterMesh") ||
                Quaternion.Angle(modelRoot.localRotation,
                    Quaternion.Euler(0, definition.ModelYaw, 0)) > .1f;
            bool wrongSpeed = !aircraft || Mathf.Abs(aircraft.maxSpeed - definition.Speed) > .01f;
            if (!prefab || !data || data.ModelPrefab != prefab || wrongModelSetup || wrongSpeed ||
                Array.IndexOf(AssetDatabase.GetDependencies(prefabPath, true), modelPath) < 0)
                needsRebuild = true;
        }

        if (needsRebuild) BuildAssets();
    }
}
