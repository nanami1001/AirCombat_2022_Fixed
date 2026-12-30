// 需求書第 5 節。純 C#，不依賴 Unity；連線時只在主機執行。
using System;
using System.Collections.Generic;
using System.Linq;

[Serializable] public class AiSettings {
    public int maxSlots = 5;
    public float pressureSeconds = 8, loseLockSeconds = 3, noNewSlotSeconds = 6,
                 replaceDelaySeconds = 3, releasedPenaltySeconds = 5, incomingHintSeconds = 2;
}

public class EngagementDirector {
    class PlayerState {
        public int Slots = 1;
        public float Pressure, NoLockTime, Cooldown;
        public readonly Dictionary<int, float> Attackers = new Dictionary<int, float>(); // enemy -> 失鎖秒數
        public readonly List<float> Pending = new List<float>(); // 被擊毀後的遞補倒數
        public readonly HashSet<int> Enemies = new HashSet<int>();
    }
    readonly AiSettings cfg;
    readonly Dictionary<int, PlayerState> players = new Dictionary<int, PlayerState>();
    readonly Dictionary<int, float> penalty = new Dictionary<int, float>();

    public EngagementDirector(AiSettings settings, IList<int> playerIds, IList<int> enemyIds) {
        cfg = settings;
        foreach (var p in playerIds) players[p] = new PlayerState();
        for (int i = 0; i < enemyIds.Count; i++) players[playerIds[i % playerIds.Count]].Enemies.Add(enemyIds[i]);
    }

    public bool IsAttacker(int enemy) => players.Values.Any(s => s.Attackers.ContainsKey(enemy));
    public int Slots(int player) => players.TryGetValue(player, out var s) ? s.Slots : 0;
    public int? TargetOf(int enemy) {
        foreach (var kv in players) if (kv.Value.Enemies.Contains(enemy)) return kv.Key;
        return null;
    }
    public bool CanFireMissile(int enemy, int missilesInFlightAtPlayer) =>
        IsAttacker(enemy) && missilesInFlightAtPlayer < Slots(TargetOf(enemy).Value);
    // UI：再過 incomingHintSeconds 秒內會增援
    public bool IncomingSoon(int player) {
        if (!players.TryGetValue(player, out var s)) return false;
        return s.Cooldown <= 0 && s.Slots < Math.Min(cfg.maxSlots, s.Enemies.Count)
               && s.Pressure >= cfg.pressureSeconds - cfg.incomingHintSeconds;
    }

    public void OnEnemyDestroyed(int enemy) {
        foreach (var s in players.Values) {
            if (!s.Enemies.Remove(enemy)) continue;
            if (s.Attackers.Remove(enemy)) s.Pending.Add(cfg.replaceDelaySeconds);
            s.Slots = Math.Max(1, Math.Min(s.Slots, s.Enemies.Count));
        }
    }

    public void OnPlayerDestroyed(int player) {
        if (!players.TryGetValue(player, out var dead)) return;
        players.Remove(player);
        if (players.Count == 0) return;
        var key = players.Keys.First();
        var old = players[key];
        var fresh = new PlayerState();          // 存活者從 1 個名額重新計算
        fresh.Enemies.UnionWith(old.Enemies);
        fresh.Enemies.UnionWith(dead.Enemies);
        players[key] = fresh;
    }

    /// canLock：敵機目前是否鎖得到玩家；score：位置與朝向的有利程度（越大越好）
    public void Tick(float dt, Func<int, int, bool> canLock, Func<int, int, float> score) {
        foreach (var id in penalty.Keys.ToList())
            if ((penalty[id] -= dt) <= 0) penalty.Remove(id);

        foreach (var kv in players) {
            int player = kv.Key; var s = kv.Value;
            bool locking = false;
            foreach (var enemy in s.Attackers.Keys.ToList()) {
                if (canLock(enemy, player)) { s.Attackers[enemy] = 0; locking = true; continue; }
                s.Attackers[enemy] += dt;
                if (s.Attackers[enemy] < cfg.loseLockSeconds) continue;
                s.Attackers.Remove(enemy);
                penalty[enemy] = cfg.releasedPenaltySeconds;
                s.Slots = Math.Max(1, s.Slots - 1);
                s.Pressure = 0;
            }

            bool wasEvaded = s.NoLockTime >= cfg.loseLockSeconds;
            s.NoLockTime = locking ? 0 : s.NoLockTime + dt;
            if (!wasEvaded && s.NoLockTime >= cfg.loseLockSeconds) s.Cooldown = cfg.noNewSlotSeconds;
            s.Cooldown = Math.Max(0, s.Cooldown - dt);

            if (locking && s.Cooldown <= 0) {
                s.Pressure += dt;
                if (s.Pressure >= cfg.pressureSeconds) {
                    s.Pressure = 0;
                    s.Slots = Math.Min(s.Slots + 1, Math.Max(1, Math.Min(cfg.maxSlots, s.Enemies.Count)));
                }
            }

            for (int i = s.Pending.Count - 1; i >= 0; i--)
                if ((s.Pending[i] -= dt) <= 0) s.Pending.RemoveAt(i);

            while (s.Attackers.Count + s.Pending.Count < s.Slots) {
                var free = s.Enemies.Where(e => !s.Attackers.ContainsKey(e))
                    .OrderBy(e => penalty.ContainsKey(e) ? 1 : 0)
                    .ThenByDescending(e => score(e, player)).ToList();
                if (free.Count == 0) break;
                s.Attackers[free[0]] = 0;
            }
            // 名額因敵機或名額減少而超編時，移除失鎖最久者
            while (s.Attackers.Count > s.Slots)
                s.Attackers.Remove(s.Attackers.OrderByDescending(a => a.Value).First().Key);
        }
    }
}
