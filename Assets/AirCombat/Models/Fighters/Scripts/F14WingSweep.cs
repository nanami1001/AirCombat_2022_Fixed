using UnityEngine;

/// <summary>
/// F-14 可變後掠翼。掛在 F14_Tomcat_VG 模型的根物件上。
/// sweep：0 = 完全展開 (20°)，1 = 完全後掠 (68°)。
/// </summary>
public class F14WingSweep : MonoBehaviour
{
    [Range(0f, 1f)] public float targetSweep = 1f;
    [Tooltip("每秒可移動的行程比例")] public float sweepSpeed = 0.5f;

    [Header("依空速自動控制 (選用)")]
    public bool autoByAirspeed = false;
    public float spreadBelowSpeed = 120f;   // m/s
    public float sweptAboveSpeed = 250f;    // m/s
    public float currentAirspeed;           // 由飛行控制腳本寫入

    const float MaxAngle = 48f;             // 模型原始姿勢為全後掠
    Transform wingL, wingR;
    Quaternion baseL, baseR;
    float current = 1f;

    void Awake()
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Wing_L") wingL = t;
            if (t.name == "Wing_R") wingR = t;
        }
        if (wingL == null || wingR == null)
        {
            Debug.LogError("F14WingSweep: 找不到 Wing_L / Wing_R", this);
            enabled = false;
            return;
        }
        baseL = wingL.localRotation;
        baseR = wingR.localRotation;
        current = targetSweep;
        Apply();
    }

    void Update()
    {
        if (autoByAirspeed)
            targetSweep = Mathf.InverseLerp(spreadBelowSpeed, sweptAboveSpeed, currentAirspeed);
        current = Mathf.MoveTowards(current, targetSweep, sweepSpeed * Time.deltaTime);
        Apply();
    }

    public void SetSwept(bool swept) => targetSweep = swept ? 1f : 0f;

    void Apply()
    {
        float spread = (1f - current) * MaxAngle;
        Turn(wingL, baseL, spread);
        Turn(wingR, baseR, spread);
    }

    // 繞機身垂直軸旋轉，方向依機翼在機身哪一側決定
    void Turn(Transform wing, Quaternion baseRot, float spread)
    {
        float side = Mathf.Sign(transform.InverseTransformPoint(wing.position).x);
        Vector3 axis = wing.parent.InverseTransformDirection(transform.forward);
        wing.localRotation = Quaternion.AngleAxis(side * spread, axis) * baseRot;
    }
}
