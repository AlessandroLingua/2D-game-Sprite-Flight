using UnityEngine;

/// <summary>
/// Teleports the object to the opposite edge when it leaves the play area.
/// Bounds come from <see cref="ScreenBounds"/>, so wrapping survives a window resize.
/// </summary>
public class ScreenWrapper : MonoBehaviour
{
    [Tooltip("How far past the edge the object travels before it wraps, as a fraction of its own size.")]
    [Range(0f, 1.5f)] public float edgeOverlap = 0.5f;

    [Tooltip("Extra world-space margin on top of the object's own size.")]
    public float extraMargin = 0f;

    Renderer[] renderers;
    float cachedMargin = -1f;
    float nextMarginRefresh;

    void Start()
    {
        renderers = GetComponentsInChildren<Renderer>(true);
    }

    void LateUpdate()
    {
        transform.position = ScreenBounds.Wrap(transform.position, Margin());
    }

    float Margin()
    {
        // Object size rarely changes, so only re-measure occasionally.
        if (cachedMargin >= 0f && Time.time < nextMarginRefresh) return cachedMargin;

        nextMarginRefresh = Time.time + 0.5f;

        float extent = 0f;
        if (renderers != null)
        {
            foreach (Renderer r in renderers)
                if (r != null && r.enabled)
                    extent = Mathf.Max(extent, Mathf.Max(r.bounds.extents.x, r.bounds.extents.y));
        }

        cachedMargin = extent * edgeOverlap + extraMargin;
        return cachedMargin;
    }
}
