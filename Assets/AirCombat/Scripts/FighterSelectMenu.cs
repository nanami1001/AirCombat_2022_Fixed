using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UI = UnityEngine.UI;

namespace FighterSelect
{
    [Serializable] public class FighterData
    {
        public string id, name, faction, country, generation, role, gun, model;
        public int speed, agility, durability, radar, lockKm, lockTargets, payloadKg;
        public float minSpeed;
        public string[] missiles, maneuvers;
        public bool afterburner, canHover, isYamato;
        public float[] nose, up;
    }
    [Serializable] public class FighterList { public FighterData[] fighters; }
    [Serializable] public class FighterModel { public string id; public GameObject prefab; }
    [Serializable] public class FighterEvent : UnityEvent<string> { }

    /// <summary>主遊戲的整合式戰機選擇畫面，資料與出擊流程共用 GameManager。</summary>
    public class FighterSelectMenu : MonoBehaviour
    {
        public TextAsset dataFile;
        public List<FighterModel> models = new List<FighterModel>();
        [Tooltip("留空則使用系統中文字型；手機或 WebGL 請指定含中文的字型")]
        public Font fontOverride;
        public FighterEvent onConfirm;

        public static string SelectedFighterId { get; private set; }
        public static GameObject SelectedPrefab { get; private set; }

        static readonly string[,] Tabs =
        {
            { "US", "美國" }, { "CN", "中國" }, { "RU", "俄羅斯" },
            { "EU", "歐洲" }, { "OT", "其他" }
        };
        static readonly Color Bg = Hex(0x0E141C), Panel = Hex(0x1A2430), PanelOn = Hex(0x25405C),
            Accent = Hex(0x3FA9F5), TextMain = Hex(0xEAF2FA), TextDim = Hex(0x93A7BC);

        FighterData[] fighters;
        readonly Dictionary<string, RenderTexture> thumbs = new Dictionary<string, RenderTexture>();
        readonly Dictionary<string, UI.Image> cardBackgrounds = new Dictionary<string, UI.Image>();
        readonly Dictionary<string, UI.Image> tabButtons = new Dictionary<string, UI.Image>();
        readonly Queue<KeyValuePair<FighterData, RenderTexture>> thumbQueue = new Queue<KeyValuePair<FighterData, RenderTexture>>();
        Font font;
        RectTransform grid;
        UI.ScrollRect scroll;
        UI.Text previewName, previewInfo, sweepLabel;
        UI.Text maneuverLabel, maneuverTooltip;
        UI.Image maneuverTooltipPanel;
        UI.Button sweepButton;
        UI.Button loadoutButton;
        GameObject menuCanvas;
        Coroutine thumbnailRenderer;
        Camera thumbCamera, previewCamera;
        Transform thumbStage, previewStage, previewPivot;
        RenderTexture previewTexture;
        F14WingSweep sweep;
        FighterData selected;

        public void ConfigureForGame(global::FighterData[] gameFighters)
        {
            dataFile = Resources.Load<TextAsset>(global::FighterCatalog.ResourcePath);
            if (!dataFile)
            {
                Debug.LogError("FighterSelectMenu: 找不到 fighters.json。", this);
                enabled = false;
                return;
            }

            models.Clear();
            foreach (global::FighterData fighter in gameFighters)
            {
                if (!fighter) continue;
                models.Add(new FighterModel { id = fighter.Id, prefab = fighter.ModelPrefab });
            }
        }

        void Start()
        {
            if (dataFile == null) { Debug.LogError("FighterSelectMenu: 沒有指定 fighters.json", this); enabled = false; return; }
            FighterList catalog = JsonUtility.FromJson<FighterList>(dataFile.text);
            if (catalog == null || catalog.fighters == null || catalog.fighters.Length == 0)
            {
                Debug.LogError("FighterSelectMenu: fighters.json 格式錯誤或沒有戰機資料。", this);
                enabled = false;
                return;
            }
            fighters = catalog.fighters;
            font = fontOverride != null ? fontOverride : Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft JhengHei", "PingFang TC", "Noto Sans CJK TC", "Arial" }, 24);
            BuildStages();
            BuildUI();
            ShowFaction("US");
            UpdateVisibility();
        }

        void Update()
        {
            UpdateVisibility();
            if (GameManager.I && menuCanvas && !menuCanvas.activeSelf) return;
            if (previewPivot != null) previewPivot.Rotate(0f, 25f * Time.unscaledDeltaTime, 0f, Space.World);
        }

        void UpdateVisibility()
        {
            if (!menuCanvas) return;
            bool visible = !GameManager.I ||
                GameManager.I.Current == GameManager.State.AircraftSelect;
            if (menuCanvas.activeSelf == visible) return;
            menuCanvas.SetActive(visible);
            if (previewCamera) previewCamera.enabled = visible;
            if (visible) EnsureThumbnailRenderer();
        }

        void OnDestroy()
        {
            foreach (var rt in thumbs.Values)
            {
                if (!rt) continue;
                rt.Release();
                Destroy(rt);
            }
            if (previewTexture)
            {
                previewTexture.Release();
                Destroy(previewTexture);
            }
        }

        // ---------------- 3D 預覽 ----------------
        void BuildStages()
        {
            thumbStage = NewStage("ThumbStage", new Vector3(0, -2000, 0), out thumbCamera);
            previewStage = NewStage("PreviewStage", new Vector3(100, -2000, 0), out previewCamera);
            previewTexture = new RenderTexture(768, 512, 16, RenderTextureFormat.ARGB32)
            {
                useMipMap = false,
                autoGenerateMips = false
            };
            previewCamera.targetTexture = previewTexture;
            previewCamera.allowHDR = false;
            previewCamera.allowMSAA = false;
            thumbCamera.enabled = false;
            AddLight(new Vector3(45, -30, 0), 1.1f);
            AddLight(new Vector3(-20, 140, 0), 0.5f);
        }

        Transform NewStage(string stageName, Vector3 position, out Camera cam)
        {
            var stage = new GameObject(stageName).transform;
            stage.SetParent(transform, false);
            stage.position = position;
            cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(stage, false);
            cam.transform.localPosition = new Vector3(0, 1.5f, -3.9f);
            cam.transform.LookAt(position);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 20f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Hex(0x2B3A4C);
            return stage;
        }

        void AddLight(Vector3 euler, float intensity)
        {
            var light = new GameObject("PreviewLight").AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.rotation = Quaternion.Euler(euler);
            light.type = LightType.Directional;
            light.intensity = intensity;
        }

        GameObject Prefab(FighterData f)
        {
            var m = models.Find(x => x.id == f.id);
            return m != null ? m.prefab : null;
        }

        // 依資料中的機頭/上方向轉正，再縮放置中，讓不同比例的模型大小一致
        Transform Spawn(FighterData f, Transform stage, float yaw)
        {
            var prefab = Prefab(f);
            if (prefab == null) return null;
            var pivot = new GameObject(f.id).transform;
            pivot.SetParent(stage, false);
            pivot.gameObject.SetActive(false);
            var holder = new GameObject("Holder").transform;
            holder.SetParent(pivot, false);
            var model = Instantiate(prefab, holder);
            global::FighterData gameFighter = GameManager.I
                ? System.Array.Find(GameManager.I.Fighters, item => item.Id == f.id)
                : null;
            Transform modelRoot = gameFighter ? model.transform.Find("ModelRoot") : null;
            if (modelRoot)
                ModelLoader.Fit(model.transform, modelRoot, gameFighter.ModelCorrection,
                    AircraftSpecs.ModelSizeFor(gameFighter));
            else
                holder.localRotation = Quaternion.Inverse(Quaternion.LookRotation(V(f.nose), V(f.up)));

            foreach (Behaviour behaviour in model.GetComponentsInChildren<Behaviour>(true))
                behaviour.enabled = false;
            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            foreach (ParticleSystem particles in model.GetComponentsInChildren<ParticleSystem>(true))
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                float s = 1.15f / Mathf.Max(b.extents.x, b.extents.y, b.extents.z, 0.0001f);
                Vector3 center = pivot.InverseTransformPoint(b.center);
                holder.localPosition = -center;
                pivot.localScale = Vector3.one * s;
            }
            pivot.localRotation = Quaternion.Euler(0, yaw, 0);
            pivot.gameObject.SetActive(true);
            return pivot;
        }

        void EnsureThumbnailRenderer()
        {
            if (thumbnailRenderer == null && thumbQueue.Count > 0 &&
                (!GameManager.I || GameManager.I.Current == GameManager.State.AircraftSelect))
                thumbnailRenderer = StartCoroutine(RenderThumbnails());
        }

        IEnumerator RenderThumbnails()
        {
            while (thumbQueue.Count > 0)
            {
                if (GameManager.I && GameManager.I.Current != GameManager.State.AircraftSelect)
                {
                    yield return null;
                    continue;
                }
                var job = thumbQueue.Dequeue();
                var pivot = Spawn(job.Key, thumbStage, 130f);
                thumbCamera.targetTexture = job.Value;
                thumbCamera.enabled = true;
                yield return new WaitForEndOfFrame();
                thumbCamera.enabled = false;
                if (pivot != null) { pivot.gameObject.SetActive(false); Destroy(pivot.gameObject); }
                yield return null;
            }
            thumbnailRenderer = null;
        }

        // ---------------- UI ----------------
        void BuildUI()
        {
            if (FindAnyEventSystem() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }

            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(UI.CanvasScaler), typeof(UI.GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            menuCanvas = canvasGo;
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<UI.CanvasScaler>();
            scaler.uiScaleMode = UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.transform;

            Stretch(Box("Background", root, Bg).rectTransform);
            Place(Label(root, "選擇戰機", 40, TextMain, TextAnchor.MiddleLeft).rectTransform, 32, 16, 300, 64);

            for (int i = 0; i < Tabs.GetLength(0); i++)
            {
                string key = Tabs[i, 0];
                var tab = MakeButton(root, key + "  " + Tabs[i, 1], 28, () => ShowFaction(key));
                Place(tab.GetComponent<RectTransform>(), 360 + i * 195, 20, 180, 60);
                tabButtons[key] = tab.GetComponent<UI.Image>();
            }

            // 左側卡片清單
            var view = Box("CardScroll", root, new Color(0, 0, 0, 0.01f));
            view.raycastTarget = true;
            Place(view.rectTransform, 32, 100, 1322, 960);
            view.gameObject.AddComponent<UI.RectMask2D>();
            scroll = view.gameObject.AddComponent<UI.ScrollRect>();
            grid = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            grid.SetParent(view.transform, false);
            grid.anchorMin = new Vector2(0, 1); grid.anchorMax = new Vector2(1, 1); grid.pivot = new Vector2(0.5f, 1);
            grid.offsetMin = grid.offsetMax = Vector2.zero;
            var layout = grid.gameObject.AddComponent<UI.GridLayoutGroup>();
            layout.cellSize = new Vector2(430, 690);
            layout.spacing = new Vector2(16, 16);
            layout.constraint = UI.GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 3;
            grid.gameObject.AddComponent<UI.ContentSizeFitter>().verticalFit = UI.ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = grid;
            scroll.viewport = view.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = UI.ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;

            // 右側大預覽
            var side = Box("PreviewPanel", root, Panel);
            Place(side.rectTransform, 1374, 100, 514, 960);
            var raw = Raw(side.transform, previewTexture);
            Place(raw.rectTransform, 12, 12, 490, 327);
            previewName = Label(side.transform, "", 34, TextMain, TextAnchor.UpperLeft);
            Place(previewName.rectTransform, 20, 355, 474, 90);
            previewInfo = Label(side.transform, "", 24, TextDim, TextAnchor.UpperLeft);
            Place(previewInfo.rectTransform, 20, 450, 474, 220);
            maneuverLabel = Label(side.transform, "", 20, TextMain, TextAnchor.UpperLeft);
            maneuverLabel.raycastTarget = true;
            Place(maneuverLabel.rectTransform, 20, 675, 474, 70);
            maneuverTooltipPanel = Box("Maneuver Tooltip Panel", side.transform, PanelOn);
            maneuverTooltip = Label(maneuverTooltipPanel.transform, "", 18, TextMain, TextAnchor.UpperLeft);
            Place(maneuverTooltip.rectTransform, 8, 8, 458, 144);
            Place(maneuverTooltipPanel.rectTransform, 1380, 130, 474, 160);
            maneuverTooltipPanel.gameObject.SetActive(false);
            AddManeuverTooltipEvents();
            sweepButton = MakeButton(side.transform, "機翼：後掠（按下展開）", 24, ToggleSweep);
            Place(sweepButton.GetComponent<RectTransform>(), 20, 770, 474, 60);
            sweepLabel = sweepButton.GetComponentInChildren<UI.Text>();
            loadoutButton = MakeButton(side.transform, "掛載設定", 26, OpenLoadout);
            Place(loadoutButton.GetComponent<RectTransform>(), 20, 850, 220, 90);
            string confirmLabel = GameManager.I && GameManager.I.NetworkRoomSelection
                ? "確認選機" : "出擊";
            var confirm = MakeButton(side.transform, confirmLabel, 34, Confirm);
            confirm.GetComponent<UI.Image>().color = Accent;
            Place(confirm.GetComponent<RectTransform>(), 260, 850, 234, 90);
        }

        void ShowFaction(string faction)
        {
            foreach (var kv in tabButtons) kv.Value.color = kv.Key == faction ? Accent : Panel;
            for (int i = grid.childCount - 1; i >= 0; i--)
            {
                var child = grid.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            cardBackgrounds.Clear();
            FighterData first = null;
            foreach (var f in fighters)
            {
                if (f.faction != faction) continue;
                if (first == null) first = f;
                BuildCard(f);
            }
            scroll.verticalNormalizedPosition = 1f;
            if (first != null) Select(first);
            EnsureThumbnailRenderer();
        }

        void BuildCard(FighterData f)
        {
            var card = MakeButton(grid, "", 20, () => Select(f));
            var t = card.transform;
            cardBackgrounds[f.id] = card.GetComponent<UI.Image>();

            RenderTexture rt;
            if (!thumbs.TryGetValue(f.id, out rt))
            {
                rt = new RenderTexture(256, 160, 16, RenderTextureFormat.ARGB32)
                {
                    useMipMap = false,
                    autoGenerateMips = false
                };
                thumbs[f.id] = rt;
                thumbQueue.Enqueue(new KeyValuePair<FighterData, RenderTexture>(f, rt));
            }
            Place(Raw(t, rt).rectTransform, 10, 10, 410, 246);
            if (Prefab(f) == null) Place(Label(t, "缺少模型", 24, TextDim, TextAnchor.MiddleCenter).rectTransform, 10, 10, 410, 246);

            Place(Label(t, f.name, 28, TextMain, TextAnchor.MiddleLeft).rectTransform, 16, 262, 400, 40);
            Place(Label(t, f.country + "・" + f.generation + "・" + f.role, 20, TextDim, TextAnchor.MiddleLeft).rectTransform, 16, 302, 400, 30);
            Stat(t, "速度", f.speed, 340);
            Stat(t, "機動性", f.agility, 370);
            Stat(t, "耐久度", f.durability, 400);
            Stat(t, "雷達", f.radar, 430);
            string info = f.isYamato
                ? "血量：114514\n主砲傷害：50　高射炮傷害：5\n艦艏巨砲傷害：676767"
                : "鎖定：" + f.lockKm + " km／同時 " + f.lockTargets + " 目標\n" +
                  "最大掛載：" + f.payloadKg.ToString("N0") + " kg\n" +
                  (f.canHover ? "具備定點懸停能力\n" : "") +
                  "導彈：" + string.Join("、", f.missiles) + "\n機砲：" + f.gun;
            Place(Label(t, info, 20, TextMain, TextAnchor.UpperLeft).rectTransform, 16, 468, 404, 144);
            UI.Text maneuver = Label(t, "特殊機動：" +
                ManeuverCatalog.DisplayText(f.maneuvers, f.afterburner), 18,
                f.afterburner ? new Color(1f, .62f, .15f) : TextMain, TextAnchor.UpperLeft);
            Place(maneuver.rectTransform, 16, 615, 404, 58);
        }

        void Stat(Transform parent, string title, int value, float y)
        {
            Place(Label(parent, title, 20, TextDim, TextAnchor.MiddleLeft).rectTransform, 16, y, 80, 28);
            Place(Box("BarBack", parent, Bg).rectTransform, 104, y + 9, 250, 10);
            Place(Box("Bar", parent, Accent).rectTransform, 104, y + 9, 250 * Mathf.Clamp01(value / 100f), 10);
            Place(Label(parent, value.ToString(), 20, TextMain, TextAnchor.MiddleRight).rectTransform, 360, y, 52, 28);
        }

        void Select(FighterData f)
        {
            selected = f;
            if (loadoutButton) loadoutButton.interactable = !f.isYamato;
            if (GameManager.I) GameManager.I.SelectAircraftById(f.id);
            foreach (var kv in cardBackgrounds) kv.Value.color = kv.Key == f.id ? PanelOn : Panel;
            previewName.text = f.name;
            previewInfo.text = f.country + "\n" + f.generation + "\n" + f.role + "\n\n" +
                (f.isYamato
                    ? "血量 114514　機動性 100\n主砲 50　高射炮 5\n艦艏巨砲 676767"
                    : "導彈：" + string.Join("、", f.missiles) + "\n機砲：" + f.gun);
            maneuverLabel.text = "特殊機動：" +
                ManeuverCatalog.DisplayText(f.maneuvers, f.afterburner);
            maneuverLabel.color = f.afterburner ? new Color(1f, .62f, .15f) : TextMain;
            maneuverTooltip.text = ManeuverCatalog.TooltipText(f.maneuvers, f.afterburner);
            maneuverTooltipPanel.gameObject.SetActive(false);

            if (previewPivot != null) { previewPivot.gameObject.SetActive(false); Destroy(previewPivot.gameObject); }
            previewPivot = Spawn(f, previewStage, 130f);
            sweep = null;
            if (f.id == "F14" && previewPivot != null)
                sweep = previewPivot.GetChild(0).GetChild(0).gameObject.AddComponent<F14WingSweep>();
            sweepButton.gameObject.SetActive(sweep != null);
            sweepLabel.text = "機翼：後掠（按下展開）";
        }

        void ToggleSweep()
        {
            if (sweep == null) return;
            bool swept = sweep.targetSweep < 0.5f;
            sweep.SetSwept(swept);
            sweepLabel.text = swept ? "機翼：後掠（按下展開）" : "機翼：展開（按下後掠）";
        }

        void AddManeuverTooltipEvents()
        {
            var trigger = maneuverLabel.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(data =>
            {
                var pointer = data as PointerEventData;
                if (pointer != null)
                    maneuverTooltipPanel.transform.position = pointer.position + new Vector2(12, -12);
                maneuverTooltipPanel.gameObject.SetActive(true);
            });
            trigger.triggers.Add(enter);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(data => maneuverTooltipPanel.gameObject.SetActive(false));
            trigger.triggers.Add(exit);
        }

        void Confirm()
        {
            if (selected == null) return;
            if (selected.isYamato)
            {
                ShowYamatoWarning();
                return;
            }
            ConfirmSelected();
        }

        void ShowYamatoWarning()
        {
            var overlay = Box("Yamato Warning Overlay", menuCanvas.transform,
                new Color(0, 0, 0, .78f));
            Stretch(overlay.rectTransform);
            var panel = Box("Yamato Warning", overlay.transform, Panel);
            Place(panel.rectTransform, 470, 310, 980, 460);
            var message = Label(panel.transform,
                "遊玩體驗提醒\n\n若在聯機模式中使用此選擇，可能會對雙方玩家的遊玩體驗造成不適，請確認是否繼續使用。",
                30, TextMain, TextAnchor.MiddleCenter);
            Place(message.rectTransform, 32, 38, 916, 270);
            var cancel = MakeButton(panel.transform, "取消", 28, () => Destroy(overlay.gameObject));
            Place(cancel.GetComponent<RectTransform>(), 195, 350, 240, 72);
            var proceed = MakeButton(panel.transform, "繼續使用", 28, () =>
            {
                Destroy(overlay.gameObject);
                ConfirmSelected();
            });
            proceed.GetComponent<UI.Image>().color = Accent;
            Place(proceed.GetComponent<RectTransform>(), 545, 350, 240, 72);
        }

        void ConfirmSelected()
        {
            SelectedFighterId = selected.id;
            SelectedPrefab = Prefab(selected);
            if (onConfirm != null) onConfirm.Invoke(selected.id);
            if (GameManager.I && GameManager.I.Current == GameManager.State.AircraftSelect)
            {
                if (GameManager.I.NetworkRoomSelection)
                {
                    GameManager.I.SelectAircraftById(selected.id);
                    if (RoomController.I) RoomController.I.ReturnFromFighterSelection();
                }
                else
                {
                    GameManager.I.StartNewGame(selected.id);
                }
            }
            else if (!GameManager.I && (onConfirm == null || onConfirm.GetPersistentEventCount() == 0))
                Debug.LogWarning("此測試選機畫面未連接主遊戲；請從 AirCombat 場景進入出擊流程。", this);
        }

        void OpenLoadout()
        {
            if (!GameManager.I || (selected != null && selected.isYamato)) return;
            if (selected != null) GameManager.I.SelectAircraftById(selected.id);
            GameManager.I.GoToLoadout();
        }

        // ---------------- 小工具 ----------------
        static UnityEngine.Object FindAnyEventSystem()
        {
            return EventSystem.current != null ? EventSystem.current : (UnityEngine.Object)GameObject.Find("EventSystem");
        }

        UI.Image Box(string n, Transform parent, Color color)
        {
            var img = new GameObject(n, typeof(RectTransform)).AddComponent<UI.Image>();
            img.transform.SetParent(parent, false);
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        UI.RawImage Raw(Transform parent, Texture texture)
        {
            var img = new GameObject("Preview", typeof(RectTransform)).AddComponent<UI.RawImage>();
            img.transform.SetParent(parent, false);
            img.texture = texture;
            img.raycastTarget = false;
            return img;
        }

        UI.Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor)
        {
            var t = new GameObject("Label", typeof(RectTransform)).AddComponent<UI.Text>();
            t.transform.SetParent(parent, false);
            t.font = font; t.fontSize = size; t.color = color; t.alignment = anchor; t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        UI.Button MakeButton(Transform parent, string text, int size, UnityAction onClick)
        {
            var img = Box("Button", parent, Color.white);
            img.raycastTarget = true;
            img.color = Panel;
            var button = img.gameObject.AddComponent<UI.Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(onClick);
            if (text.Length > 0) Stretch(Label(img.transform, text, size, TextMain, TextAnchor.MiddleCenter).rectTransform);
            return button;
        }

        static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        static Vector3 V(float[] a) { return new Vector3(a[0], a[1], a[2]); }
        static Color Hex(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }
    }
}
