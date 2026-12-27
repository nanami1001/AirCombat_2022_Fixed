using UnityEngine;

public static class ModelLoader
{
    // Attach an existing visual prefab without changing its mesh, materials, or proportions.
    public static GameObject Attach(Transform root, GameObject prefab, Vector3 rotFix, float size = 10f)
    {
        if (!root)
        {
            Debug.LogError("Cannot attach a model without a root transform.");
            return null;
        }

        if (!prefab)
        {
            Debug.LogError(root.name + " is missing a model prefab.");
            return null;
        }

        Transform holder = new GameObject("Model").transform;
        holder.SetParent(root, false);
        GameObject model = Object.Instantiate(prefab, holder, false);

        // Combat colliders belong to the aircraft prefab, not the imported visual model.
        foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
            Object.Destroy(collider);

        Fit(root, holder, Quaternion.Euler(rotFix), size);
        return model;
    }

    // Fit the existing model into the requested display size while preserving its orientation.
    public static Bounds Fit(Transform root, Transform holder, Quaternion rotation, float size)
    {
        if (!root || !holder)
            return new Bounds();

        holder.localPosition = Vector3.zero;
        holder.localRotation = rotation;
        holder.localScale = Vector3.one;

        bool found = false;
        Bounds bounds = new Bounds();
        Matrix4x4 toRoot = root.worldToLocalMatrix;

        foreach (Renderer renderer in holder.GetComponentsInChildren<Renderer>(true))
        {
            if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer))
                continue;

            Matrix4x4 toRootFromRenderer = toRoot * renderer.transform.localToWorldMatrix;
            Bounds localBounds = renderer.localBounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 sign = new Vector3(
                    (i & 1) == 0 ? -1f : 1f,
                    (i & 2) == 0 ? -1f : 1f,
                    (i & 4) == 0 ? -1f : 1f);
                Vector3 point = toRootFromRenderer.MultiplyPoint3x4(
                    localBounds.center + Vector3.Scale(localBounds.extents, sign));

                if (found)
                    bounds.Encapsulate(point);
                else
                {
                    bounds = new Bounds(point, Vector3.zero);
                    found = true;
                }
            }
        }

        if (!found)
        {
            Debug.LogError(root.name + " has no mesh renderer in its model.");
            return bounds;
        }

        float largestAxis = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z, 0.0001f);
        float scale = Mathf.Max(size, 0.0001f) / largestAxis;
        holder.localScale = Vector3.one * scale;
        holder.localPosition = -bounds.center * scale;
        return new Bounds(Vector3.zero, bounds.size * scale);
    }
}
