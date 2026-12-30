// 需求書第 4 節。數值放在 config/game_balance.json。
using System;

[Serializable] public class CompensationRow {
    public int enemies; public float multiplier; public int flares, missileS, missileM, missileH, gun20, gun25, gun30;
}
[Serializable] public class BalanceConfig { public CompensationRow[] compensation; public AiSettings ai; }

public static class Compensation {
    public static CompensationRow For(BalanceConfig cfg, int enemyCount, bool coop) {
        int key = coop ? (enemyCount + 1) / 2 : enemyCount;
        key = Math.Max(1, Math.Min(5, key));
        return Array.Find(cfg.compensation, r => r.enemies == key);
    }
}
