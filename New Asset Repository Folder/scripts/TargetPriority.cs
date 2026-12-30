// 需求書 6.1：血量低者優先，同血量取距離近者。
using System.Collections.Generic;
using System.Linq;

public struct TargetInfo { public int Id; public float Hp; public float Distance; }

public static class TargetPriority {
    public static List<int> Select(IEnumerable<TargetInfo> inRange, int simultaneous) =>
        inRange.OrderBy(t => t.Hp).ThenBy(t => t.Distance).Take(simultaneous).Select(t => t.Id).ToList();

    // T 鍵：單目標機體傳入範圍內全部敵機；多目標機體傳入已鎖定清單
    public static int Next(IList<int> ids, int current) =>
        ids.Count == 0 ? -1 : ids[(ids.IndexOf(current) + 1) % ids.Count];
}
