using UnityEngine;
using UnityEngine.InputSystem;
using System.Linq;
using System.Collections.Generic;

public class GameManager : MonoBehaviour
{
    public const float VersusShowcaseDuration = 5f;
    public const float CombatCountdownDuration = 3f;
    const float EnemyAttackGraceDuration = 3f;

    public enum State { MainMenu, Instructions, Settings, Difficulty, AircraftSelect, Loadout, Versus, Countdown, Playing, Ending, Over, NetworkMenu, NetworkRoom, ModeSelect, EnemyCountSelect }
    public static GameManager I { get; private set; }
    public State Current { get; private set; }
    public float Countdown { get; private set; } = 5f;
    public float VersusRemaining { get; private set; }
    public bool Paused { get; private set; }
    public bool Won { get; private set; }
    public bool CanFight => Current == State.Playing && !Paused &&
        (!IsNetworkBattle || disconnectTimeRemaining <= 0);
    public bool BattlePaused => !IsNetworkBattle && Paused &&
        (Current == State.Playing || (Current == State.Settings && settingsReturnState == State.Playing));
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
    public WeaponController[] Enemies { get; private set; } = new WeaponController[0];
    public int EnemyCount { get; private set; } = 1;
    public int AliveEnemyCount => Enemies.Count(enemy =>
        enemy && enemy.GetComponent<HealthSystem>() && !enemy.GetComponent<HealthSystem>().Dead);
    public int EnemyKills { get; private set; }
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
    public bool IsNetworkBattle { get; private set; }
    public bool IsCooperativeBattle { get; private set; }
    public bool NetworkMenuOpen { get; private set; }
    public bool NetworkSurrenderConfirm { get; private set; }
    public bool NetworkRoomSelection { get; private set; }
    public float DisconnectTimeRemaining => Mathf.Max(0, disconnectTimeRemaining);
    public string NetworkDisconnectReason { get; private set; }
    public int HostGunShots { get; private set; }
    public int HostGunHits { get; private set; }
    public int HostMissileShots { get; private set; }
    public int HostMissileHits { get; private set; }
    public int GuestGunShots { get; private set; }
    public int GuestGunHits { get; private set; }
    public int GuestMissileShots { get; private set; }
    public int GuestMissileHits { get; private set; }

    public WeaponController Player { get; private set; }
    public WeaponController Enemy { get; private set; }
    EngagementDirector engagementDirector;
    float battleStartedAt, nextFlybyTime, nextCollisionDamage;
    float enemyAttackAllowedAt;
    int lastCountdownSecond = 6;
    bool battleEnding;
    float disconnectTimeRemaining;
    float nextNetworkSnapshotTime;
    float networkBattleStartTime;
    int networkBattleSeed;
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
        HasCompleteFighterCatalog = catalogFighters.Length == 26;
        string[] factions = { "US", "CN", "RU", "EU", "OT" };
        int[] expectedCounts = { 7, 5, 6, 5, 3 };
        for (int i = 0; i < factions.Length && HasCompleteFighterCatalog; i++)
        {
            int factionCount = System.Array.FindAll(catalogFighters,
                fighter => fighter.Faction == factions[i]).Length;
            HasCompleteFighterCatalog = factionCount == expectedCounts[i];
        }
        int missingModels = System.Array.FindAll(catalogFighters, fighter => !fighter.ModelPrefab).Length;
        if (HasCompleteFighterCatalog && missingModels > 0)
            Debug.LogWarning($"{missingModels} 架戰機等待模型資源。確認模型已匯入後執行「空戰/從 fighters.json 建立 26 架戰機資產」。");
        Fighters = HasCompleteFighterCatalog ? catalogFighters : loadedFighters;
        System.Array.Sort(Fighters, (left, right) => left.SortOrder.CompareTo(right.SortOrder));
        if (!HasCompleteFighterCatalog)
        {
            Debug.LogError($"Expected 26 catalog FighterData assets under Resources/Fighters/Data, found {catalogFighters.Length}. " +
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
        Current = State.MainMenu;
        gameObject.AddComponent<NetworkSession>();
        gameObject.AddComponent<RoomController>();
        gameObject.AddComponent<HUDController>();
        gameObject.AddComponent<AudioManager>();
        gameObject.AddComponent<FighterPreviewController>();

        var rng = new System.Random(1);
        for (int i = 0; i < 80; i++)
        {
            var p = new Vector3(rng.Next(-1800, 1800), rng.Next(60, 900), rng.Next(-1800, 1800));
            Shape(PrimitiveType.Sphere, null, p, new Vector3(rng.Next(30, 90), 12, rng.Next(30, 70)), Color.white);
        }
    }

    public void OpenNetworkMenu()
    {
        NetworkRoomSelection = false;
        NetworkMenuOpen = false;
        if (RoomController.I) RoomController.I.ClearError();
        Current = State.NetworkMenu;
    }

    public void OpenNetworkRoom()
    {
        NetworkRoomSelection = false;
        Current = State.NetworkRoom;
    }

    public void BeginNetworkRoomSelection()
    {
        NetworkRoomSelection = true;
        // Multiplayer setup order: room mode/count -> difficulty -> fighter.
        Current = State.Difficulty;
    }

    public void ReturnToNetworkRoom()
    {
        NetworkRoomSelection = false;
        Current = State.NetworkRoom;
    }

    public void CloseNetworkMenu()
    {
        NetworkMenuOpen = false;
        NetworkSurrenderConfirm = false;
    }

    public void PressNetworkSurrender()
    {
        if (!NetworkSurrenderConfirm)
        {
            NetworkSurrenderConfirm = true;
            return;
        }
        NetworkSurrenderConfirm = false;
        if (RoomController.I) RoomController.I.SendSurrender();
    }

    public void StartNetworkBattle(NetworkRoomSnapshot room, bool localIsHost)
    {
        if (room == null || room.host == null || room.guest == null)
        {
            Debug.LogError("Cannot start LAN battle: room player data is incomplete.");
            return;
        }
        NetworkPlayerInfo local = localIsHost ? room.host : room.guest;
        NetworkPlayerInfo remote = localIsHost ? room.guest : room.host;
        FighterData localFighter = FindFighter(local.fighterId);
        FighterData remoteFighter = FindFighter(remote.fighterId);
        if (!IsValidNetworkFighter(local, localFighter) ||
            !IsValidNetworkFighter(remote, remoteFighter))
        {
            Debug.LogError("Cannot start LAN battle: a player's fighter or loadout is invalid.");
            return;
        }

        Time.timeScale = 1f;
        Paused = false;
        NetworkMenuOpen = false;
        NetworkSurrenderConfirm = false;
        disconnectTimeRemaining = 0;
        NetworkDisconnectReason = null;
        IsNetworkBattle = true;
        IsCooperativeBattle = room.matchMode == (int)NetworkMatchMode.Cooperative;
        networkBattleSeed = Mathf.Max(1, room.battleSeed);
        EnemyCount = IsCooperativeBattle ? Mathf.Clamp(room.enemyCount, 2, 4) : 1;
        ClearBattle();
        SelectAircraftById(local.fighterId);
        GunIndex = local.gunIndex;
        MissileIndex = local.missileIndex;
        MissileCount = local.missileCount;
        BattleFighterId = localFighter.Id;
        EnemyFighter = remoteFighter;

        GameRules.DifficultySpec difficulty = DifficultySettings;
        bool yamatoBattle = localFighter.IsYamato || remoteFighter.IsYamato;
        Vector3 playerSpawn = IsCooperativeBattle
            ? new Vector3(40, 500, -540)
            : yamatoBattle ? new Vector3(0, 500, -900) : new Vector3(0, 500, -500);
        Vector3 enemySpawn = IsCooperativeBattle
            ? new Vector3(80, 500, -570) : new Vector3(60, 520, 300);
        Player = Build("Player", playerSpawn, 0, localFighter,
            difficulty.PlayerSpeedMultiplier);
        Enemy = Build("Enemy", enemySpawn, 180, remoteFighter,
            difficulty.PlayerSpeedMultiplier);
        Enemies = IsCooperativeBattle ? new WeaponController[EnemyCount] : new[] { Enemy };
        ConfigureNetworkWeapon(Player, local, localFighter);
        ConfigureNetworkWeapon(Enemy, remote, remoteFighter);
        Player.SetSimultaneousTargetLimit(localFighter.LockTargets);
        Enemy.SetSimultaneousTargetLimit(remoteFighter.LockTargets);
        Player.LockAngleMultiplier = 1f;

        var localManeuvers = Player.gameObject.AddComponent<ManeuverController>();
        localManeuvers.Configure(localFighter);
        Player.gameObject.AddComponent<PlayerPilot>();
        var remoteManeuvers = Enemy.gameObject.AddComponent<ManeuverController>();
        remoteManeuvers.Configure(remoteFighter);

        var localNetwork = Player.gameObject.AddComponent<NetworkAircraft>();
        localNetwork.Configure(local.ownerId, true);
        var remoteNetwork = Enemy.gameObject.AddComponent<NetworkAircraft>();
        remoteNetwork.Configure(remote.ownerId, false);

        if (IsCooperativeBattle)
        {
            for (int i = 0; i < Enemies.Length; i++)
            {
                FighterData aiFighter = FindNetworkEnemyFighter(i);
                Vector3 spawn = CooperativeEnemySpawn(i, Enemies.Length);
                WeaponController ai = Build("Enemy " + (i + 1), spawn, 180, aiFighter,
                    difficulty.EnemySpeedMultiplier);
                Enemies[i] = ai;
                ConfigureNetworkEnemy(ai, aiFighter, difficulty);
                NetworkAircraft networkAi = ai.gameObject.AddComponent<NetworkAircraft>();
                networkAi.Configure(10000 + i, localIsHost);
            }
            EnemyFighter = remoteFighter;
            HealthSystem firstTarget = Enemies[0].GetComponent<HealthSystem>();
            Player.target = firstTarget;
            Enemy.target = firstTarget;
            if (localIsHost)
            {
                engagementDirector = gameObject.AddComponent<EngagementDirector>();
                engagementDirector.Configure(Enemies, new[]
                {
                    Player.GetComponent<HealthSystem>(),
                    Enemy.GetComponent<HealthSystem>()
                });
            }
        }
        else
        {
            Player.target = Enemy.GetComponent<HealthSystem>();
            Enemy.target = Player.GetComponent<HealthSystem>();
        }

        Camera camera = Camera.main;
        CameraController cameraController = camera.GetComponent<CameraController>();
        cameraController.ConfigureForAircraft(localFighter);
        camera.fieldOfView = 60;
        camera.cullingMask = ~0;
        cameraController.target = Player.transform;
        cameraController.enabled = true;
        camera.transform.SetPositionAndRotation(Player.transform.position +
            Player.transform.rotation * new Vector3(0, cameraController.height, -cameraController.distance),
            Player.transform.rotation);
        AudioManager.I.StartBattle(Player.transform, Enemy.transform);

        ResetNetworkStatistics();
        networkBattleStartTime = room.battleStartTime > 0
            ? room.battleStartTime
            : NetworkSession.I.NetworkTime + VersusShowcaseDuration + CombatCountdownDuration;
        battleStartedAt = Time.time;
        enemyAttackAllowedAt = 0;
        VersusRemaining = Mathf.Max(0, networkBattleStartTime -
            NetworkSession.I.NetworkTime - CombatCountdownDuration);
        Countdown = Mathf.Max(0, networkBattleStartTime - NetworkSession.I.NetworkTime);
        lastCountdownSecond = Mathf.CeilToInt(CombatCountdownDuration) + 1;
        battleEnding = false;
        nextFlybyTime = Time.time;
        nextCollisionDamage = Time.time;
        nextNetworkSnapshotTime = 0;
        SetAircraftMotion(false);
        Current = State.Versus;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // 合作模式編隊：我方中心在 +X 40，敵方中心在 -X 40，敵方採鏡像展開。
    // 起始距離 1080、接近速度 180，確保倒數後約 3 秒交會且任兩機橫向至少 40。
    static Vector3 CooperativeEnemySpawn(int index, int count)
    {
        Vector3[] offsets;
        switch (count)
        {
            case 4:
                offsets = new[]
                {
                    new Vector3(0, 0, 0), new Vector3(-40, 0, 30),
                    new Vector3(40, 0, 30), new Vector3(-80, 0, 60)
                };
                break;
            case 3:
                offsets = new[]
                {
                    new Vector3(0, 0, 0), new Vector3(-40, 0, 30),
                    new Vector3(40, 0, 30)
                };
                break;
            default:
                offsets = new[]
                {
                    new Vector3(0, 0, 0), new Vector3(-40, 0, 30)
                };
                break;
        }

        Vector3 offset = offsets[Mathf.Clamp(index, 0, offsets.Length - 1)];
        return new Vector3(-40, 500, 540) + offset;
    }

    void ConfigureNetworkWeapon(WeaponController controller, NetworkPlayerInfo player, FighterData fighter)
    {
        int gunIndex = Mathf.Max(0, player.gunIndex);
        int missileIndex = player.missileIndex;
        GameRules.GunSpec gun = GameRules.Guns[gunIndex];
        GameRules.MissileSpec missile = GameRules.Missiles[missileIndex];
        controller.Configure(gun, missile, player.missileCount,
            Mathf.Min(fighter.PayloadLimit, GameRules.GameplayPayloadLimit),
            missile.HitChance, 1f, player.gunIndex >= 0);
        controller.lockAngle = AircraftSpecs.LockAngle(fighter);
        controller.lockRange = fighter.HasCatalogData
            ? Mathf.Clamp(fighter.LockDistanceKm * 8f, 400f, 1440f)
            : 1100f;
    }

    FighterData FindFighter(string id)
    {
        return System.Array.Find(Fighters, fighter => fighter && fighter.Id == id);
    }

    bool IsValidNetworkFighter(NetworkPlayerInfo player, FighterData fighter)
    {
        return player != null && fighter && fighter.ModelPrefab &&
            player.missileIndex >= 0 && player.missileIndex < GameRules.Missiles.Length &&
            player.missileCount >= 0 &&
            player.missileCount <= GameRules.Missiles[player.missileIndex].Maximum &&
            (player.gunIndex == -1 ||
             (player.gunIndex >= 0 && player.gunIndex < GameRules.Guns.Length));
    }

    void ResetNetworkStatistics()
    {
        ShotsFired = Hits = 0;
        GunShotsFired = GunHits = 0;
        MissileShotsFired = MissileHits = 0;
        CountermeasureEvades = 0;
        HostGunShots = HostGunHits = HostMissileShots = HostMissileHits = 0;
        GuestGunShots = GuestGunHits = GuestMissileShots = GuestMissileHits = 0;
    }

    public void SelectDifficulty(int index)
    {
        Difficulty = (GameRules.Difficulty)Mathf.Clamp(index, 0, GameRules.Difficulties.Length - 1);
        Current = State.AircraftSelect;
    }

    /// <summary>開始遊戲流程第一步：一對一直接選難度，一對多先選敵機數量。</summary>
    public void SelectBattleMode(bool oneVersusMany)
    {
        if (oneVersusMany)
        {
            Current = State.EnemyCountSelect;
            return;
        }
        SetEnemyCount(1);
        Current = State.Difficulty;
    }

    public void SelectEnemyCount(int count)
    {
        SetEnemyCount(count);
        Current = State.Difficulty;
    }

    public void SetEnemyCount(int count)
    {
        if (NetworkRoomSelection || IsNetworkBattle) return;
        int next = Mathf.Clamp(count, 1, 5);
        if (EnemyCount == next) return;
        EnemyCount = next;
        SelectionRevision++;
    }

    public bool CanEnemyAttack(WeaponController aircraft)
    {
        return engagementDirector && engagementDirector.IsAttacking(aircraft);
    }

    public IEnumerable<HealthSystem> GetOpposingTargets(WeaponController owner)
    {
        if (!owner) yield break;
        // 玩家在一對多與聯機合作都應以 Enemies[] 作為完整敵機來源。
        // 舊邏輯在非合作模式只回傳 Enemy（第一架），導致第一架被擊落後，
        // CycleTarget、機砲命中掃描與導彈鎖定都找不到第二至第五架敵機。
        if (owner == Player)
        {
            foreach (WeaponController enemy in Enemies)
            {
                HealthSystem health = enemy ? enemy.GetComponent<HealthSystem>() : null;
                if (health && !health.Dead) yield return health;
            }
            yield break;
        }

        if (owner == Enemy)
        {
            if (IsCooperativeBattle)
            {
                foreach (WeaponController enemy in Enemies)
                {
                    HealthSystem health = enemy ? enemy.GetComponent<HealthSystem>() : null;
                    if (health && !health.Dead) yield return health;
                }
                yield break;
            }

            HealthSystem playerHealth = Player ? Player.GetComponent<HealthSystem>() : null;
            if (playerHealth && !playerHealth.Dead) yield return playerHealth;
            yield break;
        }

        if (Enemies.Contains(owner))
        {
            HealthSystem playerHealth = Player ? Player.GetComponent<HealthSystem>() : null;
            if (playerHealth && !playerHealth.Dead) yield return playerHealth;
            if (IsCooperativeBattle)
            {
                HealthSystem allyHealth = Enemy ? Enemy.GetComponent<HealthSystem>() : null;
                if (allyHealth && !allyHealth.Dead) yield return allyHealth;
            }
            yield break;
        }
    }

    public HealthSystem GetEnemyTarget(WeaponController aircraft)
    {
        HealthSystem assigned = engagementDirector
            ? engagementDirector.TargetFor(aircraft) : null;
        if (assigned && !assigned.Dead) return assigned;
        HealthSystem player = Player ? Player.GetComponent<HealthSystem>() : null;
        HealthSystem ally = IsCooperativeBattle && Enemy
            ? Enemy.GetComponent<HealthSystem>() : null;
        if (!ally || ally.Dead) return player && !player.Dead ? player : null;
        if (!player || player.Dead) return ally;
        float playerDistance = (player.transform.position - aircraft.transform.position).sqrMagnitude;
        float allyDistance = (ally.transform.position - aircraft.transform.position).sqrMagnitude;
        return playerDistance <= allyDistance ? player : ally;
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

    FighterData FindNetworkEnemyFighter(int index)
    {
        FighterData[] candidates = System.Array.FindAll(Fighters,
            fighter => fighter && fighter.ModelPrefab && !fighter.IsYamato);
        if (candidates.Length == 0)
            candidates = System.Array.FindAll(Fighters, fighter => fighter && fighter.ModelPrefab);
        if (candidates.Length == 0)
            throw new System.InvalidOperationException("No imported fighter prefab is available for cooperative AI.");
        System.Array.Sort(candidates, (left, right) =>
            string.CompareOrdinal(left.Id, right.Id));
        return candidates[(networkBattleSeed % candidates.Length + index) % candidates.Length];
    }

    void ConfigureNetworkEnemy(WeaponController controller, FighterData fighter,
        GameRules.DifficultySpec difficulty)
    {
        int gunIndex = WeaponCatalog.IsLoaded ? WeaponCatalog.DefaultGun(fighter.Id) : 1;
        int missileIndex = WeaponCatalog.IsLoaded ? WeaponCatalog.DefaultMissile(fighter.Id) : 0;
        if (missileIndex < 0) missileIndex = 0;
        controller.Configure(GameRules.Guns[Mathf.Max(0, gunIndex)],
            GameRules.Missiles[missileIndex], 3,
            Mathf.Min(fighter.PayloadLimit, GameRules.GameplayPayloadLimit),
            GameRules.Missiles[missileIndex].HitChance * difficulty.EnemyAccuracy,
            1f / Mathf.Max(.65f, difficulty.EnemyAccuracy), gunIndex >= 0);
        controller.lockAngle = AircraftSpecs.LockAngle(fighter);
        controller.lockRange = fighter.HasCatalogData
            ? Mathf.Clamp(fighter.LockDistanceKm * 8f, 400f, 1440f)
            : 900f;
        controller.DamageScale = difficulty.EnemyDamage;
        controller.LockTimeMultiplier = difficulty.LockTime;
        controller.missileSelected = gunIndex < 0;
        controller.SetSimultaneousTargetLimit(1);
        controller.gameObject.AddComponent<ManeuverController>().Configure(fighter);
        controller.gameObject.AddComponent<EnemyAI>().Configure(difficulty, fighter);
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

    public float SelectedLoadoutWeight => SelectedFighter && SelectedFighter.IsYamato
        ? 0
        : GameRules.LoadoutWeight(GunIndex, MissileIndex, MissileCount);
    public bool LoadoutOverweight => SelectedFighter != null &&
        !SelectedFighter.IsYamato && SelectedLoadoutWeight > SelectedPayloadLimit;
    public bool LoadoutValid => SelectedFighter != null &&
        (SelectedFighter.IsYamato || !WeaponCatalog.IsLoaded ||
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
        IsNetworkBattle = false;
        IsCooperativeBattle = false;
        NetworkMenuOpen = false;
        NetworkSurrenderConfirm = false;
        disconnectTimeRemaining = 0;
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
        // 單人敵機不隨機抽到沒有一般機砲與導彈 AI 的大和號。
        FighterData[] available = System.Array.FindAll(Fighters,
            fighter => fighter.ModelPrefab && !fighter.IsYamato);
        if (available.Length == 0)
            available = System.Array.FindAll(Fighters, fighter => fighter.ModelPrefab);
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
        bool yamatoBattle = aircraft.IsYamato || enemyAircraft.IsYamato;
        Vector3 playerSpawn = yamatoBattle ? new Vector3(0, 500, -900) : new Vector3(0, 500, -500);
        Vector3 enemySpawn = new Vector3(60, 520, 300);
        Player = Build("Player", playerSpawn, 0, aircraft,
            difficulty.PlayerSpeedMultiplier, EnemyCount);
        Player.GetComponent<CountermeasureController>().ApplyCombatCompensation(EnemyCount);
        Enemies = new WeaponController[EnemyCount];
        EnemyFighter = null;
        for (int i = 0; i < EnemyCount; i++)
        {
            FighterData enemySpec = available[Random.Range(0, available.Length)];
            float lateral = (i - (EnemyCount - 1) * .5f) * 55f;
            Vector3 spawn = enemySpawn + new Vector3(lateral, (i % 2) * 12f, 0);
            WeaponController enemyWeapon = Build("Enemy " + (i + 1), spawn, 180,
                enemySpec, difficulty.EnemySpeedMultiplier);
            Enemies[i] = enemyWeapon;
            if (i == 0) EnemyFighter = enemySpec;
            enemyWeapon.target = Player.GetComponent<HealthSystem>();

            int aircraftGunIndex = WeaponCatalog.IsLoaded
                ? WeaponCatalog.DefaultGun(enemySpec.Id) : 1;
            int aircraftMissileIndex = WeaponCatalog.IsLoaded
                ? WeaponCatalog.DefaultMissile(enemySpec.Id) : 0;
            if (aircraftMissileIndex < 0) aircraftMissileIndex = 0;
            enemyWeapon.Configure(GameRules.Guns[Mathf.Max(0, aircraftGunIndex)],
                GameRules.Missiles[aircraftMissileIndex], 3,
                Mathf.Min(enemySpec.PayloadLimit, GameRules.GameplayPayloadLimit),
                GameRules.Missiles[aircraftMissileIndex].HitChance * difficulty.EnemyAccuracy,
                1f / Mathf.Max(.65f, difficulty.EnemyAccuracy), aircraftGunIndex >= 0);
            enemyWeapon.lockAngle = AircraftSpecs.LockAngle(enemySpec);
            enemyWeapon.lockRange = enemySpec.HasCatalogData
                ? Mathf.Clamp(enemySpec.LockDistanceKm * 8f, 400f, 1440f)
                : 900f;
            enemyWeapon.DamageScale = difficulty.EnemyDamage;
            enemyWeapon.missileSelected = aircraftGunIndex < 0;
            enemyWeapon.LockTimeMultiplier = difficulty.LockTime;
            enemyWeapon.gameObject.AddComponent<ManeuverController>().Configure(enemySpec);
            enemyWeapon.gameObject.AddComponent<EnemyAI>().Configure(difficulty, enemySpec);
        }
        Enemy = Enemies[0];
        Player.target = Enemy.GetComponent<HealthSystem>();

        int playerGunIndex = Mathf.Max(0, GunIndex);
        Player.Configure(GameRules.Guns[playerGunIndex], GameRules.Missiles[MissileIndex],
            MissileCount, SelectedPayloadLimit, GameRules.Missiles[MissileIndex].HitChance,
            difficulty.AimSpread, GunIndex >= 0);
        Player.SetSimultaneousTargetLimit(aircraft.LockTargets);
        Player.ApplyEnemyCountCompensation(EnemyCount, GunIndex, MissileIndex);
        Player.lockAngle = AircraftSpecs.LockAngle(aircraft);
        Player.lockRange = aircraft.HasCatalogData
            ? Mathf.Clamp(aircraft.LockDistanceKm * 8f, 400f, 1440f)
            : 1100f;
        Player.LockTimeMultiplier = .85f;
        Player.LockAngleMultiplier = difficulty.PlayerLockTolerance;
        Player.gameObject.AddComponent<ManeuverController>().Configure(aircraft);
        Player.gameObject.AddComponent<PlayerPilot>();
        engagementDirector = gameObject.AddComponent<EngagementDirector>();
        engagementDirector.Configure(Enemies);

        Camera camera = Camera.main;
        CameraController cameraController = camera.GetComponent<CameraController>();
        cameraController.ConfigureForAircraft(aircraft);
        camera.fieldOfView = 60;
        camera.cullingMask = ~0;
        cameraController.target = Player.transform;
        cameraController.enabled = true;
        camera.transform.SetPositionAndRotation(Player.transform.position +
            Player.transform.rotation * new Vector3(0, cameraController.height, -cameraController.distance),
            Player.transform.rotation);
        AudioManager.I.StartBattle(Player.transform, Enemy.transform);

        ShotsFired = Hits = 0;
        EnemyKills = 0;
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
        Effect.ClearTransientEffects();
        if (Player)
        {
            ManeuverController maneuvers = Player.GetComponent<ManeuverController>();
            if (maneuvers) maneuvers.AbortBattle();
        }
        foreach (MissileController missile in MissileController.Active.ToArray())
            if (missile) Destroy(missile.gameObject);
        foreach (ProjectileController projectile in FindObjectsOfType<ProjectileController>())
            Destroy(projectile.gameObject);
        if (Player) Destroy(Player.gameObject);
        if (Enemy && Enemy != Player && !Enemies.Contains(Enemy))
            Destroy(Enemy.gameObject);
        foreach (WeaponController enemy in Enemies)
            if (enemy && enemy != Player) Destroy(enemy.gameObject);
        if (engagementDirector) Destroy(engagementDirector);
        Camera camera = Camera.main;
        if (camera)
        {
            CameraController cameraController = camera.GetComponent<CameraController>();
            if (cameraController) cameraController.enabled = false;
        }
        Player = null;
        Enemy = null;
        Enemies = new WeaponController[0];
        engagementDirector = null;
        BattleFighterId = null;
        VersusRemaining = 0;
        if (AudioManager.I) AudioManager.I.StopBattle();
    }

    void SetAircraftMotion(bool enabled)
    {
        if (Player)
        {
            AircraftController flight = Player.GetComponent<AircraftController>();
            NetworkAircraft networkAircraft = Player.GetComponent<NetworkAircraft>();
            if (flight) flight.enabled = enabled && (!IsNetworkBattle || !networkAircraft ||
                networkAircraft.IsLocallyOwned);
        }
        foreach (WeaponController enemy in Enemies)
        {
            if (!enemy) continue;
            AircraftController flight = enemy.GetComponent<AircraftController>();
            NetworkAircraft networkAircraft = enemy.GetComponent<NetworkAircraft>();
            if (flight) flight.enabled = enabled && (!IsNetworkBattle || !networkAircraft ||
                networkAircraft.IsLocallyOwned);
        }
    }

    public void RecordGunShot(WeaponController owner)
    {
        if (IsNetworkBattle)
        {
            if (IsHostOwner(owner)) HostGunShots++;
            else GuestGunShots++;
        }
        if (owner == Player)
        {
            ShotsFired++;
            GunShotsFired++;
        }
    }

    public void RecordMissileShot(WeaponController owner)
    {
        if (IsNetworkBattle)
        {
            if (IsHostOwner(owner)) HostMissileShots++;
            else GuestMissileShots++;
        }
        if (owner == Player)
        {
            ShotsFired++;
            MissileShotsFired++;
        }
    }

    public void RecordMissileHit(WeaponController owner)
    {
        if (IsNetworkBattle)
        {
            if (IsHostOwner(owner)) HostMissileHits++;
            else GuestMissileHits++;
        }
        if (owner == Player)
        {
            Hits++;
            MissileHits++;
        }
        if (owner) owner.ReportHit();
    }

    public void RecordGunHit(WeaponController owner)
    {
        if (IsNetworkBattle)
        {
            if (IsHostOwner(owner)) HostGunHits++;
            else GuestGunHits++;
        }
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

    bool IsHostOwner(WeaponController owner)
    {
        NetworkAircraft networkAircraft = owner ? owner.GetComponent<NetworkAircraft>() : null;
        return networkAircraft && networkAircraft.OwnerId == 0;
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

    WeaponController Build(string name, Vector3 pos, float yaw, FighterData spec,
        float maxSpeedMultiplier = 1f, int enemyCompensationCount = 1)
    {
        if (!spec.ModelPrefab)
        {
            Debug.LogError($"Fighter '{spec.Id}' has no model prefab assigned.", spec);
            return null;
        }

        GameObject root = Instantiate(spec.ModelPrefab, pos, Quaternion.Euler(0, yaw, 0));
        root.name = name;
        root.GetComponent<AircraftController>().Configure(spec, maxSpeedMultiplier);
        root.GetComponent<HealthSystem>().Init(spec.MaxHP);
        root.AddComponent<CountermeasureController>().Configure(spec, enemyCompensationCount);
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
        UpdateCooperativeSpectator();
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (Current == State.Playing && kb.escapeKey.wasPressedThisFrame)
            {
                if (IsNetworkBattle)
                {
                    NetworkMenuOpen = !NetworkMenuOpen;
                    NetworkSurrenderConfirm = false;
                }
                else SetPaused(!Paused);
            }
            else if (Current == State.Over && kb.rKey.wasPressedThisFrame) Restart();
        }

        if (disconnectTimeRemaining > 0)
        {
            disconnectTimeRemaining = Mathf.Max(0, disconnectTimeRemaining - Time.unscaledDeltaTime);
            if (disconnectTimeRemaining <= 0) ReturnToMenu();
        }

        if (Current == State.Versus)
        {
            if (IsNetworkBattle && NetworkSession.I)
                VersusRemaining = Mathf.Max(0, networkBattleStartTime -
                    NetworkSession.I.NetworkTime - CombatCountdownDuration);
            else
                VersusRemaining = Mathf.Max(0, VersusRemaining - Time.deltaTime);
            if (VersusRemaining <= 0)
            {
                Countdown = IsNetworkBattle && NetworkSession.I
                    ? Mathf.Max(0, networkBattleStartTime - NetworkSession.I.NetworkTime)
                    : CombatCountdownDuration;
                lastCountdownSecond = Mathf.CeilToInt(CombatCountdownDuration) + 1;
                SetAircraftMotion(true);
                Current = State.Countdown;
            }
        }

        else if (Current == State.Countdown)
        {
            if (IsNetworkBattle && NetworkSession.I)
                Countdown = Mathf.Max(0, networkBattleStartTime - NetworkSession.I.NetworkTime);
            else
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
            foreach (WeaponController enemy in Enemies)
            {
                if (!enemy) continue;
                HealthSystem enemyHealth = enemy.GetComponent<HealthSystem>();
                if (!enemyHealth || enemyHealth.Dead) continue;
                if (Time.time >= nextCollisionDamage &&
                    Vector3.Distance(Player.transform.position, enemy.transform.position) < 8)
                {
                    nextCollisionDamage = Time.time + 1;
                    Vector3 impact = (Player.transform.position + enemy.transform.position) * .5f;
                    Effect.SmallExplosion(impact, 5f);
                    AudioManager.I.PlayAt("explosion_small", impact);
                    Player.GetComponent<HealthSystem>().Damage(25);
                    enemyHealth.Damage(25);
                }
                Vector3 separation = enemy.transform.position - Player.transform.position;
                Vector3 relativeVelocity = enemy.GetComponent<AircraftController>().Velocity -
                    Player.GetComponent<AircraftController>().Velocity;
                if (Time.time >= nextFlybyTime && separation.magnitude < 150 &&
                    Vector3.Dot(separation.normalized, relativeVelocity) < -100)
                {
                    AudioManager.I.PlayAt("flyby", (Player.transform.position + enemy.transform.position) * .5f);
                    nextFlybyTime = Time.time + 4;
                }
            }
        }

        if (IsNetworkBattle && (Current == State.Countdown || Current == State.Playing) &&
            NetworkSession.I && NetworkSession.I.IsHost &&
            Time.unscaledTime >= nextNetworkSnapshotTime)
        {
            nextNetworkSnapshotTime = Time.unscaledTime + .1f;
            if (RoomController.I) RoomController.I.PublishCombatState();
        }

        bool locked = CanFight && !NetworkMenuOpen;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
        Effect.EnforceParticleLimit();
    }

    void UpdateCooperativeSpectator()
    {
        if (!IsCooperativeBattle || !IsNetworkBattle || !Player || !Enemy ||
            Current == State.Over || Current == State.Ending)
            return;
        HealthSystem localHealth = Player.GetComponent<HealthSystem>();
        HealthSystem allyHealth = Enemy.GetComponent<HealthSystem>();
        if (!localHealth || !allyHealth || !localHealth.Dead || allyHealth.Dead) return;
        Camera camera = Camera.main;
        CameraController controller = camera ? camera.GetComponent<CameraController>() : null;
        if (controller && controller.target != Enemy.transform)
        {
            controller.target = Enemy.transform;
            AircraftController aircraft = Enemy.GetComponent<AircraftController>();
            if (aircraft) controller.ConfigureForAircraft(aircraft.Data);
        }
    }

    public void SetPaused(bool p)
    {
        if (IsNetworkBattle)
        {
            Paused = false;
            Time.timeScale = 1;
            NetworkMenuOpen = p;
            return;
        }
        Paused = p;
        Time.timeScale = p ? 0 : 1;
    }

    public void Restart()
    {
        if (IsNetworkBattle)
        {
            if (RoomController.I) RoomController.I.VoteReplay();
        }
        else StartNewGame();
    }

    public void ReturnToMenu()
    {
        Time.timeScale = 1;
        Paused = false;
        NetworkMenuOpen = false;
        NetworkSurrenderConfirm = false;
        disconnectTimeRemaining = 0;
        IsNetworkBattle = false;
        IsCooperativeBattle = false;
        ClearBattle();
        if (NetworkSession.I) NetworkSession.I.Stop();
        hasSettingsReturn = false;
        Current = State.MainMenu;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ReturnToNetworkRoomAfterMatch()
    {
        if (!IsNetworkBattle || !NetworkSession.I || !NetworkSession.I.IsRunning) return;
        Time.timeScale = 1f;
        Paused = false;
        NetworkMenuOpen = false;
        NetworkSurrenderConfirm = false;
        disconnectTimeRemaining = 0;
        IsNetworkBattle = false;
        IsCooperativeBattle = false;
        battleEnding = false;
        ClearBattle();
        Current = State.NetworkRoom;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Destroyed(HealthSystem h)
    {
        if (battleEnding || Current == State.Over || !Player || (!Enemy && !IsNetworkBattle)) return;
        if (IsNetworkBattle)
        {
            if (!NetworkSession.I || !NetworkSession.I.IsHost || disconnectTimeRemaining > 0) return;
            if (IsCooperativeBattle)
            {
                WeaponController destroyedCoopAircraft = h.GetComponent<WeaponController>();
                if (destroyedCoopAircraft == Player || destroyedCoopAircraft == Enemy)
                {
                    FreezeAircraft(destroyedCoopAircraft);
                    StartCoroutine(HideDestroyedAircraft(h));
                    HealthSystem playerHealth = Player.GetComponent<HealthSystem>();
                    HealthSystem allyHealth = Enemy.GetComponent<HealthSystem>();
                    if (playerHealth && playerHealth.Dead && allyHealth && allyHealth.Dead)
                        FinishNetworkBattle(-2, h);
                    return;
                }

                if (destroyedCoopAircraft && Enemies.Contains(destroyedCoopAircraft))
                {
                    NotifyTargetDestroyed(h);
                    EnemyKills++;
                    FreezeAircraft(destroyedCoopAircraft);
                    if (AliveEnemyCount > 0)
                    {
                        StartCoroutine(HideDestroyedAircraft(h));
                        return;
                    }
                    FinishNetworkBattle(-1, h);
                    return;
                }
                return;
            }
            long destroyedOwner = GetNetworkAircraft(h.gameObject)
                ? GetNetworkAircraft(h.gameObject).OwnerId : -1;
            long winnerOwner = destroyedOwner == 0
                ? (RoomController.I && RoomController.I.GuestPlayer != null
                    ? RoomController.I.GuestPlayer.ownerId : 1)
                : 0;
            FinishNetworkBattle(winnerOwner, h);
            return;
        }
        // 任何敵機被擊敗後，立即通知所有仍存活的戰鬥單位清除失效目標，
        // 並選擇下一個可用目標。這同時涵蓋一對多與合作模式的 AI 敵機。
        NotifyTargetDestroyed(h);

        if (h.gameObject != Player.gameObject)
        {
            EnemyKills++;
            WeaponController destroyedAircraft = h.GetComponent<WeaponController>();
            FreezeAircraft(destroyedAircraft);
            if (AliveEnemyCount > 0)
            {
                StartCoroutine(HideDestroyedAircraft(h));
                return;
            }
        }

        battleEnding = true;
        if (Player)
        {
            ManeuverController maneuvers = Player.GetComponent<ManeuverController>();
            if (maneuvers) maneuvers.AbortBattle();
        }
        Won = h.gameObject != Player.gameObject;
        BattleDuration = Mathf.Max(0, Time.time - battleStartedAt);
        Current = State.Ending;
        FreezeAircraft(Player);
        foreach (WeaponController enemy in Enemies)
            if (enemy) FreezeAircraft(enemy);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        StartCoroutine(FinishBattleAfterDestruction(h));
    }

    void NotifyTargetDestroyed(HealthSystem destroyed)
    {
        if (!destroyed) return;
        if (Player) Player.HandleTargetDestroyed(destroyed);
        if (Enemy && Enemy != Player) Enemy.HandleTargetDestroyed(destroyed);
        foreach (WeaponController aircraft in Enemies)
            if (aircraft && aircraft != Player && aircraft != Enemy)
                aircraft.HandleTargetDestroyed(destroyed);
    }

    public NetworkAircraft GetNetworkAircraft(GameObject aircraftObject)
    {
        return aircraftObject ? aircraftObject.GetComponent<NetworkAircraft>() : null;
    }

    public NetworkAircraft GetNetworkAircraft(long ownerId)
    {
        NetworkAircraft player = Player ? Player.GetComponent<NetworkAircraft>() : null;
        if (player && player.OwnerId == ownerId) return player;
        NetworkAircraft enemy = Enemy ? Enemy.GetComponent<NetworkAircraft>() : null;
        if (enemy && enemy.OwnerId == ownerId) return enemy;
        foreach (WeaponController ai in Enemies)
        {
            NetworkAircraft network = ai ? ai.GetComponent<NetworkAircraft>() : null;
            if (network && network.OwnerId == ownerId) return network;
        }
        return null;
    }

    public bool ProcessNetworkAction(ulong senderId, NetworkActionState action)
    {
        if (!IsNetworkBattle || !NetworkSession.I || !NetworkSession.I.IsHost ||
            action == null || action.ownerId != (long)senderId || disconnectTimeRemaining > 0)
            return false;
        NetworkAircraft actor = GetNetworkAircraft(action.ownerId);
        if (!actor || !actor.GetComponent<WeaponController>()) return false;

        bool accepted = false;
        WeaponController weapons = actor.GetComponent<WeaponController>();
        NetworkActionKind actionKind = (NetworkActionKind)action.action;
        if (IsCooperativeBattle &&
            (actionKind == NetworkActionKind.Gun || actionKind == NetworkActionKind.Missile))
        {
            NetworkAircraft requestedTarget = GetNetworkAircraft(action.targetOwnerId);
            HealthSystem requestedHealth = requestedTarget
                ? requestedTarget.GetComponent<HealthSystem>() : null;
            bool isOpponent = requestedHealth &&
                System.Linq.Enumerable.Contains(GetOpposingTargets(weapons), requestedHealth);
            if (!isOpponent) return false;
            weapons.target = requestedHealth;
        }
        if ((NetworkActionKind)action.action == NetworkActionKind.Maneuver)
        {
            AircraftController flight = actor.GetComponent<AircraftController>();
            F14WingSweep sweep = actor.GetComponent<F14WingSweep>();
            ManeuverController maneuvers = actor.GetComponent<ManeuverController>();
            action.startTime = NetworkSession.I.NetworkTime;
            action.startPosition = actor.transform.position;
            action.startRotation = actor.transform.rotation;
            action.flightDirection = flight ? flight.FlightDirection : actor.transform.forward;
            action.speed = flight ? flight.Speed : 0;
            action.afterburner = maneuvers && maneuvers.AfterburnerActive;
            action.wingsSwept = sweep && sweep.IsSwept;
        }
        switch ((NetworkActionKind)action.action)
        {
            case NetworkActionKind.Gun:
                int ammoBefore = weapons.Ammo;
                weapons.FireGun();
                accepted = weapons.Ammo < ammoBefore;
                break;
            case NetworkActionKind.Missile:
                int missilesBefore = weapons.missiles;
                weapons.FireMissile();
                accepted = weapons.missiles < missilesBefore;
                break;
            case NetworkActionKind.Countermeasure:
                CountermeasureController countermeasures = actor.GetComponent<CountermeasureController>();
                int remainingBefore = countermeasures ? countermeasures.Remaining : 0;
                accepted = countermeasures && countermeasures.TryDeploy() &&
                    countermeasures.Remaining < remainingBefore;
                break;
            case NetworkActionKind.Maneuver:
                ManeuverController maneuvers = actor.GetComponent<ManeuverController>();
                accepted = maneuvers && maneuvers.TryActivate(action.key, action.rollDirection);
                break;
            case NetworkActionKind.WeaponMode:
                weapons.missileSelected = action.key != 0;
                accepted = true;
                break;
            case NetworkActionKind.YamatoPrimary:
                YamatoWeaponController yamatoPrimary = actor.GetComponent<YamatoWeaponController>();
                accepted = yamatoPrimary && action.hasAimPoint &&
                    yamatoPrimary.FirePrimaryAt(action.aimPoint);
                if (accepted) action.action = (int)NetworkActionKind.YamatoPrimaryCharge;
                break;
            case NetworkActionKind.YamatoFinal:
                YamatoWeaponController yamatoFinal = actor.GetComponent<YamatoWeaponController>();
                accepted = yamatoFinal && yamatoFinal.FireFinalWeapon();
                if (accepted) action.action = (int)NetworkActionKind.YamatoBowCharge;
                break;
            case NetworkActionKind.YamatoFlakToggle:
                YamatoWeaponController yamatoFlak = actor.GetComponent<YamatoWeaponController>();
                accepted = yamatoFlak && yamatoFlak.ToggleFlak();
                if (accepted) action.key = yamatoFlak.FlakEnabled ? 1 : 0;
                break;
            case NetworkActionKind.Surrender:
                if (senderId != NetworkSession.I.LocalClientId)
                {
                    long winner = senderId == 0 ? (long)NetworkSession.I.RemoteClientId : 0;
                    FinishNetworkBattle(winner, null);
                }
                return true;
        }

        if (accepted)
            NetworkSession.I.SendToRemote(NetworkMessageType.PlayerAction, action);
        return accepted;
    }

    public void ResolveNetworkSurrender(ulong surrenderingOwner)
    {
        if (!IsNetworkBattle || !NetworkSession.I || !NetworkSession.I.IsHost) return;
        long winnerOwner = surrenderingOwner == 0
            ? (long)NetworkSession.I.RemoteClientId
            : 0;
        FinishNetworkBattle(winnerOwner, null);
    }

    public void OnNetworkPeerDisconnected(string reason)
    {
        if (!IsNetworkBattle) return;
        NetworkDisconnectReason = string.IsNullOrWhiteSpace(reason)
            ? "對手已離線。" : reason;
        disconnectTimeRemaining = 10f;
        NetworkMenuOpen = true;
        NetworkSurrenderConfirm = false;
    }

    public void SendNetworkCombatSnapshot(NetworkSession session)
    {
        if (!IsNetworkBattle || !session || !session.IsHost || !Player || !Enemy) return;
        SendNetworkCombatState(Player);
        SendNetworkCombatState(Enemy);
        foreach (WeaponController ai in Enemies)
            if (ai) SendNetworkCombatState(ai);

        void SendNetworkCombatState(WeaponController aircraft)
        {
            NetworkAircraft network = aircraft.GetComponent<NetworkAircraft>();
            HealthSystem health = aircraft.GetComponent<HealthSystem>();
            CountermeasureController countermeasures = aircraft.GetComponent<CountermeasureController>();
            YamatoWeaponController yamato = aircraft.GetComponent<YamatoWeaponController>();
            if (!network || !health) return;
            session.SendToRemote(NetworkMessageType.CombatSnapshot, new NetworkCombatState
            {
                ownerId = network.OwnerId,
                hp = health.HP,
                maxHp = health.Max,
                leakActive = health.LeakActive,
                gunAmmo = aircraft.Ammo,
                gunMaxAmmo = aircraft.MaximumAmmo,
                missiles = aircraft.missiles,
                heat = aircraft.Heat,
                overheated = aircraft.Overheated,
                reload = aircraft.Reload,
                lockProgress = aircraft.Lock,
                countermeasures = countermeasures ? countermeasures.Remaining : 0,
                countermeasureBoost = countermeasures ? countermeasures.BoostTimeRemaining : 0,
                yamatoFlakEnabled = yamato && yamato.FlakEnabled,
                yamatoPrimaryCooldown = yamato ? yamato.PrimaryCooldownRemaining : 0,
                yamatoPrimaryChargeRemaining = yamato ? yamato.PrimaryChargeRemaining : 0,
                yamatoFinalCooldown = yamato ? yamato.FinalCooldownRemaining : 0,
                yamatoChargeRemaining = yamato ? yamato.BowChargeRemaining : 0
            }, Unity.Netcode.NetworkDelivery.UnreliableSequenced);
        }
    }

    void FinishNetworkBattle(long winnerOwnerId, HealthSystem destroyed)
    {
        if (battleEnding || !IsNetworkBattle || !NetworkSession.I || !NetworkSession.I.IsHost) return;
        battleEnding = true;
        NetworkMenuOpen = false;
        NetworkSurrenderConfirm = false;
        Won = IsCooperativeBattle
            ? winnerOwnerId == -1
            : winnerOwnerId == (long)NetworkSession.I.LocalClientId;
        BattleDuration = Mathf.Max(0, Time.time - battleStartedAt);
        FreezeAircraft(Player);
        FreezeAircraft(Enemy);
        foreach (WeaponController ai in Enemies) FreezeAircraft(ai);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (RoomController.I)
        {
            RoomController.I.PublishMatchResult(new NetworkMatchResult
            {
                winnerOwnerId = winnerOwnerId,
                duration = BattleDuration,
                hostGunShots = HostGunShots,
                hostGunHits = HostGunHits,
                hostMissileShots = HostMissileShots,
                hostMissileHits = HostMissileHits,
                guestGunShots = GuestGunShots,
                guestGunHits = GuestGunHits,
                guestMissileShots = GuestMissileShots,
                guestMissileHits = GuestMissileHits,
                countermeasureEvades = CountermeasureEvades
            });
        }

        if (destroyed)
        {
            Current = State.Ending;
            StartCoroutine(FinishBattleAfterDestruction(destroyed));
        }
        else
        {
            Current = State.Over;
            if (AudioManager.I) AudioManager.I.PlayResult(Won);
        }
    }

    public void ReceiveNetworkMatchResult(NetworkMatchResult result)
    {
        if (result == null || !IsNetworkBattle || !NetworkSession.I) return;
        battleEnding = true;
        NetworkMenuOpen = false;
        NetworkSurrenderConfirm = false;
        Won = IsCooperativeBattle
            ? result.winnerOwnerId == -1
            : result.winnerOwnerId == (long)NetworkSession.I.LocalClientId;
        BattleDuration = Mathf.Max(0, result.duration);
        bool localIsHost = NetworkSession.I.IsHost;
        HostGunShots = result.hostGunShots;
        HostGunHits = result.hostGunHits;
        HostMissileShots = result.hostMissileShots;
        HostMissileHits = result.hostMissileHits;
        GuestGunShots = result.guestGunShots;
        GuestGunHits = result.guestGunHits;
        GuestMissileShots = result.guestMissileShots;
        GuestMissileHits = result.guestMissileHits;
        GunShotsFired = localIsHost ? result.hostGunShots : result.guestGunShots;
        GunHits = localIsHost ? result.hostGunHits : result.guestGunHits;
        MissileShotsFired = localIsHost ? result.hostMissileShots : result.guestMissileShots;
        MissileHits = localIsHost ? result.hostMissileHits : result.guestMissileHits;
        CountermeasureEvades = result.countermeasureEvades;
        ShotsFired = GunShotsFired + MissileShotsFired;
        Hits = GunHits + MissileHits;
        FreezeAircraft(Player);
        FreezeAircraft(Enemy);
        foreach (WeaponController ai in Enemies) FreezeAircraft(ai);
        Current = State.Over;
        if (AudioManager.I) AudioManager.I.PlayResult(Won);
    }

    void FreezeAircraft(WeaponController aircraft)
    {
        if (!aircraft) return;
        AircraftController flight = aircraft.GetComponent<AircraftController>();
        if (flight) flight.enabled = false;
        PlayerPilot pilot = aircraft.GetComponent<PlayerPilot>();
        if (pilot) pilot.enabled = false;
        EnemyAI ai = aircraft.GetComponent<EnemyAI>();
        if (ai) ai.enabled = false;
    }

    System.Collections.IEnumerator HideDestroyedAircraft(HealthSystem destroyed)
    {
        Vector3 position = destroyed.transform.position;
        if (AudioManager.I) AudioManager.I.PlayAt("explosion_small", position);
        Effect.SmallExplosion(position, 4f);
        yield return new WaitForSeconds(1.5f);
        if (!destroyed) yield break;
        foreach (Renderer renderer in destroyed.GetComponentsInChildren<Renderer>(true))
            renderer.enabled = false;
        foreach (Collider collider in destroyed.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
    }

    System.Collections.IEnumerator FinishBattleAfterDestruction(HealthSystem destroyed)
    {
        Vector3 position = destroyed.transform.position;
        if (AudioManager.I) AudioManager.I.PlayAt("explosion_large", position);
        Effect.PlayVfx("flash", position, 1, .12f, 1, 10f, Color.white);
        yield return new WaitForSeconds(.12f);
        if (Current != State.Ending) yield break;
        Effect.PlayVfx("explosion_4x4", position, 4, 1.2f, 18, 18f, new Color(1f, .55f, .2f));
        yield return new WaitForSeconds(.45f);
        if (Current != State.Ending) yield break;
        Effect.PlayVfx("smoke_puff_4x4", position, 4, 1.8f, 14, 14f, new Color(.32f, .34f, .36f));
        yield return new WaitForSeconds(1.83f);
        if (Current != State.Ending) yield break;
        foreach (Renderer renderer in destroyed.GetComponentsInChildren<Renderer>(true))
            renderer.enabled = false;
        Current = State.Over;
        if (AudioManager.I) AudioManager.I.PlayResult(Won);
    }

    void ApplyLoadoutForSelectedFighter()
    {
        if (!SelectedFighter) return;
        if (SelectedFighter.IsYamato)
        {
            GunIndex = 0;
            MissileIndex = 0;
            MissileCount = 0;
            return;
        }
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
