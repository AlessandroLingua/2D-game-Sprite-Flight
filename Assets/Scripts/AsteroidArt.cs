using UnityEngine;

/// <summary>
/// Generates asteroid sprites (and the matching collider outline) at runtime.
/// Every rock is a different lumpy shape with craters and a rim light, and the
/// collider follows the silhouette exactly because both come from the same polygon.
/// A handful of variants per size are built lazily and then reused.
/// </summary>
public static class AsteroidArt
{
    public const int VariantsPerTier = 5;

    public struct Variant
    {
        public Sprite sprite;
        /// <summary>Silhouette in local units, ready to hand to a PolygonCollider2D.</summary>
        public Vector2[] outline;
    }

    static readonly Variant[,] cache = new Variant[3, VariantsPerTier];
    static readonly int[] textureSizePerTier = { 48, 76, 108 };

    static readonly Color[] rimAccents =
    {
        new Color(0.32f, 0.82f, 1.00f),   // cyan
        new Color(1.00f, 0.42f, 0.70f),   // magenta
        new Color(1.00f, 0.78f, 0.35f),   // amber
    };

    public static Variant Get(int tier, int variantIndex)
    {
        tier = Mathf.Clamp(tier, 0, 2);
        variantIndex = Mathf.Abs(variantIndex) % VariantsPerTier;

        if (cache[tier, variantIndex].sprite == null)
            cache[tier, variantIndex] = Build(tier, variantIndex);

        return cache[tier, variantIndex];
    }

    static Variant Build(int tier, int variantIndex)
    {
        // Deterministic per variant so the same rock always looks the same.
        var rng = new System.Random(tier * 977 + variantIndex * 131 + 17);

        int size = textureSizePerTier[tier];
        float center = size * 0.5f;
        float maxRadius = size * 0.46f;

        Vector2[] polygon = BuildPolygon(rng, center, maxRadius);
        Color baseColor = BuildBaseColor(rng);
        Color rimColor = rimAccents[rng.Next(rimAccents.Length)];
        Vector2 lightDir = new Vector2(-0.6f, 0.8f).normalized;
        Crater[] craters = BuildCraters(rng, center, maxRadius, tier);

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        var pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float coverage = Coverage(polygon, x, y);
                if (coverage <= 0f)
                {
                    pixels[y * size + x] = Color.clear;
                    continue;
                }

                Vector2 fromCenter = new Vector2(x + 0.5f - center, y + 0.5f - center);
                float distance01 = Mathf.Clamp01(fromCenter.magnitude / maxRadius);
                Vector2 normal = fromCenter.sqrMagnitude > 0.0001f ? fromCenter.normalized : Vector2.up;

                // Fake a spherical surface: the side facing the light is brighter.
                float lambert = 0.5f + 0.5f * Vector2.Dot(normal, lightDir);
                float shade = Mathf.Lerp(0.42f, 1.12f, lambert * (1f - distance01 * 0.35f));

                shade *= 1f + Grain(x, y, variantIndex) * 0.16f;
                shade *= CraterShade(craters, x, y, lightDir);

                Color c = baseColor * shade;

                // Rim light along the edge, warm on the lit side, accent-tinted on the dark side.
                float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1f, distance01));
                float litSide = Mathf.Clamp01(Vector2.Dot(normal, lightDir));
                c = Color.Lerp(c, Color.Lerp(rimColor, Color.white, litSide), rim * (0.18f + litSide * 0.42f));

                c.a = coverage;
                pixels[y * size + x] = c;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);

        // Same polygon, converted from pixels to local units, so physics matches the art.
        var outline = new Vector2[polygon.Length];
        for (int i = 0; i < polygon.Length; i++)
            outline[i] = (polygon[i] - Vector2.one * center) / size;

        return new Variant { sprite = sprite, outline = outline };
    }

    // ---------------------------------------------------------------- shape

    static Vector2[] BuildPolygon(System.Random rng, float center, float maxRadius)
    {
        int vertices = 11 + rng.Next(4);
        var radii = new float[vertices];

        for (int i = 0; i < vertices; i++)
            radii[i] = Mathf.Lerp(0.66f, 1f, (float)rng.NextDouble());

        // One smoothing pass keeps the rock lumpy instead of spiky.
        var smoothed = new float[vertices];
        for (int i = 0; i < vertices; i++)
        {
            float prev = radii[(i - 1 + vertices) % vertices];
            float next = radii[(i + 1) % vertices];
            smoothed[i] = radii[i] * 0.6f + (prev + next) * 0.2f;
        }

        var polygon = new Vector2[vertices];
        for (int i = 0; i < vertices; i++)
        {
            float angle = (i / (float)vertices) * Mathf.PI * 2f
                        + (float)(rng.NextDouble() - 0.5) * (Mathf.PI / vertices) * 0.7f;
            float r = smoothed[i] * maxRadius;
            polygon[i] = new Vector2(center + Mathf.Cos(angle) * r, center + Mathf.Sin(angle) * r);
        }

        return polygon;
    }

    /// <summary>Pixel coverage via 2x2 supersampling, which gives the silhouette clean edges.</summary>
    static float Coverage(Vector2[] polygon, int x, int y)
    {
        int inside = 0;
        for (int sy = 0; sy < 2; sy++)
            for (int sx = 0; sx < 2; sx++)
                if (Contains(polygon, new Vector2(x + 0.25f + sx * 0.5f, y + 0.25f + sy * 0.5f)))
                    inside++;

        return inside * 0.25f;
    }

    static bool Contains(Vector2[] polygon, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            if ((polygon[i].y > p.y) == (polygon[j].y > p.y)) continue;

            float t = (p.y - polygon[i].y) / (polygon[j].y - polygon[i].y);
            if (p.x < polygon[i].x + t * (polygon[j].x - polygon[i].x))
                inside = !inside;
        }
        return inside;
    }

    // ---------------------------------------------------------------- surface detail

    struct Crater
    {
        public Vector2 center;
        public float radius;
        public float depth;
    }

    static Crater[] BuildCraters(System.Random rng, float center, float maxRadius, int tier)
    {
        int count = 2 + tier + rng.Next(2);
        var craters = new Crater[count];

        for (int i = 0; i < count; i++)
        {
            float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dist = (float)rng.NextDouble() * maxRadius * 0.6f;

            craters[i] = new Crater
            {
                center = new Vector2(center + Mathf.Cos(angle) * dist, center + Mathf.Sin(angle) * dist),
                radius = maxRadius * Mathf.Lerp(0.12f, 0.30f, (float)rng.NextDouble()),
                depth = Mathf.Lerp(0.30f, 0.62f, (float)rng.NextDouble())
            };
        }

        return craters;
    }

    static float CraterShade(Crater[] craters, int x, int y, Vector2 lightDir)
    {
        float shade = 1f;
        Vector2 p = new Vector2(x + 0.5f, y + 0.5f);

        foreach (Crater crater in craters)
        {
            Vector2 offset = p - crater.center;
            float d = offset.magnitude / crater.radius;
            if (d >= 1f) continue;

            // Dark towards the light, bright on the far wall: reads as a dent, not a bump.
            float profile = Mathf.SmoothStep(1f, 0f, d);
            float facing = offset.sqrMagnitude > 0.0001f ? Vector2.Dot(offset.normalized, lightDir) : 0f;
            shade *= Mathf.Lerp(1f, crater.depth + facing * 0.35f, profile);
        }

        return Mathf.Clamp(shade, 0.15f, 1.6f);
    }

    static Color BuildBaseColor(System.Random rng)
    {
        // Cool grey rock with a slight, per-rock hue drift.
        float hue = Mathf.Lerp(0.55f, 0.72f, (float)rng.NextDouble());
        float saturation = Mathf.Lerp(0.05f, 0.20f, (float)rng.NextDouble());
        float value = Mathf.Lerp(0.52f, 0.68f, (float)rng.NextDouble());
        return Color.HSVToRGB(hue, saturation, value);
    }

    /// <summary>Cheap deterministic value noise so the surface is not flat.</summary>
    static float Grain(int x, int y, int seed)
    {
        int h = x * 374761393 + y * 668265263 + seed * 2147483647;
        h = (h ^ (h >> 13)) * 1274126177;
        h ^= h >> 16;
        return ((h & 0xFFFF) / 65535f) * 2f - 1f;
    }
}
