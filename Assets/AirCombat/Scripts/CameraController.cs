using UnityEngine;
using UnityEngine.InputSystem;

public class CameraController : MonoBehaviour
{
    public Transform target;
    public float distance = 24, height = 6, smooth = 8, sensitivity = .12f;
    public bool invertY;
    Vector2 look; float idle;
    Quaternion follow;

    void Start() => follow = target.rotation;

    void LateUpdate()
    {
        if (GameManager.I.CanFight && Mouse.current != null)
        {
            Vector2 d = Mouse.current.delta.ReadValue();
            idle = d.sqrMagnitude > 1 ? 0 : idle + Time.deltaTime;
            look.x = Mathf.Clamp(look.x + d.x * sensitivity, -150, 150);
            float verticalDirection = invertY ? 1f : -1f;
            if (GameManager.I.BattleFighterId == "J20") verticalDirection *= -1f;
            look.y = Mathf.Clamp(look.y + d.y * sensitivity * verticalDirection, -60, 60);
            if (idle > 1) look = Vector2.Lerp(look, Vector2.zero, 4 * Time.deltaTime);
        }
        // 只帶入部分滾轉，避免畫面暈眩
        var wanted = Quaternion.LookRotation(target.forward, Vector3.Slerp(Vector3.up, target.up, .35f));
        follow = Quaternion.Slerp(follow, wanted, smooth * Time.deltaTime);
        var rot = follow * Quaternion.Euler(look.y, look.x, 0);
        transform.SetPositionAndRotation(target.position + rot * new Vector3(0, height, -distance), rot);
    }
}
