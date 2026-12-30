using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class HUDController : MonoBehaviour
{
    public static HUDController I { get; private set; }
    public static Key F14WingSweepKey { get; private set; } = Key.B;
    const string F14WingSweepKeyPreference = "F14WingSweepKey";
    static readonly Color Cyan = new Color(0.208f, 0.949f, 0.878f, 1f);
    static readonly Color TextColor = new Color(0.910f, 0.965f, 1f, 1f);
    static readonly Color PanelColor = new Color(6f / 255f, 17f / 255f, 31f / 255f, 0.92f);
    static readonly Color BackgroundColor = new Color(0.024f, 0.067f, 0.122f, 1f);
    static readonly Color Amber = new Color(1f, 0.690f, 0.125f, 1f);
    static readonly Color Red = new Color(1f, 0.302f, 0.369f, 1f);
    static readonly Color Green = new Color(0.361f, 1f, 0.616f, 1f);
    static readonly Color AccessibleBlue = new Color(.337f, .706f, .914f, 1f);
    static readonly Color AccessibleOrange = new Color(.902f, .624f, 0f, 1f);
    static readonly Color AccessibleGreen = new Color(0f, .620f, .451f, 1f);
    // 戰鬥 HUD：面板底色 alpha .35、邊框 .6；文字與量表不透明
    static readonly Color HudFill = new Color(6f / 255f, 17f / 255f, 31f / 255f, .35f);
    static readonly Color HudBorder = new Color(0.208f, 0.949f, 0.878f, .6f);
    static readonly Color BarTrack = new Color(.12f, .18f, .24f, 1f);

    Canvas canvas;
    RectTransform root;
    readonly Stack<RectTransform> panels = new Stack<RectTransform>();
    TMP_FontAsset font;
    float masterVolume = 1f, musicVolume = 1f, sfxVolume = 1f, mouseSensitivity = .12f;
    int qualityIndex = 1, smokeQualityIndex = 1;
    bool invertY, afterburnerFx = true, vaporFx = true, dynamicLights = true;
    bool subtitles = true, colorAssist, screenShake = false, gForceEffect = true;
    bool rebindingF14WingSweepKey;
    string wingSweepBindingMessage;
    float hudScale = 1f;
    readonly int[] resolutions = { 1280, 1600, 1920 };
    int resolutionIndex = 2;
    GameManager.State lastState = (GameManager.State)(-1);
    int lastSelectionRevision = -1;
    TMP_Text playerHpText, enemyHpText, enemyNameText, weaponText, flightText, heatText, countdownText, warningText;
    TMP_Text enemyDistanceText, enemyLockText, enemyCountText, countermeasureText, hitText, subtitleText;
    Image playerHpFill, enemyHpFill, heatFill, throttleFill;
    Image enemyLockFill;
    readonly List<Image> playerHpSegments = new List<Image>();
    readonly List<Image> heatSegments = new List<Image>();
    readonly List<RectTransform> enemyRadarMarkers = new List<RectTransform>();
    RectTransform teammateRadarMarker;
    readonly List<RectTransform> additionalLockMarkers = new List<RectTransform>();
    RectTransform reticle, leadMarker, lockMarker, radarEnemyMarker, enemyInfoPanel;
    RectTransform firstPersonOverlay;
    RectTransform firstPersonHorizon;
    readonly List<RectTransform> firstPersonPitchLadder = new List<RectTransform>();
    RectTransform firstPersonAircraftMarker;
    readonly List<RectTransform> firstPersonRollTicks = new List<RectTransform>();
    TMP_Text firstPersonReadout;
    Vector3 previousFirstPersonVelocity;
    float previousFirstPersonVelocityTime;
    float firstPersonG = 1f;
    RectTransform[] radarCompassLabels;
    RingGraphic lockRing;
    RectTransform enemyDirectionIndicator;
    Image lockWarning;
    bool lastPaused;
    bool pausedInstructions;
    bool lastNetworkMenuOpen;
    float nextNetworkRoomRefresh;
    float previousPlayerHp = -1f;
    int lastNetworkRoomRevision = -1;
    TMP_InputField networkNameInput, networkAddressInput;
    Button networkJoinButton;
    TMP_Text networkStatusText, networkDisconnectText;
    ScrollRect fighterScroll;
    float savedScroll = 1f;
    string scrollFaction;
    readonly List<WarningSlot> warningSlots = new List<WarningSlot>();
    readonly List<ManeuverSkillSlot> maneuverSkillSlots = new List<ManeuverSkillSlot>();
    TMP_Text maneuverStatusText;

    sealed class WarningSlot
    {
        public RectTransform Root;
        public TMP_Text Text;
        public Image Icon;
    }

    sealed class ManeuverSkillSlot
    {
        public string Id;
        public string Name;
        public bool IsAfterburner;
        public float Cooldown;
        public RectTransform Root;
        public Image Icon;
        public Image CooldownMask;
        public TMP_Text CooldownText;
        public Outline FrameOutline;
        public bool WasCooling;
        public float ReadyPulseRemaining;
    }

    void Awake()
    {
        if (I && I != this)
        {
            Destroy(this);
            return;
        }
        I = this;
        int savedWingSweepKey = PlayerPrefs.GetInt(F14WingSweepKeyPreference, (int)Key.B);
        Key configuredWingSweepKey = (Key)savedWingSweepKey;
        F14WingSweepKey = IsBindableWingSweepKey(configuredWingSweepKey)
            ? configuredWingSweepKey : Key.B;
        masterVolume = PlayerPrefs.GetFloat("MasterVolume", 1f);
        musicVolume = PlayerPrefs.GetFloat("MusicVolume", 1f);
        sfxVolume = PlayerPrefs.GetFloat("SfxVolume", 1f);
        mouseSensitivity = PlayerPrefs.GetFloat("MouseSensitivity", .12f);
        qualityIndex = Mathf.Clamp(PlayerPrefs.GetInt("QualityIndex", 1), 0, 2);
        smokeQualityIndex = Mathf.Clamp(PlayerPrefs.GetInt("SmokeQuality", 1), 0, 2);
        invertY = PlayerPrefs.GetInt("InvertY", 0) != 0;
        afterburnerFx = PlayerPrefs.GetInt("AfterburnerFx", 1) != 0;
        vaporFx = PlayerPrefs.GetInt("VaporFx", 1) != 0;
        dynamicLights = PlayerPrefs.GetInt("DynamicLights", 1) != 0;
        subtitles = PlayerPrefs.GetInt("Subtitles", 1) != 0;
        colorAssist = PlayerPrefs.GetInt("ColorAssist", 0) != 0;
        screenShake = PlayerPrefs.GetInt("ScreenShake", 0) != 0;
        gForceEffect = PlayerPrefs.GetInt("GForceEffect", 1) != 0;
        hudScale = Mathf.Clamp(PlayerPrefs.GetFloat("HudScale", 1f), .8f, 1.2f);
        resolutionIndex = Mathf.Clamp(PlayerPrefs.GetInt("ResolutionIndex", 2), 0, resolutions.Length - 1);
        CreateCanvas();
        canvas.GetComponent<CanvasScaler>().scaleFactor = hudScale;
        QualitySettings.SetQualityLevel(Mathf.Min(qualityIndex, QualitySettings.names.Length - 1));
        LoadFont();
        ApplyCameraSettings();
        Rebuild();
    }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    void OnEnable()
    {
        if (canvas) Rebuild();
    }

    void Update()
    {
        if (!canvas) return;
        if (rebindingF14WingSweepKey)
        {
            CaptureWingSweepKey();
            return;
        }
        var game = GameManager.I;
        RoomController room = RoomController.I;
        bool refreshRoomLatency = game && game.Current == GameManager.State.NetworkRoom &&
            room && room.IsConnected && Time.unscaledTime >= nextNetworkRoomRefresh;
        if (refreshRoomLatency) nextNetworkRoomRefresh = Time.unscaledTime + 1f;
        if (game && (game.Current != lastState || game.Paused != lastPaused ||
            game.NetworkMenuOpen != lastNetworkMenuOpen ||
            ((game.Current == GameManager.State.NetworkRoom ||
              (game.Current == GameManager.State.Over && game.IsNetworkBattle)) && room &&
             room.Revision != lastNetworkRoomRevision) || refreshRoomLatency))
            Rebuild();
        if (game && game.SelectionRevision != lastSelectionRevision &&
            (game.Current == GameManager.State.AircraftSelect || game.Current == GameManager.State.Loadout))
        {
            lastSelectionRevision = game.SelectionRevision;
            Rebuild();
        }
        if (game && game.Current == GameManager.State.Versus)
            RefreshVersus(game);
        else if (game && !game.Paused &&
            (game.Current == GameManager.State.Countdown || game.Current == GameManager.State.Playing))
            RefreshCombat(game);
        if (game && game.Current == GameManager.State.NetworkMenu)
            RefreshNetworkMenu();
        if (game && game.IsNetworkBattle && game.DisconnectTimeRemaining > 0 &&
            networkDisconnectText)
            networkDisconnectText.text = $"對手連線中斷：{game.NetworkDisconnectReason}\n" +
                $"將於 {Mathf.CeilToInt(game.DisconnectTimeRemaining)} 秒後返回主選單";
    }

    void CreateCanvas()
    {
        var canvasObject = new GameObject("JetFighter UI", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = .5f;

        EventSystem eventSystem = FindObjectOfType<EventSystem>();
        if (!eventSystem)
        {
            var eventSystemObject = new GameObject("EventSystem", typeof(EventSystem));
            eventSystem = eventSystemObject.GetComponent<EventSystem>();
            eventSystemObject.transform.SetParent(transform, false);
        }
        if (!eventSystem.GetComponent<InputSystemUIInputModule>())
            eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        var legacyModule = eventSystem.GetComponent<StandaloneInputModule>();
        if (legacyModule) Destroy(legacyModule);
        root = canvasObject.GetComponent<RectTransform>();
    }

    void LoadFont()
    {
        font = Resources.Load<TMP_FontAsset>("JetFighterUI/Fonts/NotoSansTC SDF Runtime");
        if (!font) font = TMP_Settings.defaultFontAsset;
    }

    Sprite Sprite(string relativePath)
    {
        return Resources.Load<Sprite>("JetFighterUI/" + relativePath);
    }

    void Clear()
    {
        for (int i = root.childCount - 1; i >= 0; i--)
            Destroy(root.GetChild(i).gameObject);
        maneuverSkillSlots.Clear();
        maneuverStatusText = null;
        enemyRadarMarkers.Clear();
        teammateRadarMarker = null;
        additionalLockMarkers.Clear();
        enemyCountText = null;
        firstPersonOverlay = null;
        firstPersonHorizon = null;
        firstPersonReadout = null;
        firstPersonPitchLadder.Clear();
        networkNameInput = networkAddressInput = null;
        networkStatusText = networkDisconnectText = null;
    }

    RectTransform Panel(string name, Sprite sprite, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        var panel = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        panel.SetParent(root, false);
        panel.anchorMin = anchorMin;
        panel.anchorMax = anchorMax;
        panel.pivot = new Vector2(.5f, .5f);
        panel.anchoredPosition = anchoredPosition;
        panel.sizeDelta = sizeDelta;
        var image = panel.GetComponent<Image>();
        image.sprite = sprite;
        image.type = sprite ? Image.Type.Sliced : Image.Type.Simple;
        image.color = sprite ? TextColor : PanelColor;
        image.raycastTarget = false;
        return panel;
    }

    RectTransform FullBackground(string spriteName)
    {
        var background = new GameObject("Background", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        background.SetParent(root, false);
        background.anchorMin = Vector2.zero;
        background.anchorMax = Vector2.one;
        background.offsetMin = Vector2.zero;
        background.offsetMax = Vector2.zero;
        var image = background.GetComponent<Image>();
        image.sprite = Sprite("backgrounds/png/" + spriteName);
        image.color = Color.white;
        image.raycastTarget = false;
        return background;
    }

    TMP_Text Text(RectTransform parent, string name, string text, float fontSize, TextAlignmentOptions alignment,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPosition, Vector2 sizeDelta, Color? color = null)
    {
        var labelObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        var label = labelObject.GetComponent<RectTransform>();
        label.SetParent(parent, false);
        label.anchorMin = anchorMin;
        label.anchorMax = anchorMax;
        label.pivot = new Vector2(.5f, .5f);
        label.anchoredPosition = anchoredPosition;
        label.sizeDelta = sizeDelta;
        var tmp = labelObject.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.font = font;
        tmp.fontSize = fontSize;
        tmp.alignment = alignment;
        tmp.color = color ?? TextColor;
        tmp.enableWordWrapping = false;
        tmp.raycastTarget = false;
        return tmp;
    }

    sealed class UIButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        Vector3 targetScale = Vector3.one;
        RectTransform rect;
        Image image;
        Button button;
        bool hovered;

        public void Configure(RectTransform target, Image targetImage, Button targetButton)
        {
            rect = target;
            image = targetImage;
            button = targetButton;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!button || !button.interactable) return;
            hovered = true;
            targetScale = Vector3.one * 1.05f;
            if (AudioManager.I) AudioManager.I.Play2D("button_hover");
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            targetScale = Vector3.one;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!button || !button.interactable) return;
            targetScale = Vector3.one * .98f;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            targetScale = hovered && button && button.interactable
                ? Vector3.one * 1.05f
                : Vector3.one;
        }

        void Update()
        {
            if (!rect) return;
            rect.localScale = Vector3.Lerp(rect.localScale, targetScale,
                1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        }

        void OnDisable()
        {
            hovered = false;
            targetScale = Vector3.one;
            if (rect) rect.localScale = Vector3.one;
        }
    }

    Button CreateButton(RectTransform parent, string name, string label, Vector2 anchoredPosition,
        Vector2 size, Action action, bool danger = false, string iconPath = null)
    {
        var buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        var image = buttonObject.GetComponent<Image>();
        image.sprite = Sprite(danger ? "ui/png/btn_danger" : "ui/png/btn_primary_normal");
        image.type = Image.Type.Sliced;
        image.raycastTarget = true;
        var button = buttonObject.GetComponent<Button>();
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = danger ? new Color(1f, .72f, .76f) : new Color(.82f, 1f, 1f);
        colors.pressedColor = danger ? new Color(.8f, .18f, .24f) : new Color(.48f, 1f, .94f);
        colors.disabledColor = new Color(.28f, .34f, .38f, 1f);
        colors.colorMultiplier = 1f;
        button.colors = colors;
        button.targetGraphic = image;

        var state = button.spriteState;
        state.highlightedSprite = Sprite("ui/png/btn_primary_hover");
        state.pressedSprite = Sprite("ui/png/btn_primary_pressed");
        state.disabledSprite = Sprite("ui/png/btn_primary_disabled");
        button.spriteState = state;
        if (action != null) button.onClick.AddListener(() => { PlayClick(); action(); });
        var feedback = buttonObject.AddComponent<UIButtonFeedback>();
        feedback.Configure(rect, image, button);

        var text = Text(rect, name + " Text", label, size.y >= 70 ? 28 : 22,
            TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        if (!string.IsNullOrEmpty(iconPath))
        {
            var textRect = text.rectTransform;
            textRect.anchoredPosition = new Vector2(20, 0);
            textRect.sizeDelta = new Vector2(-48, 0);

            var iconObject = new GameObject(name + " Icon", typeof(RectTransform), typeof(Image));
            var iconRect = iconObject.GetComponent<RectTransform>();
            iconRect.SetParent(rect, false);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0, .5f);
            iconRect.pivot = new Vector2(.5f, .5f);
            iconRect.anchoredPosition = new Vector2(34, 0);
            iconRect.sizeDelta = new Vector2(32, 32);
            var icon = iconObject.GetComponent<Image>();
            icon.sprite = Sprite(iconPath);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }
        return button;
    }

    void PlayClick()
    {
        if (AudioManager.I) AudioManager.I.Play2D("button_click");
    }

    void Rebuild()
    {
        var game = GameManager.I;
        if (!game) return;
        if (fighterScroll) savedScroll = fighterScroll.verticalNormalizedPosition;
        fighterScroll = null;
        Clear();
        lastSelectionRevision = game.SelectionRevision;
        lastState = game.Current;
        lastPaused = game.Paused;
        lastNetworkMenuOpen = game.NetworkMenuOpen;
        lastNetworkRoomRevision = RoomController.I ? RoomController.I.Revision : -1;
        // 戰鬥畫面用 Expand，任何長寬比下面板都不會超過畫面的 18% x 20%
        bool inCombat = !game.Paused && (game.Current == GameManager.State.Countdown ||
            game.Current == GameManager.State.Playing);
        canvas.GetComponent<CanvasScaler>().screenMatchMode = inCombat
            ? CanvasScaler.ScreenMatchMode.Expand
            : CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        if (game.Current == GameManager.State.Over)
        {
            DrawResult(game);
        }
        else if (game.Paused && game.Current != GameManager.State.Settings &&
            game.Current != GameManager.State.Instructions)
        {
            DrawPause(game);
        }
        else
        {
            switch (game.Current)
            {
                case GameManager.State.MainMenu:
                    DrawMainMenu(game);
                    break;
                case GameManager.State.NetworkMenu:
                    DrawNetworkMenu();
                    break;
                case GameManager.State.NetworkRoom:
                    DrawNetworkRoom();
                    break;
                case GameManager.State.Instructions:
                    DrawInstructions(game);
                    break;
                case GameManager.State.Settings:
                    DrawSettings(game);
                    break;
                case GameManager.State.ModeSelect:
                    DrawModeSelect(game);
                    break;
                case GameManager.State.EnemyCountSelect:
                    DrawEnemyCountSelect(game);
                    break;
                case GameManager.State.Difficulty:
                    DrawDifficulty(game);
                    break;
                case GameManager.State.AircraftSelect:
                    if (!game.HasIntegratedFighterSelector) DrawHangar(game);
                    break;
                case GameManager.State.Loadout:
                    DrawWeapons(game);
                    break;
                case GameManager.State.Versus:
                    DrawVersus(game);
                    break;
                case GameManager.State.Countdown:
                case GameManager.State.Playing:
                    DrawCombat(game);
                    break;
                case GameManager.State.Ending:
                    DrawEnding();
                    break;
            }
        }
        if (game.IsNetworkBattle && game.Current == GameManager.State.Playing &&
            game.NetworkMenuOpen && game.DisconnectTimeRemaining <= 0)
            DrawNetworkBattleMenu(game);
        if (game.IsNetworkBattle && game.DisconnectTimeRemaining > 0)
            DrawNetworkDisconnect(game);
        DrawPostStartNavigation(game);
    }

    void DrawPostStartNavigation(GameManager game)
    {
        if (game.Current == GameManager.State.MainMenu ||
            game.Current == GameManager.State.NetworkMenu ||
            game.Current == GameManager.State.NetworkRoom ||
            game.Current == GameManager.State.Countdown ||
            game.Current == GameManager.State.Playing ||
            game.IsNetworkBattle ||
            (game.Paused && game.Current != GameManager.State.Settings &&
             game.Current != GameManager.State.Instructions))
            return;

        Action openSettings = null;
        if (game.Current != GameManager.State.Settings)
            openSettings = () => game.Navigate(GameManager.State.Settings);
        Button settings = CreateButton(root, "Screen Settings",
            game.Current == GameManager.State.Settings ? "設定中" : "設定",
            new Vector2(650, 480), new Vector2(180, 60),
            openSettings,
            iconPath: "icons/png/ic_settings");
        settings.interactable = game.Current != GameManager.State.Settings;

        bool alreadyHasCoverButton = game.Current == GameManager.State.Over ||
            (game.Current == GameManager.State.Instructions && !pausedInstructions);
        if (!alreadyHasCoverButton)
            CreateButton(root, "Screen Cover", "返回封面",
                new Vector2(840, 480), new Vector2(180, 60),
                ReturnToCover, iconPath: "icons/png/ic_home");
    }

    void ReturnToCover()
    {
        pausedInstructions = false;
        if (GameManager.I) GameManager.I.ReturnToMenu();
    }

    void DrawMainMenu(GameManager game)
    {
        FullBackground("bg_menu");
        Text(root, "Title", "Warplanes and Thunder", 44, TextAlignmentOptions.Left,
            Vector2.zero, Vector2.zero, new Vector2(322, 946), new Vector2(500, 70), Cyan);
        Text(root, "Subtitle", "ORIGINAL 3D AIR COMBAT", 18, TextAlignmentOptions.Left,
            Vector2.zero, Vector2.zero, new Vector2(322, 884), new Vector2(500, 40), TextColor);

        var buttons = new Vector2(660, -110);
        CreateButton(root, "Start", "開始遊戲", buttons, new Vector2(360, 80),
            () => game.Navigate(GameManager.State.ModeSelect), iconPath: "icons/png/ic_play");
        CreateButton(root, "LAN", "區域連線", new Vector2(buttons.x, buttons.y - 88),
            new Vector2(360, 80), () => game.OpenNetworkMenu());
        CreateButton(root, "Controls", "操作說明", new Vector2(buttons.x, buttons.y - 176),
            new Vector2(360, 80), () => game.Navigate(GameManager.State.Instructions),
            iconPath: "icons/png/ic_help");
        CreateButton(root, "Settings", "設定", new Vector2(buttons.x, buttons.y - 264),
            new Vector2(360, 80), () => game.Navigate(GameManager.State.Settings),
            iconPath: "icons/png/ic_settings");
        CreateButton(root, "Exit", "離開遊戲", new Vector2(buttons.x, buttons.y - 352),
            new Vector2(360, 80), () => Application.Quit(), true, "icons/png/ic_exit");
    }

    void DrawNetworkMenu()
    {
        FullBackground("bg_panel_aux");
        Text(root, "Network Title", "雙人區域連線", 44, TextAlignmentOptions.Left,
            Vector2.zero, Vector2.zero, new Vector2(322, 946), new Vector2(600, 70), Cyan);
        var panel = Panel("Network Connect Panel", Sprite("ui/png/panel_large"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(900, 600));
        Text(panel, "Player Name Label", "玩家名稱（最多 12 字）", 24, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 205), new Vector2(600, 40), Cyan);
        networkNameInput = CreateInputField(panel, "Player Name Input",
            PlayerPrefs.GetString("NetworkPlayerName", string.Empty),
            "輸入玩家名稱；留白使用預設名稱", new Vector2(0, 145), new Vector2(600, 64), 12);
        Text(panel, "Host Address Label", "主機 IPv4 位址", 24, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 55), new Vector2(600, 40), Cyan);
        networkAddressInput = CreateInputField(panel, "Host Address Input",
            PlayerPrefs.GetString("LastNetworkAddress", string.Empty),
            "例如 192.168.1.25", new Vector2(0, -5), new Vector2(600, 64), 15);

        CreateButton(panel, "Create LAN Room", "建立房間", new Vector2(-175, -125),
            new Vector2(300, 76), () =>
            {
                if (RoomController.I)
                    RoomController.I.CreateRoom(networkNameInput ? networkNameInput.text : string.Empty);
            });
        networkJoinButton = CreateButton(panel, "Join LAN Room", "加入房間", new Vector2(175, -125),
            new Vector2(300, 76), () =>
            {
                string address = networkAddressInput ? networkAddressInput.text : string.Empty;
                PlayerPrefs.SetString("LastNetworkAddress", address);
                if (RoomController.I)
                    RoomController.I.JoinRoom(networkNameInput ? networkNameInput.text : string.Empty, address);
            });
        networkStatusText = Text(panel, "Network Status", "", 20, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, -205), new Vector2(780, 54), Amber);
        CreateButton(root, "Network Back", "返回", new Vector2(0, -450),
            new Vector2(300, 72), () => GameManager.I.Navigate(GameManager.State.MainMenu),
            iconPath: "icons/png/ic_back");
        RefreshNetworkMenu();
    }

    void RefreshNetworkMenu()
    {
        if (!networkStatusText) return;
        RoomController room = RoomController.I;
        if (!room)
        {
            networkStatusText.text = "連線服務尚未初始化。";
            return;
        }
        if (networkJoinButton)
            networkJoinButton.interactable = !room.IsRoomActive &&
                RoomController.IsValidIPv4Address(networkAddressInput ? networkAddressInput.text : string.Empty);
        networkStatusText.text = !string.IsNullOrEmpty(room.LastError)
            ? room.LastError
            : room.IsJoining ? "正在等待主機接受連線…"
            : "同一區域網路內使用 IPv4；UDP 7777；最多兩位玩家。";
    }

    TMP_InputField CreateInputField(RectTransform parent, string name, string value,
        string placeholderText, Vector2 position, Vector2 size, int characterLimit)
    {
        var fieldObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
        RectTransform fieldRect = fieldObject.GetComponent<RectTransform>();
        fieldRect.SetParent(parent, false);
        fieldRect.anchorMin = fieldRect.anchorMax = new Vector2(.5f, .5f);
        fieldRect.pivot = new Vector2(.5f, .5f);
        fieldRect.anchoredPosition = position;
        fieldRect.sizeDelta = size;
        Image background = fieldObject.GetComponent<Image>();
        background.color = new Color(.035f, .09f, .14f, .98f);

        var viewportObject = new GameObject("Text Viewport", typeof(RectTransform), typeof(RectMask2D));
        RectTransform viewport = viewportObject.GetComponent<RectTransform>();
        viewport.SetParent(fieldRect, false);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(18, 8);
        viewport.offsetMax = new Vector2(-18, -8);
        TMP_Text text = Text(viewport, "Text", "", 24, TextAlignmentOptions.MidlineLeft,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        TMP_Text placeholder = Text(viewport, "Placeholder", placeholderText, 22,
            TextAlignmentOptions.MidlineLeft, Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero, new Color(.67f, .76f, .82f, .65f));
        TMP_InputField input = fieldObject.GetComponent<TMP_InputField>();
        input.textViewport = viewport;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.targetGraphic = background;
        input.characterLimit = characterLimit;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.text = value;
        return input;
    }

    void DrawNetworkRoom()
    {
        FullBackground("bg_hangar");
        RoomController room = RoomController.I;
        if (!room) return;
        Text(root, "Room Title", "區域連線房間", 44, TextAlignmentOptions.Left,
            Vector2.zero, Vector2.zero, new Vector2(322, 946), new Vector2(600, 70), Cyan);
        var panel = Panel("Room Panel", Sprite("ui/png/panel_large"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 10), new Vector2(1180, 570));
        NetworkPlayerInfo host = room.HostPlayer;
        NetworkPlayerInfo guest = room.GuestPlayer;
        bool cooperative = room.MatchMode == NetworkMatchMode.Cooperative;
        Text(panel, "Room Mode Label", "玩法", 20, TextAlignmentOptions.Left,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(-520, 220), new Vector2(70, 46), TextColor);
        Button versusMode = CreateButton(panel, "Room Mode Versus", "對抗",
            new Vector2(-410, 220), new Vector2(150, 48),
            () => room.SetMatchMode(NetworkMatchMode.Versus));
        Button cooperativeMode = CreateButton(panel, "Room Mode Cooperative", "合作",
            new Vector2(-245, 220), new Vector2(150, 48),
            () => room.SetMatchMode(NetworkMatchMode.Cooperative));
        versusMode.interactable = room.IsHost && cooperative;
        cooperativeMode.interactable = room.IsHost && !cooperative;
        if (cooperative)
        {
            Text(panel, "Room Enemy Count Label", $"敵機數量　{room.EnemyCount}",
                20, TextAlignmentOptions.Center, new Vector2(.5f, .5f),
                new Vector2(.5f, .5f), new Vector2(345, 220), new Vector2(190, 46), TextColor);
            Button fewerEnemies = CreateButton(panel, "Room Fewer Enemies", "−",
                new Vector2(465, 220), new Vector2(52, 48),
                () => room.SetEnemyCount(room.EnemyCount - 1));
            Button moreEnemies = CreateButton(panel, "Room More Enemies", "+",
                new Vector2(525, 220), new Vector2(52, 48),
                () => room.SetEnemyCount(room.EnemyCount + 1));
            fewerEnemies.interactable = room.IsHost && room.EnemyCount > 2;
            moreEnemies.interactable = room.IsHost && room.EnemyCount < 4;
        }
        Text(panel, "Host Player", FormatRoomPlayer(cooperative ? "我方" : "主機", host, room.IsHost),
            26, TextAlignmentOptions.Center, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(-280, 100), new Vector2(480, 210), TextColor);
        Text(panel, "Guest Player", FormatRoomPlayer(cooperative ? "我方" : "客戶端", guest, !room.IsHost),
            26, TextAlignmentOptions.Center, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(280, 100), new Vector2(480, 210), guest != null ? TextColor : Amber);
        string status = room.IsJoining ? "正在連線…" :
            room.IsConnected ? "雙方已連線" : "等待對手加入";
        Text(panel, "Room Status", $"{status}\n主機 IP：{room.HostAddress}　UDP {NetworkSession.Port}" +
            (room.IsConnected ? $"　延遲：{room.PingMilliseconds:0} ms" : ""),
            20, TextAlignmentOptions.Center, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, -40), new Vector2(960, 64),
            room.IsConnected ? LatencyColor(room.PingMilliseconds) : Amber);
        if (!string.IsNullOrEmpty(room.HostAddress))
            CreateButton(panel, "Copy Host IP", "複製 IP", new Vector2(505, -110),
                new Vector2(120, 46), () => GUIUtility.systemCopyBuffer = room.HostAddress);

        CreateButton(panel, "Room Select Aircraft", "選擇戰機／掛載", new Vector2(-390, -190),
            new Vector2(310, 72), room.BeginFighterSelection);
        NetworkPlayerInfo local = room.LocalPlayer;
        Button ready = CreateButton(panel, "Room Ready",
            local != null && local.ready ? "取消準備" : "準備",
            new Vector2(0, -190), new Vector2(270, 72), room.ToggleReady);
        ready.interactable = room.IsConnected;
        if (room.IsHost)
        {
            Button start = CreateButton(panel, "Room Start", "開始對戰", new Vector2(390, -190),
                new Vector2(310, 72), room.StartMatch);
            start.interactable = room.CanStart;
        }
        else
            Text(panel, "Room Wait For Host", "等待主機開始", 23,
                TextAlignmentOptions.Center, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(390, -190), new Vector2(310, 72), Amber);
        if (!string.IsNullOrEmpty(room.LastError))
            Text(panel, "Room Error", room.LastError, 19, TextAlignmentOptions.Center,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0, -130), new Vector2(800, 40), Red);

        CreateButton(root, "Room Leave", "離開房間", new Vector2(0, -455),
            new Vector2(300, 72), room.LeaveRoom, true, "icons/png/ic_back");
    }

    string FormatRoomPlayer(string label, NetworkPlayerInfo player, bool local)
    {
        if (player == null)
            return label + "\n等待加入…";
        GameManager game = GameManager.I;
        FighterData fighter = game ? Array.Find(game.Fighters,
            candidate => candidate && candidate.Id == player.fighterId) : null;
        string fighterName = fighter ? fighter.DisplayName : "尚未選機";
        string status = player.ready ? "已準備" : "尚未準備";
        return $"{label}{(local ? "（本機）" : "")}\n{player.playerName}\n" +
            $"{fighterName}\n{status}";
    }

    static Color LatencyColor(float milliseconds)
    {
        return milliseconds < 50f ? Green : milliseconds <= 120f ? Amber : Red;
    }

    void DrawNetworkBattleMenu(GameManager game)
    {
        var dim = new GameObject("Network Menu Dim", typeof(RectTransform), typeof(Image));
        RectTransform dimRect = dim.GetComponent<RectTransform>();
        dimRect.SetParent(root, false);
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = Vector2.zero;
        dimRect.offsetMax = Vector2.zero;
        dim.GetComponent<Image>().color = new Color(.01f, .04f, .08f, .72f);

        var panel = Panel("Network Battle Menu", Sprite("ui/png/window_dialog"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(590, 500));
        Text(panel, "Network Battle Menu Title", "多人戰鬥選單", 34,
            TextAlignmentOptions.Center, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 190), new Vector2(440, 60), Cyan);
        Text(panel, "Network Battle Menu Hint", "飛機會繼續直線飛行；此選單不會暫停全域時間。",
            18, TextAlignmentOptions.Center, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 135), new Vector2(500, 48), TextColor);
        CreateButton(panel, "Network Resume", "返回戰鬥", new Vector2(0, 65),
            new Vector2(340, 70), game.CloseNetworkMenu);
        CreateButton(panel, "Network Surrender", game.NetworkSurrenderConfirm
                ? "再次按下確認認輸" : "認輸",
            new Vector2(0, -25), new Vector2(340, 70), () =>
            {
                game.PressNetworkSurrender();
                Rebuild();
            }, true);
        CreateButton(panel, "Network Leave Battle", "離開連線對戰", new Vector2(0, -115),
            new Vector2(340, 70), () =>
            {
                if (RoomController.I) RoomController.I.LeaveRoom();
            }, true);
    }

    void DrawNetworkDisconnect(GameManager game)
    {
        var dim = new GameObject("Network Disconnect Dim", typeof(RectTransform), typeof(Image));
        RectTransform dimRect = dim.GetComponent<RectTransform>();
        dimRect.SetParent(root, false);
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = Vector2.zero;
        dimRect.offsetMax = Vector2.zero;
        dim.GetComponent<Image>().color = new Color(.01f, .04f, .08f, .78f);
        var panel = Panel("Network Disconnect Panel", Sprite("ui/png/window_dialog"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(640, 340));
        Text(panel, "Disconnect Title", "連線已中斷", 36, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 90), new Vector2(480, 58), Red);
        networkDisconnectText = Text(panel, "Disconnect Countdown",
            game.NetworkDisconnectReason, 22, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 15), new Vector2(560, 70), TextColor);
        CreateButton(panel, "Disconnect Exit", "立即返回主選單", new Vector2(0, -95),
            new Vector2(340, 68), () =>
            {
                if (RoomController.I) RoomController.I.LeaveRoom();
            });
    }

    void DrawInstructions(GameManager game)
    {
        FullBackground("bg_panel_aux");
        Text(root, "PageTitle", "操作說明", 44, TextAlignmentOptions.Left,
            Vector2.zero, Vector2.zero, new Vector2(322, 946), new Vector2(500, 70), Cyan);

        var panel = Panel("Controls Panel", Sprite("ui/png/panel_large"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(880, 680));
        string[] lines =
        {
            "W / S　俯仰",
            "A / D　滾轉",
            "Q / E　偏航",
            "左 Shift / Left Ctrl　加速 / 減速",
            "滑鼠　調整視角（駕駛艙按中鍵回正）",
            "滑鼠左鍵　機砲",
            "滑鼠右鍵 / Space　導彈（需完成鎖定）",
            "Tab　切換機砲 / 導彈",
            "1～5　特殊機動（依戰機支援；老舊機型為加力燃燒室）",
            "C　釋放誘導彈",
            "F-14　" + F14WingSweepKey + " 切換機翼（展開可低速飛行／後掠速度較快）",
            "Esc　單人暫停；多人戰鬥選單（不會暫停模擬）",
            "區域連線：輸入主機 IPv4；UDP 7777；最多兩位玩家"
        };
        for (int i = 0; i < lines.Length; i++)
        {
            Text(panel, "Control " + i, lines[i], 24, TextAlignmentOptions.MidlineLeft,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0, 252 - i * 39), new Vector2(760, 36),
                i % 2 == 0 ? TextColor : Cyan);
        }
        CreateButton(root, "Back", "返回", new Vector2(0, -450),
            new Vector2(360, 80), () =>
            {
                if (pausedInstructions)
                {
                    pausedInstructions = false;
                    game.Navigate(GameManager.State.Playing);
                    game.SetPaused(true);
                }
                else
                {
                    game.Navigate(GameManager.State.MainMenu);
                }
            }, iconPath: "icons/png/ic_back");
    }

    void DrawSettings(GameManager game)
    {
        FullBackground("bg_panel_aux");
        Text(root, "PageTitle", "設定", 44, TextAlignmentOptions.Left,
            Vector2.zero, Vector2.zero, new Vector2(322, 946), new Vector2(500, 70), Cyan);
        var panel = Panel("Settings Panel", Sprite("ui/png/panel_large"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(960, 940));

        CreateSlider(panel, "主音量", masterVolume, 0, 1, value =>
        {
            masterVolume = value;
            if (AudioManager.I) AudioManager.I.SetMasterVolume(value);
        }, new Vector2(0, 300));
        CreateSlider(panel, "音樂音量", musicVolume, 0, 1, value =>
        {
            musicVolume = value;
            if (AudioManager.I) AudioManager.I.SetVolumes(musicVolume, sfxVolume);
        }, new Vector2(0, 205));
        CreateSlider(panel, "音效音量", sfxVolume, 0, 1, value =>
        {
            sfxVolume = value;
            if (AudioManager.I) AudioManager.I.SetVolumes(musicVolume, sfxVolume);
        }, new Vector2(0, 110));
        CreateSlider(panel, "滑鼠靈敏度", mouseSensitivity, .02f, .4f, value =>
        {
            mouseSensitivity = value;
            if (Camera.main && Camera.main.GetComponent<CameraController>())
                Camera.main.GetComponent<CameraController>().sensitivity = value;
        }, new Vector2(0, 15));

        CreateButton(panel, "Resolution", $"解析度　{resolutions[resolutionIndex]}×{resolutions[resolutionIndex] * 9 / 16}",
            new Vector2(-235, -90), new Vector2(440, 68), () =>
            {
                resolutionIndex = (resolutionIndex + 1) % resolutions.Length;
                Screen.SetResolution(resolutions[resolutionIndex], resolutions[resolutionIndex] * 9 / 16, Screen.fullScreen);
                Rebuild();
            });
        CreateButton(panel, "Fullscreen", Screen.fullScreen ? "切換視窗模式" : "切換全螢幕",
            new Vector2(235, -90), new Vector2(440, 68), () =>
            {
                Screen.fullScreen = !Screen.fullScreen;
                Rebuild();
            });
        CreateButton(panel, "Quality", "畫質：" + new[] { "低", "中", "高" }[qualityIndex],
            new Vector2(-235, -170), new Vector2(440, 68), () =>
            {
                qualityIndex = (qualityIndex + 1) % 3;
                QualitySettings.SetQualityLevel(Mathf.Min(qualityIndex, QualitySettings.names.Length - 1));
                Rebuild();
            });
        CreateButton(panel, "Smoke Quality", "煙霧品質：" + new[] { "低", "中", "高" }[smokeQualityIndex],
            new Vector2(235, -170), new Vector2(440, 68), () =>
            {
                smokeQualityIndex = (smokeQualityIndex + 1) % 3;
                Rebuild();
            });
        CreateButton(panel, "Invert Y", "反轉垂直軸：" + (invertY ? "開" : "關"),
            new Vector2(-310, -250), new Vector2(270, 64), () => { invertY = !invertY; Rebuild(); });
        CreateButton(panel, "Afterburner FX", "尾焰：" + (afterburnerFx ? "開" : "關"),
            new Vector2(0, -250), new Vector2(270, 64), () => { afterburnerFx = !afterburnerFx; Rebuild(); });
        CreateButton(panel, "Vapor FX", "凝結雲：" + (vaporFx ? "開" : "關"),
            new Vector2(310, -250), new Vector2(270, 64), () => { vaporFx = !vaporFx; Rebuild(); });
        CreateButton(panel, "Dynamic Lights", "動態光照：" + (dynamicLights ? "開" : "關"),
            new Vector2(-310, -325), new Vector2(210, 64), () => { dynamicLights = !dynamicLights; Rebuild(); });
        CreateButton(panel, "HUD Scale", "HUD：" + Mathf.RoundToInt(hudScale * 100) + "%",
            new Vector2(-90, -325), new Vector2(210, 64), () =>
            {
                hudScale = hudScale >= 1.2f ? .8f : hudScale + .2f;
                canvas.GetComponent<CanvasScaler>().scaleFactor = hudScale;
                Rebuild();
            });
        CreateButton(panel, "Subtitles", "字幕：" + (subtitles ? "開" : "關"),
            new Vector2(130, -325), new Vector2(210, 64), () => { subtitles = !subtitles; Rebuild(); });
        CreateButton(panel, "Color Assist", "色彩辨識：" + (colorAssist ? "開" : "關"),
            new Vector2(350, -325), new Vector2(210, 64), () => { colorAssist = !colorAssist; Rebuild(); });
        CreateButton(panel, "Screen Shake", "畫面震動：" + (screenShake ? "開" : "關"),
            new Vector2(-180, -395), new Vector2(300, 64), () =>
            {
                screenShake = !screenShake;
                ApplyCameraSettings();
                Rebuild();
            });
        CreateButton(panel, "G Force Effect", "高 G 視覺效果：" + (gForceEffect ? "開" : "關"),
            new Vector2(180, -395), new Vector2(300, 64), () =>
            {
                gForceEffect = !gForceEffect;
                ApplyCameraSettings();
                Rebuild();
            });
        CreateButton(panel, "Reset Settings", "恢復預設", new Vector2(-235, -445),
            new Vector2(440, 56), ResetSettings, iconPath: "icons/png/ic_reset");
        string wingSweepKeyLabel = rebindingF14WingSweepKey
            ? wingSweepBindingMessage
            : $"F-14 機翼切換鍵：{F14WingSweepKey}";
        CreateButton(panel, "F14 Wing Sweep Key", wingSweepKeyLabel, new Vector2(235, -445),
            new Vector2(440, 56), () =>
            {
                rebindingF14WingSweepKey = true;
                wingSweepBindingMessage = "請按新按鍵（Esc 取消）";
                Rebuild();
            });
        CreateButton(root, "SaveBack", "套用並返回", new Vector2(-190, -505),
            new Vector2(300, 64), SaveAndReturn, iconPath: "icons/png/ic_apply");
        CreateButton(root, "SettingsBack", "返回", new Vector2(190, -505),
            new Vector2(300, 64), SaveAndReturn, iconPath: "icons/png/ic_back");
    }

    void CreateSlider(RectTransform parent, string label, float value, float min, float max,
        Action<float> changed, Vector2 position)
    {
        Text(parent, label + "Label", label, 22, TextAlignmentOptions.MidlineLeft,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(-100, position.y + 32), new Vector2(300, 40));
        var sliderObject = new GameObject(label + "Slider", typeof(RectTransform), typeof(Slider),
            typeof(Image));
        var rect = sliderObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(400, 16);
        var track = rect.GetComponent<Image>();
        track.sprite = Sprite("ui/png/slider_track");
        track.type = Image.Type.Sliced;
        var slider = rect.GetComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = value;
        slider.targetGraphic = track;
        slider.onValueChanged.AddListener(v => changed(v));

        var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        var fillRect = fill.GetComponent<RectTransform>();
        fillRect.SetParent(rect, false);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        fill.GetComponent<Image>().sprite = Sprite("ui/png/slider_fill");

        var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        var handleRect = handle.GetComponent<RectTransform>();
        handleRect.SetParent(rect, false);
        handleRect.anchorMin = handleRect.anchorMax = new Vector2(.5f, .5f);
        handleRect.sizeDelta = new Vector2(40, 40);
        handle.GetComponent<Image>().sprite = Sprite("ui/png/slider_knob");
        slider.handleRect = handleRect;
        slider.fillRect = fillRect;
    }

    void SaveAndReturn()
    {
        PlayerPrefs.SetFloat("MasterVolume", masterVolume);
        PlayerPrefs.SetFloat("MusicVolume", musicVolume);
        PlayerPrefs.SetFloat("SfxVolume", sfxVolume);
        PlayerPrefs.SetFloat("MouseSensitivity", mouseSensitivity);
        PlayerPrefs.SetInt("ResolutionIndex", resolutionIndex);
        PlayerPrefs.SetInt("QualityIndex", qualityIndex);
        PlayerPrefs.SetInt("SmokeQuality", smokeQualityIndex);
        PlayerPrefs.SetInt("InvertY", invertY ? 1 : 0);
        PlayerPrefs.SetInt("AfterburnerFx", afterburnerFx ? 1 : 0);
        PlayerPrefs.SetInt("VaporFx", vaporFx ? 1 : 0);
        PlayerPrefs.SetInt("DynamicLights", dynamicLights ? 1 : 0);
        PlayerPrefs.SetInt("Subtitles", subtitles ? 1 : 0);
        PlayerPrefs.SetInt("ColorAssist", colorAssist ? 1 : 0);
        PlayerPrefs.SetInt("ScreenShake", screenShake ? 1 : 0);
        PlayerPrefs.SetInt("GForceEffect", gForceEffect ? 1 : 0);
        PlayerPrefs.SetInt(F14WingSweepKeyPreference, (int)F14WingSweepKey);
        PlayerPrefs.SetFloat("HudScale", hudScale);
        PlayerPrefs.Save();
        ApplyCameraSettings();
        if (AudioManager.I)
        {
            AudioManager.I.SetMasterVolume(masterVolume);
            AudioManager.I.SetVolumes(musicVolume, sfxVolume);
        }
        if (GameManager.I) GameManager.I.ReturnFromSettings();
    }

    void ApplyCameraSettings()
    {
        Camera mainCamera = Camera.main;
        if (!mainCamera) return;
        CameraController cameraController = mainCamera.GetComponent<CameraController>();
        if (!cameraController) return;
        cameraController.sensitivity = mouseSensitivity;
        cameraController.invertY = invertY;
        cameraController.ScreenShakeEnabled = screenShake;
        cameraController.GForceEffectEnabled = gForceEffect;
    }

    [Serializable]
    sealed class SettingsDefaults
    {
        public float masterVolume = 1, musicVolume = 1, sfxVolume = 1;
        public bool fullscreen = true, invertY, subtitles = true, colorAssist;
        public bool afterburnerFx = true, vaporFx = true, dynamicLights = true;
        public bool screenShake = false, gForceEffect = true;
        public float mouseSensitivity = .12f, hudScale = 1;
        public string resolution = "1920x1080", quality = "medium", smokeQuality = "medium";
        public string f14WingSweepKey = "B";
    }

    void ResetSettings()
    {
        TextAsset asset = Resources.Load<TextAsset>("Data/settings_defaults");
        if (!asset)
        {
            Debug.LogError("Missing Resources/Data/settings_defaults.json.");
            return;
        }
        SettingsDefaults defaults;
        try
        {
            defaults = JsonUtility.FromJson<SettingsDefaults>(asset.text);
        }
        catch (ArgumentException exception)
        {
            Debug.LogError("Could not parse settings_defaults.json: " + exception.Message);
            return;
        }
        if (defaults == null)
        {
            Debug.LogError("settings_defaults.json is empty or invalid.");
            return;
        }
        Key defaultWingSweepKey;
        F14WingSweepKey = Enum.TryParse(defaults.f14WingSweepKey, true, out defaultWingSweepKey) &&
            IsBindableWingSweepKey(defaultWingSweepKey) ? defaultWingSweepKey : Key.B;
        rebindingF14WingSweepKey = false;
        masterVolume = Mathf.Clamp01(defaults.masterVolume);
        musicVolume = Mathf.Clamp01(defaults.musicVolume);
        sfxVolume = Mathf.Clamp01(defaults.sfxVolume);
        mouseSensitivity = Mathf.Clamp(defaults.mouseSensitivity, .02f, .4f);
        hudScale = Mathf.Clamp(defaults.hudScale, .8f, 1.2f);
        invertY = defaults.invertY;
        subtitles = defaults.subtitles;
        colorAssist = defaults.colorAssist;
        afterburnerFx = defaults.afterburnerFx;
        vaporFx = defaults.vaporFx;
        dynamicLights = defaults.dynamicLights;
        screenShake = defaults.screenShake;
        gForceEffect = defaults.gForceEffect;
        qualityIndex = QualityIndex(defaults.quality);
        smokeQualityIndex = QualityIndex(defaults.smokeQuality);
        Screen.fullScreen = defaults.fullscreen;
        string[] resolution = (defaults.resolution ?? "").Split('x');
        int width, height;
        if (resolution.Length == 2 && int.TryParse(resolution[0], out width) &&
            int.TryParse(resolution[1], out height))
        {
            Screen.SetResolution(width, height, defaults.fullscreen);
            resolutionIndex = Mathf.Clamp(Array.IndexOf(resolutions, width), 0, resolutions.Length - 1);
        }
        QualitySettings.SetQualityLevel(Mathf.Min(qualityIndex, QualitySettings.names.Length - 1));
        if (AudioManager.I)
        {
            AudioManager.I.SetMasterVolume(masterVolume);
            AudioManager.I.SetVolumes(musicVolume, sfxVolume);
        }
        ApplyCameraSettings();
        canvas.GetComponent<CanvasScaler>().scaleFactor = hudScale;
        Rebuild();
    }

    static int QualityIndex(string value)
    {
        if (string.Equals(value, "low", StringComparison.OrdinalIgnoreCase)) return 0;
        if (string.Equals(value, "high", StringComparison.OrdinalIgnoreCase)) return 2;
        return 1;
    }

    void CaptureWingSweepKey()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            rebindingF14WingSweepKey = false;
            wingSweepBindingMessage = null;
            Rebuild();
            return;
        }

        foreach (var key in keyboard.allKeys)
        {
            if (!key.wasPressedThisFrame) continue;
            if (!IsBindableWingSweepKey(key.keyCode))
            {
                wingSweepBindingMessage = "此鍵保留；請選其他按鍵";
                Rebuild();
                return;
            }
            F14WingSweepKey = key.keyCode;
            rebindingF14WingSweepKey = false;
            wingSweepBindingMessage = null;
            Rebuild();
            return;
        }
    }

    static bool IsBindableWingSweepKey(Key key)
    {
        switch (key)
        {
            case Key.None:
            case Key.Tab:
            case Key.Digit1:
            case Key.Digit2:
            case Key.Digit3:
            case Key.Digit4:
            case Key.Digit5:
            case Key.W:
            case Key.A:
            case Key.S:
            case Key.D:
            case Key.Q:
            case Key.E:
            case Key.C:
            case Key.Space:
            case Key.Enter:
            case Key.Escape:
            case Key.LeftShift:
            case Key.RightShift:
            case Key.LeftCtrl:
            case Key.RightCtrl:
            case Key.LeftAlt:
            case Key.RightAlt:
            case Key.LeftMeta:
            case Key.RightMeta:
                return false;
            default:
                return Enum.IsDefined(typeof(Key), key);
        }
    }

    void DrawModeSelect(GameManager game)
    {
        FullBackground("bg_panel_aux");
        Text(root, "PageTitle", "選擇對戰模式", 44, TextAlignmentOptions.Left,
            Vector2.zero, Vector2.zero, new Vector2(322, 946), new Vector2(500, 70), Cyan);
        DrawChoiceCard("One Versus One", -300, "一對一", "與 1 架敵機單挑", Green,
            () => game.SelectBattleMode(false));
        DrawChoiceCard("One Versus Many", 300, "一對多", "獨自迎戰 2–5 架敵機", Red,
            () => game.SelectBattleMode(true));
        CreateButton(root, "Back", "返回主選單", new Vector2(-720, -450),
            new Vector2(300, 80), () => game.Navigate(GameManager.State.MainMenu),
            iconPath: "icons/png/ic_back");
    }

    void DrawEnemyCountSelect(GameManager game)
    {
        FullBackground("bg_panel_aux");
        Text(root, "PageTitle", "選擇敵人數量", 44, TextAlignmentOptions.Left,
            Vector2.zero, Vector2.zero, new Vector2(322, 946), new Vector2(500, 70), Cyan);
        for (int count = 2; count <= 5; count++)
        {
            int selected = count;
            var card = Panel("Enemy Count " + count, Sprite("ui/png/panel_info"),
                new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2((count - 3.5f) * 390, 0), new Vector2(340, 420));
            Text(card, "Count", count.ToString(), 110, TextAlignmentOptions.Center,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0, 70), new Vector2(300, 140), Cyan);
            Text(card, "Label", "架敵機", 28, TextAlignmentOptions.Center,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0, -30), new Vector2(300, 50));
            CreateButton(card, "Select", "選擇", new Vector2(0, -135), new Vector2(240, 72),
                () => game.SelectEnemyCount(selected));
        }
        CreateButton(root, "Back", "上一步", new Vector2(-720, -450),
            new Vector2(300, 80), () => game.Navigate(GameManager.State.ModeSelect),
            iconPath: "icons/png/ic_back");
    }

    void DrawChoiceCard(string name, float x, string title, string detail, Color color, Action select)
    {
        var card = Panel(name + " Card", Sprite("ui/png/panel_info"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(x, 0), new Vector2(480, 480));
        Text(card, "Name", title, 52, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 110), new Vector2(400, 80), color);
        Text(card, "Detail", detail, 26, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, -10), new Vector2(400, 80));
        CreateButton(card, "Select", "選擇", new Vector2(0, -160), new Vector2(260, 76),
            () => select());
    }

    void DrawDifficulty(GameManager game)
    {
        FullBackground("bg_panel_aux");
        Text(root, "PageTitle", "選擇難度", 44, TextAlignmentOptions.Left,
            Vector2.zero, Vector2.zero, new Vector2(322, 946), new Vector2(500, 70), Cyan);
        for (int i = 0; i < GameRules.Difficulties.Length; i++)
        {
            int index = i;
            var spec = GameRules.Difficulties[i];
            var card = Panel(spec.Name + " Card",
                i == 2 ? Sprite("ui/png/panel_info") : Sprite("ui/png/panel_info"),
                new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2((i - 1) * 520, 0), new Vector2(420, 520));
            Text(card, "Name", spec.Name, 36, TextAlignmentOptions.Center,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0, 150), new Vector2(340, 60),
                i == 2 ? Red : i == 0 ? Green : Cyan);
            Text(card, "Detail", $"敵方傷害 {spec.EnemyDamage:0.0}×\n敵方準度 {spec.EnemyAccuracy:0.0}×\n導彈間隔 {spec.MissileInterval:0} 秒",
                22, TextAlignmentOptions.Center,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0, 20), new Vector2(340, 180));
            CreateButton(card, "Select", "選擇",
                new Vector2(0, -180), new Vector2(260, 76), () => game.SelectDifficulty(index));
        }
        CreateButton(root, "Back", game.NetworkRoomSelection ? "返回房間" : "上一步",
            new Vector2(-720, -450), new Vector2(300, 80), () =>
            {
                if (game.NetworkRoomSelection && RoomController.I)
                    RoomController.I.ReturnFromFighterSelection();
                else
                    game.Navigate(game.EnemyCount > 1
                        ? GameManager.State.EnemyCountSelect : GameManager.State.ModeSelect);
            },
            iconPath: "icons/png/ic_back");
    }

    void DrawHangar(GameManager game)
    {
        if (!game.HasCompleteFighterCatalog)
        {
            DrawLegacyHangar(game);
            return;
        }

        FighterData aircraft = game.SelectedFighter;
        if (aircraft == null) return;
        FullBackground("bg_hangar");
        Text(root, "PageTitle", "選擇戰機", 42, TextAlignmentOptions.Left,
            Vector2.zero, Vector2.zero, new Vector2(262, 1018), new Vector2(460, 64), Cyan);

        var countries = Panel("Countries", Sprite("ui/png/panel_info"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(-800, -15), new Vector2(250, 800));
        var fighterList = Panel("Fighter List Panel", Sprite("ui/png/panel_info"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(-365, -15), new Vector2(560, 800));
        var details = Panel("Fighter Details", Sprite("ui/png/panel_info"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(435, -15), new Vector2(980, 800));

        Text(countries, "Country Title", "國家／地區", 25, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 330), new Vector2(220, 52), Cyan);
        string[] factions = { "US", "CN", "RU", "EU" };
        string[] factionNames = { "美國", "中國", "俄羅斯", "歐洲" };
        float[] factionY = { 225, 105, -15, -135 };
        for (int i = 0; i < factions.Length; i++)
        {
            string faction = factions[i];
            int count = 0;
            foreach (FighterData fighter in game.Fighters)
                if (fighter.Faction == faction) count++;
            Button country = CreateButton(countries, "Faction " + faction,
                factionNames[i] + "\n" + count + " 架", new Vector2(0, factionY[i]),
                new Vector2(210, 88), () =>
                {
                    FighterData first = Array.Find(game.Fighters, fighter => fighter.Faction == faction);
                    if (first) game.SelectAircraftById(first.Id);
                });
            country.GetComponent<Image>().color = aircraft.Faction == faction
                ? new Color(.65f, 1f, .96f) : Color.white;
        }

        Text(fighterList, "Fighter List Title", factionNames[Array.IndexOf(factions, aircraft.Faction)] + "　戰機清單", 25,
            TextAlignmentOptions.Center, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 330), new Vector2(520, 52), Cyan);
        var scrollObject = new GameObject("Fighter Scroll", typeof(RectTransform),
            typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
        var scrollRect = scrollObject.GetComponent<RectTransform>();
        scrollRect.SetParent(fighterList, false);
        scrollRect.anchorMin = Vector2.zero;
        scrollRect.anchorMax = Vector2.one;
        scrollRect.offsetMin = new Vector2(12, 12);
        scrollRect.offsetMax = new Vector2(-12, -68);
        var scrollImage = scrollObject.GetComponent<Image>();
        scrollImage.color = new Color(0, 0, 0, .01f);
        scrollImage.raycastTarget = true;
        var scroll = scrollObject.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 45;

        var content = new GameObject("Fighter List Content", typeof(RectTransform),
            typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
        content.SetParent(scrollRect, false);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var layout = content.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(4, 4, 4, 4);
        layout.spacing = 10;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = content;
        scroll.viewport = scrollRect;
        FighterPreviewController previewController = game.GetComponent<FighterPreviewController>();
        if (previewController) previewController.PrepareSelectionPreview();
        foreach (FighterData fighter in game.Fighters)
            if (fighter.Faction == aircraft.Faction)
                AddFighterCard(content, fighter, aircraft.Id, game, previewController);
        // 同一國家內切換戰機時保留捲動位置
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        scroll.verticalNormalizedPosition = scrollFaction == aircraft.Faction ? savedScroll : 1;
        scrollFaction = aircraft.Faction;
        fighterScroll = scroll;

        Text(details, "Selected Aircraft Name", aircraft.DisplayName, 34,
            TextAlignmentOptions.Center, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 340), new Vector2(900, 54), TextColor);
        var previewImageObject = new GameObject("Selected Fighter Preview",
            typeof(RectTransform), typeof(RawImage));
        var previewRect = previewImageObject.GetComponent<RectTransform>();
        previewRect.SetParent(details, false);
        previewRect.anchorMin = previewRect.anchorMax = new Vector2(.5f, .5f);
        previewRect.pivot = new Vector2(.5f, .5f);
        previewRect.anchoredPosition = new Vector2(-230, 70);
        previewRect.sizeDelta = new Vector2(460, 310);
        var previewImage = previewImageObject.GetComponent<RawImage>();
        previewImage.texture = previewController ? previewController.Texture : null;
        previewImage.raycastTarget = false;
        if (!aircraft.ModelPrefab)
            Text(details, "Missing Aircraft Model", "等待模型資源",
                24, TextAlignmentOptions.Center, new Vector2(.5f, .5f),
                new Vector2(.5f, .5f), new Vector2(-230, 70), new Vector2(440, 80), Red);

        string[] weaponNames = aircraft.Missiles ?? Array.Empty<string>();
        string info = $"國家／地區：{aircraft.Country}\n世代：{aircraft.Generation}\n類別：{aircraft.Role}\n" +
            $"最大速度：{aircraft.Speed}　機動性：{aircraft.Agility}　耐久度：{aircraft.Durability}\n" +
            $"雷達：{aircraft.Radar}\n鎖定距離：{aircraft.LockDistanceKm} km　同時鎖定：{aircraft.LockTargets}\n" +
            (aircraft.IsYamato
                ? "主砲傷害 50　高射炮傷害 5　艦艏巨砲傷害 676767\n主砲冷卻 5 秒　艦艏巨砲冷卻 15 秒"
                : $"最大掛載：{aircraft.PayloadLimit:N0} kg\n誘導彈：{CountermeasureController.CapacityFor(aircraft)} 枚\n" +
                  $"導彈：{string.Join("、", weaponNames)}\n機砲：{aircraft.GunName}\n" +
                  (aircraft.CanHover ? "可降低速度至 0% 定點懸停\n" : "") +
                  $"特殊機動：{ManeuverCatalog.DisplayText(aircraft)}");
        TMP_Text detailsText = Text(details, "Aircraft Stats", info, 19,
            TextAlignmentOptions.TopLeft, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(235, 55), new Vector2(450, 500), TextColor);
        detailsText.enableWordWrapping = true;
        detailsText.overflowMode = TextOverflowModes.Overflow;

        if (aircraft.Id == "F14")
        {
            string wingState = previewController && previewController.F14WingsSwept ? "後掠" : "展開";
            Button wingButton = CreateButton(details, "F14 Wing Toggle",
                "F-14 機翼：" + wingState + "（切換）",
                new Vector2(-230, -140), new Vector2(430, 68), () =>
                {
                    if (previewController && previewController.ToggleF14Wings()) Rebuild();
                });
            wingButton.interactable = previewController && previewController.CanToggleF14Wings;
        }
        if (!game.NetworkRoomSelection)
        {
            // 模式與敵機數量已在開始遊戲流程中決定，這裡只顯示
            Text(details, "Enemy Count", game.EnemyCount > 1
                    ? $"一對多　敵機數量　{game.EnemyCount}" : "一對一", 20,
                TextAlignmentOptions.Center, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(-230, -220), new Vector2(360, 46), Cyan);
            float multiplier = GameRules.CountermeasureCompensationForEnemyCount(game.EnemyCount);
            int gunAmmo = game.GunIndex >= 0
                ? GameRules.GunAmmoCompensationForEnemyCount(game.GunIndex, game.EnemyCount)
                : 0;
            string compensation =
                $"補償 {multiplier:0.#}×｜誘餌彈 {Mathf.CeilToInt(4f * multiplier)}" +
                $"｜導彈 {GameRules.MissileCompensationForEnemyCount(0, game.EnemyCount)}/" +
                $"{GameRules.MissileCompensationForEnemyCount(1, game.EnemyCount)}/" +
                $"{GameRules.MissileCompensationForEnemyCount(2, game.EnemyCount)}" +
                (aircraft.IsYamato ? "｜彈藥無限" : $"｜機砲 {gunAmmo}");
            Text(details, "Enemy Compensation", compensation, 15,
                TextAlignmentOptions.Center, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(-230, -270), new Vector2(460, 36), TextColor);
        }
        CreateButton(details, "Loadout", "掛載設定", new Vector2(-230, -320),
            new Vector2(360, 76), () => game.GoToLoadout(), iconPath: "icons/png/ic_settings");
        Button launch = CreateButton(details, "Launch",
            game.NetworkRoomSelection ? "確認選機" : "出擊", new Vector2(230, -320),
            new Vector2(360, 76), () =>
            {
                if (game.NetworkRoomSelection)
                {
                    game.SelectAircraftById(aircraft.Id);
                    if (RoomController.I) RoomController.I.ReturnFromFighterSelection();
                }
                else game.StartNewGame(aircraft.Id);
            },
            iconPath: "icons/png/ic_play");
        launch.interactable = game.LoadoutValid && aircraft.ModelPrefab;
        CreateButton(root, "Back", game.NetworkRoomSelection ? "返回房間" : "返回難度",
            new Vector2(-800, -450),
            new Vector2(250, 72), () =>
            {
                if (game.NetworkRoomSelection && RoomController.I)
                    RoomController.I.ReturnFromFighterSelection();
                else game.Navigate(GameManager.State.Difficulty);
            },
            iconPath: "icons/png/ic_back");
    }

    void DrawLegacyHangar(GameManager game)
    {
        FullBackground("bg_hangar");
        FighterData aircraft = game.SelectedFighter;
        if (aircraft == null) return;
        Text(root, "AircraftName", aircraft.DisplayName, 36, TextAlignmentOptions.Left,
            Vector2.zero, Vector2.zero, new Vector2(422, 946), new Vector2(700, 70), TextColor);

        var preview = Panel("3D Preview", null,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(-250, 20), new Vector2(840, 620));
        var previewController = game.GetComponent<FighterPreviewController>();
        if (previewController && previewController.Texture)
        {
            var raw = new GameObject("Preview Render", typeof(RectTransform), typeof(RawImage));
            var rect = raw.GetComponent<RectTransform>();
            rect.SetParent(preview, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var rawImage = raw.GetComponent<RawImage>();
            rawImage.texture = previewController.Texture;
            rawImage.raycastTarget = false;
        }
        CreateButton(root, "Previous Aircraft", "◀", new Vector2(-600, 20),
            new Vector2(88, 88), () => game.SelectAircraftRelative(-1), iconPath: null);
        CreateButton(root, "Next Aircraft", "▶", new Vector2(600, 20),
            new Vector2(88, 88), () => game.SelectAircraftRelative(1), iconPath: null);

        var info = Panel("Aircraft Info", Sprite("ui/png/panel_info"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(620, 20), new Vector2(420, 620));
        string[] data =
        {
            $"生命　{aircraft.MaxHP:0}",
            $"最高速度　{aircraft.MaxSpeed:0} m/s",
            $"滾轉　{aircraft.RollSpeed:0}°/s",
            $"俯仰　{aircraft.PitchSpeed:0}°/s",
            $"掛載上限　{aircraft.PayloadLimit:0} kg",
            $"誘導彈　{CountermeasureController.CapacityFor(aircraft)} 枚"
        };
        for (int i = 0; i < data.Length; i++)
            Text(info, "Stat " + i, data[i], 24, TextAlignmentOptions.MidlineLeft,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0, 180 - i * 70), new Vector2(340, 50));
        CreateButton(info, "Loadout", "選擇掛載武器", new Vector2(0, -235),
            new Vector2(340, 76), () => game.Navigate(GameManager.State.Loadout));

        for (int i = 0; i < game.Fighters.Length; i++)
        {
            int index = i;
            float x = 170 + i * 158;
            var tab = CreateButton(root, "Tab " + i, (i + 1).ToString("00"),
                new Vector2(x - 960, -460), new Vector2(140, 88),
                () => game.SelectAircraft(index));
            var tabImage = tab.GetComponent<Image>();
            tabImage.sprite = i == game.AircraftIndex
                ? Sprite("ui/png/tab_aircraft_selected")
                : Sprite("ui/png/tab_aircraft_normal");
            tabImage.type = Image.Type.Sliced;
        }
        CreateButton(root, "Back", "返回難度", new Vector2(-760, -340),
            new Vector2(320, 76), () => game.Navigate(GameManager.State.Difficulty),
            iconPath: "icons/png/ic_back");
    }

    void AddFighterCard(RectTransform parent, FighterData fighter, string selectedId,
        GameManager game, FighterPreviewController previewController)
    {
        Button button = CreateButton(parent, "Fighter " + fighter.Id, "",
            Vector2.zero, new Vector2(0, 104),
            () => game.SelectAircraftById(fighter.Id));
        RectTransform rect = button.GetComponent<RectTransform>();
        LayoutElement element = button.gameObject.AddComponent<LayoutElement>();
        element.preferredHeight = 104;
        Image image = button.GetComponent<Image>();
        image.color = fighter.Id == selectedId ? new Color(.65f, 1f, .96f) : Color.white;

        var thumbnailObject = new GameObject("Thumbnail", typeof(RectTransform), typeof(RawImage));
        RectTransform thumbnailRect = thumbnailObject.GetComponent<RectTransform>();
        thumbnailRect.SetParent(rect, false);
        thumbnailRect.anchorMin = thumbnailRect.anchorMax = new Vector2(0, .5f);
        thumbnailRect.pivot = new Vector2(0, .5f);
        thumbnailRect.anchoredPosition = new Vector2(10, 0);
        thumbnailRect.sizeDelta = new Vector2(142, 84);
        RawImage thumbnail = thumbnailObject.GetComponent<RawImage>();
        thumbnail.texture = previewController ? previewController.GetThumbnail(fighter) : null;
        thumbnail.raycastTarget = false;
        thumbnail.enabled = thumbnail.texture; // 沒有模型時不顯示白色方塊

        Text(rect, "Fighter Name", fighter.DisplayName, 21, TextAlignmentOptions.MidlineLeft,
            new Vector2(0, .5f), new Vector2(1, .5f),
            new Vector2(72, 19), new Vector2(-180, 34), TextColor);
        Text(rect, "Fighter Subtitle", fighter.Generation + "・" + fighter.Role, 16,
            TextAlignmentOptions.MidlineLeft, new Vector2(0, .5f), new Vector2(1, .5f),
            new Vector2(72, -20), new Vector2(-180, 30), TextColor);
    }

    void DrawWeapons(GameManager game)
    {
        FullBackground("bg_hangar");
        FighterData aircraft = game.SelectedFighter;
        if (aircraft == null) return;
        Text(root, "PageTitle", "武器配置", 44, TextAlignmentOptions.Left,
            Vector2.zero, Vector2.zero, new Vector2(322, 946), new Vector2(500, 70), Cyan);
        Text(root, "Aircraft", aircraft.DisplayName, 26, TextAlignmentOptions.Left,
            Vector2.zero, Vector2.zero, new Vector2(322, 870), new Vector2(500, 50), TextColor);

        var gun = Panel("Gun Panel", Sprite("ui/png/panel_info"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(-360, 20), new Vector2(620, 560));
        Text(gun, "GunTitle", "機砲", 30, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 210), new Vector2(400, 50), Cyan);
        if (game.GunIndex >= 0)
        {
            if (WeaponCatalog.CanChangeGun(aircraft.Id))
            {
                CreateWeaponSelector(gun, GameRules.Guns[game.GunIndex].Name,
                    () => game.SetGunRelative(-1),
                    () => game.SetGunRelative(1),
                    new Vector2(0, 100));
            }
            else
            {
                Text(gun, "Fixed Gun", "固定機砲：" + GameRules.Guns[game.GunIndex].Name,
                    24, TextAlignmentOptions.Center,
                    new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                    new Vector2(0, 100), new Vector2(500, 60), TextColor);
            }
            CreateStatusIconInside(gun, "Gun Icon", "icons/png/ic_gun",
                new Vector2(0, 155), new Vector2(72, 72));
            var gunSpec = GameRules.Guns[game.GunIndex];
            Text(gun, "GunData", $"傷害　{gunSpec.Damage:0}\n射速　{gunSpec.FireRate:0}/s\n重量　{gunSpec.Weight:0} kg\n彈藥　{gunSpec.Ammo}",
                22, TextAlignmentOptions.Center,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0, -60), new Vector2(480, 220));
        }
        else
        {
            Text(gun, "No Gun", "無機砲\n此機型無相容機砲", 26, TextAlignmentOptions.Center,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                Vector2.zero, new Vector2(480, 120), Amber);
        }

        var missile = Panel("Missile Panel", Sprite("ui/png/panel_info"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(360, 20), new Vector2(620, 560));
        Text(missile, "MissileTitle", "導彈", 30, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 210), new Vector2(400, 50), Cyan);
        CreateWeaponSelector(missile, GameRules.Missiles[game.MissileIndex].Name,
            () => game.SetMissileRelative(-1),
            () => game.SetMissileRelative(1),
            new Vector2(0, 100));
        CreateStatusIconInside(missile, "Missile Icon", "icons/png/ic_missile",
            new Vector2(0, 155), new Vector2(72, 72));
        var missileSpec = GameRules.Missiles[game.MissileIndex];
        Text(missile, "MissileData", $"數量　{game.MissileCount}/{missileSpec.Maximum}\n命中率　{missileSpec.HitChance * 100:0}%\n傷害　{missileSpec.Damage:0}\n單枚重量　{missileSpec.Weight:0} kg",
            22, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, -60), new Vector2(480, 220));
        var minus = CreateButton(missile, "Minus", "−", new Vector2(-190, -195),
            new Vector2(80, 80), () => game.ChangeMissileCount(-1));
        var plus = CreateButton(missile, "Plus", "＋", new Vector2(190, -195),
            new Vector2(80, 80), () => game.ChangeMissileCount(1));
        minus.interactable = game.MissileCount > 0;
        plus.interactable = game.MissileCount < GameRules.Missiles[game.MissileIndex].Maximum;

        Color weightColor = game.LoadoutOverweight ? Red : Green;
        Text(root, "Weight", $"目前重量　{game.SelectedLoadoutWeight:0} / {game.SelectedPayloadLimit:0} kg",
            28, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, -360), new Vector2(700, 50), weightColor);
        var weightBar = new GameObject("Weight Bar", typeof(RectTransform), typeof(Image));
        var weightRect = weightBar.GetComponent<RectTransform>();
        weightRect.SetParent(root, false);
        weightRect.anchorMin = weightRect.anchorMax = new Vector2(.5f, .5f);
        weightRect.pivot = new Vector2(.5f, .5f);
        weightRect.anchoredPosition = new Vector2(0, -410);
        weightRect.sizeDelta = new Vector2(700, 18);
        var weightImage = weightBar.GetComponent<Image>();
        weightImage.sprite = Sprite("ui/png/slider_track");
        weightImage.type = Image.Type.Sliced;
        weightImage.raycastTarget = false;
        var weightFillObject = new GameObject("Weight Fill", typeof(RectTransform), typeof(Image));
        var weightFillRect = weightFillObject.GetComponent<RectTransform>();
        weightFillRect.SetParent(weightRect, false);
        weightFillRect.anchorMin = Vector2.zero;
        weightFillRect.anchorMax = Vector2.one;
        weightFillRect.offsetMin = Vector2.zero;
        weightFillRect.offsetMax = Vector2.zero;
        var weightFill = weightFillObject.GetComponent<Image>();
        weightFill.sprite = Sprite("ui/png/slider_fill");
        weightFill.type = Image.Type.Filled;
        weightFill.fillMethod = Image.FillMethod.Horizontal;
        weightFill.fillAmount = Mathf.Clamp01(game.SelectedLoadoutWeight / Mathf.Max(game.SelectedPayloadLimit, 1));
        weightFill.color = weightColor;
        weightFill.raycastTarget = false;
        if (game.LoadoutOverweight)
            Text(root, "Overweight Warning",
                "超過掛載上限：速度最多降低 25%，機動最多降低 35%。仍可出擊。",
                21, TextAlignmentOptions.Center, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0, -330), new Vector2(900, 42), Red);
        var launch = CreateButton(root, "Launch",
            game.NetworkRoomSelection ? "套用掛載" : "起飛",
            new Vector2(220, -450), new Vector2(360, 80), () =>
            {
                if (game.NetworkRoomSelection && RoomController.I)
                    RoomController.I.ReturnFromLoadout();
                else game.StartNewGame();
            },
            iconPath: "icons/png/ic_play");
        launch.interactable = aircraft.ModelPrefab && game.LoadoutValid;
        if (!aircraft.ModelPrefab)
            Text(root, "Missing Model Hint", "等待模型資源，尚無法起飛", 24, TextAlignmentOptions.Center,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0, 340), new Vector2(700, 50), Red);
        CreateButton(root, "Back", "返回機庫", new Vector2(-220, -450),
            new Vector2(360, 80), () => game.Navigate(GameManager.State.AircraftSelect),
            iconPath: "icons/png/ic_back");
    }

    void CreateWeaponSelector(RectTransform parent, string name, Action previous, Action next, Vector2 position)
    {
        CreateButton(parent, "Previous", "◀", new Vector2(position.x - 230, position.y),
            new Vector2(80, 80), previous);
        Text(parent, "WeaponName", name, 26, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            position, new Vector2(340, 50), TextColor);
        CreateButton(parent, "Next", "▶", new Vector2(position.x + 230, position.y),
            new Vector2(80, 80), next);
    }

    void DrawPause(GameManager game)
    {
        FullBackground("bg_battle");
        var dim = new GameObject("Pause Dim", typeof(RectTransform), typeof(Image));
        var dimRect = dim.GetComponent<RectTransform>();
        dimRect.SetParent(root, false);
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = Vector2.zero;
        dimRect.offsetMax = Vector2.zero;
        dim.GetComponent<Image>().color = new Color(.01f, .04f, .08f, .78f);

        var panel = Panel("Pause Panel", Sprite("ui/png/window_dialog"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 0), new Vector2(560, 620));
        Text(panel, "Pause Title", "暫停", 36, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 230), new Vector2(400, 60), Cyan);
        CreateButton(panel, "Resume", "繼續", new Vector2(0, 120),
            new Vector2(360, 80), () => game.SetPaused(false));
        CreateButton(panel, "Restart", "重新開始", new Vector2(0, 20),
            new Vector2(360, 80), () => game.Restart());
        CreateButton(panel, "Pause Settings", "設定", new Vector2(0, -80),
            new Vector2(360, 80), () =>
            {
                game.Navigate(GameManager.State.Settings);
            });
        CreateButton(panel, "Pause Controls", "操作說明", new Vector2(0, -180),
            new Vector2(360, 80), () =>
            {
                pausedInstructions = true;
                game.Navigate(GameManager.State.Instructions);
            });
        CreateButton(panel, "Pause Menu", "返回主頁", new Vector2(0, -280),
            new Vector2(360, 80), () => game.ReturnToMenu(), true);
    }

    void DrawResult(GameManager game)
    {
        FighterData resultFighter = Array.Find(game.Fighters,
            fighter => fighter.Id == game.BattleFighterId);
        FullBackground(game.Won ? "bg_result_win" : "bg_result_lose");
        var chevron = Sprite(game.Won ? "ui/png/chevron_bar_win" : "ui/png/chevron_bar_lose");
        Text(root, "Result", game.Won ? "YOU WIN" : "YOU LOSE", 72,
            TextAlignmentOptions.Right,
            new Vector2(1, 1), new Vector2(1, 1),
            new Vector2(-420, -120), new Vector2(700, 100),
            game.Won ? Amber : Red);

        bool networkResult = game.IsNetworkBattle;
        var stats = Panel("Result Stats", chevron,
            new Vector2(1, .5f), new Vector2(1, .5f),
            new Vector2(-360, 20), new Vector2(560, networkResult ? 500 : 420));
        RectTransform modelPanel = Panel("Result Fighter Preview", null,
            new Vector2(.25f, .55f), new Vector2(.25f, .55f),
            Vector2.zero, new Vector2(680, 460));
        var modelImageObject = new GameObject("Result Fighter Model",
            typeof(RectTransform), typeof(RawImage));
        RectTransform modelImageRect = modelImageObject.GetComponent<RectTransform>();
        modelImageRect.SetParent(modelPanel, false);
        modelImageRect.anchorMin = Vector2.zero;
        modelImageRect.anchorMax = Vector2.one;
        modelImageRect.offsetMin = new Vector2(8, 8);
        modelImageRect.offsetMax = new Vector2(-8, -8);
        // Panel() 沒有 sprite 時會填深色底，結算畫面不需要
        modelPanel.GetComponent<Image>().enabled = false;
        RawImage modelImage = modelImageObject.GetComponent<RawImage>();
        FighterPreviewController previewController = game.GetComponent<FighterPreviewController>();
        modelImage.texture = previewController ? previewController.Texture : null;
        modelImage.raycastTarget = false;
        if (!resultFighter || !resultFighter.ModelPrefab)
            Text(modelPanel, "Missing Fighter Model", "找不到所選戰機模型",
                24, TextAlignmentOptions.Center, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, Red);

        float gunAccuracy = game.GunShotsFired > 0
            ? (float)game.GunHits / game.GunShotsFired * 100f : 0f;
        float missileAccuracy = game.MissileShotsFired > 0
            ? (float)game.MissileHits / game.MissileShotsFired * 100f : 0f;
        string[] labels;
        if (networkResult)
        {
            float hostGunAccuracy = game.HostGunShots > 0
                ? (float)game.HostGunHits / game.HostGunShots * 100f : 0f;
            float guestGunAccuracy = game.GuestGunShots > 0
                ? (float)game.GuestGunHits / game.GuestGunShots * 100f : 0f;
            float hostMissileAccuracy = game.HostMissileShots > 0
                ? (float)game.HostMissileHits / game.HostMissileShots * 100f : 0f;
            float guestMissileAccuracy = game.GuestMissileShots > 0
                ? (float)game.GuestMissileHits / game.GuestMissileShots * 100f : 0f;
            RoomController room = RoomController.I;
            string hostName = room && room.HostPlayer != null ? room.HostPlayer.playerName : "主機";
            string guestName = room && room.GuestPlayer != null ? room.GuestPlayer.playerName : "訪客";
            var networkLabels = new List<string>
            {
                $"戰鬥耗時　{FormatTime(game.BattleDuration)}",
                $"{hostName} 機砲命中率　{hostGunAccuracy:0.0}%",
                $"{guestName} 機砲命中率　{guestGunAccuracy:0.0}%",
                $"{hostName} 導彈命中率　{hostMissileAccuracy:0.0}%",
                $"{guestName} 導彈命中率　{guestMissileAccuracy:0.0}%",
                $"誘導彈閃避　{game.CountermeasureEvades} 次"
            };
            if (game.IsCooperativeBattle)
                networkLabels.Insert(1, $"擊墜敵機　{game.EnemyKills} / {game.EnemyCount}");
            labels = networkLabels.ToArray();
        }
        else
        {
            labels = new[]
            {
                $"戰鬥耗時　{FormatTime(game.BattleDuration)}",
                $"擊墜敵機　{game.EnemyKills} / {game.EnemyCount}",
                $"機砲命中率　{gunAccuracy:0.0}%",
                $"導彈命中率　{missileAccuracy:0.0}%",
                $"誘導彈閃避　{game.CountermeasureEvades} 次"
            };
        }
        for (int i = 0; i < labels.Length; i++)
            Text(stats, "Result Stat " + i, labels[i], networkResult ? 20 : 24, TextAlignmentOptions.Left,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(20, networkResult ? 170 - i * 62 : 120 - i * 90),
                new Vector2(480, 54), TextColor);

        Text(root, "Result Aircraft", resultFighter ? resultFighter.DisplayName : "",
            30, TextAlignmentOptions.Center,
            new Vector2(.5f, 0), new Vector2(.5f, 0),
            new Vector2(-350, 250), new Vector2(500, 60), TextColor);
        string replayText = game.IsNetworkBattle && RoomController.I &&
            RoomController.I.ReplayVotePending ? "已同意，等待對手" :
            game.IsNetworkBattle ? "同意再戰" : "再次戰鬥";
        Button replay = CreateButton(root, "Replay", replayText,
            networkResult ? new Vector2(-650, -450) : new Vector2(-700, -450),
            networkResult ? new Vector2(300, 80) : new Vector2(360, 80),
            () => game.Restart(), iconPath: "icons/png/ic_retry");
        if (game.IsNetworkBattle)
            replay.interactable = RoomController.I && RoomController.I.IsConnected;
        if (game.IsNetworkBattle)
        {
            Button returnRoom = CreateButton(root, "Result Return Room", "返回房間",
                new Vector2(-320, -450), new Vector2(300, 80),
                () => { if (RoomController.I) RoomController.I.ReturnToRoom(); });
            returnRoom.interactable = RoomController.I && RoomController.I.IsConnected;
            CreateButton(root, "Result Leave Network", "離開連線",
                new Vector2(10, -450), new Vector2(300, 80),
                () => { if (RoomController.I) RoomController.I.LeaveRoom(); },
                iconPath: "icons/png/ic_home");
        }
        else
            CreateButton(root, "Result Menu", "返回主頁", new Vector2(-320, -450),
                new Vector2(360, 80), () => game.ReturnToMenu(), iconPath: "icons/png/ic_home");
    }

    void DrawVersus(GameManager game)
    {
        var shade = new GameObject("VS Background", typeof(RectTransform), typeof(Image));
        RectTransform shadeRect = shade.GetComponent<RectTransform>();
        shadeRect.SetParent(root, false);
        shadeRect.anchorMin = Vector2.zero;
        shadeRect.anchorMax = Vector2.one;
        shadeRect.offsetMin = Vector2.zero;
        shadeRect.offsetMax = Vector2.zero;
        Image shadeImage = shade.GetComponent<Image>();
        shadeImage.color = new Color(.015f, .035f, .07f, .78f);
        shadeImage.raycastTarget = false;

        CreateVersusPanel("Player VS Panel", game.SelectedFighter, true, new Vector2(-430, 30));
        CreateVersusPanel("Enemy VS Panel", game.EnemyFighter, false, new Vector2(430, 30));
        var emblem = new GameObject("VS Emblem", typeof(RectTransform), typeof(Image));
        RectTransform emblemRect = emblem.GetComponent<RectTransform>();
        emblemRect.SetParent(root, false);
        emblemRect.anchorMin = emblemRect.anchorMax = new Vector2(.5f, .5f);
        emblemRect.anchoredPosition = new Vector2(0, 60);
        emblemRect.sizeDelta = new Vector2(150, 150);
        Image emblemImage = emblem.GetComponent<Image>();
        emblemImage.sprite = Sprite("ui/png/vs_emblem");
        emblemImage.preserveAspect = true;
        emblemImage.raycastTarget = false;
        if (!emblemImage.sprite)
            Text(root, "VS", "VS", 56, TextAlignmentOptions.Center,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 60),
                new Vector2(150, 100), Cyan);

        countdownText = Text(root, "VS Countdown", "", 64, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -250),
            new Vector2(400, 90), Amber);
        Text(root, "VS Hint", game.IsCooperativeBattle
                ? $"合作編隊迎頭交戰　我方 2 架　敵方 AI {game.EnemyCount} 架"
                : "戰機資料展示", 22, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -320),
            new Vector2(400, 40), TextColor);
        RefreshVersus(game);
    }

    void CreateVersusPanel(string name, FighterData fighter, bool player, Vector2 position)
    {
        if (!fighter) return;
        bool cooperative = GameManager.I && GameManager.I.IsCooperativeBattle;
        var panel = Panel(name, Sprite(player || cooperative
                ? "ui/png/panel_vs_blue" : "ui/png/panel_vs_red"),
            new Vector2(.5f, .5f), new Vector2(.5f, .5f), position, new Vector2(600, 500));
        string teamLabel = player ? "玩家戰機 / 藍色" : "敵方戰機 / 紅色";
        RoomController room = RoomController.I;
        if (GameManager.I && GameManager.I.IsNetworkBattle && room)
        {
            NetworkPlayerInfo playerInfo = player ? room.LocalPlayer :
                room.IsHost ? room.GuestPlayer : room.HostPlayer;
            if (playerInfo != null)
                teamLabel = cooperative
                    ? $"{playerInfo.playerName}（{(playerInfo == room.HostPlayer ? "我方長機" : "我方僚機")}）"
                    : $"{playerInfo.playerName}（{(playerInfo == room.HostPlayer ? "主機" : "訪客")}）";
        }
        else if (cooperative)
            teamLabel = player ? "我方長機" : "我方僚機";
        Text(panel, "Team", teamLabel, 22,
            TextAlignmentOptions.Center, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 205), new Vector2(520, 40), player || cooperative ? Cyan : Red);
        Text(panel, "Fighter Name", fighter.DisplayName, 30, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 155), new Vector2(520, 48), TextColor);
        FighterPreviewController previewController = GameManager.I
            ? GameManager.I.GetComponent<FighterPreviewController>()
            : null;
        var modelObject = new GameObject("Fighter Model", typeof(RectTransform), typeof(RawImage));
        RectTransform modelRect = modelObject.GetComponent<RectTransform>();
        modelRect.SetParent(panel, false);
        modelRect.anchorMin = modelRect.anchorMax = new Vector2(.5f, .5f);
        modelRect.anchoredPosition = new Vector2(0, 12);
        modelRect.sizeDelta = new Vector2(384, 240);
        RawImage modelImage = modelObject.GetComponent<RawImage>();
        modelImage.texture = previewController ? previewController.GetShowcaseTexture(fighter) : null;
        modelImage.raycastTarget = false;
        WeaponController armament = GameManager.I
            ? (player ? GameManager.I.Player : GameManager.I.Enemy)
            : null;
        string gunInfo = armament && armament.MaximumAmmo > 0
            ? $"{armament.Gun.Name} × {armament.MaximumAmmo}"
            : "無";
        string missileInfo = armament
            ? $"{armament.Missile.Name} × {armament.missiles}"
            : string.Join("、", fighter.Missiles ?? Array.Empty<string>());
        string weaponInfo = $"機砲：{gunInfo}　飛彈：{missileInfo}";
        string details = $"速度 {fighter.Speed}　機動 {fighter.Agility}　耐久 {fighter.Durability}\n" +
            $"雷達 {fighter.Radar}　鎖定 {fighter.LockDistanceKm} km　目標 {fighter.LockTargets}\n{weaponInfo}";
        if (cooperative)
        {
            string formationInfo = player
                ? $"\n彈藥補償倍率　{GameRules.CountermeasureCompensationForEnemyCount(GameManager.I.EnemyCount):0.#}×"
                : $"\n敵機數量　{GameManager.I.EnemyCount}";
            details += formationInfo;
        }
        TMP_Text info = Text(panel, "Fighter Stats", details, 20, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, -185), new Vector2(540, 120), TextColor);
        info.enableWordWrapping = true;
    }

    void RefreshVersus(GameManager game)
    {
        if (countdownText) countdownText.text = Mathf.CeilToInt(game.VersusRemaining).ToString();
    }

    void DrawEnding()
    {
        var dim = new GameObject("End Transition Dim", typeof(RectTransform), typeof(Image));
        RectTransform rect = dim.GetComponent<RectTransform>();
        rect.SetParent(root, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        dim.GetComponent<Image>().color = new Color(.01f, .03f, .06f, .62f);
        dim.GetComponent<Image>().raycastTarget = false;
        Text(root, "Destroyed", "TARGET DESTROYED", 56, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 40), new Vector2(900, 90), Amber);
        Text(root, "ResultTransition", "結算資料整理中…", 24, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, -50), new Vector2(600, 50), TextColor);
    }

    string FormatTime(float seconds)
    {
        int minutes = Mathf.FloorToInt(seconds / 60f);
        int remainder = Mathf.FloorToInt(seconds % 60f);
        return $"{minutes:00}:{remainder:00}";
    }

    // 以畫面角落或邊緣為基準的半透明科技風面板
    RectTransform HudPanel(string name, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var panel = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        panel.SetParent(root, false);
        panel.anchorMin = panel.anchorMax = panel.pivot = anchor;
        panel.anchoredPosition = position;
        panel.sizeDelta = size;
        var image = panel.GetComponent<Image>();
        image.color = HudFill;
        image.raycastTarget = false;
        Border(panel, new Vector2(0, 1), Vector2.one, new Vector2(0, 2));
        Border(panel, Vector2.zero, new Vector2(1, 0), new Vector2(0, 2));
        Border(panel, Vector2.zero, new Vector2(0, 1), new Vector2(2, 0));
        Border(panel, new Vector2(1, 0), Vector2.one, new Vector2(2, 0));
        return panel;
    }

    void Border(RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 size)
    {
        var line = new GameObject("Border", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        line.SetParent(parent, false);
        line.anchorMin = anchorMin;
        line.anchorMax = anchorMax;
        line.pivot = (anchorMin + anchorMax) * .5f;
        line.anchoredPosition = Vector2.zero;
        line.sizeDelta = size;
        var image = line.GetComponent<Image>();
        image.color = HudBorder;
        image.raycastTarget = false;
    }

    RingGraphic CreateRing(RectTransform parent, string name, float radius, Color color)
    {
        var ring = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<RingGraphic>();
        ring.rectTransform.SetParent(parent, false);
        ring.color = color;
        ring.raycastTarget = false;
        ring.SetRadius(radius);
        return ring;
    }

    TMP_Text HudText(RectTransform parent, string name, float fontSize, Vector2 position, Vector2 size,
        Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
    {
        var center = new Vector2(.5f, .5f);
        return Text(parent, name, "", fontSize, alignment, center, center, position, size, color);
    }

    void DrawCombat(GameManager game)
    {
        previousPlayerHp = game.Player ? game.Player.GetComponent<HealthSystem>().HP : -1f;

        // 左上：生命、機砲熱量、飛行數據
        var left = HudPanel("Player Status", new Vector2(0, 1), new Vector2(16, -16), new Vector2(345, 270));
        CreateStatusIconInside(left, "Player HP Icon", "icons/png/ic_hp",
            new Vector2(-147, 89), new Vector2(22, 22));
        HudText(left, "PlayerName", 18, new Vector2(10, 89), new Vector2(270, 24), Cyan).text = "我方戰機";
        playerHpText = HudText(left, "Player HP", 16, new Vector2(0, 65), new Vector2(313, 22), TextColor);
        playerHpSegments.Clear();
        CreateSegmentedBar(left, "Player HP Segments", "status/png/bar_fill_hp",
            new Vector2(0, 46), new Vector2(313, 11), playerHpSegments);
        heatText = HudText(left, "HeatLabel", 16, new Vector2(0, 22), new Vector2(313, 22), Amber);
        heatSegments.Clear();
        CreateSegmentedBar(left, "Heat Segments", "status/png/bar_fill_heat",
            new Vector2(0, 3), new Vector2(313, 11), heatSegments);
        flightText = HudText(left, "Flight Data", 16, new Vector2(0, -90), new Vector2(313, 88), TextColor);
        DrawManeuverSkillBar(game.SelectedFighter);

        // 右上：雷達
        var radar = HudPanel("Radar", Vector2.one, new Vector2(-16, -16), new Vector2(216, 216));
        CreateRing(radar, "Radar Outer", 77, HudBorder);
        CreateRing(radar, "Radar Inner", 39, HudBorder);
        string[] compassPoints = { "N", "E", "S", "W" };
        radarCompassLabels = new RectTransform[compassPoints.Length];
        for (int i = 0; i < compassPoints.Length; i++)
        {
            TMP_Text label = HudText(radar, "Compass " + compassPoints[i], 14, Vector2.zero,
                new Vector2(20, 20), Cyan, TextAlignmentOptions.Center);
            label.text = compassPoints[i];
            radarCompassLabels[i] = label.rectTransform;
        }
        CreateStatusIconInside(radar, "Radar Player", "status/png/radar_player",
            Vector2.zero, new Vector2(16, 16));
        teammateRadarMarker = CreateStatusIconInside(radar, "Radar Teammate",
            "icons/png/ic_plane", Vector2.zero, new Vector2(18, 18));
        teammateRadarMarker.gameObject.SetActive(false);
        radarEnemyMarker = CreateStatusIconInside(radar, "Radar Enemy", "icons/png/ic_enemy",
            Vector2.zero, new Vector2(22, 22));
        radarEnemyMarker.gameObject.SetActive(false);
        enemyRadarMarkers.Clear();
        for (int i = 0; i < 5; i++)
        {
            RectTransform marker = CreateStatusIconInside(radar, "Radar Enemy " + (i + 1),
                "icons/png/ic_enemy", Vector2.zero, new Vector2(18, 18));
            marker.gameObject.SetActive(false);
            enemyRadarMarkers.Add(marker);
        }

        // 敵機資料固定在雷達下方，畫面中央保持淨空
        enemyInfoPanel = HudPanel("Enemy Target Data", Vector2.one, new Vector2(-16, -244),
            new Vector2(216, 164));
        enemyNameText = HudText(enemyInfoPanel, "Enemy Name", 15, new Vector2(0, 64), new Vector2(196, 22), Red);
        enemyCountText = HudText(enemyInfoPanel, "Enemy Count", 14, new Vector2(0, 43),
            new Vector2(196, 20), Amber, TextAlignmentOptions.Center);
        enemyDistanceText = HudText(enemyInfoPanel, "Enemy Distance", 14, new Vector2(0, 22),
            new Vector2(196, 20), TextColor);
        enemyHpText = HudText(enemyInfoPanel, "Enemy HP", 14, new Vector2(0, 1), new Vector2(196, 20), TextColor);
        enemyHpFill = CreateCombatBar(enemyInfoPanel, "Enemy HP Bar",
            new Vector2(-98, -19), new Vector2(196, 7), Green);
        enemyLockText = HudText(enemyInfoPanel, "Enemy Lock", 14, new Vector2(0, -41),
            new Vector2(196, 20), Cyan);
        enemyLockFill = CreateCombatBar(enemyInfoPanel, "Enemy Lock Bar",
            new Vector2(-98, -60), new Vector2(196, 7), Cyan);
        enemyInfoPanel.gameObject.SetActive(false);

        // 右下：武器
        var right = HudPanel("Weapon Status", new Vector2(1, 0), new Vector2(-16, 16), new Vector2(330, 165));
        CreateStatusIconInside(right, "Weapon Icon", "icons/png/ic_missile",
            new Vector2(-138, 52), new Vector2(30, 30));
        weaponText = HudText(right, "Weapon Status", 16, new Vector2(20, 14), new Vector2(260, 112), TextColor);
        countermeasureText = HudText(right, "Countermeasure Status", 15, new Vector2(0, -62),
            new Vector2(300, 24), Amber, TextAlignmentOptions.Right);

        // 中央：準星、鎖定圈（提前量與鎖定標記跟著目標）
        lockRing = CreateRing(root, "Lock Ring", 100, HudBorder);
        lockRing.gameObject.SetActive(false);
        reticle = CreateStatusIcon("Reticle", "status/png/reticle_gun", Vector2.zero, new Vector2(96, 96));
        leadMarker = CreateStatusIcon("Lead Marker", "status/png/marker_lead", Vector2.zero, new Vector2(48, 48));
        leadMarker.gameObject.SetActive(false);
        lockMarker = CreateStatusIcon("Lock Marker", "status/png/lock_searching", Vector2.zero, new Vector2(96, 96));
        lockMarker.gameObject.SetActive(false);
        additionalLockMarkers.Clear();
        for (int i = 0; i < 4; i++)
        {
            RectTransform marker = CreateStatusIcon("Additional Lock Marker " + (i + 2),
                "status/png/lock_searching", Vector2.zero, new Vector2(76, 76));
            marker.gameObject.SetActive(false);
            additionalLockMarkers.Add(marker);
        }
        enemyDirectionIndicator = CreateStatusIcon("Enemy Direction", "icons/png/ic_turn",
            Vector2.zero, new Vector2(54, 54));
        enemyDirectionIndicator.gameObject.SetActive(false);

        countdownText = Text(root, "Countdown", "", 72, TextAlignmentOptions.Center,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(0, 80), new Vector2(300, 120), TextColor);
        var top = new Vector2(.5f, 1);
        hitText = Text(root, "Hit Prompt", "", 24, TextAlignmentOptions.Center,
            top, top, new Vector2(0, -230), new Vector2(345, 40), Amber);
        subtitleText = Text(root, "Combat Subtitle", "", 22, TextAlignmentOptions.Center,
            new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 72),
            new Vector2(760, 44), TextColor);

        // 中上：警告
        warningSlots.Clear();
        for (int i = 0; i < 4; i++)
        {
            var rect = HudPanel("Warning " + i, top, new Vector2(0, -16 - i * 46), new Vector2(345, 40));
            var warningText = Text(rect, "Warning Text " + i, "", 20,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, TextColor);
            var icon = CreateStatusIconInside(rect, "Warning Icon " + i, "icons/png/ic_warning",
                new Vector2(-145, 0), new Vector2(28, 28));
            warningSlots.Add(new WarningSlot
            {
                Root = rect,
                Text = warningText,
                Icon = icon.GetComponent<Image>()
            });
            rect.gameObject.SetActive(false);
        }

        lockWarning = new GameObject("Lock Warning", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var warningRect = lockWarning.rectTransform;
        warningRect.SetParent(root, false);
        warningRect.anchorMin = Vector2.zero;
        warningRect.anchorMax = Vector2.one;
        warningRect.offsetMin = Vector2.zero;
        warningRect.offsetMax = Vector2.zero;
        lockWarning.sprite = Sprite("fx/png/vignette_lock_warning");
        lockWarning.color = new Color(1f, 1f, 1f, 0f);
        lockWarning.raycastTarget = false;
        CreateFirstPersonHud();
    }

    void CreateFirstPersonHud()
    {
        firstPersonOverlay = new GameObject("First Person Flight HUD", typeof(RectTransform))
            .GetComponent<RectTransform>();
        firstPersonOverlay.SetParent(root, false);
        firstPersonOverlay.anchorMin = Vector2.zero;
        firstPersonOverlay.anchorMax = Vector2.one;
        firstPersonOverlay.offsetMin = Vector2.zero;
        firstPersonOverlay.offsetMax = Vector2.zero;
        Color hudColor = new Color(.36f, 1f, .68f, .92f);
        firstPersonHorizon = CreateFirstPersonLine("HUD Horizon", new Vector2(220, 2), hudColor);
        CreateFirstPersonAttitudeMarker(hudColor);
        CreateFirstPersonRollScale(hudColor);
        firstPersonReadout = Text(firstPersonOverlay, "HUD Flight Readout", "",
            19, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(35, -35), new Vector2(510, 34), hudColor);
        for (int i = 0; i < 8; i++)
        {
            RectTransform line = CreateFirstPersonLine("Pitch Ladder " + i,
                new Vector2(i % 2 == 0 ? 100 : 140, 2), new Color(.36f, 1f, .68f, .7f));
            firstPersonPitchLadder.Add(line);
        }
        CreateFirstPersonInfo(hudColor);
        firstPersonOverlay.gameObject.SetActive(false);
    }

    void CreateFirstPersonAttitudeMarker(Color color)
    {
        firstPersonAircraftMarker = CreateFirstPersonLine("Aircraft Attitude Marker", new Vector2(96, 4), color);
        firstPersonAircraftMarker.sizeDelta = new Vector2(96, 4);
        // 固定的飛機符號：不隨地平線移動。
        CreateFirstPersonLineChild(firstPersonAircraftMarker, "Marker Left", new Vector2(30, 3), new Vector2(-33, 0), color);
        CreateFirstPersonLineChild(firstPersonAircraftMarker, "Marker Right", new Vector2(30, 3), new Vector2(33, 0), color);
    }

    void CreateFirstPersonRollScale(Color color)
    {
        firstPersonRollTicks.Clear();
        float[] angles = { -60f, -45f, -30f, -20f, -10f, 10f, 20f, 30f, 45f, 60f };
        foreach (float angle in angles)
        {
            float radians = angle * Mathf.Deg2Rad;
            Vector2 pos = new Vector2(Mathf.Sin(radians) * 250f, 170f - Mathf.Cos(radians) * 45f);
            RectTransform tick = CreateFirstPersonLine("Roll Tick " + angle, new Vector2(Mathf.Abs(angle) >= 45 ? 5 : 3, 24), color);
            tick.anchoredPosition = pos;
            tick.localRotation = Quaternion.Euler(0, 0, -angle);
            firstPersonRollTicks.Add(tick);
        }
    }

    RectTransform CreateFirstPersonLineChild(RectTransform parent, string name, Vector2 size, Vector2 position, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rect = image.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        image.GetComponent<Image>().color = color;
        image.GetComponent<Image>().raycastTarget = false;
        return rect;
    }

    // 座艙資訊：左側本機與戰況、右側主目標、每架敵機一個框
    const int FirstPersonBoxCount = 8;
    // 座艙外框與字體統一使用透明綠
    static readonly Color FirstPersonGreen = new Color(.2f, 1f, .4f, .78f);
    TMP_Text firstPersonTargetInfo;
    readonly List<RectTransform> firstPersonBoxes = new List<RectTransform>();
    readonly List<TMP_Text> firstPersonBoxLabels = new List<TMP_Text>();
    readonly List<WeaponController> firstPersonContacts = new List<WeaponController>();
    float firstPersonBattleTime;

    void CreateFirstPersonInfo(Color color)
    {
        Vector2 center = new Vector2(.5f, .5f);
        // 速度／高度讀數移到畫面中央左側，避開左上角面板
        RectTransform readout = firstPersonReadout.rectTransform;
        readout.anchorMin = readout.anchorMax = center;
        readout.anchoredPosition = new Vector2(-440, -20);
        readout.anchoredPosition = new Vector2(-460, -20);
        readout.sizeDelta = new Vector2(340, 320);
        firstPersonTargetInfo = Text(firstPersonOverlay, "HUD Target Info", "", 26,
            TextAlignmentOptions.Right, center, center, new Vector2(460, -20),
            new Vector2(340, 320), color);
        EmphasizeFirstPersonText(firstPersonReadout, 26);
        EmphasizeFirstPersonText(firstPersonTargetInfo, 26);
        AddFirstPersonBackdrop(readout);
        AddFirstPersonBackdrop(firstPersonTargetInfo.rectTransform);

        firstPersonBoxes.Clear();
        firstPersonBoxLabels.Clear();
        for (int i = 0; i < FirstPersonBoxCount; i++)
        {
            RectTransform box = new GameObject("HUD Target Box " + i, typeof(RectTransform))
                .GetComponent<RectTransform>();
            box.SetParent(firstPersonOverlay, false);
            box.anchorMin = box.anchorMax = center;
            for (int side = 0; side < 4; side++)
            {
                var edge = new GameObject("Edge " + side, typeof(RectTransform), typeof(Image));
                RectTransform rect = edge.GetComponent<RectTransform>();
                rect.SetParent(box, false);
                bool horizontal = side < 2;
                bool high = side % 2 == 1;
                rect.anchorMin = horizontal ? new Vector2(0, high ? 1 : 0) : new Vector2(high ? 1 : 0, 0);
                rect.anchorMax = horizontal ? new Vector2(1, high ? 1 : 0) : new Vector2(high ? 1 : 0, 1);
                rect.sizeDelta = horizontal ? new Vector2(0, 4) : new Vector2(4, 0);
                edge.GetComponent<Image>().raycastTarget = false;
            }
            TMP_Text boxLabel = Text(box, "Label", "", 21, TextAlignmentOptions.Left,
                new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(108, 0),
                new Vector2(200, 60), color);
            EmphasizeFirstPersonText(boxLabel, 21);
            firstPersonBoxLabels.Add(boxLabel);
            box.gameObject.SetActive(false);
            firstPersonBoxes.Add(box);
        }
    }

    // 粗體加黑色描邊，亮天空與灰地面上都看得清楚
    void EmphasizeFirstPersonText(TMP_Text label, float size)
    {
        label.fontSize = size;
        label.fontStyle = FontStyles.Bold;
        label.color = FirstPersonGreen;
        label.outlineColor = new Color32(0, 30, 10, 170);
        label.outlineWidth = .16f;
    }

    // 文字後方的半透明深色底
    void AddFirstPersonBackdrop(RectTransform label)
    {
        var backdrop = new GameObject("HUD Backdrop", typeof(RectTransform), typeof(Image));
        RectTransform rect = backdrop.GetComponent<RectTransform>();
        rect.SetParent(firstPersonOverlay, false);
        rect.anchorMin = rect.anchorMax = label.anchorMin;
        rect.anchoredPosition = label.anchoredPosition;
        rect.sizeDelta = label.sizeDelta + new Vector2(24, 16);
        Image image = backdrop.GetComponent<Image>();
        image.color = new Color(0f, .12f, .04f, .35f);
        image.raycastTarget = false;
        for (int side = 0; side < 4; side++)
        {
            var edge = new GameObject("Frame " + side, typeof(RectTransform), typeof(Image));
            RectTransform line = edge.GetComponent<RectTransform>();
            line.SetParent(rect, false);
            bool horizontal = side < 2;
            bool high = side % 2 == 1;
            line.anchorMin = horizontal ? new Vector2(0, high ? 1 : 0) : new Vector2(high ? 1 : 0, 0);
            line.anchorMax = horizontal ? new Vector2(1, high ? 1 : 0) : new Vector2(high ? 1 : 0, 1);
            line.sizeDelta = horizontal ? new Vector2(0, 3) : new Vector2(3, 0);
            Image border = edge.GetComponent<Image>();
            border.color = FirstPersonGreen;
            border.raycastTarget = false;
        }
        label.SetAsLastSibling();
    }

    void UpdateFirstPersonInfo(WeaponController player, AircraftController aircraft)
    {
        GameManager game = GameManager.I;
        HealthSystem own = player.GetComponent<HealthSystem>();
        if (game.Current == GameManager.State.Countdown) firstPersonBattleTime = 0;
        else if (game.CanFight) firstPersonBattleTime += Time.deltaTime;

        firstPersonContacts.Clear();
        foreach (WeaponController enemy in game.Enemies)
        {
            HealthSystem health = enemy ? enemy.GetComponent<HealthSystem>() : null;
            if (health && !health.Dead) firstPersonContacts.Add(enemy);
        }

        for (int i = 0; i < firstPersonBoxes.Count; i++)
        {
            RectTransform box = firstPersonBoxes[i];
            Vector2 point = Vector2.zero;
            bool shown = i < firstPersonContacts.Count &&
                ProjectWorld(firstPersonContacts[i].transform.position, out point);
            box.gameObject.SetActive(shown);
            if (!shown) continue;
            WeaponController enemy = firstPersonContacts[i];
            HealthSystem health = enemy.GetComponent<HealthSystem>();
            int priority = player.TargetPriority(health);
            bool primary = player.target == health;
            Color color = FirstPersonGreen;
            box.anchoredPosition = point;
            box.sizeDelta = Vector2.one * (primary ? 64f : 46f);
            foreach (Image edge in box.GetComponentsInChildren<Image>())
                edge.color = color;
            float range = Vector3.Distance(player.transform.position, enemy.transform.position);
            TMP_Text label = firstPersonBoxLabels[i];
            label.color = color;
            label.text = (priority > 0 ? $"[{priority}] " : "") +
                $"HP {health.HP:0}\n{range:0} m";
        }

        int tracked = 0;
        foreach (HealthSystem candidate in player.TrackedTargets)
            if (candidate && !candidate.Dead) tracked++;
        int seconds = Mathf.FloorToInt(firstPersonBattleTime);
        float throttle = aircraft.TargetSpeed /
            Mathf.Max(aircraft.NominalEffectiveMaxSpeed, 1f) * 100f;
        string left = firstPersonReadout.text +
            $"\n節流閥 {throttle:0}%" +
            (own ? $"\n生命 {own.HP:0}/{own.Max:0}" : "") +
            $"\n敵機 {game.AliveEnemyCount}/{game.EnemyCount}　鎖定 ×{tracked}" +
            $"\n時間 {seconds / 60:00}:{seconds % 60:00}";
        if (!aircraft.IsYamato)
            left += $"\n機砲 {player.Ammo}　熱量 {player.Heat * 100:0}%" +
                $"\n導彈 {player.missiles}" +
                (player.Reload > 0 ? $"（裝填 {player.Reload:0.0}s）" : "");
        firstPersonReadout.text = left;

        HealthSystem target = player.target;
        firstPersonTargetInfo.color = firstPersonReadout.color;
        if (!target || target.Dead)
        {
            firstPersonTargetInfo.text = "無目標";
            return;
        }
        AircraftController other = target.GetComponent<AircraftController>();
        Vector3 offset = target.transform.position - player.transform.position;
        float closing = Vector3.Dot(
            aircraft.Velocity - (other ? other.Velocity : Vector3.zero), offset.normalized);
        float bearing = Vector3.SignedAngle(player.transform.forward,
            offset, player.transform.up);
        firstPersonTargetInfo.text =
            (other && other.Data ? other.Data.DisplayName : "敵方戰機") +
            $"\n距離 {offset.magnitude:0} m" +
            $"\n接近率 {closing * 3.6f:+0;-0;0} km/h" +
            $"\n方位 {bearing:+0;-0;0}°" +
            $"\n高度差 {offset.y:+0;-0;0} m" +
            $"\n生命 {target.HP:0}/{target.Max:0}" +
            $"\n鎖定 {player.Lock * 100:0}%" + (player.Locked ? "　可發射" : "");
    }

    RectTransform CreateFirstPersonLine(string name, Vector2 size, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rect = image.GetComponent<RectTransform>();
        rect.SetParent(firstPersonOverlay, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        Image graphic = image.GetComponent<Image>();
        graphic.color = color;
        graphic.raycastTarget = false;
        return rect;
    }

    void DrawManeuverSkillBar(FighterData fighter)
    {
        if (!fighter) return;

        var supported = new List<ManeuverCatalog.ManeuverInfo>();
        if (!fighter.Afterburner && fighter.Maneuvers != null)
        {
            foreach (string id in fighter.Maneuvers)
            {
                ManeuverCatalog.ManeuverInfo info = ManeuverCatalog.Find(id);
                if (info != null) supported.Add(info);
            }
            supported.Sort((left, right) => left.Key.CompareTo(right.Key));
        }
        int count = fighter.Afterburner ? 1 : supported.Count;
        if (count == 0) return;

        var barObject = new GameObject("Maneuver Skill Bar", typeof(RectTransform));
        RectTransform bar = barObject.GetComponent<RectTransform>();
        bar.SetParent(root, false);
        bar.anchorMin = bar.anchorMax = new Vector2(0, 1);
        bar.pivot = new Vector2(0, 1);
        bar.anchoredPosition = new Vector2(16, -294);
        bar.sizeDelta = new Vector2(345, 120);

        if (fighter.Afterburner)
        {
            ManeuverTuning tuning = ManeuverTuning.Current;
            float cooldown = tuning != null && tuning.afterburner != null
                ? tuning.afterburner.cooldown : 0f;
            CreateManeuverSkillSlot(bar, 0, "afterburner", "加力燃燒室", "1～5",
                cooldown, true, "06_Afterburner");
        }
        else
        {
            for (int i = 0; i < supported.Count; i++)
            {
                ManeuverCatalog.ManeuverInfo info = supported[i];
                ManeuverTuning tuning = ManeuverTuning.Current;
                ManeuverProfile profile = tuning != null ? tuning.Find(info.Id) : null;
                float cooldown = profile != null ? profile.cooldown : info.Cooldown;
                CreateManeuverSkillSlot(bar, i, info.Id, info.Name, info.Key.ToString(),
                    cooldown, false, ManeuverIconName(info.Id));
            }
        }

        maneuverStatusText = Text(bar, "Maneuver Status", "", 16, TextAlignmentOptions.Center,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(172.5f, -105),
            new Vector2(345, 20), TextColor);
    }

    void CreateManeuverSkillSlot(RectTransform bar, int index, string id, string name,
        string key, float cooldown, bool isAfterburner, string iconName)
    {
        const float slotSize = 64f;
        const float spacing = 6f;
        float x = index * (slotSize + spacing);

        var slotObject = new GameObject("Maneuver " + id, typeof(RectTransform), typeof(Image));
        RectTransform slotRect = slotObject.GetComponent<RectTransform>();
        slotRect.SetParent(bar, false);
        slotRect.anchorMin = slotRect.anchorMax = new Vector2(0, 1);
        slotRect.pivot = new Vector2(0, 1);
        slotRect.anchoredPosition = new Vector2(x, 0);
        slotRect.sizeDelta = new Vector2(slotSize, slotSize);

        Image frame = slotObject.GetComponent<Image>();
        frame.color = new Color(.025f, .07f, .12f, .82f);
        frame.raycastTarget = false;
        Outline outline = slotObject.AddComponent<Outline>();
        outline.effectColor = HudBorder;
        outline.effectDistance = new Vector2(2, 2);
        outline.useGraphicAlpha = false;

        var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        RectTransform iconRect = iconObject.GetComponent<RectTransform>();
        iconRect.SetParent(slotRect, false);
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(.5f, .5f);
        iconRect.pivot = new Vector2(.5f, .5f);
        iconRect.sizeDelta = new Vector2(58, 58);
        Image icon = iconObject.GetComponent<Image>();
        string resourcePath = "icons/png/maneuver/" + iconName;
        icon.sprite = Sprite(resourcePath);
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        if (!icon.sprite)
        {
            Debug.LogError("Missing maneuver HUD icon: Resources/JetFighterUI/" +
                resourcePath + ".png", this);
            TMP_Text fallback = Text(slotRect, "Icon Name Fallback", name, 12,
                TextAlignmentOptions.Center, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                Vector2.zero, new Vector2(58, 58), TextColor);
            fallback.enableWordWrapping = true;
            fallback.raycastTarget = false;
        }

        var maskObject = new GameObject("Cooldown Radial", typeof(RectTransform), typeof(Image));
        RectTransform maskRect = maskObject.GetComponent<RectTransform>();
        maskRect.SetParent(slotRect, false);
        maskRect.anchorMin = maskRect.anchorMax = new Vector2(.5f, .5f);
        maskRect.pivot = new Vector2(.5f, .5f);
        maskRect.sizeDelta = new Vector2(58, 58);
        Image mask = maskObject.GetComponent<Image>();
        mask.sprite = icon.sprite;
        mask.preserveAspect = true;
        mask.type = Image.Type.Filled;
        mask.fillMethod = Image.FillMethod.Radial360;
        mask.fillOrigin = 0;
        mask.fillClockwise = true;
        mask.color = new Color(0, 0, 0, isAfterburner ? .58f : .38f);
        mask.raycastTarget = false;
        maskObject.SetActive(false);

        TMP_Text cooldownText = Text(slotRect, "Cooldown Remaining", "", 14,
            TextAlignmentOptions.Center, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            Vector2.zero, new Vector2(58, 24), TextColor);
        cooldownText.raycastTarget = false;
        cooldownText.gameObject.SetActive(false);

        TMP_Text keyText = Text(bar, "Maneuver Key " + id, key, 18,
            TextAlignmentOptions.Center, new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(x + slotSize * .5f, -78), new Vector2(slotSize, 24), TextColor);
        keyText.raycastTarget = false;

        maneuverSkillSlots.Add(new ManeuverSkillSlot
        {
            Id = id,
            Name = name,
            IsAfterburner = isAfterburner,
            Cooldown = cooldown,
            Root = slotRect,
            Icon = icon,
            CooldownMask = mask,
            CooldownText = cooldownText,
            FrameOutline = outline
        });
    }

    static string ManeuverIconName(string id)
    {
        switch (id)
        {
            case "cobra": return "01_Cobra";
            case "pendulum": return "02_Bell";
            case "jturn": return "03_JTurn";
            case "kulbit": return "04_Kulbit";
            case "highg_roll": return "05_BarrelRoll";
            default: return id;
        }
    }

    void RefreshManeuverSkillBar(ManeuverController maneuvers)
    {
        if (maneuverSkillSlots.Count == 0) return;

        string status = maneuvers != null && maneuvers.AfterburnerActive
            ? "執行中　加力燃燒室"
            : maneuvers != null && !string.IsNullOrEmpty(maneuvers.CurrentManeuverName)
                ? "執行中　" + maneuvers.CurrentManeuverName
                : maneuvers != null ? maneuvers.StatusMessage : null;
        if (maneuverStatusText)
        {
            maneuverStatusText.text = status ?? "";
            maneuverStatusText.color = maneuvers != null &&
                (maneuvers.AfterburnerActive || !string.IsNullOrEmpty(maneuvers.CurrentManeuverName))
                    ? Amber : TextColor;
        }

        foreach (ManeuverSkillSlot slot in maneuverSkillSlots)
        {
            float remaining = maneuvers == null ? 0
                : slot.IsAfterburner
                    ? maneuvers.AfterburnerCooldownRemaining
                    : maneuvers.CooldownRemaining(slot.Id);
            bool active = maneuvers != null && (slot.IsAfterburner
                ? maneuvers.AfterburnerActive
                : !string.IsNullOrEmpty(maneuvers.CurrentManeuverName) &&
                    maneuvers.CurrentManeuverName == slot.Name);
            bool cooling = !active && remaining > 0;
            if (slot.WasCooling && !cooling && !active)
                slot.ReadyPulseRemaining = .2f;
            slot.WasCooling = cooling || (active && slot.WasCooling);

            slot.FrameOutline.effectColor = active
                ? new Color(1f, .86f, .2f, 1f)
                : cooling ? new Color(.55f, .61f, .68f, .72f) : HudBorder;
            slot.Icon.color = cooling && !slot.IsAfterburner
                ? new Color(.48f, .48f, .48f, 1f) : Color.white;
            slot.CooldownMask.gameObject.SetActive(cooling);
            slot.CooldownText.gameObject.SetActive(cooling);
            if (cooling)
            {
                slot.CooldownMask.fillAmount = slot.Cooldown > 0
                    ? Mathf.Clamp01(remaining / slot.Cooldown) : 1f;
                slot.CooldownText.text = remaining >= 10
                    ? Mathf.CeilToInt(remaining).ToString()
                    : remaining.ToString("0.0");
            }

            if (slot.ReadyPulseRemaining > 0)
            {
                slot.ReadyPulseRemaining = Mathf.Max(0, slot.ReadyPulseRemaining - Time.deltaTime);
                float progress = 1f - slot.ReadyPulseRemaining / .2f;
                float scale = 1f + .1f * Mathf.Sin(progress * Mathf.PI);
                slot.Root.localScale = Vector3.one * scale;
            }
            else
            {
                slot.Root.localScale = Vector3.one;
            }
        }
    }

    RectTransform CreateStatusIcon(string name, string spritePath, Vector2 anchoredPosition, Vector2 size)
    {
        var icon = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = icon.GetComponent<RectTransform>();
        rect.SetParent(root, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        icon.GetComponent<Image>().sprite = Sprite(spritePath);
        icon.GetComponent<Image>().preserveAspect = true;
        icon.GetComponent<Image>().raycastTarget = false;
        return rect;
    }

    RectTransform CreateStatusIconInside(RectTransform parent, string name, string spritePath,
        Vector2 anchoredPosition, Vector2 size)
    {
        var icon = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = icon.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        var image = icon.GetComponent<Image>();
        image.sprite = Sprite(spritePath);
        image.preserveAspect = true;
        image.raycastTarget = false;
        return rect;
    }

    void CreateSegmentedBar(RectTransform parent, string name, string spritePath,
        Vector2 position, Vector2 size, List<Image> segments)
    {
        const int count = 10;
        float gap = 6f;
        float segmentWidth = (size.x - gap * (count - 1)) / count;
        for (int i = 0; i < count; i++)
        {
            var segment = new GameObject(name + " " + i, typeof(RectTransform), typeof(Image));
            var rect = segment.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(
                position.x - size.x * .5f + segmentWidth * (.5f + i) + gap * i,
                position.y);
            rect.sizeDelta = new Vector2(segmentWidth, size.y);
            var image = segment.GetComponent<Image>();
            image.sprite = Sprite(spritePath);
            image.type = Image.Type.Sliced;
            image.color = TextColor;
            image.raycastTarget = false;
            segments.Add(image);
        }
    }

    static void FillSegments(List<Image> segments, float fill, Color active, Color inactive)
    {
        float exact = Mathf.Clamp01(fill) * segments.Count;
        for (int i = 0; i < segments.Count; i++)
            segments[i].color = i < Mathf.CeilToInt(exact) ? active : inactive;
    }

    Image CreateFilledBar(RectTransform parent, string name, string spritePath, Vector2 position, Vector2 size)
    {
        var bar = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = bar.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var image = bar.GetComponent<Image>();
        image.sprite = Sprite(spritePath);
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Horizontal;
        image.fillOrigin = 0;
        image.fillAmount = 1f;
        image.raycastTarget = false;
        return image;
    }

    Image CreateCombatBar(RectTransform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        var trackObject = new GameObject(name + " Track", typeof(RectTransform), typeof(Image));
        var trackRect = trackObject.GetComponent<RectTransform>();
        trackRect.SetParent(parent, false);
        trackRect.anchorMin = trackRect.anchorMax = new Vector2(.5f, .5f);
        trackRect.pivot = new Vector2(0, .5f);
        trackRect.anchoredPosition = position;
        trackRect.sizeDelta = size;
        var trackImage = trackObject.GetComponent<Image>();
        trackImage.sprite = Sprite("status/png/progress_fill");
        trackImage.color = BarTrack;
        trackImage.raycastTarget = false;

        var fillObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        var fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.SetParent(parent, false);
        fillRect.anchorMin = fillRect.anchorMax = new Vector2(.5f, .5f);
        fillRect.pivot = new Vector2(0, .5f);
        fillRect.anchoredPosition = position;
        fillRect.sizeDelta = size;
        var fillImage = fillObject.GetComponent<Image>();
        fillImage.sprite = Sprite("status/png/progress_fill");
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = 0;
        fillImage.fillAmount = 0;
        fillImage.color = color;
        fillImage.raycastTarget = false;
        return fillImage;
    }

    bool ProjectWorld(Vector3 world, out Vector2 local)
    {
        local = Vector2.zero;
        if (!Camera.main) return false;
        Vector3 screen = Camera.main.WorldToScreenPoint(world);
        if (screen.z <= 0) return false;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out local);
        return screen.x >= 0 && screen.x <= Screen.width && screen.y >= 0 && screen.y <= Screen.height;
    }

    void UpdateFirstPersonHud(WeaponController player, AircraftController aircraft)
    {
        Camera camera = Camera.main;
        CameraController controller = camera ? camera.GetComponent<CameraController>() : null;
        bool visible = controller && controller.IsFirstPerson;
        if (firstPersonOverlay) firstPersonOverlay.gameObject.SetActive(visible);
        if (!visible || !camera || !firstPersonHorizon || !firstPersonReadout) return;

        // 姿態儀必須讀取「戰機姿態」，不能讀取滑鼠視線。
        // 這樣玩家左右看時，地平線不會跟著頭部視角錯位。
        Vector3 forward = aircraft.transform.forward.normalized;
        float pitch = Mathf.Asin(Mathf.Clamp(Vector3.Dot(forward, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;

        Vector3 projectedWorldUp = Vector3.ProjectOnPlane(Vector3.up, forward);
        float roll = 0f;
        if (projectedWorldUp.sqrMagnitude > .0001f)
        {
            projectedWorldUp.Normalize();
            roll = Vector3.SignedAngle(projectedWorldUp, aircraft.transform.up, forward);
        }

        float horizonAngle = -roll;
        firstPersonHorizon.anchoredPosition = new Vector2(0, Mathf.Clamp(-pitch * 5f, -150f, 150f));
        firstPersonHorizon.localRotation = Quaternion.Euler(0, 0, horizonAngle);
        for (int i = 0; i < firstPersonPitchLadder.Count; i++)
        {
            int step = i < 4 ? -(i + 1) : i - 3;
            RectTransform ladder = firstPersonPitchLadder[i];
            ladder.anchoredPosition = new Vector2(0,
                Mathf.Clamp(-(pitch - step * 10f) * 5f, -180f, 180f));
            ladder.localRotation = Quaternion.Euler(0, 0, horizonAngle);
        }

        // 固定飛機符號永遠代表機體中心，不隨地平線上下或左右滾動。
        if (firstPersonAircraftMarker)
        {
            firstPersonAircraftMarker.anchoredPosition = Vector2.zero;
            firstPersonAircraftMarker.localRotation = Quaternion.identity;
        }

        float now = Time.unscaledTime;
        if (previousFirstPersonVelocityTime > 0)
        {
            float delta = Mathf.Max(.001f, now - previousFirstPersonVelocityTime);
            Vector3 acceleration = (aircraft.Velocity - previousFirstPersonVelocity) / delta;
            firstPersonG = Mathf.Clamp(1f +
                Vector3.Dot(acceleration, aircraft.transform.up) / 9.81f, -9f, 9f);
        }
        previousFirstPersonVelocity = aircraft.Velocity;
        previousFirstPersonVelocityTime = now;
        float heading = Mathf.Repeat(Mathf.Atan2(player.transform.forward.x,
            player.transform.forward.z) * Mathf.Rad2Deg, 360f);
        firstPersonReadout.color = FirstPersonGreen;
        firstPersonReadout.text =
            $"SPD {aircraft.Speed * 3.6f:0} km/h   ALT {player.transform.position.y:0} m\n" +
            $"HDG {heading:000}°   G {firstPersonG:0.0}";
        UpdateFirstPersonInfo(player, aircraft);
    }

    void RefreshCombat(GameManager game)
    {
        if (!game.Player) return;
        var player = game.Player;
        RoomController room = RoomController.I;
        WeaponController enemy = player.target ? player.target.GetComponent<WeaponController>() : null;
        if (!enemy)
            foreach (WeaponController candidate in game.Enemies)
            {
                HealthSystem candidateHealth = candidate ? candidate.GetComponent<HealthSystem>() : null;
                if (candidateHealth && !candidateHealth.Dead)
                {
                    enemy = candidate;
                    break;
                }
            }
        if (!enemy) return;
        var playerHealth = player.GetComponent<HealthSystem>();
        var enemyHealth = enemy.GetComponent<HealthSystem>();
        var aircraft = player.GetComponent<AircraftController>();
        if (!playerHealth || !enemyHealth || !aircraft) return;
        Color friendlyColor = colorAssist ? AccessibleBlue : Cyan;
        Color threatColor = colorAssist ? AccessibleOrange : Red;
        Color healthyColor = colorAssist ? AccessibleGreen : Green;

        float hpRatio = Mathf.Clamp01(playerHealth.HP / Mathf.Max(playerHealth.Max, 1));
        playerHpText.text = $"生命　{playerHealth.HP:0} / {playerHealth.Max:0}";
        FillSegments(playerHpSegments, hpRatio, hpRatio < .3f ? threatColor : healthyColor,
            BarTrack);

        float enemyHpRatio = Mathf.Clamp01(enemyHealth.HP / Mathf.Max(enemyHealth.Max, 1));
        enemyHpText.text = $"生命　{enemyHealth.HP:0}";
        enemyHpFill.fillAmount = enemyHpRatio;
        enemyHpFill.color = threatColor;
        enemyCountText.text = $"敵機　{game.AliveEnemyCount} / {game.EnemyCount}";
        FillSegments(heatSegments, player.Heat,
            player.Overheated ? threatColor : player.Heat > .7f
                ? (colorAssist ? AccessibleOrange : Amber) : friendlyColor,
            BarTrack);
        heatText.text = $"機砲熱量　{player.Heat * 100:0}%";
        heatText.color = player.Overheated ? threatColor : player.Heat > .7f
            ? (colorAssist ? AccessibleOrange : Amber) : friendlyColor;

        flightText.text =
            $"目標速度　{aircraft.TargetSpeed / Mathf.Max(aircraft.NominalEffectiveMaxSpeed, 1f) * 100:0}%\n" +
            $"速度　{aircraft.Speed * 3.6f:0} km/h\n" +
            $"高度　{player.transform.position.y:0} m";
        if (aircraft.CanHover)
            flightText.text += aircraft.Speed <= 1f ? "\n定點懸停" : "\n垂直起降／懸停";
        F14WingSweep wingSweep = player.GetComponent<F14WingSweep>();
        if (wingSweep)
            flightText.text += $"\nF-14 機翼　{(wingSweep.IsSwept ? "後掠" : "展開")}（{F14WingSweepKey}）";
        if (game.IsCooperativeBattle && game.Enemy && room)
        {
            HealthSystem teammate = game.Enemy.GetComponent<HealthSystem>();
            NetworkPlayerInfo teammateInfo = room.IsHost ? room.GuestPlayer : room.HostPlayer;
            if (teammate && teammateInfo != null)
            {
                float teammateDistance = Vector3.Distance(
                    player.transform.position, game.Enemy.transform.position);
                flightText.text += $"\n隊友 {teammateInfo.playerName}　生命 {teammate.HP:0}　{teammateDistance:0}m";
            }
        }
        UpdateFirstPersonHud(player, aircraft);
        ManeuverController maneuvers = player.GetComponent<ManeuverController>();
        RefreshManeuverSkillBar(maneuvers);

        var countermeasure = player.GetComponent<CountermeasureController>();
        YamatoWeaponController yamato = player.GetComponent<YamatoWeaponController>();
        if (yamato)
        {
            string primaryStatus = yamato.PrimaryChargeRemaining > 0
                ? $"蓄力中 {yamato.PrimaryChargeRemaining:0.0}s"
                : yamato.PrimaryCooldownRemaining > 0
                    ? $"冷卻 {yamato.PrimaryCooldownRemaining:0.0}s"
                    : "就緒";
            string bowStatus = yamato.BowChargeRemaining > 0
                ? $"蓄能中 {yamato.BowChargeRemaining:0.0}s"
                : yamato.FinalCooldownRemaining > 0
                    ? $"冷卻 {yamato.FinalCooldownRemaining:0.0}s"
                    : "就緒";
            weaponText.text = "彈藥　∞\n" +
                $"主砲雷射　左鍵（齊射傷害 50／{primaryStatus}）\n" +
                $"高射炮　G 切換（24 門／每次命中 5）　{(yamato.FlakEnabled ? "啟用中" : "關閉")}\n" +
                $"艦艏巨砲　Space／右鍵（傷害 676767／{bowStatus}）\n" +
                $"鎖定狀態　{(player.Locked ? "已鎖定" : "鎖定中")}";
        }
        else
        {
            string weaponName = player.missileSelected ? player.Missile.Name : player.Gun.Name;
            weaponText.text =
                $"目前武器　{weaponName}（Tab 切換）\n" +
                $"機砲彈藥　{player.Ammo}/{player.MaximumAmmo}\n" +
                $"AIM-9　{player.missiles}\nF1-F5 選擇目標／T 循環目標";
            if (player.Reload > 0)
                weaponText.text += $"\n導彈裝填　{player.Reload:0.0}s";
            if (player.missileSelected && player.CanFireMissile)
                weaponText.text += "\n釋放導彈";
        }
        if (countermeasure)
            countermeasureText.text = $"誘導彈　{countermeasure.Remaining}/{countermeasure.Capacity}";
        else
            countermeasureText.text = "";

        // 鎖定圈：半徑依實際鎖定半角（含難度倍率）換算
        Camera view = Camera.main;
        if (view && ProjectWorld(player.transform.position + player.transform.forward * player.lockRange,
            out Vector2 ringCenter))
        {
            float radius = Screen.height * .5f * Mathf.Tan(player.EffectiveLockAngle * Mathf.Deg2Rad) /
                Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            lockRing.gameObject.SetActive(true);
            lockRing.rectTransform.anchoredPosition = ringCenter;
            lockRing.SetRadius(radius / canvas.scaleFactor);
        }
        else lockRing.gameObject.SetActive(false);

        if (yamato)
        {
            reticle.gameObject.SetActive(true);
            reticle.anchoredPosition = Vector2.zero;
        }
        else if (ProjectWorld(player.transform.position + player.transform.forward * 400, out Vector2 aimPoint))
        {
            reticle.gameObject.SetActive(true);
            reticle.anchoredPosition = aimPoint;
        }
        else reticle.gameObject.SetActive(false);

        Vector2 enemyPoint = Vector2.zero;
        bool enemyVisible = !enemyHealth.Dead && ProjectWorld(enemy.transform.position, out enemyPoint);
        NetworkPlayerInfo opponent = game.IsNetworkBattle && room
            ? room.IsHost ? room.GuestPlayer : room.HostPlayer
            : null;
        FighterData targetData = enemy.GetComponent<AircraftController>()
            ? enemy.GetComponent<AircraftController>().Data : game.EnemyFighter;
        int targetPriority = player.TargetPriority(enemyHealth);
        enemyNameText.text = opponent != null
            ? $"{opponent.playerName} · {(targetData ? targetData.DisplayName : "戰機")}"
            : targetData ? targetData.DisplayName : "敵方戰機";
        if (targetPriority > 0 && game.Enemies.Length > 1)
            enemyNameText.text += $"　優先 {targetPriority}";
        enemyNameText.color = threatColor;
        enemyLockText.color = friendlyColor;
        if (radarEnemyMarker) radarEnemyMarker.gameObject.SetActive(false);
        if (enemyVisible)
        {
            lockMarker.gameObject.SetActive(true);
            lockMarker.anchoredPosition = enemyPoint;
            lockMarker.GetComponent<Image>().sprite = player.Locked
                ? Sprite("status/png/lock_done")
                : Sprite("status/png/lock_searching");
            enemyDirectionIndicator.gameObject.SetActive(false);
        }
        else
        {
            lockMarker.gameObject.SetActive(false);
            if (!enemyHealth.Dead && Camera.main)
            {
                Vector3 screen = Camera.main.WorldToScreenPoint(enemy.transform.position);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out Vector2 local);
                local.x = Mathf.Clamp(local.x, -root.rect.width * .5f + 36f, root.rect.width * .5f - 36f);
                local.y = Mathf.Clamp(local.y, -root.rect.height * .5f + 36f, root.rect.height * .5f - 36f);
                enemyDirectionIndicator.anchoredPosition = local;
                enemyDirectionIndicator.gameObject.SetActive(true);
                float angle = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
                enemyDirectionIndicator.localRotation = Quaternion.Euler(0, 0, angle - 90);
            }
            else enemyDirectionIndicator.gameObject.SetActive(false);
        }

        int extraMarkerIndex = 0;
        foreach (RectTransform marker in additionalLockMarkers)
            marker.gameObject.SetActive(false);
        foreach (HealthSystem tracked in player.TrackedTargets)
        {
            if (!tracked || tracked == enemyHealth || extraMarkerIndex >= additionalLockMarkers.Count)
                continue;
            RectTransform marker = additionalLockMarkers[extraMarkerIndex++];
            if (!ProjectWorld(tracked.transform.position, out Vector2 trackedPoint)) continue;
            marker.anchoredPosition = trackedPoint;
            Image image = marker.GetComponent<Image>();
            image.color = player.TargetPriority(tracked) == 2 ? Amber : friendlyColor;
            marker.gameObject.SetActive(true);
        }

        enemyInfoPanel.gameObject.SetActive(true);

        float distance = Vector3.Distance(player.transform.position, enemy.transform.position);
        enemyDistanceText.text = game.IsNetworkBattle && room
            ? $"距離 {distance:0}m / RTT {room.PingMilliseconds:0}ms"
            : $"距離　{distance:0} m";
        enemyDistanceText.color = game.IsNetworkBattle && room
            ? LatencyColor(room.PingMilliseconds) : TextColor;
        enemyLockText.text = $"鎖定進度　{player.Lock * 100:0}%";
        enemyLockFill.fillAmount = Mathf.Clamp01(player.Lock);
        int radarIndex = 0;
        foreach (RectTransform marker in enemyRadarMarkers)
        {
            marker.gameObject.SetActive(false);
        }
        foreach (WeaponController radarEnemy in game.Enemies)
        {
            HealthSystem health = radarEnemy ? radarEnemy.GetComponent<HealthSystem>() : null;
            if (!health || health.Dead || radarIndex >= enemyRadarMarkers.Count) continue;
            RectTransform marker = enemyRadarMarkers[radarIndex++];
            Vector3 relative = Quaternion.Inverse(player.transform.rotation) *
                (radarEnemy.transform.position - player.transform.position);
            Vector2 radarPoint = new Vector2(relative.x, relative.z);
            float radarRadius = 77f;
            if (radarPoint.sqrMagnitude > radarRadius * radarRadius)
                radarPoint = radarPoint.normalized * radarRadius;
            marker.anchoredPosition = radarPoint;
            marker.GetComponent<Image>().color = game.CanEnemyAttack(radarEnemy)
                ? threatColor : (colorAssist ? AccessibleOrange : Amber);
            marker.gameObject.SetActive(true);
        }
        bool showTeammate = game.IsCooperativeBattle && game.Enemy &&
            game.Enemy.GetComponent<HealthSystem>() &&
            !game.Enemy.GetComponent<HealthSystem>().Dead;
        if (teammateRadarMarker)
        {
            teammateRadarMarker.gameObject.SetActive(showTeammate);
            if (showTeammate)
            {
                Vector3 relative = Quaternion.Inverse(player.transform.rotation) *
                    (game.Enemy.transform.position - player.transform.position);
                Vector2 radarPoint = new Vector2(relative.x, relative.z);
                if (radarPoint.sqrMagnitude > 77f * 77f)
                    radarPoint = radarPoint.normalized * 77f;
                teammateRadarMarker.anchoredPosition = radarPoint;
                Image teammateIcon = teammateRadarMarker.GetComponent<Image>();
                if (teammateIcon) teammateIcon.color = friendlyColor;
            }
        }
        if (radarCompassLabels != null)
        {
            Vector3[] compassDirections =
                { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            for (int i = 0; i < radarCompassLabels.Length; i++)
            {
                Vector3 relativeDirection = Quaternion.Inverse(player.transform.rotation) *
                    compassDirections[i];
                Vector2 compassPoint = new Vector2(relativeDirection.x, relativeDirection.z).normalized;
                radarCompassLabels[i].anchoredPosition = compassPoint * 92f;
            }
        }

        if (!yamato && player.Locked && !player.missileSelected)
        {
            var targetAircraft = enemy.GetComponent<AircraftController>();
            Vector3 toEnemy = enemy.transform.position - player.transform.position;
            float flightTime = toEnemy.magnitude / Mathf.Max(player.Gun.Speed, 1);
            Vector3 lead = enemy.transform.position + targetAircraft.Velocity * flightTime;
            if (ProjectWorld(lead, out Vector2 leadPoint))
            {
                leadMarker.gameObject.SetActive(true);
                leadMarker.anchoredPosition = leadPoint;
            }
            else leadMarker.gameObject.SetActive(false);
        }
        else leadMarker.gameObject.SetActive(false);

        bool incoming = false;
        foreach (MissileController missile in MissileController.Active)
        {
            if (missile && missile.Target == playerHealth)
            {
                incoming = true;
                break;
            }
        }
        int lockCount = 0;
        var lockDirections = new List<string>();
        foreach (WeaponController attacker in game.Enemies)
            if (attacker && !attacker.GetComponent<HealthSystem>().Dead &&
                game.CanEnemyAttack(attacker) && attacker.Locked &&
                (!game.IsCooperativeBattle || game.GetEnemyTarget(attacker) == playerHealth))
            {
                lockCount++;
                Vector3 relative = player.transform.InverseTransformPoint(attacker.transform.position);
                string horizontal = relative.x >= 0 ? "右" : "左";
                string depth = relative.z >= 0 ? "前" : "後";
                lockDirections.Add(horizontal + depth);
            }
        bool enemyLocked = lockCount > 0;
        bool attacked = previousPlayerHp > 0 && playerHealth.HP + .01f < previousPlayerHp;
        // Hit feedback must not shake the camera; the cockpit remains stable.
        previousPlayerHp = playerHealth.HP;
        bool outOfRange = distance > player.lockRange;

        var warnings = new List<(string text, Color color)>();
        if (incoming) warnings.Add(("導彈來襲", threatColor));
        if (enemyLocked)
            warnings.Add(($"被 {lockCount} 架敵機鎖定（{string.Join("、", lockDirections)}）",
                threatColor));
        if (game.GetComponent<EngagementDirector>() &&
            game.GetComponent<EngagementDirector>().ReinforcementWarningRemaining > 0)
            warnings.Add(("另一架敵機接近中", colorAssist ? AccessibleOrange : Amber));
        if (attacked) warnings.Add(("受到攻擊", threatColor));
        if (outOfRange) warnings.Add(("超出鎖定範圍", colorAssist ? AccessibleOrange : Amber));
        for (int i = 0; i < warningSlots.Count; i++)
        {
            var slot = warningSlots[i];
            bool active = i < warnings.Count;
            slot.Root.gameObject.SetActive(active);
            if (!active) continue;
            var warning = warnings[i];
            slot.Text.text = warning.text;
            slot.Text.color = warning.color;
            slot.Icon.color = warning.color;
        }

        if (lockWarning)
        {
            float pulse = (Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f) + 1f) * .5f;
            Color warningColor = threatColor;
            warningColor.a = incoming || enemyLocked ? .12f + pulse * .28f : 0f;
            lockWarning.color = warningColor;
        }
        hitText.text = Time.time - player.LastHit < .8f && player.LastHit > 0
            ? "命中"
            : "";
        if (subtitleText)
        {
            string caption = incoming ? "飛彈來襲"
                : enemyLocked ? "敵機正在鎖定你"
                : attacked ? "戰機遭受攻擊"
                : player.Locked ? "目標已鎖定"
                : outOfRange ? "目標在鎖定範圍外"
                : "戰鬥中";
            subtitleText.gameObject.SetActive(subtitles);
            subtitleText.text = subtitles ? caption : "";
            subtitleText.color = incoming || enemyLocked || attacked
                ? threatColor
                : friendlyColor;
        }
        countdownText.text = game.Current == GameManager.State.Countdown
            ? Mathf.CeilToInt(game.Countdown).ToString()
            : "";
    }
}
