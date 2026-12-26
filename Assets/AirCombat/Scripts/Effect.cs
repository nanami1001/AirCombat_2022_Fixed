using UnityEngine;

public class Effect : MonoBehaviour
{
    Vector3 velocity, grow; float life;

    public static void Tracer(Vector3 pos, Vector3 dir)
    {
        var g = GameManager.Shape(PrimitiveType.Cube, null, pos, new Vector3(.15f, .15f, 5), Color.yellow);
        g.transform.forward = dir;
        var e = g.AddComponent<Effect>(); e.velocity = dir * 900; e.life = .65f;
    }

    public static void Burst(Vector3 pos, float size)
    {
        var g = GameManager.Shape(PrimitiveType.Sphere, null, pos, Vector3.one, new Color(1, .5f, .05f));
        var e = g.AddComponent<Effect>(); e.grow = Vector3.one * size / .3f; e.life = .3f;
    }

    void Update()
    {
        transform.position += velocity * Time.deltaTime;
        transform.localScale += grow * Time.deltaTime;
        if ((life -= Time.deltaTime) <= 0) Destroy(gameObject);
    }
}
