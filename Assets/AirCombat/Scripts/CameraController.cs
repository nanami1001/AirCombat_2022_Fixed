using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class CameraController : MonoBehaviour
{
    const float StandardFarClipPlane = 6000f;
    const float YamatoFarClipPlane = 10000f;
    const float YamatoDistance = 220f;
    const float YamatoHeight = 48f;

    public Transform target;
    public float distance = 24, height = 6, smooth = 8, sensitivity = .12f;
    public bool invertY;
    public float FieldOfViewOffset { get; set; }
    Vector2 look; float idle;
    Quaternion follow, positionFollow;
    Camera view;

    [Tooltip("機動中段拉近後的水平距離")]
    public float closeDistance = 14, closeHeight = 3.5f;
    ManeuverController maneuvers;
    AircraftController targetAircraft;
    float standardDistance, standardHeight, standardFarClip;
    bool holding;
    float heldYaw, heldDistance, heldHeight;
    float standardNearClip;
    float standardFieldOfView;
    Vector2 headLook, headLookTarget;
    const float HeadLookSmoothing = 25f;
    float shakeRemaining, shakeStrength;
    Vector3 previousAircraftVelocity;
    float previousVelocityTime;
    Transform rendererTarget;
    readonly List<Renderer> hiddenAircraftRenderers = new List<Renderer>();
    readonly List<bool> rendererVisibility = new List<bool>();
    Transform cockpitRoot;
    Transform cockpitAnchor;
    Transform cockpitModel;

    // 第一人稱：不再使用固定的 WaspEye 座標。
    // 優先使用戰機自己的 CockpitAnchor；若沒有，依 FighterData 自動建立。
    static readonly Vector3 CockpitEyeInBounds = new Vector3(.5f, .665f, .46f);
    const float CockpitWidth = 1.5f;
    const float CockpitForwardOffset = .5f;
    const float FirstPersonFov = 70f;
    const float FirstPersonPitch = 8f;
    const string WaspCockpitResource =
        "Cockpit/WaspInterdictor/a7f8e300a664408d9c98dfda43b230f7";

    public bool IsFirstPerson { get; private set; }
    public bool ScreenShakeEnabled { get; set; } = true;
    public bool GForceEffectEnabled { get; set; } = true;
    public float GLoad { get; private set; } = 1f;
    public Ray CenterAimRay { get; private set; }
    public bool HasCenterAimRay { get; private set; }

    void OnDisable()
    {
        holding = false;
        IsFirstPerson = false;
        RestoreAircraftRenderers();
        if (view) view.nearClipPlane = standardNearClip;
        if (cockpitRoot) cockpitRoot.gameObject.SetActive(false);
        cockpitAnchor = null;
    }

    void Awake()
    {
        view = GetComponent<Camera>();
        standardDistance = distance;
        standardHeight = height;
        standardFarClip = view ? view.farClipPlane : StandardFarClipPlane;
        standardNearClip = view ? view.nearClipPlane : .3f;
        standardFieldOfView = view ? view.fieldOfView : 60f;
    }

    void Start()
    {
        if (target)
        {
            follow = target.rotation;
            positionFollow = ChasePositionRotation();
        }
    }

    public void ConfigureForAircraft(FighterData fighter)
    {
        bool yamato = fighter && fighter.IsYamato;
        distance = yamato ? YamatoDistance : standardDistance;
        height = yamato ? YamatoHeight : standardHeight;
        if (view)
            view.farClipPlane = Mathf.Max(standardFarClip,
                yamato ? YamatoFarClipPlane : StandardFarClipPlane);
    }

    void LateUpdate()
    {
        if (!target)
        {
            HasCenterAimRay = false;
            return;
        }
        if (!targetAircraft || targetAircraft.transform != target)
        {
            targetAircraft = target.GetComponent<AircraftController>();
            cockpitAnchor = target ? target.Find("CockpitAnchor") : null;
            if (cockpitRoot && cockpitRoot.parent != cockpitAnchor && cockpitAnchor)
                cockpitRoot.SetParent(cockpitAnchor, false);
        }
        UpdateGLoad();
        UpdateAircraftVisibility();
        GameManager game = GameManager.I;
        if (Keyboard.current != null && game &&
            (game.Current == GameManager.State.Countdown || game.Current == GameManager.State.Playing) &&
            Keyboard.current.vKey.wasPressedThisFrame)
            ToggleFirstPerson();
        if (IsFirstPerson)
        {
            UpdateFirstPersonView();
            return;
        }
        // 視角固定：不隨速度或 G 力縮放，只保留機動技的視角偏移
        if (view)
            view.fieldOfView = standardFieldOfView + FieldOfViewOffset;
        if (!maneuvers || maneuvers.transform != target) maneuvers = target.GetComponent<ManeuverController>();
        if (maneuvers && maneuvers.InputLocked)
        {
            ManeuverCamera(maneuvers.ManeuverProgress);
            positionFollow = ChasePositionRotation();
            CaptureCenterAimRay();
            return;
        }
        holding = false;
        if (GameManager.I.CanFight && Mouse.current != null)
        {
            Vector2 d = Mouse.current.delta.ReadValue();
            idle = d.sqrMagnitude > 1 ? 0 : idle + Time.deltaTime;
            float horizontalLimit = targetAircraft && targetAircraft.IsYamato ? 360f : 150f;
            float verticalLimit = targetAircraft && targetAircraft.IsYamato ? 80f : 60f;
            look.x = Mathf.Clamp(look.x + d.x * sensitivity, -horizontalLimit, horizontalLimit);
            bool aircraftVerticalInverted =
                targetAircraft != null && targetAircraft.InvertCameraVertical;
            bool verticalInverted = invertY ^ aircraftVerticalInverted;
            // Quaternion.Euler 的正 X 旋轉會讓視線向下，因此要反轉滑鼠 Y
            // 才能讓滑鼠上移對應「抬頭」，並保留反轉垂直軸設定的語意。
            float verticalDirection = verticalInverted ? 1f : -1f;
            look.y = Mathf.Clamp(look.y + d.y * sensitivity * verticalDirection,
                -verticalLimit, verticalLimit);
            if (idle > 1) look = Vector2.Lerp(look, Vector2.zero, 4 * Time.deltaTime);
        }
        follow = Quaternion.Slerp(follow, ChaseRotation(), smooth * Time.deltaTime);
        positionFollow = Quaternion.Slerp(positionFollow, ChasePositionRotation(),
            smooth * Time.deltaTime);
        var positionRotation = positionFollow * Quaternion.Euler(look.y, look.x, 0);
        // 鏡頭與戰機的相對位置固定，戰機停在畫面上的同一點
        Vector3 cameraPosition = target.position +
            positionRotation * new Vector3(0, height, -distance);
        // v1.6 keeps the aircraft in the lower part of the frame. Looking at
        // the aircraft itself recenters it and defeats the requested chase view.
        transform.SetPositionAndRotation(cameraPosition, positionRotation);
        CaptureCenterAimRay();
        ApplyShake();
    }

    public void ToggleFirstPerson()
    {
        SetFirstPerson(!IsFirstPerson);
    }

    public void SetFirstPerson(bool enabled)
    {
        if (IsFirstPerson == enabled) return;
        IsFirstPerson = enabled;
        headLook = headLookTarget = Vector2.zero;
        if (enabled) EnsureCockpitAnchor();
        if (view) view.nearClipPlane = enabled ? .05f : standardNearClip;
        if (enabled)
        {
            if (!cockpitRoot) CreateCockpit();
            if (cockpitRoot) cockpitRoot.gameObject.SetActive(true);
        }
        else if (cockpitRoot)
            cockpitRoot.gameObject.SetActive(false);
        RestoreAircraftRenderers();
        rendererTarget = null;
        UpdateAircraftVisibility();
    }

    void UpdateAircraftVisibility()
    {
        if (rendererTarget == target) return;
        RestoreAircraftRenderers();
        rendererTarget = target;
        if (!IsFirstPerson || !rendererTarget) return;
        foreach (Renderer renderer in rendererTarget.GetComponentsInChildren<Renderer>(true))
        {
            if (cockpitRoot && renderer.transform.IsChildOf(cockpitRoot)) continue;
            hiddenAircraftRenderers.Add(renderer);
            rendererVisibility.Add(renderer.enabled);
            renderer.enabled = false;
        }
    }

    void RestoreAircraftRenderers()
    {
        for (int i = 0; i < hiddenAircraftRenderers.Count; i++)
            if (hiddenAircraftRenderers[i])
                hiddenAircraftRenderers[i].enabled = rendererVisibility[i];
        hiddenAircraftRenderers.Clear();
        rendererVisibility.Clear();
    }

    void UpdateFirstPersonView()
    {
        if (view)
        {
            view.nearClipPlane = .05f;
            view.fieldOfView = FirstPersonFov + FieldOfViewOffset;
        }
        Mouse mouse = Mouse.current;
        bool canLook = GameManager.I && !GameManager.I.Paused && !GameManager.I.NetworkMenuOpen &&
            (GameManager.I.Current == GameManager.State.Countdown ||
             GameManager.I.Current == GameManager.State.Playing);
        if (mouse != null && canLook)
        {
            // 視角停在玩家看的位置；按滑鼠中鍵回到正前方
            if (mouse.middleButton.wasPressedThisFrame)
                headLookTarget = Vector2.zero;
            Vector2 delta = mouse.delta.ReadValue() * sensitivity;
            headLookTarget.x = Mathf.Clamp(headLookTarget.x + delta.x, -180f, 180f);
            bool yamato = targetAircraft && targetAircraft.IsYamato;
            bool verticalInverted = invertY ^
                (yamato && targetAircraft.InvertCameraVertical);
            float verticalDirection = verticalInverted ? 1f : -1f;
            headLookTarget.y = Mathf.Clamp(headLookTarget.y + delta.y * verticalDirection, -80f, 80f);
        }
        headLook = Vector2.Lerp(headLook, headLookTarget,
            1f - Mathf.Exp(-HeadLookSmoothing * Time.deltaTime));

        EnsureCockpitAnchor();
        Vector3 eye = cockpitAnchor ? cockpitAnchor.position : target.position;
        Quaternion aircraftRotation = cockpitAnchor ? cockpitAnchor.rotation : target.rotation;
        Quaternion rotation = aircraftRotation *
            Quaternion.Euler(FirstPersonPitch + headLook.y, headLook.x, 0);
        transform.SetPositionAndRotation(eye, rotation);
        if (cockpitRoot && cockpitAnchor)
        {
            // 駕駛艙跟著戰機姿態走，不跟著滑鼠頭部視角旋轉。
            if (cockpitRoot.parent != cockpitAnchor)
                cockpitRoot.SetParent(cockpitAnchor, false);
            cockpitRoot.localPosition = Vector3.zero;
            cockpitRoot.localRotation = Quaternion.identity;
            cockpitRoot.localScale = Vector3.one;
            ApplyCockpitTuning();
        }
        CaptureCenterAimRay();
        ApplyShake();
    }

    void CaptureCenterAimRay()
    {
        HasCenterAimRay = view && targetAircraft && targetAircraft.IsYamato;
        if (HasCenterAimRay)
            CenterAimRay = view.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
    }

    public void AddShake(float strength, float duration)
    {
        if (IsFirstPerson || !ScreenShakeEnabled) return;
        shakeStrength = Mathf.Max(shakeStrength, strength);
        shakeRemaining = Mathf.Max(shakeRemaining, duration);
    }

    void UpdateGLoad()
    {
        if (!targetAircraft)
        {
            GLoad = 1f;
            previousVelocityTime = 0;
            return;
        }
        float now = Time.unscaledTime;
        if (previousVelocityTime > 0)
        {
            float delta = Mathf.Max(.001f, now - previousVelocityTime);
            Vector3 acceleration = (targetAircraft.Velocity - previousAircraftVelocity) / delta;
            GLoad = Mathf.Clamp(1f +
                Vector3.Dot(acceleration, targetAircraft.transform.up) / 9.81f, -9f, 9f);
        }
        previousAircraftVelocity = targetAircraft.Velocity;
        previousVelocityTime = now;
    }

    void ApplyShake()
    {
        if (!ScreenShakeEnabled || shakeRemaining <= 0) return;
        float fade = Mathf.Clamp01(shakeRemaining / .2f);
        transform.position += Random.insideUnitSphere * shakeStrength * fade;
        shakeRemaining = Mathf.Max(0, shakeRemaining - Time.unscaledDeltaTime);
        if (shakeRemaining <= 0) shakeStrength = 0;
    }

    void EnsureCockpitAnchor()
    {
        if (!target) return;

        if (cockpitAnchor && cockpitAnchor.IsChildOf(target))
            return;

        cockpitAnchor = target.Find("CockpitAnchor");
        if (!cockpitAnchor)
        {
            cockpitAnchor = new GameObject("CockpitAnchor").transform;
            cockpitAnchor.SetParent(target, false);
            FighterData data = targetAircraft ? targetAircraft.Data : null;
            Vector3 anchorPosition = data
                ? data.CockpitLocalPosition
                : new Vector3(0f, 1.65f, .75f);
            anchorPosition.z += CockpitForwardOffset;
            cockpitAnchor.localPosition = anchorPosition;
            cockpitAnchor.localRotation = data
                ? Quaternion.Euler(data.CockpitLocalEuler)
                : Quaternion.identity;
        }

        if (!cockpitRoot) CreateCockpit();
        if (!cockpitRoot) return;

        if (cockpitRoot.parent != cockpitAnchor)
            cockpitRoot.SetParent(cockpitAnchor, false);
        cockpitRoot.localPosition = Vector3.zero;
        cockpitRoot.localRotation = Quaternion.identity;
        cockpitRoot.localScale = Vector3.one;
    }

    void CreateCockpit()
    {
        var rootObject = new GameObject("First Person Cockpit");
        cockpitRoot = rootObject.transform;
        cockpitRoot.SetParent(cockpitAnchor ? cockpitAnchor : transform, false);

        FighterData data = targetAircraft ? targetAircraft.Data : null;

        GameObject waspPrefab = Resources.Load<GameObject>(WaspCockpitResource);
        if (!waspPrefab)
            waspPrefab = Resources.Load<GameObject>("CockpitWasp");
        if (waspPrefab)
        {
            GameObject wasp = Instantiate(waspPrefab, cockpitRoot);
            wasp.name = "Generic First Person Cockpit";
            cockpitModel = wasp.transform;
            wasp.transform.localPosition = data ? data.CockpitModelLocalPosition : Vector3.zero;
            wasp.transform.localRotation = data
                ? Quaternion.Euler(data.CockpitModelLocalEuler)
                : Quaternion.identity;
            wasp.transform.localScale = Vector3.one;
            foreach (Collider collider in wasp.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            Renderer[] cockpitRenderers = wasp.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in cockpitRenderers)
            {
                renderer.enabled = true;
                renderer.gameObject.layer = gameObject.layer;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            RemoveObstructiveCanopyGeometry(wasp);
            if (cockpitRenderers.Length > 0)
            {
                List<Renderer> visibleRenderers = new List<Renderer>();
                foreach (Renderer renderer in cockpitRenderers)
                    if (renderer.enabled) visibleRenderers.Add(renderer);
                if (visibleRenderers.Count == 0) return;
                Bounds bounds = visibleRenderers[0].bounds;
                for (int i = 1; i < visibleRenderers.Count; i++)
                    bounds.Encapsulate(visibleRenderers[i].bounds);
                float scale = CockpitWidth / Mathf.Max(.001f, bounds.size.x);
                Vector3 eyeWorld = bounds.min + Vector3.Scale(bounds.size, CockpitEyeInBounds);
                Vector3 eye = cockpitRoot.InverseTransformPoint(eyeWorld);
                wasp.transform.localScale = Vector3.one * scale;
                wasp.transform.localPosition = -eye * scale;
            }
            ApplyCockpitColors(wasp);
            CreateBubbleCanopy();
            return;
        }

        Debug.LogWarning($"Wasp cockpit model '{WaspCockpitResource}' was not imported; using the procedural cockpit fallback.");
        CockpitPart("Dashboard", new Vector3(0, -.72f, 1.05f),
            new Vector3(2.4f, .32f, 1.4f), new Color(.012f, .016f, .02f));
        CockpitPart("Left Canopy Rail", new Vector3(-.92f, .12f, 1.45f),
            new Vector3(.1f, .1f, 2.2f), new Color(.012f, .016f, .02f));
        CockpitPart("Right Canopy Rail", new Vector3(.92f, .12f, 1.45f),
            new Vector3(.1f, .1f, 2.2f), new Color(.012f, .016f, .02f));
        CockpitPart("Canopy Crossbar", new Vector3(0, .85f, 1.55f),
            new Vector3(2f, .09f, 2.2f), new Color(.012f, .016f, .02f));
        CockpitPart("HUD Frame", new Vector3(0, .28f, .72f),
            new Vector3(1.05f, .055f, .07f), new Color(.02f, .62f, .16f));
        CockpitPart("Left Instrument Screen", new Vector3(-.58f, -.47f, .44f),
            new Vector3(.55f, .28f, .025f), new Color(.02f, .62f, .16f));
        CockpitPart("Right Instrument Screen", new Vector3(.58f, -.47f, .44f),
            new Vector3(.55f, .28f, .025f), new Color(.02f, .62f, .16f));
        CreateBubbleCanopy();
    }

    void ApplyCockpitColors(GameObject cockpit)
    {
        Color black = new Color(.012f, .016f, .02f, 1f);
        Color green = new Color(.02f, .62f, .16f, 1f);
        Color canopyGlass = new Color(.03f, .06f, .08f, .10f);
        Shader transparentShader = Resources.Load<Shader>("Shaders/CockpitGlass");
        if (!transparentShader) transparentShader = Shader.Find("Standard");
        foreach (Renderer renderer in cockpit.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.materials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                string id = (renderer.name + " " + material.name).ToLowerInvariant();
                // 氣泡式座艙蓋只有玻璃材質透明；座艙框架、邊條與其他
                // canopy 結構維持黑／綠實色，不因父節點名稱而整批透明。
                bool glass = id.Contains("glass") || id.Contains("window") ||
                    id.Contains("windshield") || id.Contains("visor") ||
                    id.Contains("transparent");
                bool greenPanel = !glass && (id.Contains("screen") || id.Contains("display") ||
                    id.Contains("hud") || id.Contains("emissive"));
                material.color = glass ? canopyGlass : greenPanel ? green : black;
                if (glass)
                {
                    // Imported FBX materials may use an opaque/custom shader where
                    // _Mode alone has no effect. Use Standard explicitly so the
                    // canopy is actually alpha blended in the first-person view.
                    if (transparentShader) material.shader = transparentShader;
                    SetTransparentGlass(material, canopyGlass.a);
                    if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
                    if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", .85f);
                    material.DisableKeyword("_EMISSION");
                    continue;
                }
                if (greenPanel && material.HasProperty("_EmissionColor"))
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", green * 1.8f);
                }
            }
            renderer.materials = materials;
        }
    }

    static void RemoveObstructiveCanopyGeometry(GameObject cockpit)
    {
        // 艙蓋保留在第一人稱畫面中，改由 ApplyCockpitColors 套用透明玻璃材質。
        // 舊版直接停用 canopy_bow_*，會造成艙蓋模型缺失或只剩錯誤的色塊。
        foreach (Transform child in cockpit.GetComponentsInChildren<Transform>(true))
        {
            if (!child.name.StartsWith("canopy_bow_", System.StringComparison.OrdinalIgnoreCase))
                continue;
            foreach (Renderer renderer in child.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = true;
        }
    }

    void CreateBubbleCanopy()
    {
        if (!cockpitRoot || cockpitRoot.Find("F16 Bubble Canopy")) return;

        GameObject canopy = new GameObject("F16 Bubble Canopy");
        canopy.transform.SetParent(cockpitRoot, false);
        canopy.transform.localPosition = new Vector3(0f, .22f, .55f);

        const int segments = 48;
        const int rings = 12;
        const float radiusX = 1.55f;
        const float radiusY = .82f;
        const float radiusZ = 1.7f;
        Vector3[] vertices = new Vector3[(rings + 1) * segments];
        int[] triangles = new int[rings * segments * 6];
        for (int ring = 0; ring <= rings; ring++)
        {
            float phi = Mathf.PI * .5f * ring / rings;
            float sinPhi = Mathf.Sin(phi);
            float cosPhi = Mathf.Cos(phi);
            for (int segment = 0; segment < segments; segment++)
            {
                float theta = Mathf.PI * 2f * segment / segments;
                vertices[ring * segments + segment] = new Vector3(
                    Mathf.Cos(theta) * sinPhi * radiusX,
                    cosPhi * radiusY,
                    Mathf.Sin(theta) * sinPhi * radiusZ);
            }
        }
        int triangle = 0;
        for (int ring = 0; ring < rings; ring++)
        {
            for (int segment = 0; segment < segments; segment++)
            {
                int next = (segment + 1) % segments;
                int a = ring * segments + segment;
                int b = ring * segments + next;
                int c = (ring + 1) * segments + segment;
                int d = (ring + 1) * segments + next;
                triangles[triangle++] = a;
                triangles[triangle++] = c;
                triangles[triangle++] = b;
                triangles[triangle++] = b;
                triangles[triangle++] = c;
                triangles[triangle++] = d;
            }
        }

        Mesh mesh = new Mesh { name = "F16 Bubble Canopy Mesh" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        MeshFilter filter = canopy.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = canopy.AddComponent<MeshRenderer>();
        Shader glassShader = Resources.Load<Shader>("Shaders/CockpitGlass");
        if (!glassShader) glassShader = Shader.Find("Standard");
        Material glass = new Material(glassShader);
        glass.name = "F16 Bubble Canopy Glass";
        glass.color = new Color(.008f, .012f, .018f, .12f);
        SetTransparentGlass(glass, .12f);
        if (glass.HasProperty("_Cull")) glass.SetInt("_Cull", 0);
        renderer.sharedMaterial = glass;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.gameObject.layer = gameObject.layer;
    }

    static void SetTransparentGlass(Material material, float alpha)
    {
        if (material.HasProperty("_Mode")) material.SetFloat("_Mode", 3f);
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_SrcBlend"))
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (material.HasProperty("_DstBlend"))
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_ZWrite")) material.SetInt("_ZWrite", 0);
        if (material.HasProperty("_Cull")) material.SetInt("_Cull", 0);
        material.EnableKeyword("_ALPHABLEND_ON");
        material.DisableKeyword("_ALPHATEST_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        Color color = material.color;
        color.a = alpha;
        material.color = color;
        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);
    }

    void ApplyCockpitTuning()
    {
        if (!target || !cockpitAnchor) return;
        FighterData data = targetAircraft ? targetAircraft.Data : null;
        if (data)
        {
            // 只有自動建立的 Anchor 才由資料覆寫；場景手動建立的 Anchor 可直接在 Inspector 微調。
            if (cockpitAnchor.name == "CockpitAnchor")
            {
                // 若 Anchor 沒有手動標記，保留場景值；資料值只用於第一次建立。
            }
            // The model is fitted once in CreateCockpit. Do not overwrite its
            // fitted eye alignment every frame with the raw import defaults.
        }
    }

    void CockpitPart(string name, Vector3 position, Vector3 scale, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        Collider collider = part.GetComponent<Collider>();
        if (collider) Destroy(collider);
        part.transform.SetParent(cockpitRoot, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        Renderer renderer = part.GetComponent<Renderer>();
        renderer.material.color = color;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    // 只帶入部分滾轉，避免畫面暈眩
    Quaternion ChaseRotation() =>
        Quaternion.LookRotation(target.forward, Vector3.Slerp(Vector3.up, target.up, .35f));

    Quaternion ChasePositionRotation()
    {
        Vector3 horizontalForward = Vector3.ProjectOnPlane(target.forward, Vector3.up);
        if (horizontalForward.sqrMagnitude < .0001f)
            horizontalForward = Vector3.ProjectOnPlane(target.up, Vector3.up);
        if (horizontalForward.sqrMagnitude < .0001f)
            horizontalForward = Vector3.forward;
        return Quaternion.LookRotation(horizontalForward.normalized, Vector3.up);
    }

    // 全程對準飛機：前半維持啟動時的視角，中段拉近，最後 1/4 繞回第三人稱
    void ManeuverCamera(float progress)
    {
        if (!holding)
        {
            holding = true;
            Vector3 start = transform.position - target.position;
            heldYaw = Mathf.Atan2(start.x, start.z) * Mathf.Rad2Deg;
            heldDistance = new Vector2(start.x, start.z).magnitude;
            heldHeight = start.y;
            look = Vector2.zero;
        }

        float zoom = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.4f, .6f, progress));
        float back = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.75f, 1f, progress));
        float yaw = heldYaw;
        float range = Mathf.Lerp(heldDistance, closeDistance, zoom);
        float rise = Mathf.Lerp(heldHeight, closeHeight, zoom);

        follow = ChaseRotation();
        Vector3 chase = follow * new Vector3(0, height, -distance);
        yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(chase.x, chase.z) * Mathf.Rad2Deg, back);
        range = Mathf.Lerp(range, new Vector2(chase.x, chase.z).magnitude, back);
        rise = Mathf.Lerp(rise, chase.y, back);

        Vector3 position = target.position +
            Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, range) + Vector3.up * rise;
        Quaternion lookAtPlane = Quaternion.LookRotation(target.position + Vector3.up * height * back - position);
        transform.SetPositionAndRotation(position, Quaternion.Slerp(lookAtPlane, follow, back * back));
    }
}
