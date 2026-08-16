using UnityEngine;

/// <summary>
/// Play-area extents derived from the main camera.
/// Recomputed automatically when the window is resized or the zoom changes,
/// so screen wrapping keeps working after a resolution change.
/// </summary>
public static class ScreenBounds
{
    static Camera cam;
    static int lastWidth, lastHeight;
    static float lastOrthoSize;
    static float halfWidth = 13.3f, halfHeight = 7.5f;

    public static float HalfWidth { get { Refresh(); return halfWidth; } }
    public static float HalfHeight { get { Refresh(); return halfHeight; } }
    public static Vector2 Half { get { Refresh(); return new Vector2(halfWidth, halfHeight); } }

    public static void Refresh()
    {
        if (cam == null)
        {
            cam = Camera.main;
            if (cam == null) return;
            lastWidth = lastHeight = 0;
        }

        if (Screen.width == lastWidth && Screen.height == lastHeight &&
            Mathf.Approximately(cam.orthographicSize, lastOrthoSize))
            return;

        lastWidth = Screen.width;
        lastHeight = Screen.height;
        lastOrthoSize = cam.orthographicSize;

        halfHeight = cam.orthographicSize;
        halfWidth = halfHeight * cam.aspect;
    }

    /// <summary>Teleports a point that left the play area to the opposite side.</summary>
    public static Vector3 Wrap(Vector3 p, float margin = 0f)
    {
        float w = HalfWidth + margin;
        float h = HalfHeight + margin;

        if (p.x > w) p.x = -w;
        else if (p.x < -w) p.x = w;

        if (p.y > h) p.y = -h;
        else if (p.y < -h) p.y = h;

        return p;
    }

    /// <summary>Random point just outside the visible area, used to fly asteroids in.</summary>
    public static Vector2 RandomRimPoint(float margin)
    {
        float w = HalfWidth + margin;
        float h = HalfHeight + margin;

        return Random.value < 0.5f
            ? new Vector2(Random.Range(-w, w), Random.value < 0.5f ? -h : h)
            : new Vector2(Random.value < 0.5f ? -w : w, Random.Range(-h, h));
    }

    /// <summary>Random point inside the play area that keeps its distance from <paramref name="avoid"/>.</summary>
    public static Vector2 RandomInteriorPoint(Vector2 avoid, float minDistance, float inset = 1f)
    {
        for (int attempt = 0; attempt < 24; attempt++)
        {
            Vector2 p = new Vector2(
                Random.Range(-HalfWidth + inset, HalfWidth - inset),
                Random.Range(-HalfHeight + inset, HalfHeight - inset));

            if (Vector2.Distance(p, avoid) >= minDistance) return p;
        }

        // Fall back to the corner furthest from the point we are avoiding.
        return new Vector2(
            avoid.x > 0 ? -HalfWidth + inset : HalfWidth - inset,
            avoid.y > 0 ? -HalfHeight + inset : HalfHeight - inset);
    }

    public static bool Contains(Vector2 p, float margin = 0f)
        => Mathf.Abs(p.x) <= HalfWidth + margin && Mathf.Abs(p.y) <= HalfHeight + margin;
}
