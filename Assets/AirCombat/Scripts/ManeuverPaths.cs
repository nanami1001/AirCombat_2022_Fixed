using UnityEngine;

// 眼鏡蛇與鐘擺的飛行軌跡。姿態以世界水平面為基準，不受啟動時的傾斜影響。
public static class ManeuverPaths
{
    public struct Pose
    {
        public Quaternion body;     // 機身姿態
        public Vector3 direction;   // 實際移動方向
        public float speed;
        public int phase;
        public bool done;
        public bool vapor;          // 是否持續噴出白霧
    }

    // 眼鏡蛇時間表：秒、機頭角度、飛行路徑角度（正值向上）、速度比例
    static readonly float[] CobraTime  = { 0f, .6f, 1.1f, 1.7f, 2.4f, 3.2f, 3.8f, 4.8f };
    static readonly float[] CobraNose  = { 0f, 80f, 100f, 65f, 0f, -38f, -30f, 0f };
    static readonly float[] CobraPath  = { 0f, 22f, 34f, 28f, 0f, -32f, -24f, 0f };
    static readonly float[] CobraSpeed = { 1f, .78f, .6f, .58f, .7f, 1.1f, 1.2f, 1f };

    // 鐘擺各動作的時段（秒）。相鄰時段稍微重疊，銜接才不會停頓
    const float PullUpEnd = .9f;                        // 拉到垂直
    const float TurnStart = .75f, PullOutStart = 3.6f;  // 機頭畫圓
    const float PullOutEnd = 4.9f;                      // 改平朝反方向
    // 從後方看順時針：360 度一圈，再加 180 度停在垂直向下
    const float TurnDegrees = 540f;
    // 沿原方向的速度比例，負值代表往反方向
    static readonly float[] SlideTime  = { 0f, .6f, 3.2f, 4.4f, 5.2f, 6.2f };
    static readonly float[] SlideValue = { 1f, .85f, .5f, .24f, 0f, -.4f };

    public const float PendulumRecoverySeconds = 3f;            // 結束後繼續加速

    public static bool Has(string id) => id == "cobra" || id == "pendulum";

    public static float Duration(string id) => id == "cobra"
        ? CobraTime[CobraTime.Length - 1] : SlideTime[SlideTime.Length - 1];

    // 通過所有關鍵點的平滑曲線：角速度連續，且不會超出關鍵值
    public static float Curve(float[] times, float[] values, float time)
    {
        int last = times.Length - 1;
        if (time <= times[0]) return values[0];
        if (time >= times[last]) return values[last];
        int i = 0;
        while (time > times[i + 1]) i++;
        float h = times[i + 1] - times[i];
        float u = (time - times[i]) / h, u2 = u * u, u3 = u2 * u;
        return (2 * u3 - 3 * u2 + 1) * values[i] + (u3 - 2 * u2 + u) * h * Slope(times, values, i) +
            (-2 * u3 + 3 * u2) * values[i + 1] + (u3 - u2) * h * Slope(times, values, i + 1);
    }

    static float Slope(float[] times, float[] values, int i)
    {
        if (i == 0 || i == times.Length - 1) return 0;
        float a = (values[i] - values[i - 1]) / (times[i] - times[i - 1]);
        float b = (values[i + 1] - values[i]) / (times[i + 1] - times[i]);
        return a * b <= 0 ? 0 : 2 * a * b / (a + b);
    }

    static float Ease(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t * (t * (6 * t - 15) + 10);
    }

    public static Pose Evaluate(string id, float time, Quaternion startRotation, Vector3 startDirection,
        float startSpeed, float maxSpeed)
    {
        Vector3 forward = Vector3.ProjectOnPlane(startDirection, Vector3.up);
        if (forward.sqrMagnitude < .001f) forward = Vector3.ProjectOnPlane(startRotation * Vector3.up, Vector3.up);
        forward.Normalize();
        Quaternion level = Quaternion.LookRotation(forward, Vector3.up);
        // 啟動時的傾斜在前 0.6 秒內平順消除
        Quaternion tilt = Quaternion.Slerp(Quaternion.Inverse(level) * startRotation, Quaternion.identity,
            Ease(time / .6f));

        var pose = new Pose { done = time >= Duration(id) };
        if (id == "cobra")
        {
            float startPath = Mathf.Asin(Mathf.Clamp(startDirection.normalized.y, -1, 1)) * Mathf.Rad2Deg;
            float path = Curve(CobraTime, CobraPath, time) + startPath * (1 - Ease(time / .6f));
            pose.body = level * Quaternion.Euler(-Curve(CobraTime, CobraNose, time), 0, 0) * tilt;
            pose.direction = level * Quaternion.Euler(-path, 0, 0) * Vector3.forward;
            pose.speed = startSpeed * Curve(CobraTime, CobraSpeed, time);
            pose.phase = time < 1.1f ? 0 : time < 2.4f ? 1 : time < 3.8f ? 2 : 3;
            return pose;
        }

        // 鐘擺：機頭與移動方向分開，移動方向保持水平，所以高度不變
        Quaternion noseUp = level * Quaternion.Euler(-90, 0, 0);
        if (time < PullOutStart)
        {
            float pitch = 90 * Ease(time / PullUpEnd);
            float turn = TurnDegrees * Ease((time - TurnStart) / (PullOutStart - TurnStart));
            // 轉軸是原本的飛行方向，機頭在鏡頭畫面上繞圓
            pose.body = Quaternion.AngleAxis(-turn, forward) * level * Quaternion.Euler(-pitch, 0, 0) * tilt;
        }
        else
        {
            // 由機頭垂直向下改平，朝向原本的反方向
            Quaternion noseDown = Quaternion.AngleAxis(-TurnDegrees, forward) * noseUp;
            pose.body = Quaternion.Slerp(noseDown, Quaternion.LookRotation(-forward, Vector3.up),
                Ease((time - PullOutStart) / (PullOutEnd - PullOutStart)));
        }
        float along = startSpeed * Curve(SlideTime, SlideValue, time);
        pose.direction = along >= 0 ? forward : -forward;
        pose.speed = Mathf.Abs(along);
        pose.phase = time < TurnStart ? 0 : time < PullOutStart ? 1 : time < PullOutEnd ? 2 : 3;
        pose.vapor = time >= TurnStart && time < PullOutStart;
        return pose;
    }
}
