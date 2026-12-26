using UnityEngine;
using UnityEngine.InputSystem;

public sealed class FighterPreviewController : MonoBehaviour
{
    const int PreviewLayer = 30;
    const int TextureWidth = 768;
    const int TextureHeight = 512;

    Camera previewCamera;
    RenderTexture previewTexture;
    GameObject previewRoot;
    int displayedIndex = -1;
    float baseDistance = 60;
    float zoom = 1;
    float rotationVelocity;
    bool dragging;
    Vector2 previousMouse;
    float transition = 1;

    public RenderTexture Texture => previewTexture;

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
        previewCamera.backgroundColor = new Color(.035f, .075f, .12f, 1);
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
        if (GameManager.I == null || GameManager.I.Current != GameManager.State.AircraftSelect)
        {
            if (previewRoot) Destroy(previewRoot);
            previewRoot = null;
            displayedIndex = -1;
            dragging = false;
            return;
        }

        int selected = GameManager.I.AircraftIndex;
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
        if (previewRoot) Destroy(previewRoot);
        displayedIndex = index;
        FighterData fighter = GameManager.I.Fighters[index];
        if (!fighter.ModelPrefab)
        {
            Debug.LogError($"Fighter '{fighter.Id}' has no model prefab assigned.", fighter);
            return;
        }

        previewRoot = Instantiate(fighter.ModelPrefab, transform);
        previewRoot.name = fighter.Id + " Preview";
        SetLayerRecursively(previewRoot, PreviewLayer);
        Transform modelRoot = previewRoot.transform.Find("ModelRoot");
        if (modelRoot)
            ModelLoader.Fit(previewRoot.transform, modelRoot,
                AircraftSpecs.ModelRotation(fighter.Id), AircraftSpecs.ModelSize);
        previewRoot.transform.localPosition = Vector3.zero;
        previewRoot.transform.localRotation = Quaternion.Euler(0, 25, 0);
        previewRoot.transform.localScale = Vector3.one * .92f;
        transition = 0;
        dragging = false;

        Bounds bounds = GetRendererBounds(previewRoot);
        baseDistance = Mathf.Max(bounds.size.magnitude * 1.8f, 8);
        previewCamera.transform.position = bounds.center + new Vector3(0, bounds.extents.y * .45f, -baseDistance * zoom);
        previewCamera.transform.LookAt(bounds.center);
        previewCamera.farClipPlane = baseDistance * 4 + bounds.size.magnitude;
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
        if (previewCamera) Destroy(previewCamera.gameObject);
        if (previewRoot) Destroy(previewRoot);
    }
}
