using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class FighterAssetBuilder
{
    [Serializable]
    sealed class YamatoConfig
    {
        public YamatoMounts mounts;
    }

    [Serializable]
    sealed class YamatoMounts
    {
        public YamatoMount[] main_gun_muzzles;
        public YamatoMount[] aa_guns;
        public float[] bow_cannon_muzzle;
    }

    [Serializable]
    sealed class YamatoMount
    {
        public int id;
        public float[] pos;
        public float[] dir;
        public float[] facing;
    }

    sealed class ModelMovePlan
    {
        public FighterCatalog.Entry Fighter;
        public string SourceModel;
        public string DestinationModel;
        public string DestinationFolder;
        public readonly List<string> Dependencies = new List<string>();
        public readonly List<string> Materials = new List<string>();
        public readonly List<string> Sidecars = new List<string>();
    }

    sealed class FighterDefinition
    {
        public string Id, ModelFile, Name, Description;
        public string LegacyModelFile;
        public float Hp, Speed, Roll, Pitch, Payload, ModelYaw;
        public int Order;
        public Quaternion? CatalogCorrection;

        public FighterDefinition(string id, string modelFile, string name, string description, float hp,
            float speed, float roll, float pitch, float payload, float modelYaw, int order,
            string legacyModelFile = null)
        {
            Id = id; ModelFile = modelFile; Name = name; Description = description; Hp = hp;
            Speed = speed; Roll = roll; Pitch = pitch; Payload = payload; ModelYaw = modelYaw; Order = order;
            LegacyModelFile = legacyModelFile;
        }
    }

    static readonly FighterDefinition[] Definitions =
    {
        new FighterDefinition("F14_Tomcat", "F14_Tomcat.obj", "F-14 Tomcat", "雙引擎艦載戰鬥機，配備可變後掠翼。", 110, 105, 105, 68, 2100, 90, 0),
        new FighterDefinition("F4_PhantomII", "F4_PhantomII/F4_PhantomII.obj", "F-4 Phantom II", "雙座雙發戰鬥機，強調高速與重型掛載。", 125, 99, 90, 60, 2400, 180, 1),
        new FighterDefinition("Eurofighter_Typhoon", "eurofighter-typhoon.fbx", "Eurofighter Typhoon", "具前翼與三角翼構型的高敏捷戰鬥機。", 95, 111, 140, 88, 1800, 90, 2),
        new FighterDefinition("SU33", "Su33_FlankerD/Su33_FlankerD.fbx", "Su-33", "大型艦載雙發戰鬥機，具前翼與折疊翼結構。", 120, 102, 100, 66, 2200, -90, 3),
        new FighterDefinition("FA18", "FA18E_SuperHornet/FA18E_SuperHornet.obj", "F/A-18", "雙發艦載多用途戰鬥機，具大型翼根延伸段。", 105, 107, 125, 78, 2000, 90, 4),
        new FighterDefinition("F15_Eagle", "US/F15/F15.fbx", "F-15 Eagle", "雙發制空戰鬥機，具高載荷與高速性能。", 115, 110, 118, 76, 2500, -90, 5, "F15_Eagle/F15_Eagle.fbx"),
        new FighterDefinition("F16_FightingFalcon", "US/F16/F16.fbx", "F-16 Fighting Falcon", "單發多用途戰鬥機，具高敏捷度。", 100, 110, 145, 90, 1800, -90, 6, "F16_FightingFalcon/F16_FightingFalcon.fbx"),
        new FighterDefinition("F22_Raptor", "US/F22/F22.obj", "F-22 Raptor", "第五代匿蹤制空戰鬥機。", 110, 111, 130, 88, 2200, 90, 7, "F22_Raptor/F-22_3.obj"),
        new FighterDefinition("Su27_Flanker", "RU/SU27/SU27.obj", "Su-27 Flanker", "雙發重型制空戰鬥機。", 120, 109, 115, 75, 2300, 0, 8, "Su27_Flanker/69VRQNWW8I5RAT9LMML30Z6X0.obj"),
        new FighterDefinition("Su30_FlankerC", "Su30_FlankerC/Su30_FlankerC.fbx", "Su-30 Flanker-C", "雙座雙發多用途戰鬥機。", 125, 108, 105, 72, 2600, -90, 9),
        new FighterDefinition("Su35_FlankerE", "Su35_FlankerE/Su35_FlankerE.fbx", "Su-35 Flanker-E", "具推力向量控制的高敏捷多用途戰鬥機。", 115, 111, 135, 84, 2400, -90, 10)
    };

    const string ModelDirectory = "Assets/AirCombat/Models/Fighters";
    const string PrefabDirectory = "Assets/AirCombat/Resources/Fighters/Prefabs";
    const string DataDirectory = "Assets/AirCombat/Resources/Fighters/Data";
    const string MaterialDirectory = "Assets/AirCombat/Models/Fighters/Materials";
    const string YamatoPackDirectory = ModelDirectory + "/OT/YAMATO/PackV2";
    const string YamatoConfigPath = YamatoPackDirectory + "/yamato_config.json";
    const string CatalogPath = DataDirectory + "/fighters.json";
    const float YamatoModelLength = 333f;
    const string OrganizeAttemptSessionKey = "AirCombat.FighterAssetBuilder.OrganizeCatalogModelsAttempted";
    const string MissingCatalogModelSessionKey = "AirCombat.FighterAssetBuilder.MissingCatalogModel";
    static bool catalogRebuildScheduled;

    public static void OrganizeCatalogPaths()
    {
        const string oldFolder = ModelDirectory + "/FighterSelect";
        const string newFolder = "Assets/AirCombat/Scripts/FighterSelect";
        EnsureDirectory("Assets/AirCombat/Scripts");
        EnsureDirectory(DataDirectory);

        if (AssetDatabase.IsValidFolder(oldFolder) && !AssetDatabase.IsValidFolder(newFolder))
        {
            string error = AssetDatabase.MoveAsset(oldFolder, newFolder);
            if (!string.IsNullOrEmpty(error))
            {
                Debug.LogError($"Could not move {oldFolder} to {newFolder}: {error}");
                return;
            }
        }
        else if (AssetDatabase.IsValidFolder(oldFolder) && AssetDatabase.IsValidFolder(newFolder))
        {
            Debug.LogError($"Both selector folders exist; refusing to overwrite {newFolder}.");
            return;
        }

        string oldCatalog = newFolder + "/fighters.json";
        if (AssetDatabase.LoadAssetAtPath<TextAsset>(oldCatalog) &&
            !AssetDatabase.LoadAssetAtPath<TextAsset>(CatalogPath))
        {
            string error = AssetDatabase.MoveAsset(oldCatalog, CatalogPath);
            if (!string.IsNullOrEmpty(error))
            {
                Debug.LogError($"Could not move {oldCatalog} to {CatalogPath}: {error}");
                return;
            }
        }
        else if (AssetDatabase.LoadAssetAtPath<TextAsset>(oldCatalog) &&
            AssetDatabase.LoadAssetAtPath<TextAsset>(CatalogPath))
        {
            Debug.LogError($"Both fighter catalog files exist; refusing to overwrite {CatalogPath}.");
            return;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Moved the selector scripts and fighter catalog with their existing Unity asset GUIDs.");
    }

    [MenuItem("空戰/整理 26 架戰機模型目錄")]
    public static void OrganizeCatalogModels()
    {
        TextAsset catalogAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(CatalogPath);
        if (!catalogAsset)
        {
            Debug.LogError($"Fighter catalog not found: {CatalogPath}. Run 空戰/整理選機與資料檔路徑 first.");
            return;
        }

        FighterCatalog.File catalog = JsonUtility.FromJson<FighterCatalog.File>(catalogAsset.text);
        if (catalog == null || catalog.fighters == null || catalog.fighters.Length != 26)
        {
            Debug.LogError($"Expected exactly 26 fighters in {CatalogPath}.");
            return;
        }

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (FighterCatalog.Entry fighter in catalog.fighters)
        {
            if (fighter == null || string.IsNullOrEmpty(fighter.id) || !ids.Add(fighter.id) ||
                (fighter.faction != "US" && fighter.faction != "CN" &&
                 fighter.faction != "RU" && fighter.faction != "EU" && fighter.faction != "OT"))
            {
                Debug.LogError("Fighter catalog contains an invalid or duplicate ID/faction.");
                return;
            }
        }

        string[] factionIds = { "US", "CN", "RU", "EU", "OT" };
        int[] factionSizes = { 7, 5, 6, 5, 3 };
        for (int i = 0; i < factionIds.Length; i++)
        {
            int count = 0;
            foreach (FighterCatalog.Entry fighter in catalog.fighters)
                if (fighter.faction == factionIds[i]) count++;
            if (count != factionSizes[i])
            {
                Debug.LogError($"Expected {factionSizes[i]} fighters for {factionIds[i]}, found {count}.");
                return;
            }
        }

        var plans = new List<ModelMovePlan>();
        var plannedDependencyDestinations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (FighterCatalog.Entry fighter in catalog.fighters)
        {
            string destinationFolder = $"{ModelDirectory}/{fighter.faction}/{fighter.id}";
            string extension = Path.GetExtension(fighter.model);
            string destinationModel = $"{destinationFolder}/{fighter.id}{extension}";
            string sourceModel = NormalizeAssetPath($"{ModelDirectory}/{fighter.model}");
            if (!File.Exists(FullPath(sourceModel)) && File.Exists(FullPath(destinationModel)))
                sourceModel = destinationModel;
            if (!File.Exists(FullPath(sourceModel)))
            {
                Debug.LogError($"Missing source model for {fighter.id}: {sourceModel}");
                return;
            }
            if (!string.Equals(sourceModel, destinationModel, StringComparison.OrdinalIgnoreCase) &&
                File.Exists(FullPath(destinationModel)))
            {
                Debug.LogError($"Both source and destination models exist for {fighter.id}; refusing to overwrite {destinationModel}.");
                return;
            }

            var plan = new ModelMovePlan
            {
                Fighter = fighter,
                SourceModel = sourceModel,
                DestinationModel = destinationModel,
                DestinationFolder = destinationFolder
            };
            var dependencies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string dependency in AssetDatabase.GetDependencies(sourceModel, true))
                if (!AddModelDependency(dependency, plan, dependencies, plannedDependencyDestinations))
                    return;

            string sourceFolder = Path.GetDirectoryName(sourceModel).Replace('\\', '/');
            bool sharedSourceFolder = false;
            foreach (FighterCatalog.Entry other in catalog.fighters)
            {
                if (other.id == fighter.id) continue;
                string otherFolder = Path.GetDirectoryName($"{ModelDirectory}/{other.model}").Replace('\\', '/');
                if (string.Equals(sourceFolder, otherFolder, StringComparison.OrdinalIgnoreCase))
                {
                    sharedSourceFolder = true;
                    break;
                }
            }
            if (!sharedSourceFolder && !string.Equals(sourceFolder, ModelDirectory, StringComparison.OrdinalIgnoreCase))
            {
                foreach (string sidecar in Directory.GetFiles(FullPath(sourceFolder)))
                {
                    string sidecarPath = $"{sourceFolder}/{Path.GetFileName(sidecar)}";
                    if (!IsModelDependency(sidecarPath)) continue;
                    plan.Sidecars.Add(sidecarPath);
                    if (Path.GetExtension(sidecarPath).Equals(".mtl", StringComparison.OrdinalIgnoreCase) &&
                        !plan.Materials.Contains(sidecarPath))
                        plan.Materials.Add(sidecarPath);
                    if (!AddModelDependency(sidecarPath, plan, dependencies, plannedDependencyDestinations))
                        return;
                }
            }

            if (Path.GetExtension(sourceModel).Equals(".obj", StringComparison.OrdinalIgnoreCase))
            {
                foreach (string materialPath in ObjMaterialPaths(sourceModel))
                {
                    if (!File.Exists(FullPath(materialPath)) &&
                        !File.Exists(FullPath($"{destinationFolder}/{Path.GetFileName(materialPath)}")))
                    {
                        Debug.LogError($"Missing OBJ material for {fighter.id}: {materialPath}");
                        return;
                    }
                    if (!AddModelDependency(materialPath, plan, dependencies, plannedDependencyDestinations))
                        return;
                }
            }

            foreach (string materialPath in plan.Materials.ToArray())
            {
                if (!File.Exists(FullPath(materialPath))) continue;
                foreach (string texturePath in MaterialTexturePaths(materialPath))
                {
                    if (!File.Exists(FullPath(texturePath)) &&
                        !File.Exists(FullPath($"{destinationFolder}/{Path.GetFileName(texturePath)}")))
                    {
                        Debug.LogError($"Missing texture for {fighter.id}: {texturePath} (referenced by {materialPath})");
                        return;
                    }
                    if (!AddModelDependency(texturePath, plan, dependencies, plannedDependencyDestinations))
                        return;
                }
            }
            plans.Add(plan);
        }

        foreach (ModelMovePlan plan in plans)
        {
            var destinationSources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var sources = new HashSet<string>(plan.Dependencies, StringComparer.OrdinalIgnoreCase);
            sources.UnionWith(plan.Sidecars);
            foreach (string source in sources)
            {
                string destination = $"{plan.DestinationFolder}/{Path.GetFileName(source)}";
                string existingSource;
                if (destinationSources.TryGetValue(destination, out existingSource) &&
                    !string.Equals(source, existingSource, StringComparison.OrdinalIgnoreCase))
                {
                    Debug.LogError($"Two dependencies for {plan.Fighter.id} would collide at {destination}.");
                    return;
                }
                destinationSources[destination] = source;
            }
        }

        foreach (ModelMovePlan plan in plans)
        {
            EnsureDirectory(plan.DestinationFolder);
            foreach (string source in plan.Dependencies)
            {
                string destination = $"{plan.DestinationFolder}/{Path.GetFileName(source)}";
                if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase)) continue;
                string error = MoveCatalogAsset(source, destination);
                if (!string.IsNullOrEmpty(error))
                {
                    Debug.LogError($"Could not move fighter dependency {source} to {destination}: {error}");
                    return;
                }
            }

            if (!string.Equals(plan.SourceModel, plan.DestinationModel, StringComparison.OrdinalIgnoreCase))
            {
                string error = MoveCatalogAsset(plan.SourceModel, plan.DestinationModel);
                if (!string.IsNullOrEmpty(error))
                {
                    Debug.LogError($"Could not move fighter model {plan.SourceModel} to {plan.DestinationModel}: {error}");
                    return;
                }
            }

            foreach (string source in plan.Sidecars)
            {
                string destination = $"{plan.DestinationFolder}/{Path.GetFileName(source)}";
                if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase) ||
                    !File.Exists(FullPath(source)))
                    continue;
                if (File.Exists(FullPath(destination)))
                {
                    Debug.LogError($"Both source and destination sidecars exist; refusing to overwrite {destination}.");
                    return;
                }
                string error = MoveCatalogAsset(source, destination);
                if (!string.IsNullOrEmpty(error))
                {
                    Debug.LogError($"Could not move fighter sidecar {source} to {destination}: {error}");
                    return;
                }
                if (Path.GetExtension(destination).Equals(".mtl", StringComparison.OrdinalIgnoreCase) &&
                    !plan.Materials.Contains(destination))
                    plan.Materials.Add(destination);
            }
        }

        foreach (ModelMovePlan plan in plans)
        {
            RewriteObjMaterialReferences(plan.DestinationModel);
            foreach (string material in plan.Materials)
            {
                string target = $"{plan.DestinationFolder}/{Path.GetFileName(material)}";
                if (File.Exists(FullPath(target))) RewriteMaterialTextureReferences(target);
            }
            plan.Fighter.model = $"{plan.Fighter.faction}/{plan.Fighter.id}/{Path.GetFileName(plan.DestinationModel)}";
        }

        var destinationFolders = new HashSet<string>(
            plans.ConvertAll(plan => plan.DestinationFolder), StringComparer.OrdinalIgnoreCase);
        foreach (ModelMovePlan plan in plans)
        {
            string sourceFolder = Path.GetDirectoryName(plan.SourceModel).Replace('\\', '/');
            if (destinationFolders.Contains(sourceFolder) || !AssetDatabase.IsValidFolder(sourceFolder) ||
                Directory.GetFileSystemEntries(FullPath(sourceFolder)).Length != 0)
                continue;
            if (!AssetDatabase.DeleteAsset(sourceFolder))
                Debug.LogWarning($"Could not remove empty source model folder {sourceFolder}.");
        }

        File.WriteAllText(FullPath(CatalogPath), JsonUtility.ToJson(catalog, true), new UTF8Encoding(false));
        AssetDatabase.Refresh();
        Debug.Log("Organized all 26 fighter models and their referenced materials/textures.");
    }

    static string MoveCatalogAsset(string source, string destination)
    {
        string error = AssetDatabase.MoveAsset(source, destination);
        string sourcePath = FullPath(source);
        string destinationPath = FullPath(destination);
        if (!File.Exists(sourcePath))
        {
            if (!File.Exists(destinationPath)) return error ?? $"Move did not create {destination}.";
            string movedSourceMeta = sourcePath + ".meta";
            string movedDestinationMeta = destinationPath + ".meta";
            if (File.Exists(movedSourceMeta))
            {
                if (File.Exists(movedDestinationMeta))
                    return $"Both source and destination metadata exist: {movedSourceMeta}, {movedDestinationMeta}.";
                File.Move(movedSourceMeta, movedDestinationMeta);
            }
            return null;
        }
        if (File.Exists(destinationPath))
            return $"Both source and destination exist after AssetDatabase.MoveAsset: {source}, {destination}.";

        string sourceMeta = sourcePath + ".meta";
        string destinationMeta = destinationPath + ".meta";
        if (File.Exists(sourceMeta) && File.Exists(destinationMeta))
            return $"Both source and destination metadata exist: {sourceMeta}, {destinationMeta}.";

        File.Move(sourcePath, destinationPath);
        if (File.Exists(sourceMeta)) File.Move(sourceMeta, destinationMeta);
        Debug.LogWarning($"AssetDatabase.MoveAsset did not relocate {source}; moved the file and its existing metadata directly.");
        return null;
    }

    static bool AddModelDependency(string assetPath, ModelMovePlan plan, HashSet<string> dependencies,
        Dictionary<string, string> plannedDestinations)
    {
        assetPath = NormalizeAssetPath(assetPath);
        if (!IsModelDependency(assetPath)) return true;

        string destination = $"{plan.DestinationFolder}/{Path.GetFileName(assetPath)}";
        string otherDestination;
        if (plannedDestinations.TryGetValue(assetPath, out otherDestination) &&
            !string.Equals(otherDestination, destination, StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogError($"Shared fighter dependency {assetPath} is referenced from multiple fighter folders.");
            return false;
        }
        plannedDestinations[assetPath] = destination;
        if (string.Equals(assetPath, destination, StringComparison.OrdinalIgnoreCase))
        {
            if (Path.GetExtension(assetPath).Equals(".mtl", StringComparison.OrdinalIgnoreCase) &&
                !plan.Materials.Contains(assetPath))
                plan.Materials.Add(assetPath);
            return true;
        }
        if (!File.Exists(FullPath(assetPath)))
        {
            if (File.Exists(FullPath(destination)) &&
                Path.GetExtension(assetPath).Equals(".mtl", StringComparison.OrdinalIgnoreCase))
                plan.Materials.Add(destination);
            return true;
        }
        if (File.Exists(FullPath(destination)))
        {
            Debug.LogError($"Both source and destination dependencies exist; refusing to overwrite {destination}.");
            return false;
        }
        if (!dependencies.Add(assetPath)) return true;
        if (Path.GetExtension(assetPath).Equals(".mtl", StringComparison.OrdinalIgnoreCase))
            plan.Materials.Add(assetPath);
        return true;
    }

    static bool IsModelDependency(string assetPath)
    {
        if (!assetPath.StartsWith(ModelDirectory + "/", StringComparison.OrdinalIgnoreCase))
            return false;
        string extension = Path.GetExtension(assetPath).ToLowerInvariant();
        return extension == ".mtl" || extension == ".mat" || extension == ".png" ||
            extension == ".jpg" || extension == ".jpeg" || extension == ".tga" ||
            extension == ".bmp" || extension == ".tif" || extension == ".tiff" ||
            extension == ".exr" || extension == ".dds" || extension == ".psd";
    }

    static IEnumerable<string> ObjMaterialPaths(string objPath)
    {
        string folder = Path.GetDirectoryName(objPath).Replace('\\', '/');
        foreach (string line in File.ReadAllLines(FullPath(objPath)))
        {
            string trimmed = line.Trim();
            if (!trimmed.StartsWith("mtllib ", StringComparison.OrdinalIgnoreCase)) continue;
            string[] names = trimmed.Substring(7).Split(new[] { ' ', '\t' },
                StringSplitOptions.RemoveEmptyEntries);
            foreach (string name in names)
            {
                string resolved = ResolveLocalAssetReference(folder, name);
                if (!string.IsNullOrEmpty(resolved)) yield return resolved;
            }
        }
    }

    static IEnumerable<string> MaterialTexturePaths(string materialPath)
    {
        string folder = Path.GetDirectoryName(materialPath).Replace('\\', '/');
        foreach (string line in File.ReadAllLines(FullPath(materialPath)))
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0) continue;
            string[] parts = trimmed.Split(new[] { ' ', '\t' },
                StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;
            string command = parts[0].ToLowerInvariant();
            if (!command.StartsWith("map_") && command != "bump" && command != "disp" &&
                command != "decal" && command != "norm")
                continue;
            string resolved = ResolveLocalAssetReference(folder, parts[parts.Length - 1]);
            if (!string.IsNullOrEmpty(resolved)) yield return resolved;
        }
    }

    static string ResolveLocalAssetReference(string folder, string reference)
    {
        string localPath = NormalizeAssetPath(Path.Combine(folder,
            reference.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar)));
        return File.Exists(FullPath(localPath)) ? localPath : ResolveAssetReference(folder, reference);
    }

    static string ResolveAssetReference(string folder, string reference)
    {
        string fullPath = Path.GetFullPath(Path.Combine(FullPath(folder),
            reference.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar)));
        string assetsRoot = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(assetsRoot, StringComparison.OrdinalIgnoreCase)) return null;
        return "Assets/" + fullPath.Substring(assetsRoot.Length).Replace('\\', '/');
    }

    static void RewriteObjMaterialReferences(string objPath)
    {
        if (!Path.GetExtension(objPath).Equals(".obj", StringComparison.OrdinalIgnoreCase)) return;
        string[] lines = File.ReadAllLines(FullPath(objPath));
        bool changed = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string trimmed = lines[i].Trim();
            if (!trimmed.StartsWith("mtllib ", StringComparison.OrdinalIgnoreCase)) continue;
            string[] names = trimmed.Substring(7).Split(new[] { ' ', '\t' },
                StringSplitOptions.RemoveEmptyEntries);
            string rewritten = "mtllib " + string.Join(" ",
                Array.ConvertAll(names, name => Path.GetFileName(name)));
            if (trimmed == rewritten) continue;
            lines[i] = rewritten;
            changed = true;
        }
        if (!changed) return;
        File.WriteAllLines(FullPath(objPath), lines, new UTF8Encoding(false));
        AssetDatabase.ImportAsset(objPath, ImportAssetOptions.ForceUpdate);
    }

    static void RewriteMaterialTextureReferences(string materialPath)
    {
        string[] lines = File.ReadAllLines(FullPath(materialPath));
        bool changed = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string trimmed = lines[i].TrimEnd();
            string[] parts = trimmed.TrimStart().Split(new[] { ' ', '\t' },
                StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;
            string command = parts[0].ToLowerInvariant();
            if (!command.StartsWith("map_") && command != "bump" && command != "disp" &&
                command != "decal" && command != "norm")
                continue;
            int lastSpace = trimmed.LastIndexOfAny(new[] { ' ', '\t' });
            if (lastSpace < 0) continue;
            string texturePath = trimmed.Substring(lastSpace + 1);
            string textureName = Path.GetFileName(texturePath.Replace('\\', '/'));
            if (textureName == texturePath) continue;
            lines[i] = trimmed.Substring(0, lastSpace + 1) + textureName;
            changed = true;
        }
        if (!changed) return;
        File.WriteAllLines(FullPath(materialPath), lines, new UTF8Encoding(false));
        AssetDatabase.ImportAsset(materialPath, ImportAssetOptions.ForceUpdate);
    }

    static string NormalizeAssetPath(string assetPath) => assetPath.Replace('\\', '/');

    static string FullPath(string assetPath) =>
        Path.Combine(Directory.GetParent(Application.dataPath).FullName,
            assetPath.Replace('/', Path.DirectorySeparatorChar));

    static string ResolveModelPath(FighterDefinition definition)
    {
        string modelPath = $"{ModelDirectory}/{definition.ModelFile}";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(modelPath) ||
            string.IsNullOrEmpty(definition.LegacyModelFile))
            return modelPath;

        string legacyPath = $"{ModelDirectory}/{definition.LegacyModelFile}";
        return AssetDatabase.LoadAssetAtPath<GameObject>(legacyPath) ? legacyPath : modelPath;
    }

    [MenuItem("空戰/建立或更新戰鬥機資產")]
    public static void BuildAssets()
    {
        if (AssetDatabase.LoadAssetAtPath<TextAsset>(CatalogPath))
        {
            BuildCatalogAssets();
            return;
        }

        EnsureDirectory(PrefabDirectory);
        EnsureDirectory(DataDirectory);
        EnsureDirectory(MaterialDirectory);
        Material[] materials = CreateMaterials();

        foreach (FighterDefinition definition in Definitions)
        {
            string modelPath = ResolveModelPath(definition);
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
            data.PrefabPath = prefabPath;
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

    [MenuItem("空戰/從 fighters.json 建立 26 架戰機資產")]
    public static void BuildCatalogAssets()
    {
        TextAsset catalogAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(CatalogPath);
        if (!catalogAsset)
        {
            Debug.LogError($"Fighter catalog not found: {CatalogPath}.");
            return;
        }

        FighterCatalog.File catalog = JsonUtility.FromJson<FighterCatalog.File>(catalogAsset.text);
        if (catalog == null || catalog.fighters == null || catalog.fighters.Length != 26)
        {
            Debug.LogError($"Expected exactly 26 fighters in {CatalogPath}.");
            return;
        }

        string[] factions = { "US", "CN", "RU", "EU", "OT" };
        int[] expectedCounts = { 7, 5, 6, 5, 3 };
        var catalogIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (FighterCatalog.Entry fighter in catalog.fighters)
        {
            if (fighter == null || string.IsNullOrEmpty(fighter.id) || !catalogIds.Add(fighter.id))
            {
                Debug.LogError($"Fighter catalog contains a missing or duplicate ID in {CatalogPath}.");
                return;
            }
        }
        for (int i = 0; i < factions.Length; i++)
        {
            int count = 0;
            foreach (FighterCatalog.Entry fighter in catalog.fighters)
                if (fighter.faction == factions[i]) count++;
            if (count != expectedCounts[i])
            {
                Debug.LogError($"Expected {expectedCounts[i]} fighters for {factions[i]}, found {count}.");
                return;
            }
        }

        // 模型不齊就不寫入任何檔案
        YamatoConfig yamatoConfig = null;
        string yamatoConfigHash = string.Empty;
        foreach (FighterCatalog.Entry fighter in catalog.fighters)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDirectory}/{fighter.model}")) continue;
            Debug.LogError($"Missing fighter model for {fighter.id}: {ModelDirectory}/{fighter.model}");
            return;
        }
        foreach (FighterCatalog.Entry fighter in catalog.fighters)
        {
            if (!fighter.isYamato) continue;
            TextAsset configAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(YamatoConfigPath);
            if (!configAsset)
            {
                Debug.LogError($"Missing Yamato mount config: {YamatoConfigPath}");
                return;
            }
            yamatoConfig = JsonUtility.FromJson<YamatoConfig>(configAsset.text);
            if (!IsValidYamatoConfig(yamatoConfig))
            {
                Debug.LogError($"Invalid Yamato mount config: {YamatoConfigPath}");
                return;
            }
            string yamatoModelPath = $"{ModelDirectory}/{fighter.model}";
            GameObject yamatoModel = AssetDatabase.LoadAssetAtPath<GameObject>(yamatoModelPath);
            if (!yamatoModel)
            {
                Debug.LogError($"Missing Yamato FBX: {yamatoModelPath}");
                return;
            }
            Bounds importedBounds = GetLocalBounds(yamatoModel);
            float importedLength = Mathf.Max(importedBounds.size.x, importedBounds.size.y,
                importedBounds.size.z);
            if (Mathf.Abs(importedLength - YamatoModelLength) > YamatoModelLength * .05f)
            {
                Debug.LogError($"Yamato imported Renderer bounds are {importedLength:F1}; " +
                    $"expected approximately {YamatoModelLength:F0}. Prefab generation was skipped.");
                return;
            }
            yamatoConfigHash = AssetDatabase.GetAssetDependencyHash(YamatoConfigPath).ToString();
            break;
        }

        EnsureDirectory(PrefabDirectory);
        EnsureDirectory(DataDirectory);
        EnsureDirectory(MaterialDirectory);
        Material[] materials = CreateMaterials();

        for (int i = 0; i < catalog.fighters.Length; i++)
        {
            FighterCatalog.Entry fighter = catalog.fighters[i];
            if (string.IsNullOrEmpty(fighter.id) || string.IsNullOrEmpty(fighter.model) ||
                fighter.nose == null || fighter.nose.Length != 3 || fighter.up == null || fighter.up.Length != 3)
            {
                Debug.LogError($"Fighter at catalog index {i} has an invalid ID, model path, or orientation.");
                return;
            }
            Vector3 nose = new Vector3(fighter.nose[0], fighter.nose[1], fighter.nose[2]);
            Vector3 up = new Vector3(fighter.up[0], fighter.up[1], fighter.up[2]);
            if (nose.sqrMagnitude < .0001f || up.sqrMagnitude < .0001f ||
                Vector3.Cross(nose, up).sqrMagnitude < .0001f)
            {
                Debug.LogError($"Fighter {fighter.id} has invalid nose/up vectors.");
                return;
            }

            string modelPath = $"{ModelDirectory}/{fighter.model}";
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (!source || source.GetComponentsInChildren<Renderer>(true).Length == 0)
            {
                Debug.LogError($"Missing fighter model or renderers for {fighter.id}: {modelPath}");
                return;
            }

            var definition = new FighterDefinition(fighter.id, fighter.model, fighter.name, fighter.role,
                fighter.durability, fighter.speed, 50 + fighter.agility * .75f,
                35 + fighter.agility * .55f, fighter.payloadKg, 0, i)
            {
                CatalogCorrection = Quaternion.Inverse(Quaternion.LookRotation(nose.normalized, up.normalized))
            };
            string prefabPath = $"{PrefabDirectory}/{fighter.id}.prefab";
            GameObject prefab = CreatePrefab(source, definition, prefabPath, materials,
                fighter.isYamato ? yamatoConfig : null,
                fighter.isYamato ? yamatoConfigHash : null);

            string dataPath = $"{DataDirectory}/{fighter.id}.asset";
            FighterData data = AssetDatabase.LoadAssetAtPath<FighterData>(dataPath);
            if (!data)
            {
                data = ScriptableObject.CreateInstance<FighterData>();
                AssetDatabase.CreateAsset(data, dataPath);
            }
            data.Id = fighter.id;
            data.DisplayName = fighter.name;
            data.ModelPrefab = prefab;
            data.PrefabPath = prefabPath;
            data.Faction = fighter.faction;
            data.Country = fighter.country;
            data.Generation = fighter.generation;
            data.Role = fighter.role;
            data.Speed = fighter.speed;
            data.Agility = fighter.agility;
            data.Durability = fighter.durability;
            data.MinSpeed = fighter.canHover || fighter.isYamato
                ? fighter.minSpeed
                : fighter.minSpeed > 0 ? fighter.minSpeed : 50;
            data.CanHover = fighter.canHover;
            data.InvertCameraVertical = fighter.invertCameraVertical;
            data.IsYamato = fighter.isYamato;
            data.Radar = fighter.radar;
            data.LockDistanceKm = fighter.lockKm;
            data.LockTargets = fighter.lockTargets;
            data.Missiles = fighter.missiles;
            data.Maneuvers = fighter.maneuvers ?? new string[0];
            data.Afterburner = fighter.afterburner;
            data.GunName = fighter.gun;
            data.ModelForward = nose.normalized;
            data.ModelUp = up.normalized;
            data.MaxHP = fighter.durability;
            data.MaxSpeed = fighter.speed;
            data.RollSpeed = definition.Roll;
            data.PitchSpeed = definition.Pitch;
            data.PayloadLimit = fighter.payloadKg;
            data.CountermeasureCount = fighter.countermeasureCount > 0 ? fighter.countermeasureCount : 4;
            data.Description = fighter.role;
            data.SortOrder = i;
            EditorUtility.SetDirty(data);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Created or updated 26 combat-ready fighter prefabs and FighterData assets.");
    }

    static GameObject CreatePrefab(GameObject source, FighterDefinition definition, string path, Material[] materials,
        YamatoConfig yamatoConfig = null, string yamatoConfigHash = null)
    {
        bool isYamato = definition.Id == "YAMATO";
        GameObject root = new GameObject(definition.Id);
        root.AddComponent<Rigidbody>().isKinematic = true;
        AircraftController aircraft = root.AddComponent<AircraftController>();
        aircraft.maxSpeed = definition.Speed;
        root.AddComponent<HealthSystem>();
        root.AddComponent<WeaponController>();
        if (isYamato)
            root.AddComponent<YamatoWeaponController>().MountConfigHash = yamatoConfigHash;

        Transform model = Child(root.transform, "ModelRoot");
        model.localRotation = isYamato
            ? Quaternion.identity
            : definition.CatalogCorrection ?? Quaternion.identity;
        GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        modelInstance.name = "FighterMesh";
        modelInstance.transform.SetParent(model, false);
        if (isYamato) modelInstance.transform.localRotation = Quaternion.identity;
        if (isYamato) ApplyYamatoMaterials(modelInstance);
        else ApplyMaterials(modelInstance, materials);
        if (string.Equals(definition.Id, "F2", StringComparison.OrdinalIgnoreCase))
            F2MaterialSetup.Apply(modelInstance);

        Bounds sourceBounds = GetLocalBounds(modelInstance);
        float fitScale = isYamato
            ? YamatoModelLength / Mathf.Max(sourceBounds.size.x, sourceBounds.size.y,
                sourceBounds.size.z, .01f)
            : 18f / Mathf.Max(sourceBounds.size.magnitude, .01f);
        if (isYamato)
        {
            model.localScale = Vector3.one * fitScale;
            modelInstance.transform.localPosition = -sourceBounds.center;
        }
        else
        {
            modelInstance.transform.localScale = Vector3.one * fitScale;
            modelInstance.transform.localPosition = -sourceBounds.center * fitScale;
        }
        Bounds bounds = RotateBounds(sourceBounds, model.localRotation);
        bounds.center = Vector3.zero;
        bounds.size *= fitScale;

        Transform weapons = Child(root.transform, "WeaponPoints");
        Transform gun = Point(weapons, "GunMuzzle", new Vector3(0, 0, bounds.max.z + .2f));
        Point(weapons, "Missile_L_01", new Vector3(-bounds.extents.x * .28f, -.15f, bounds.max.z * .25f));
        Point(weapons, "Missile_L_02", new Vector3(-bounds.extents.x * .55f, -.15f, bounds.center.z));
        Point(weapons, "Missile_R_01", new Vector3(bounds.extents.x * .28f, -.15f, bounds.max.z * .25f));
        Point(weapons, "Missile_R_02", new Vector3(bounds.extents.x * .55f, -.15f, bounds.center.z));
        if (isYamato)
            CreateYamatoMounts(root.transform, weapons, modelInstance, yamatoConfig);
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
        if (isYamato)
        {
            AddBox(colliders, "Yamato Hull Collider", bounds.center,
                new Vector3(Mathf.Max(1f, bounds.size.x * .9f), Mathf.Max(1f, bounds.size.y * .9f),
                    Mathf.Max(1f, bounds.size.z * .96f)));
        }
        else
        {
            AddBox(colliders, "Fuselage Collider", new Vector3(0, 0, bounds.center.z),
                new Vector3(Mathf.Max(.8f, bounds.extents.x * .28f), Mathf.Max(.7f, bounds.extents.y * .35f), bounds.size.z * .8f));
            AddBox(colliders, "Wing Collider", new Vector3(0, -.05f, bounds.center.z),
                new Vector3(bounds.size.x * .82f, .35f, bounds.size.z * .42f));
            AddBox(colliders, "Tail Collider", new Vector3(0, 0, bounds.min.z * .62f),
                new Vector3(bounds.size.x * .45f, .65f, bounds.size.z * .2f));
        }

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    static void CreateYamatoMounts(Transform root, Transform weaponPoints, GameObject model,
        YamatoConfig config)
    {
        Transform mounts = Child(weaponPoints, "Yamato");
        for (int i = 0; i < config.mounts.main_gun_muzzles.Length; i++)
        {
            YamatoMount sourceMount = config.mounts.main_gun_muzzles[i];
            AddYamatoMount(root, model, mounts, $"MainGunMuzzle_{i}",
                sourceMount.pos, sourceMount.dir);
        }

        for (int i = 0; i < config.mounts.aa_guns.Length; i++)
        {
            YamatoMount sourceMount = config.mounts.aa_guns[i];
            AddYamatoMount(root, model, mounts, $"AAMuzzle_{i}",
                sourceMount.pos, sourceMount.facing);
        }

        AddYamatoMount(root, model, mounts, "BowMuzzle",
            config.mounts.bow_cannon_muzzle, new[] { 0f, 0f, 1f });
    }

    static void AddYamatoMount(Transform root, GameObject model, Transform parent,
        string name, float[] sourcePosition, float[] sourceDirection)
    {
        Vector3 position = new Vector3(sourcePosition[0], sourcePosition[1], sourcePosition[2]);
        Vector3 direction = sourceDirection != null && sourceDirection.Length == 3
            ? new Vector3(sourceDirection[0], sourceDirection[1], sourceDirection[2])
            : Vector3.zero;
        Transform point = Point(parent, name, Vector3.zero);
        point.localPosition = root.InverseTransformPoint(model.transform.TransformPoint(position));
        if (direction.sqrMagnitude < .0001f) return;
        Vector3 localDirection = root.InverseTransformDirection(model.transform.TransformDirection(direction));
        if (localDirection.sqrMagnitude > .0001f)
            point.localRotation = Quaternion.LookRotation(localDirection.normalized, Vector3.up);
    }

    static bool IsValidYamatoConfig(YamatoConfig config)
    {
        if (config == null || config.mounts == null ||
            config.mounts.main_gun_muzzles == null || config.mounts.main_gun_muzzles.Length != 9 ||
            config.mounts.aa_guns == null || config.mounts.aa_guns.Length != 24 ||
            !IsCoordinate(config.mounts.bow_cannon_muzzle))
            return false;

        foreach (YamatoMount mount in config.mounts.main_gun_muzzles)
            if (mount == null || !IsCoordinate(mount.pos) || !IsCoordinate(mount.dir)) return false;
        foreach (YamatoMount mount in config.mounts.aa_guns)
            if (mount == null || !IsCoordinate(mount.pos) ||
                (mount.facing != null && !IsCoordinate(mount.facing))) return false;
        return true;
    }

    static bool IsCoordinate(float[] value) =>
        value != null && value.Length == 3 &&
        !float.IsNaN(value[0]) && !float.IsInfinity(value[0]) &&
        !float.IsNaN(value[1]) && !float.IsInfinity(value[1]) &&
        !float.IsNaN(value[2]) && !float.IsInfinity(value[2]);

    static void ApplyYamatoMaterials(GameObject model)
    {
        Material[] materials = CreateYamatoMaterials();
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
                string materialName = sourceMaterials[i] ? sourceMaterials[i].name.ToLowerInvariant() : string.Empty;
                if (materialName.Contains("upper")) sourceMaterials[i] = materials[0];
                else if (materialName.Contains("bottom")) sourceMaterials[i] = materials[1];
                else if (materialName.Contains("detail") || materialName.Contains("material"))
                    sourceMaterials[i] = materials[2];
                else
                {
                    Debug.LogError($"Yamato FBX has an unmapped material slot: " +
                        $"{renderer.name}/{materialName}");
                    sourceMaterials[i] = materials[2];
                }
            }
            renderer.sharedMaterials = sourceMaterials;
        }
    }

    static Material[] CreateYamatoMaterials()
    {
        string[] names = { "HullUpper", "HullBottom", "Detail" };
        string[] textureNames = { "yamato_hull_upper", "yamato_hull_bottom", "yamato_detail" };
        EnsureDirectory(YamatoPackDirectory + "/Materials");
        Material[] materials = new Material[names.Length];
        Shader shader = Shader.Find("Standard");
        if (!shader) throw new InvalidOperationException("Unity Standard shader is unavailable for Yamato materials.");

        Texture2D detail = AssetDatabase.LoadAssetAtPath<Texture2D>(YamatoPackDirectory + "/yamato_detail.png");
        for (int i = 0; i < names.Length; i++)
        {
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(
                YamatoPackDirectory + "/" + textureNames[i] + ".png");
            if (!texture)
                throw new InvalidOperationException("Missing Yamato texture: " +
                    YamatoPackDirectory + "/" + textureNames[i] + ".png");
            string path = YamatoPackDirectory + "/Materials/" + names[i] + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.mainTexture = texture;
            material.color = Color.white;
            material.SetFloat("_Metallic", .3f);
            material.SetFloat("_Glossiness", .45f);
            if (i < 2 && detail)
            {
                material.SetTexture("_DetailAlbedoMap", detail);
                material.SetFloat("_DetailAlbedoMapScale", .35f);
                material.EnableKeyword("_DETAIL_MULX2");
            }
            EditorUtility.SetDirty(material);
            materials[i] = material;
        }
        return materials;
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
        TextAsset catalogAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(CatalogPath);
        if (catalogAsset)
        {
            if (CatalogModelsNeedOrganization(catalogAsset))
            {
                if (!SessionState.GetBool(OrganizeAttemptSessionKey, false))
                {
                    SessionState.SetBool(OrganizeAttemptSessionKey, true);
                    OrganizeCatalogModels();
                }
                return;
            }
            if (CatalogAssetsNeedRebuild(catalogAsset)) ScheduleCatalogAssetRebuild();
            return;
        }

        bool needsRebuild = false;
        foreach (FighterDefinition definition in Definitions)
        {
            string modelPath = ResolveModelPath(definition);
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

    static void ScheduleCatalogAssetRebuild()
    {
        if (catalogRebuildScheduled) return;
        catalogRebuildScheduled = true;
        EditorApplication.update += BuildCatalogAssetsWhenIdle;
    }

    static void BuildCatalogAssetsWhenIdle()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        EditorApplication.update -= BuildCatalogAssetsWhenIdle;
        catalogRebuildScheduled = false;

        TextAsset catalogAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(CatalogPath);
        if (!catalogAsset) return;
        if (CatalogModelsNeedOrganization(catalogAsset))
        {
            if (!SessionState.GetBool(OrganizeAttemptSessionKey, false))
            {
                SessionState.SetBool(OrganizeAttemptSessionKey, true);
                OrganizeCatalogModels();
            }
            return;
        }
        if (CatalogAssetsNeedRebuild(catalogAsset)) BuildCatalogAssets();
    }

    static bool CatalogModelsNeedOrganization(TextAsset catalogAsset)
    {
        FighterCatalog.File catalog = JsonUtility.FromJson<FighterCatalog.File>(catalogAsset.text);
        if (catalog == null || catalog.fighters == null || catalog.fighters.Length != 26)
            return false;

        foreach (FighterCatalog.Entry fighter in catalog.fighters)
        {
            if (fighter == null || string.IsNullOrEmpty(fighter.id) ||
                string.IsNullOrEmpty(fighter.faction) || string.IsNullOrEmpty(fighter.model))
                return false;

            string expected = $"{fighter.faction}/{fighter.id}/{fighter.id}{Path.GetExtension(fighter.model)}";
            if (!string.Equals(NormalizeAssetPath(fighter.model), expected, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    static bool CatalogAssetsNeedRebuild(TextAsset catalogAsset)
    {
        FighterCatalog.File catalog = JsonUtility.FromJson<FighterCatalog.File>(catalogAsset.text);
        if (catalog == null || catalog.fighters == null || catalog.fighters.Length != 26) return false;

        foreach (FighterCatalog.Entry fighter in catalog.fighters)
        {
            string modelPath = $"{ModelDirectory}/{fighter.model}";
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (!model || model.GetComponentsInChildren<Renderer>(true).Length == 0)
            {
                string lastMissingModel = SessionState.GetString(MissingCatalogModelSessionKey, string.Empty);
                if (!string.Equals(lastMissingModel, modelPath, StringComparison.Ordinal))
                {
                    Debug.LogWarning($"Skipping automatic fighter asset rebuild until this model imports as a renderable GameObject: {modelPath}");
                    SessionState.SetString(MissingCatalogModelSessionKey, modelPath);
                }
                return false;
            }
        }
        SessionState.SetString(MissingCatalogModelSessionKey, string.Empty);

        foreach (FighterCatalog.Entry fighter in catalog.fighters)
        {
            string modelPath = $"{ModelDirectory}/{fighter.model}";
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            string prefabPath = $"{PrefabDirectory}/{fighter.id}.prefab";
            string dataPath = $"{DataDirectory}/{fighter.id}.asset";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            FighterData data = AssetDatabase.LoadAssetAtPath<FighterData>(dataPath);
            if (!model || !prefab || !data ||
                data.ModelPrefab != prefab ||
                Array.IndexOf(AssetDatabase.GetDependencies(prefabPath, true), modelPath) < 0)
                return true;
            if (fighter.isYamato && YamatoPrefabNeedsRebuild(prefab, data, model,
                AssetDatabase.GetAssetDependencyHash(YamatoConfigPath).ToString()))
                return true;
        }
        return false;
    }

    static bool YamatoPrefabNeedsRebuild(GameObject prefab, FighterData data, GameObject model,
        string yamatoConfigHash)
    {
        YamatoWeaponController controller = prefab.GetComponent<YamatoWeaponController>();
        Transform modelRoot = prefab.transform.Find("ModelRoot");
        Transform modelMesh = modelRoot ? modelRoot.Find("FighterMesh") : null;
        Bounds importedBounds = GetLocalBounds(model);
        float expectedScale = YamatoModelLength /
            Mathf.Max(importedBounds.size.x, importedBounds.size.y, importedBounds.size.z, .01f);
        if (!controller || controller.MountConfigHash != yamatoConfigHash || !data.IsYamato ||
            Mathf.Abs(data.MaxHP - 114514f) > .01f || Mathf.Abs(data.MaxSpeed - 100f) > .01f ||
            Mathf.Abs(data.MinSpeed) > .01f || data.InvertCameraVertical ||
            Vector3.Angle(data.ModelForward, Vector3.forward) > .1f ||
            Vector3.Angle(data.ModelUp, Vector3.up) > .1f ||
            Quaternion.Angle(data.ModelCorrection, Quaternion.identity) > .1f ||
            !modelRoot || Quaternion.Angle(modelRoot.localRotation, Quaternion.identity) > .1f ||
            Vector3.Distance(modelRoot.localScale, Vector3.one * expectedScale) > .001f ||
            !modelMesh || Quaternion.Angle(modelMesh.localRotation, Quaternion.identity) > .1f ||
            Vector3.Distance(modelMesh.localScale, model.transform.localScale) > .001f)
            return true;

        for (int i = 0; i < 9; i++)
            if (!prefab.transform.Find($"WeaponPoints/Yamato/MainGunMuzzle_{i}")) return true;
        for (int i = 0; i < 24; i++)
            if (!prefab.transform.Find($"WeaponPoints/Yamato/AAMuzzle_{i}")) return true;
        if (!prefab.transform.Find("WeaponPoints/Yamato/BowMuzzle")) return true;

        Transform collider = prefab.transform.Find("Colliders/Yamato Hull Collider");
        BoxCollider hull = collider ? collider.GetComponent<BoxCollider>() : null;
        return !hull || Mathf.Max(hull.size.x, hull.size.y, hull.size.z) < YamatoModelLength * .9f;
    }
}
