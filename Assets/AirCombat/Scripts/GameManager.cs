using UnityEngine;
using UnityEngine.InputSystem;
using System.Linq;

public class GameManager : MonoBehaviour
{
    const float VersusShowcaseDuration = 5f;
    const float CombatCountdownDuration = 3f;
    const float EnemyAttackGraceDuration = 3f;

    public enum State { MainMenu, Instructions, Settings, Difficulty, AircraftSelect, Loadout, Versus, Countdown, Playing, Ending, Over }
    public static GameManager I { get; private set; }
    public State Current { get; private set; }
    public float Countdown { get; private set; } = 5f;
    public float VersusRemaining { get; private set; }
    public bool Paused { get; private set; }
    public bool Won { get; private set; }
    public bool CanFight => Current == State.Playing && !Paused;
    public bool EnemyCanAttack => CanFight && Time.time >= enemyAttackAllowedAt;
    public GameRules.Difficulty Difficulty { get; private set; } = GameRules.Difficulty.Normal;
    public GameRules.DifficultySpec DifficultySettings => GameRules.Difficulties[(int)Difficulty];
    public FighterData[] Fighters { get; private set; } = new FighterData[0];
    public bool HasIntegratedFighterSelector { get; private set; }
    public FighterData SelectedFighter => Fighters.Length > AircraftIndex ? Fighters[AircraftIndex] : null;
    public string SelectedFighterId => SelectedFighter ? SelectedFighter.Id : null;
    public string BattleFighterId { get; private set; }
    public bool HasCompleteFighterCatalog { get; private set; }
    public FighterData EnemyFighter { get; private set; }
    public int AircraftIndex { get; private set; }
    public float SelectedPayloadLimit => SelectedFighter
        ? Mathf.Min(SelectedFighter.PayloadLimit, GameRules.GameplayPayloadLimit)
        : 0;
    public int GunIndex { get; private set; } = 1;
    public int MissileIndex { get; private set; } = 1;
    public int MissileCount { get; private set; } = 6;
    public float BattleDuration { get; private set; }
    public int ShotsFired { get; private set; }
    public int Hits { get; private set; }
    public int GunShotsFired { get; private set; }
    public int GunHits { get; private set; }
    public int MissileShotsFired { get; private set; }
    public int MissileHits { get; private set; }
    public int CountermeasureEvades { get; private set; }
    public const float ArenaRadius = 1500f;
    public int SelectionRevision { get; private set; }

    public WeaponController Player { get; private set; }
    public WeaponController Enemy { get; private set; }
    float battleStartedAt, nextFlybyTime, nextCollisionDamage;
    float enemyAttackAllowedAt;
    int lastCountdownSecond = 6;
    bool battleEnding;
    State settingsReturnState = State.MainMenu;
    bool settingsReturnPaused;
    bool hasSettingsReturn;

    void Awake()
    {
        I = this;
        WeaponCatalog.Load();
        LoadoutStore.Load();
        FighterData[] loadedFighters = Resources.LoadAll<FighterData>("Fighters/Data");
        FighterData[] catalogFighters = FighterCatalog.Load(loadedFighters);
        HasCompleteFighterCatalog = catalogFighters.Length == 21;
        string[] factions = { "US", "CN", "RU", "EU" };
        int[] expectedCounts = { 7, 5, 5, 4 };
        for (int i = 0; i < factions.Length && HasCompleteFighterCatalog; i++)
        {
            int factionCount = System.Array.FindAll(catalogFighters,
                fighter => fighter.Faction == factions[i]).Length;
            HasCompleteFighterCatalog = factionCount == expectedCounts[i];
        }
        int missingModels = System.Array.FindAll(catalogFighters, fighter => !fighter.ModelPrefab).Length;
        if (HasCompleteFighterCatalog && missingModels > 0)
            Debug.LogWarning($"{missingModels} 架戰機等待模型資源。放回 Model_fixed 後執行「空戰/從 fighters.json 建立 21 架戰機資產」。");
        Fighters = HasCompleteFighterCatalog ? catalogFighters : loadedFighters;
        System.Array.Sort(Fighters, (left, right) => left.SortOrder.CompareTo(right.SortOrder));
        if (!HasCompleteFighterCatalog)
        {
            Debug.LogError($"Expected 21 catalog FighterData assets under Resources/Fighters/Data, found {catalogFighters.Length}. " +
                "Check Assets/AirCombat/Resources/Fighters/Data/fighters.json.");
            AircraftIndex = Fighters.Length > 1 ? 1 : 0;
        }
        ApplyLoadoutForSelectedFighter();
        if (HasCompleteFighterCatalog && missingModels == 0)
        {
            var selector = gameObject.AddComponent<FighterSelect.FighterSelectMenu>();
            selector.ConfigureForGame(Fighters);
            HasIntegratedFighterSelector = true;
        }
        Time.timeScale = 1f;
        if (FindObjectOfType<Light>() == null)
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(50, -30, 0);
        }
        var cam = Camera.main;
        if (cam == null)
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cam = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
        }
        cam.farClipPlane = 6000;
        cam.fieldOfView = 60;
        CameraController cameraController = cam.GetComponent<CameraController>();
        if (!cameraController) cameraController = cam.gameObject.AddComponent<CameraController>();
        cameraController.enabled = false;
        gameObject.AddComponent<HUDController>();
        gameObject.AddComponent<AudioManager>();
        gameObject.AddComponent<FighterPreviewController>();
        Current = State.MainMenu;

        var rng = new System.Random(1);
        for (int i = 0; i < 80; i++)
        {
            var p = new Vector3(rng.Next(-1800, 1800), rng.Next(60, 900), rng.Next(-1800, 1800));
            Shape(PrimitiveType.Sphere, null, p, new Vector3(rng.Next(30, 90), 12, rng.Next(30, 70)), Color.white);
        }
    }

    public void SelectDifficulty(int index)
    {
        Difficulty = (GameRules.Difficulty)Mathf.Clamp(index, 0, GameRules.Difficulties.Length - 1);
        Current = State.AircraftSelect;
    }

    public void SelectAircraft(int index)
    {
        if (Fighters.Length == 0) return;
        int next = Mathf.Clamp(index, 0, Fighters.Length - 1);
        if (next == AircraftIndex) return;
        AircraftIndex = next;
        ApplyLoadoutForSelectedFighter();
        SelectionRevision++;
    }

    public bool SelectAircraftById(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        for (int i = 0; i < Fighters.Length; i++)
        {
            if (Fighters[i].Id != id) continue;
            SelectAircraft(i);
            return true;
        }
        Debug.LogError($"Cannot select fighter '{id}': no matching FighterData asset was loaded.");
        return false;
    }

    public void StartNewGame(string fighterId)
    {
        if (!SelectAircraftById(fighterId)) return;
        StartNewGame();
    }

    public void SelectAircraftRelative(int delta)
    {
        if (Fighters.Length == 0) return;
        AircraftIndex = (AircraftIndex + delta + Fighters.Length) % Fighters.Length;
        ApplyLoadoutForSelectedFighter();
        SelectionRevision++;
    }

    public void SetGun(int index)
    {
        if (index < 0 || index >= GameRules.Guns.Length ||
            (WeaponCatalog.IsLoaded && !WeaponCatalog.IsGunCompatible(SelectedFighterId, index)))
            return;
        int next = Mathf.Clamp(index, 0, GameRules.Guns.Length - 1);
        if (next == GunIndex) return;
        GunIndex = next;
        MissileCount = Mathf.Min(MissileCount, GameRules.Missiles[MissileIndex].Maximum);
        SaveSelectedLoadout();
        SelectionRevision++;
    }

    public void SetGunRelative(int delta)
    {
        if (WeaponCatalog.IsLoaded)
        {
            int next = WeaponCatalog.NextGun(SelectedFighterId, GunIndex, delta < 0 ? -1 : 1);
            if (next >= 0) SetGun(next);
            return;
        }
        SetGun((GunIndex + delta + GameRules.Guns.Length) % GameRules.Guns.Length);
    }

    public void SetMissile(int index)
    {
        if (index < 0 || index >= GameRules.Missiles.Length ||
            (WeaponCatalog.IsLoaded && !WeaponCatalog.IsMissileCompatible(SelectedFighterId, index)))
            return;
        int next = Mathf.Clamp(index, 0, GameRules.Missiles.Length - 1);
        if (next == MissileIndex) return;
        MissileIndex = next;
        MissileCount = Mathf.Min(MissileCount, GameRules.Missiles[MissileIndex].Maximum);
        SaveSelectedLoadout();
        SelectionRevision++;
    }

    public void SetMissileRelative(int delta)
    {
        if (WeaponCatalog.IsLoaded)
        {
            int next = WeaponCatalog.NextMissile(SelectedFighterId, MissileIndex, delta < 0 ? -1 : 1);
            if (next >= 0) SetMissile(next);
            return;
        }
        SetMissile((MissileIndex + delta + GameRules.Missiles.Length) % GameRules.Missiles.Length);
    }

    public bool ChangeMissileCount(int delta)
    {
        int next = Mathf.Clamp(MissileCount + delta, 0, GameRules.Missiles[MissileIndex].Maximum);
        if (next == MissileCount) return false;
        MissileCount = next;
        SaveSelectedLoadout();
        SelectionRevision++;
        return true;
    }

    public float SelectedLoadoutWeight => GameRules.LoadoutWeight(GunIndex, MissileIndex, MissileCount);
    public bool LoadoutOverweight => SelectedFighter != null &&
        SelectedLoadoutWeight > SelectedPayloadLimit;
    public bool LoadoutValid => SelectedFighter != null &&
        (!WeaponCatalog.IsLoaded ||
         (WeaponCatalog.IsMissileCompatible(SelectedFighterId, MissileIndex) &&
          (GunIndex < 0 || WeaponCatalog.IsGunCompatible(SelectedFighterId, GunIndex)) &&
          MissileCount >= 0 && MissileCount <= GameRules.Missiles[MissileIndex].Maximum));

    public void Navigate(State destination)
    {
        if (destination == State.Settings && Current != State.Settings)
        {
            settingsReturnState = Current;
            settingsReturnPaused = Paused;
            hasSettingsReturn = true;
            if (Player) SetPaused(true);
        }
        else if (destination == State.Playing)
        {
            SetPaused(false);
        }
        Current = destination;
    }

    public void ReturnFromSettings()
    {
        if (Current != State.Settings) return;
        Current = hasSettingsReturn ? settingsReturnState : State.MainMenu;
        bool restorePaused = hasSettingsReturn && settingsReturnPaused;
        hasSettingsReturn = false;
        SetPaused(restorePaused);
    }

    public void GoToLoadout()
    {
        Time.timeScale = 1;
        Paused = false;
        ClearBattle();
        Current = State.Loadout;
    }

    public void StartNewGame()
    {
        if (Fighters.Length == 0 || !SelectedFighter)
        {
            Debug.LogError("Cannot start a battle because no fighter is selected.");
            return;
        }
        if (!LoadoutValid)
        {
            Debug.LogError($"Cannot start with the current loadout: it is incompatible with {SelectedFighter.Id}.");
            if (AudioManager.I) AudioManager.I.Play2D("ui_error");
            return;
        }
        if (LoadoutOverweight)
            Debug.LogWarning($"Starting overweight: {SelectedLoadoutWeight:0} kg exceeds " +
                $"{SelectedPayloadLimit:0} kg for {SelectedFighter.Id}; speed and maneuverability are reduced.");
        FighterData aircraft = SelectedFighter;
        // 每場隨機挑選敵機（含與玩家同型）
        FighterData[] available = System.Array.FindAll(Fighters, fighter => fighter.ModelPrefab);
        FighterData enemyAircraft = available.Length > 0 ? available[Random.Range(0, available.Length)] : aircraft;
        if (!aircraft.ModelPrefab || !enemyAircraft.ModelPrefab)
        {
            FighterData missing = !aircraft.ModelPrefab ? aircraft : enemyAircraft;
            string prefabPath = string.IsNullOrEmpty(missing.PrefabPath)
                ? $"Assets/AirCombat/Resources/Fighters/Prefabs/{missing.Id}.prefab"
                : missing.PrefabPath;
            Debug.LogError($"Cannot start the battle: fighter ID '{missing.Id}' is missing prefab at " +
                $"{prefabPath}.", missing);
            return;
        }

        Time.timeScale = 1f;
        Paused = false;
        ClearBattle();
        BattleFighterId = aircraft.Id;

        GameRules.DifficultySpec difficulty = DifficultySettings;
        Player = Build("Player", new Vector3(0, 500, -500), 0, aircraft);
        Enemy = Build("Enemy", new Vector3(60, 520, 300), 180, enemyAircraft);
        EnemyFighter = enemyAircraft;
        Player.target = Enemy.GetComponent<HealthSystem>();
        Enemy.target = Player.GetComponent<HealthSystem>();

        int playerGunIndex = Mathf.Max(0, GunIndex);
        Player.Configure(GameRules.Guns[playerGunIndex], GameRules.Missiles[MissileIndex],
            MissileCount, SelectedPayloadLimit, GameRules.Missiles[MissileIndex].HitChance,
            difficulty.AimSpread, GunIndex >= 0);
        Player.lockAngle = AircraftSpecs.LockAngle(aircraft);
        Player.lockRange = aircraft.HasCatalogData
            ? Mathf.Clamp(aircraft.LockDistanceKm * 8f, 400f, 1440f)
            : 1100f;
        Player.LockTimeMultiplier = .85f;
        int enemyGunIndex = WeaponCatalog.IsLoaded ? WeaponCatalog.DefaultGun(enemyAircraft.Id) : 1;
        int enemyMissileIndex = WeaponCatalog.IsLoaded ? WeaponCatalog.DefaultMissile(enemyAircraft.Id) : 0;
        if (enemyMissileIndex < 0) enemyMissileIndex = 0;
        Enemy.Configure(GameRules.Guns[Mathf.Max(0, enemyGunIndex)],
            GameRules.Missiles[enemyMissileIndex], 3,
            Mathf.Min(enemyAircraft.PayloadLimit, GameRules.GameplayPayloadLimit),
            GameRules.Missiles[enemyMissileIndex].HitChance * difficulty.EnemyAccuracy,
            1f / Mathf.Max(.65f, difficulty.EnemyAccuracy), enemyGunIndex >= 0);
        Enemy.lockAngle = AircraftSpecs.LockAngle(enemyAircraft);
        Enemy.lockRange = enemyAircraft.HasCatalogData
            ? Mathf.Clamp(enemyAircraft.LockDistanceKm * 8f, 400f, 1440f)
            : 900f;
        Enemy.gunDamage *= difficulty.EnemyDamage;
        Enemy.DamageScale = difficulty.EnemyDamage;
        Enemy.missileSelected = enemyGunIndex < 0;
        Enemy.LockTimeMultiplier = difficulty.LockTime;
        Player.LockAngleMultiplier = difficulty.PlayerLockTolerance;
        Enemy.gameObject.AddComponent<EnemyAI>().Configure(difficulty);
        Player.gameObject.AddComponent<PlayerPilot>();

        Camera camera = Camera.main;
        CameraController cameraController = camera.GetComponent<CameraController>();
        camera.farClipPlane = Mathf.Max(6000f, camera.farClipPlane);
        camera.fieldOfView = 60;
        camera.cullingMask = ~0;
        cameraController.target = Player.transform;
        cameraController.enabled = true;
        camera.transform.SetPositionAndRotation(Player.transform.position + new Vector3(0, 6, -24),
            Player.transform.rotation);
        AudioManager.I.StartBattle(Player.transform, Enemy.transform);

        ShotsFired = Hits = 0;
        GunShotsFired = GunHits = 0;
        MissileShotsFired = MissileHits = 0;
        CountermeasureEvades = 0;
        battleStartedAt = Time.time;
        enemyAttackAllowedAt = 0;
        VersusRemaining = VersusShowcaseDuration;
        Countdown = CombatCountdownDuration;
        lastCountdownSecond = Mathf.CeilToInt(CombatCountdownDuration) + 1;
        battleEnding = false;
        nextFlybyTime = Time.time;
        nextCollisionDamage = Time.time;
        SetAircraftMotion(false);
        Current = State.Versus;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void ClearBattle()
    {
        foreach (MissileController missile in MissileController.Active.ToArray())
            if (missile) Destroy(missile.gameObject);
        foreach (ProjectileController projectile in FindObjectsOfType<ProjectileController>())
            Destroy(projectile.gameObject);
        if (Player) Destroy(Player.gameObject);
        if (Enemy) Destroy(Enemy.gameObject);
        Camera camera = Camera.main;
        if (camera)
        {
            CameraController cameraController = camera.GetComponent<CameraController>();
            if (cameraController) cameraController.enabled = false;
        }
        Player = null;
        Enemy = null;
        BattleFighterId = null;
        VersusRemaining = 0;
        if (AudioManager.I) AudioManager.I.StopBattle();
    }

    void SetAircraftMotion(bool enabled)
    {
        if (Player)
        {
            AircraftController flight = Player.GetComponent<AircraftController>();
            if (flight) flight.enabled = enabled;
        }
        if (Enemy)
        {
            AircraftController flight = Enemy.GetComponent<AircraftController>();
            if (flight) flight.enabled = enabled;
        }
    }

    public void RecordGunShot(WeaponController owner)
    {
        if (owner == Player)
        {
            ShotsFired++;
            GunShotsFired++;
        }
    }

    public void RecordMissileShot(WeaponController owner)
    {
        if (owner == Player)
        {
            ShotsFired++;
            MissileShotsFired++;
        }
    }

    public void RecordMissileHit(WeaponController owner)
    {
        if (owner == Player)
        {
            Hits++;
            MissileHits++;
        }
        if (owner) owner.ReportHit();
    }

    public void RecordGunHit(WeaponController owner)
    {
        if (owner == Player)
        {
            Hits++;
            GunHits++;
        }
        if (owner) owner.ReportHit();
    }

    public void RecordCountermeasureEvade()
    {
        CountermeasureEvades++;
    }

    public static GameObject Shape(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color color)
    {
        var g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().material.color = color;
        return g;
    }

    WeaponController Build(string name, Vector3 pos, float yaw, FighterData spec)
    {
        if (!spec.ModelPrefab)
        {
            Debug.LogError($"Fighter '{spec.Id}' has no model prefab assigned.", spec);
            return null;
        }

        GameObject root = Instantiate(spec.ModelPrefab, pos, Quaternion.Euler(0, yaw, 0));
        root.name = name;
        root.GetComponent<AircraftController>().Configure(spec);
        root.GetComponent<HealthSystem>().Init(spec.MaxHP);
        root.AddComponent<CountermeasureController>().Configure(spec);
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            renderer.enabled = true;
            renderer.gameObject.layer = 0;
            if (!renderer.sharedMaterial) continue;
        }
        return root.GetComponent<WeaponController>();
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (Current == State.Playing && kb.escapeKey.wasPressedThisFrame) SetPaused(!Paused);
            else if (Current == State.Over && kb.rKey.wasPressedThisFrame) Restart();
        }

        if (Current == State.Versus)
        {
            VersusRemaining = Mathf.Max(0, VersusRemaining - Time.deltaTime);
            if (VersusRemaining <= 0)
            {
                Countdown = CombatCountdownDuration;
                lastCountdownSecond = Mathf.CeilToInt(CombatCountdownDuration) + 1;
                SetAircraftMotion(true);
                Current = State.Countdown;
            }
        }

        else if (Current == State.Countdown)
        {
            Countdown = Mathf.Max(0, Countdown - Time.deltaTime);
            int second = Mathf.CeilToInt(Countdown);
            if (second != lastCountdownSecond)
            {
                lastCountdownSecond = second;
                if (AudioManager.I)
                    AudioManager.I.Play2D(second > 0 ? "countdown_beep" : "countdown_go");
            }
            if (Countdown <= 0)
            {
                Current = State.Playing;
                battleStartedAt = Time.time;
                enemyAttackAllowedAt = Time.time + EnemyAttackGraceDuration;
            }
        }

        if (CanFight)
        {
            if (Time.time >= nextCollisionDamage &&
                Vector3.Distance(Player.transform.position, Enemy.transform.position) < 8)
            {
                nextCollisionDamage = Time.time + 1;
                Vector3 impact = (Player.transform.position + Enemy.transform.position) * .5f;
                Effect.SmallExplosion(impact, 5f);
                AudioManager.I.PlayAt("explosion_small", impact);
                Player.GetComponent<HealthSystem>().Damage(25);
                Enemy.GetComponent<HealthSystem>().Damage(25);
            }
            Vector3 separation = Enemy.transform.position - Player.transform.position;
            Vector3 relativeVelocity = Enemy.GetComponent<AircraftController>().Velocity -
                Player.GetComponent<AircraftController>().Velocity;
            if (Time.time >= nextFlybyTime && separation.magnitude < 150 &&
                Vector3.Dot(separation.normalized, relativeVelocity) < -100)
            {
                AudioManager.I.PlayAt("flyby", (Player.transform.position + Enemy.transform.position) * .5f);
                nextFlybyTime = Time.time + 4;
            }
        }

        bool locked = Current == State.Playing && !Paused;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    public void SetPaused(bool p) { Paused = p; Time.timeScale = p ? 0 : 1; }
    public void Restart() { StartNewGame(); }

    public void ReturnToMenu()
    {
        Time.timeScale = 1;
        Paused = false;
        ClearBattle();
        hasSettingsReturn = false;
        Current = State.MainMenu;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Destroyed(HealthSystem h)
    {
        if (battleEnding || Current == State.Over || !Player || !Enemy) return;
        battleEnding = true;
        Won = h.gameObject != Player.gameObject;
        BattleDuration = Mathf.Max(0, Time.time - battleStartedAt);
        Current = State.Ending;
        FreezeAircraft(Player);
        FreezeAircraft(Enemy);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        StartCoroutine(FinishBattleAfterDestruction(h));
    }

    void FreezeAircraft(WeaponController aircraft)
    {
        AircraftController flight = aircraft.GetComponent<AircraftController>();
        if (flight) flight.enabled = false;
        PlayerPilot pilot = aircraft.GetComponent<PlayerPilot>();
        if (pilot) pilot.enabled = false;
        EnemyAI ai = aircraft.GetComponent<EnemyAI>();
        if (ai) ai.enabled = false;
    }

    System.Collections.IEnumerator FinishBattleAfterDestruction(HealthSystem destroyed)
    {
        Vector3 position = destroyed.transform.position;
        if (AudioManager.I) AudioManager.I.PlayAt("explosion_large", position);
        Effect.PlayVfx("flash", position, 1, .12f, 1, 10f, Color.white);
        yield return new WaitForSeconds(.12f);
        Effect.PlayVfx("explosion_4x4", position, 4, 1.2f, 18, 18f, new Color(1f, .55f, .2f));
        yield return new WaitForSeconds(.45f);
        Effect.PlayVfx("smoke_puff_4x4", position, 4, 1.8f, 14, 14f, new Color(.32f, .34f, .36f));
        yield return new WaitForSeconds(1.83f);
        foreach (Renderer renderer in destroyed.GetComponentsInChildren<Renderer>(true))
            renderer.enabled = false;
        Current = State.Over;
        if (AudioManager.I) AudioManager.I.PlayResult(Won);
    }

    void ApplyLoadoutForSelectedFighter()
    {
        if (!SelectedFighter) return;
        int gunIndex = WeaponCatalog.IsLoaded
            ? WeaponCatalog.DefaultGun(SelectedFighter.Id)
            : Mathf.Clamp(GunIndex, 0, GameRules.Guns.Length - 1);
        int missileIndex = WeaponCatalog.IsLoaded
            ? WeaponCatalog.DefaultMissile(SelectedFighter.Id)
            : Mathf.Clamp(MissileIndex, 0, GameRules.Missiles.Length - 1);
        LoadoutStore.Entry saved = LoadoutStore.Find(SelectedFighter.Id);
        if (saved != null && WeaponCatalog.IsLoaded)
        {
            int savedGun = WeaponCatalog.GunIndex(saved.gun);
            int savedMissile = WeaponCatalog.MissileIndex(saved.missile);
            if (WeaponCatalog.IsGunCompatible(SelectedFighter.Id, savedGun)) gunIndex = savedGun;
            if (WeaponCatalog.IsMissileCompatible(SelectedFighter.Id, savedMissile))
                missileIndex = savedMissile;
        }
        GunIndex = gunIndex;
        MissileIndex = Mathf.Max(0, missileIndex);
        MissileCount = saved != null
            ? Mathf.Clamp(saved.missileCount, 0, GameRules.Missiles[MissileIndex].Maximum)
            : Mathf.Min(4, GameRules.Missiles[MissileIndex].Maximum);
    }

    void SaveSelectedLoadout()
    {
        if (SelectedFighter)
            LoadoutStore.Save(SelectedFighter.Id, GunIndex, MissileIndex, MissileCount);
    }
}
