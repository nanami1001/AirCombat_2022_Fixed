using UnityEngine;

public static class ModelLoader
{
    // rotFix：讓機頭朝 +Z、機背朝 +Y 的修正角度
    public static GameObject Attach(Transform root, GameObject prefab, Vector3 rotFix, float size = 10f)
    {
        if (!prefab) { Debug.LogError(root.name + " 缺少模型 Prefab"); return null; }
        var holder = new GameObject("Model").transform;
        holder.SetParent(root, false);
        var model = Object.Instantiate(prefab, holder);
        foreach (var c in model.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        Fit(root, holder, Quaternion.Euler(rotFix), size);
        return model;
    }

    // 旋轉、縮放並置中 holder（必須是 root 的直接子物件）。
    // 尺寸在 root 的本地座標計算，因此不受目前航向影響。回傳縮放後的本地外框。
    public static Bounds Fit(Transform root, Transform holder, Quaternion rotation, float size)
    {
        holder.localPosition = Vector3.zero;
        holder.localRotation = rotation;
        holder.localScale = Vector3.one;

        bool found = false;
        var bounds = new Bounds();
        Matrix4x4 toRoot = root.worldToLocalMatrix;
        foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
            Matrix4x4 m = toRoot * r.transform.localToWorldMatrix;
            Bounds local = r.localBounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 sign = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                Vector3 p = m.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, sign));
                if (found) bounds.Encapsulate(p);
                else { bounds = new Bounds(p, Vector3.zero); found = true; }
            }
        }
        if (!found) { Debug.LogError(root.name + " 的模型沒有 Renderer"); return bounds; }

        float k = size / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z, .0001f);
        holder.localScale = Vector3.one * k;
        holder.localPosition = -bounds.center * k;
        return new Bounds(Vector3.zero, bounds.size * k);
    }
}
