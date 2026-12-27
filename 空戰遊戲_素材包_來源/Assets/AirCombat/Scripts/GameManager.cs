using UnityEngine;
using UnityEngine.InputSystem;
using System.Linq;

public class GameManager : MonoBehaviour
{
    public enum State { MainMenu, Instructions, Settings, Difficulty, AircraftSelect, Loadout, Countdown, Playing, Over }
    public static GameManager I { get; private set; }
    public State Current { get; private set; }
    public float Countdown { get; private set; } = 3f;
    public bool Paused { get; private set; }
    public bool Won { get; private set; }
    public bool CanFight => Current == State.Playing && !Paused;
    public GameRules.Difficulty Difficulty { get; private set; } = GameRules.Difficulty.Normal;
    public GameRules.DifficultySpec DifficultySettings => GameRules.Difficulties[(int)Difficulty];
    public FighterData[] Fighters { get; private set; } = new FighterData[0];
    public FighterData SelectedFighter => Fighters.Length > AircraftIndex ? Fighters[AircraftIndex] : null;
    public string SelectedFighterId => SelectedFighter ? SelectedFighter.Id : null;
    public string BattleFighterId { get; private set; }
    public bool HasCompleteFighterCatalog { get; private set; }
    public FighterData EnemyFighter { get; private set; }
    public int AircraftIndex { get; private set; }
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

    void Awake()
    {
        I = this;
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
        SelectionRevision++;
    }

    public void SetGun(int index)
    {
        int next = Mathf.Clamp(index, 0, GameRules.Guns.Length - 1);
        if (next == GunIndex) return;
        GunIndex = next;
        MissileCount = Mathf.Min(MissileCount, GameRules.Missiles[MissileIndex].Maximum);
        SelectionRevision++;
    }

    public void SetGunRelative(int delta) =>
        SetGun((GunIndex + delta + GameRules.Guns.Length) % GameRules.Guns.Length);

    public void SetMissile(int index)
    {
        int next = Mathf.Clamp(index, 0, GameRules.Missiles.Length - 1);
        if (next == MissileIndex) return;
        MissileIndex = next;
        MissileCount = Mathf.Min(MissileCount, GameRules.Missiles[MissileIndex].Maximum);
        SelectionRevision++;
    }

    public void SetMissileRelative(int delta) =>
        SetMissile((MissileIndex + delta + GameRules.Missiles.Length) % GameRules.Missiles.Length);

    public bool ChangeMissileCount(int delta)
    {
        int next = Mathf.Clamp(MissileCount + delta, 0, GameRules.Missiles[MissileIndex].Maximum);
        if (next == MissileCount || (delta > 0 && GameRules.LoadoutWeight(GunIndex, MissileIndex, next) >
            SelectedFighter.PayloadLimit)) return false;
        MissileCount = next;
        SelectionRevision++;
        return true;
    }

    public float SelectedLoadoutWeight => GameRules.LoadoutWeight(GunIndex, MissileIndex, MissileCount);
    public bool LoadoutValid => SelectedFighter != null && SelectedLoadoutWeight <= SelectedFighter.PayloadLimit;

    public void Navigate(State destination)
    {
        if (destination == State.Settings && Player)
        {
            Paused = true;
            Time.timeScale = 0;
        }
        else if (destination == State.Playing)
        {
            Paused = false;
            Time.timeScale = 1;
        }
        Current = destination;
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
            Debug.LogWarning($"Cannot start with the current loadout: " +
                $"{SelectedLoadoutWeight:0} kg exceeds {SelectedFighter.PayloadLimit:0} kg for {SelectedFighter.Id}.");
            return;
        }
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

        Player.Configure(GameRules.Guns[GunIndex], GameRules.Missiles[MissileIndex],
            MissileCount, aircraft.PayloadLimit, GameRules.Missiles[MissileIndex].HitChance, difficulty.AimSpread);
        Player.lockAngle = AircraftSpecs.LockAngle(aircraft);
        Player.lockRange = aircraft.HasCatalogData
            ? Mathf.Clamp(aircraft.LockDistanceKm * 8f, 400f, 1440f)
            : 1100f;
        Player.LockTimeMultiplier = .85f;
        Enemy.Configure(GameRules.Guns[1], GameRules.Missiles[0], 3,
            enemyAircraft.PayloadLimit, GameRules.Missiles[0].HitChance * difficulty.EnemyAccuracy,
            1f / Mathf.Max(.65f, difficulty.EnemyAccuracy));
        Enemy.lockAngle = AircraftSpecs.LockAngle(enemyAircraft);
        Enemy.lockRange = enemyAircraft.HasCatalogData
            ? Mathf.Clamp(enemyAircraft.LockDistanceKm * 8f, 400f, 1440f)
            : 900f;
        Enemy.gunDamage *= difficulty.EnemyDamage;
        Enemy.DamageScale = difficulty.EnemyDamage;
        Enemy.missileSelected = true;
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
        Countdown = 3;
        nextFlybyTime = Time.time;
        nextCollisionDamage = Time.time;
        Current = State.Countdown;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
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
        if (AudioManager.I) AudioManager.I.StopBattle();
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
        root.AddComponent<CountermeasureController>();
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

        if (Current == State.Countdown && Countdown > 0) Countdown -= Time.deltaTime;
        if (Current == State.Countdown && Countdown <= 0)
        {
            Current = State.Playing;
            battleStartedAt = Time.time;
        }

        if (CanFight)
        {
            if (Time.time >= nextCollisionDamage &&
                Vector3.Distance(Player.transform.position, Enemy.transform.position) < 8)
            {
                nextCollisionDamage = Time.time + 1;
                Vector3 impact = (Player.transform.position + Enemy.transform.position) * .5f;
                Effect.Burst(impact, 14);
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

        bool locked = (Current == State.Playing || Current == State.Countdown) && !Paused;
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
        Current = State.MainMenu;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Destroyed(HealthSystem h)
    {
        if (Current == State.Over) return;
        Won = h.gameObject != Player.gameObject;
        Current = State.Over;
        BattleDuration = Mathf.Max(0, Time.time - battleStartedAt);
        Time.timeScale = 0;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        AudioManager.I.PlayResult(Won);
    }
}
