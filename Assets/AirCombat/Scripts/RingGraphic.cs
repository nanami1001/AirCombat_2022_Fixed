using UnityEngine;
using UnityEngine.UI;

// 固定線寬的圓環，用於鎖定圈與雷達
public sealed class RingGraphic : MaskableGraphic
{
    const int Segments = 64;
    const float Thickness = 2f;

    public void SetRadius(float radius)
    {
        var size = Vector2.one * radius * 2;
        if ((rectTransform.sizeDelta - size).sqrMagnitude < .01f) return;
        rectTransform.sizeDelta = size;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float outer = rectTransform.rect.width * .5f;
        for (int i = 0; i <= Segments; i++)
        {
            float a = i * Mathf.PI * 2 / Segments;
            var direction = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            mesh.AddVert(direction * outer, color, Vector2.zero);
            mesh.AddVert(direction * (outer - Thickness), color, Vector2.zero);
            if (i == 0) continue;
            int v = i * 2;
            mesh.AddTriangle(v - 2, v, v - 1);
            mesh.AddTriangle(v - 1, v, v + 1);
        }
    }
}
