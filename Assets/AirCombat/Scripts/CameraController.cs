using UnityEngine;
using UnityEngine.InputSystem;

public class CameraController : MonoBehaviour
{
    public Transform target;
    public float distance = 24, height = 6, smooth = 8, sensitivity = .12f;
    public bool invertY;
    public float FieldOfViewOffset { get; set; }
    Vector2 look; float idle;
    Quaternion follow;
    Camera view;

    [Tooltip("機動中段拉近後的水平距離")]
    public float closeDistance = 14, closeHeight = 3.5f;
    ManeuverController maneuvers;
    bool holding;
    float heldYaw, heldDistance, heldHeight;

    void OnDisable() => holding = false;

    void Awake()
    {
        view = GetComponent<Camera>();
    }

    void Start() => follow = target.rotation;

    void LateUpdate()
    {
        if (view) view.fieldOfView = 60f + FieldOfViewOffset;
        if (!target) return;
        if (!maneuvers || maneuvers.transform != target) maneuvers = target.GetComponent<ManeuverController>();
        if (maneuvers && maneuvers.InputLocked)
        {
            ManeuverCamera(maneuvers.ManeuverProgress);
            return;
        }
        holding = false;
        if (GameManager.I.CanFight && Mouse.current != null)
        {
            Vector2 d = Mouse.current.delta.ReadValue();
            idle = d.sqrMagnitude > 1 ? 0 : idle + Time.deltaTime;
            look.x = Mathf.Clamp(look.x + d.x * sensitivity, -150, 150);
            float verticalDirection = invertY ? 1f : -1f;
            look.y = Mathf.Clamp(look.y + d.y * sensitivity * verticalDirection, -60, 60);
            if (idle > 1) look = Vector2.Lerp(look, Vector2.zero, 4 * Time.deltaTime);
        }
        follow = Quaternion.Slerp(follow, ChaseRotation(), smooth * Time.deltaTime);
        var rot = follow * Quaternion.Euler(look.y, look.x, 0);
        transform.SetPositionAndRotation(target.position + rot * new Vector3(0, height, -distance), rot);
    }

    // 只帶入部分滾轉，避免畫面暈眩
    Quaternion ChaseRotation() =>
        Quaternion.LookRotation(target.forward, Vector3.Slerp(Vector3.up, target.up, .35f));

    // 全程對準飛機：前半維持啟動時的視角，中段拉近，最後 1/4 繞回第三人稱
    void ManeuverCamera(float progress)
    {
        if (!holding)
        {
            holding = true;
            Vector3 start = transform.position - target.position;
            heldYaw = Mathf.Atan2(start.x, start.z) * Mathf.Rad2Deg;
            heldDistance = new Vector2(start.x, start.z).magnitude;
            heldHeight = start.y;
            look = Vector2.zero;
        }

        float zoom = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.4f, .6f, progress));
        float back = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.75f, 1f, progress));
        float yaw = heldYaw;
        float range = Mathf.Lerp(heldDistance, closeDistance, zoom);
        float rise = Mathf.Lerp(heldHeight, closeHeight, zoom);

        follow = ChaseRotation();
        Vector3 chase = follow * new Vector3(0, height, -distance);
        yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(chase.x, chase.z) * Mathf.Rad2Deg, back);
        range = Mathf.Lerp(range, new Vector2(chase.x, chase.z).magnitude, back);
        rise = Mathf.Lerp(rise, chase.y, back);

        Vector3 position = target.position +
            Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, range) + Vector3.up * rise;
        Quaternion lookAtPlane = Quaternion.LookRotation(target.position + Vector3.up * height * back - position);
        transform.SetPositionAndRotation(position, Quaternion.Slerp(lookAtPlane, follow, back * back));
    }
}
