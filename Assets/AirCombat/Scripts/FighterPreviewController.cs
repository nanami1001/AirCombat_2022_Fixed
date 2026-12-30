using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class FighterPreviewController : MonoBehaviour
{
    const int PreviewLayer = 30;
    const int TextureWidth = 768;
    const int TextureHeight = 512;
    const int ShowcaseWidth = 512;
    const int ShowcaseHeight = 320;

    Camera previewCamera;
    RenderTexture previewTexture;
    readonly Dictionary<string, RenderTexture> thumbnails = new Dictionary<string, RenderTexture>();
    readonly Dictionary<string, RenderTexture> showcaseTextures = new Dictionary<string, RenderTexture>();
    GameObject previewRoot;
    // F14WingSweep 隨 Model_fixed 提供；用名稱取得型別，模型資源不在時專案仍可編譯
    static readonly System.Type F14SweepType = System.Type.GetType("F14WingSweep, Assembly-CSharp");
    static readonly Color SelectionBackground = new Color(.035f, .075f, .12f, 1);
    Component f14Sweep;
    bool f14WingsSwept = true;
    int displayedIndex = -1;
    float baseDistance = 60;
    float zoom = 1;
    float rotationVelocity;
    bool dragging;
    bool missingBattleFighterLogged;
    Vector2 previousMouse;
    float transition = 1;

    public RenderTexture Texture => previewTexture;
    public bool CanToggleF14Wings => f14Sweep;
    public bool F14WingsSwept => f14WingsSwept;
    public bool HasPreview => previewRoot;

    public void PrepareSelectionPreview()
    {
        if (GameManager.I && GameManager.I.Current == GameManager.State.AircraftSelect &&
            displayedIndex != GameManager.I.AircraftIndex)
            ShowFighter(GameManager.I.AircraftIndex);
    }

    public RenderTexture GetThumbnail(FighterData fighter)
    {
        if (!fighter || !fighter.ModelPrefab) return null;
        RenderTexture texture;
        if (thumbnails.TryGetValue(fighter.Id, out texture) && texture) return texture;

        texture = new RenderTexture(256, 160, 16, RenderTextureFormat.ARGB32)
        {
            name = "Fighter Thumbnail " + fighter.Id,
            useMipMap = false,
            autoGenerateMips = false
        };
        // 大預覽與縮圖在同一圖層、同一位置，拍縮圖時要先隱藏
        bool previewWasActive = previewRoot && previewRoot.activeSelf;
        if (previewWasActive) previewRoot.SetActive(false);
        previewCamera.backgroundColor = SelectionBackground;
        GameObject model = Instantiate(fighter.ModelPrefab, transform);
        model.name = fighter.Id + " Thumbnail";
        SetLayerRecursively(model, PreviewLayer);
        foreach (Behaviour behaviour in model.GetComponentsInChildren<Behaviour>(true))
            behaviour.enabled = false;

        Transform modelRoot = model.transform.Find("ModelRoot");
        if (modelRoot)
            ModelLoader.Fit(model.transform, modelRoot, fighter.ModelCorrection,
                AircraftSpecs.ModelSizeFor(fighter));
        model.transform.localRotation = Quaternion.Euler(0, 25, 0);

        Bounds bounds = GetRendererBounds(model);
        float distance = Mathf.Max(bounds.size.magnitude * 1.8f, 8);
        RenderTexture previousTexture = previewCamera.targetTexture;
        Vector3 previousPosition = previewCamera.transform.position;
        Quaternion previousRotation = previewCamera.transform.rotation;
        float previousFarClip = previewCamera.farClipPlane;
        previewCamera.targetTexture = texture;
        previewCamera.transform.position = bounds.center + new Vector3(0, bounds.extents.y * .45f, -distance);
        previewCamera.transform.LookAt(bounds.center);
        previewCamera.farClipPlane = distance * 4 + bounds.size.magnitude;
        previewCamera.Render();
        previewCamera.targetTexture = previousTexture;
        previewCamera.transform.SetPositionAndRotation(previousPosition, previousRotation);
        previewCamera.farClipPlane = previousFarClip;
        model.SetActive(false);
        Destroy(model);
        if (previewWasActive) previewRoot.SetActive(true);
        thumbnails[fighter.Id] = texture;
        return texture;
    }

    public RenderTexture GetShowcaseTexture(FighterData fighter)
    {
        if (!fighter || !fighter.ModelPrefab) return null;
        RenderTexture texture;
        if (showcaseTextures.TryGetValue(fighter.Id, out texture) && texture) return texture;

        texture = new RenderTexture(ShowcaseWidth, ShowcaseHeight, 16, RenderTextureFormat.ARGB32)
        {
            name = "Fighter Showcase " + fighter.Id,
            useMipMap = false,
            autoGenerateMips = false
        };
        bool previewWasActive = previewRoot && previewRoot.activeSelf;
        if (previewWasActive) previewRoot.SetActive(false);
        GameObject model = Instantiate(fighter.ModelPrefab, transform);
        model.name = fighter.Id + " Showcase";
        SetLayerRecursively(model, PreviewLayer);
        foreach (Behaviour behaviour in model.GetComponentsInChildren<Behaviour>(true))
            behaviour.enabled = false;
        foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (ParticleSystem particles in model.GetComponentsInChildren<ParticleSystem>(true))
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        Transform modelRoot = model.transform.Find("ModelRoot");
        if (modelRoot)
            ModelLoader.Fit(model.transform, modelRoot, fighter.ModelCorrection,
                AircraftSpecs.ModelSizeFor(fighter));
        model.transform.localRotation = Quaternion.Euler(0, 130, 0);

        Bounds bounds = GetRendererBounds(model);
        float distance = Mathf.Max(bounds.size.magnitude * 1.8f, 8);
        RenderTexture previousTexture = previewCamera.targetTexture;
        Vector3 previousPosition = previewCamera.transform.position;
        Quaternion previousRotation = previewCamera.transform.rotation;
        float previousFarClip = previewCamera.farClipPlane;
        Color previousBackground = previewCamera.backgroundColor;
        previewCamera.targetTexture = texture;
        previewCamera.backgroundColor = SelectionBackground;
        previewCamera.transform.position = bounds.center + new Vector3(0, bounds.extents.y * .4f, -distance);
        previewCamera.transform.LookAt(bounds.center);
        previewCamera.farClipPlane = distance * 4 + bounds.size.magnitude;
        previewCamera.Render();
        previewCamera.targetTexture = previousTexture;
        previewCamera.transform.SetPositionAndRotation(previousPosition, previousRotation);
        previewCamera.farClipPlane = previousFarClip;
        previewCamera.backgroundColor = previousBackground;
        model.SetActive(false);
        Destroy(model);
        if (previewWasActive) previewRoot.SetActive(true);
        showcaseTextures[fighter.Id] = texture;
        return texture;
    }

    void Awake()
    {
        previewTexture = new RenderTexture(TextureWidth, TextureHeight, 16, RenderTextureFormat.ARGB32)
        {
            name = "Fighter Preview",
            useMipMap = false,
            autoGenerateMips = false
        };
        previewCamera = new GameObject("Fighter Preview Camera").AddComponent<Camera>();
        previewCamera.transform.SetParent(transform, false);
        previewCamera.enabled = false;
        previewCamera.targetTexture = previewTexture;
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = SelectionBackground;
        // 保留 RenderTexture 的 Alpha 通道（HDR 緩衝在部分平台沒有 Alpha）
        previewCamera.allowHDR = false;
        previewCamera.allowMSAA = false;
        previewCamera.renderingPath = RenderingPath.Forward;
        previewCamera.cullingMask = 1 << PreviewLayer;
        previewCamera.fieldOfView = 32;
        previewCamera.nearClipPlane = .1f;
        previewCamera.farClipPlane = 5000;

        CreatePreviewLight("Preview Key Light", new Vector3(-4, 8, -8), 1.2f);
        CreatePreviewLight("Preview Fill Light", new Vector3(5, 2, 4), .65f);
    }

    void CreatePreviewLight(string lightName, Vector3 direction, float intensity)
    {
        Light light = new GameObject(lightName).AddComponent<Light>();
        light.transform.SetParent(transform, false);
        light.transform.rotation = Quaternion.LookRotation(direction.normalized);
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.cullingMask = 1 << PreviewLayer;
    }

    void Update()
    {
        if (GameManager.I && GameManager.I.Current == GameManager.State.AircraftSelect &&
            GameManager.I.HasIntegratedFighterSelector)
        {
            DestroyPreviewRoot();
            displayedIndex = -1;
            dragging = false;
            return;
        }

        if (GameManager.I == null || (GameManager.I.Current != GameManager.State.AircraftSelect &&
            GameManager.I.Current != GameManager.State.Over))
        {
            DestroyPreviewRoot();
            displayedIndex = -1;
            missingBattleFighterLogged = false;
            dragging = false;
            return;
        }

        FighterData[] fighters = GameManager.I.Fighters;
        if (fighters.Length == 0)
        {
            DestroyPreviewRoot();
            displayedIndex = -1;
            return;
        }

        // 勝敗畫面透明清除，讓結算背景透出；選機畫面維持原本底色
        bool isResult = GameManager.I.Current == GameManager.State.Over;
        previewCamera.backgroundColor = isResult ? Color.clear : SelectionBackground;
        if (isResult) zoom = 1;

        int selected = GameManager.I.AircraftIndex;
        if (GameManager.I.Current == GameManager.State.Over)
        {
            selected = -1;
            for (int i = 0; i < fighters.Length; i++)
            {
                if (fighters[i].Id != GameManager.I.BattleFighterId) continue;
                selected = i;
                break;
            }
            if (selected < 0)
            {
                if (!missingBattleFighterLogged)
                    Debug.LogError($"Results preview cannot find battle fighter ID '{GameManager.I.BattleFighterId}'.");
                missingBattleFighterLogged = true;
                DestroyPreviewRoot();
                displayedIndex = -1;
                previewCamera.Render();
                return;
            }
        }
        missingBattleFighterLogged = false;
        if (selected < 0 || selected >= fighters.Length)
        {
            DestroyPreviewRoot();
            displayedIndex = -1;
            return;
        }
        if (selected != displayedIndex) ShowFighter(selected);
        if (!previewRoot) return;

        if (!dragging)
            previewRoot.transform.Rotate(Vector3.up, 12f * Time.unscaledDeltaTime, Space.World);

        transition = Mathf.MoveTowards(transition, 1, Time.unscaledDeltaTime * 5);
        float size = Mathf.SmoothStep(.92f, 1, transition);
        previewRoot.transform.localScale = Vector3.one * size;
        RenderPreview();
    }

    void ShowFighter(int index)
    {
        DestroyPreviewRoot();
        displayedIndex = index;
        FighterData fighter = GameManager.I.Fighters[index];
        f14Sweep = null;
        f14WingsSwept = true;
        if (!fighter.ModelPrefab)
        {
            string prefabPath = string.IsNullOrEmpty(fighter.PrefabPath)
                ? $"Assets/AirCombat/Resources/Fighters/Prefabs/{fighter.Id}.prefab"
                : fighter.PrefabPath;
            Debug.LogWarning($"Fighter preview is missing ID '{fighter.Id}' at " +
                $"{prefabPath}.", fighter);
            previewCamera.Render();
            return;
        }

        previewRoot = Instantiate(fighter.ModelPrefab, transform);
        previewRoot.name = fighter.Id + " Preview";
        SetLayerRecursively(previewRoot, PreviewLayer);
        Transform modelRoot = previewRoot.transform.Find("ModelRoot");
        if (modelRoot)
            ModelLoader.Fit(previewRoot.transform, modelRoot,
                fighter.ModelCorrection, AircraftSpecs.ModelSizeFor(fighter));
        previewRoot.transform.localPosition = Vector3.zero;
        previewRoot.transform.localRotation = Quaternion.Euler(0, 25, 0);
        previewRoot.transform.localScale = Vector3.one * .92f;
        transition = 0;
        dragging = false;
        if (fighter.Id == "F14")
        {
            if (F14SweepType != null && HasF14WingTransforms(previewRoot.transform))
                f14Sweep = previewRoot.AddComponent(F14SweepType);
            else
            {
                string prefabPath = string.IsNullOrEmpty(fighter.PrefabPath)
                    ? $"Assets/AirCombat/Resources/Fighters/Prefabs/{fighter.Id}.prefab"
                    : fighter.PrefabPath;
                Debug.LogError($"F-14 preview ID '{fighter.Id}' at " +
                    $"{prefabPath} " +
                    "needs the F14WingSweep script and Wing_L / Wing_R transforms.", fighter);
            }
        }

        Bounds bounds = GetRendererBounds(previewRoot);
        baseDistance = Mathf.Max(bounds.size.magnitude * 1.8f, 8);
        previewCamera.transform.position = bounds.center + new Vector3(0, bounds.extents.y * .45f, -baseDistance * zoom);
        previewCamera.transform.LookAt(bounds.center);
        previewCamera.farClipPlane = baseDistance * 4 + bounds.size.magnitude;
    }

    void DestroyPreviewRoot()
    {
        if (previewRoot)
        {
            previewRoot.SetActive(false);
            Destroy(previewRoot);
        }
        previewRoot = null;
        f14Sweep = null;
    }

    public bool ToggleF14Wings()
    {
        if (!f14Sweep) return false;
        f14WingsSwept = !f14WingsSwept;
        f14Sweep.SendMessage("SetSwept", f14WingsSwept);
        return true;
    }

    static bool HasF14WingTransforms(Transform root)
    {
        bool left = false, right = false;
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == "Wing_L") left = true;
            else if (child.name == "Wing_R") right = true;
        }
        return left && right;
    }

    static Bounds GetRendererBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.one * 10);
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    static void SetLayerRecursively(GameObject root, int layer)
    {
        root.layer = layer;
        foreach (Transform child in root.transform) SetLayerRecursively(child.gameObject, layer);
    }

    void RenderPreview()
    {
        if (!previewCamera || !previewRoot) return;
        Bounds bounds = GetRendererBounds(previewRoot);
        Vector3 offset = new Vector3(0, bounds.extents.y * .45f, -baseDistance * zoom);
        previewCamera.transform.position = bounds.center + offset;
        previewCamera.transform.LookAt(bounds.center);
        previewCamera.Render();
    }

    public void Draw(Rect rect)
    {
        if (!previewTexture || GameManager.I.Current != GameManager.State.AircraftSelect) return;

        GUI.Box(rect, GUIContent.none);
        GUI.DrawTexture(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4),
            previewTexture, ScaleMode.ScaleToFit, false);

        Event current = Event.current;
        if (current.type == EventType.MouseDown && current.button == 0 && rect.Contains(current.mousePosition))
        {
            dragging = true;
            previousMouse = current.mousePosition;
            current.Use();
        }
        else if (current.type == EventType.MouseDrag && dragging)
        {
            Vector2 delta = current.mousePosition - previousMouse;
            previousMouse = current.mousePosition;
            if (previewRoot)
            {
                previewRoot.transform.Rotate(Vector3.up, -delta.x * .45f, Space.World);
                previewRoot.transform.Rotate(Vector3.right, delta.y * .45f, Space.Self);
            }
            current.Use();
        }
        else if (current.type == EventType.MouseUp && dragging)
        {
            dragging = false;
            current.Use();
        }
        else if (current.type == EventType.ScrollWheel && rect.Contains(current.mousePosition))
        {
            zoom = Mathf.Clamp(zoom * (1 + current.delta.y * .05f), .85f, 1.35f);
            current.Use();
        }
    }

    void OnDestroy()
    {
        if (previewTexture)
        {
            previewTexture.Release();
            Destroy(previewTexture);
        }
        foreach (RenderTexture thumbnail in thumbnails.Values)
        {
            if (!thumbnail) continue;
            thumbnail.Release();
            Destroy(thumbnail);
        }
        foreach (RenderTexture texture in showcaseTextures.Values)
        {
            if (!texture) continue;
            texture.Release();
            Destroy(texture);
        }
        if (previewCamera) Destroy(previewCamera.gameObject);
        DestroyPreviewRoot();
    }
}
