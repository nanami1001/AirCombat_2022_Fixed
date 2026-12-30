// 需求書第 3 節。Unity：Y 向上，兩隊沿 Z 軸相向。
using UnityEngine;

public static class Formation {
    // index 0 長機，1 右後，2 左後，3 右二
    static readonly Vector3[] Slot = {
        new Vector3(0,0,0), new Vector3(40,0,-30), new Vector3(-40,0,-30), new Vector3(80,0,-60) };

    public static void Spawn(int index, bool enemy, float teamSpeed, out Vector3 pos, out Quaternion rot) {
        float distance = teamSpeed * 2 * 6;               // 90 → 1080
        rot = Quaternion.Euler(0, enemy ? 180 : 0, 0);
        var origin = new Vector3(enemy ? -40 : 40, 0, (enemy ? 1 : -1) * distance / 2);  // 兩隊中心相距 80，任兩機橫向至少 40
        pos = origin + rot * Slot[index];
    }
}
