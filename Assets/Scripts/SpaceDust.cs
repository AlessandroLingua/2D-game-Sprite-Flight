using UnityEngine;

/// <summary>
/// Parallax starfield. Three depth layers drift at different speeds, the nearest
/// stars twinkle, and a few soft nebula clouds sit far behind everything, which
/// gives the empty background a sense of depth and motion.
/// </summary>
public class SpaceDust : MonoBehaviour
{
    [Header("Density")]
    public int dustCount = 100;
    [Tooltip("Multiplies dustCount. Lower this if you need to save performance.")]
    [Range(0.25f, 5f)] public float densityMultiplier = 3f;

    [Header("Motion")]
    public float minSpeed = 0.02f;
    public float maxSpeed = 0.25f;

    [Header("Look")]
    public float minSize = 0.03f;
    public float maxSize = 0.14f;
    [Range(0f, 1f)] public float minAlpha = 0.08f;
    [Range(0f, 1f)] public float maxAlpha = 0.55f;
    [Tooltip("How strongly the nearest layer pulses.")]
    [Range(0f, 1f)] public float twinkleStrength = 0.45f;

    [Header("Nebulae")]
    public int nebulaCount = 3;
    [Range(0f, 0.4f)] public float nebulaAlpha = 0.13f;

    struct Star
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public Vector2 velocity;
        public float baseAlpha;
        public float twinklePhase;
        public float twinkleSpeed;
    }

    // Per-layer speed, size and brightness multipliers: far stars are small, dim and slow.
    static readonly float[] layerSpeed = { 0.35f, 0.7f, 1.25f };
    static readonly float[] layerSize = { 0.6f, 0.85f, 1.3f };
    static readonly float[] layerAlpha = { 0.55f, 0.8f, 1.15f };
    static readonly int[] layerSorting = { -40, -35, -30 };

    static readonly Color[] starTints =
    {
        Color.white, Color.white, Color.white, Color.white,
        new Color(0.72f, 0.88f, 1.00f),   // blue-white
        new Color(1.00f, 0.90f, 0.76f),   // warm
        new Color(0.80f, 1.00f, 0.98f),   // cyan
        new Color(1.00f, 0.80f, 0.92f),   // pink
    };

    Star[] stars;
    Sprite dotSprite;
    Sprite cloudSprite;

    void Start()
    {
        dotSprite = BuildRadialSprite(24, 2.0f);
        cloudSprite = BuildRadialSprite(128, 0.9f);

        int total = Mathf.Max(1, Mathf.RoundToInt(dustCount * densityMultiplier));
        stars = new Star[total];

        for (int i = 0; i < total; i++)
            stars[i] = CreateStar(i % 3);

        for (int i = 0; i < nebulaCount; i++)
            CreateNebula();
    }

    void Update()
    {
        float halfWidth = ScreenBounds.HalfWidth;
        float halfHeight = ScreenBounds.HalfHeight;
        float dt = Time.deltaTime;

        for (int i = 0; i < stars.Length; i++)
        {
            Transform t = stars[i].transform;
            if (t == null) continue;

            Vector3 p = t.position + (Vector3)(stars[i].velocity * dt);

            if (p.x > halfWidth) p.x = -halfWidth;
            else if (p.x < -halfWidth) p.x = halfWidth;
            if (p.y > halfHeight) p.y = -halfHeight;
            else if (p.y < -halfHeight) p.y = halfHeight;

            t.position = p;

            if (stars[i].twinkleSpeed > 0f && stars[i].renderer != null)
            {
                float pulse = 1f + Mathf.Sin(Time.time * stars[i].twinkleSpeed + stars[i].twinklePhase) * twinkleStrength;
                Color c = stars[i].renderer.color;
                c.a = Mathf.Clamp01(stars[i].baseAlpha * pulse);
                stars[i].renderer.color = c;
            }
        }
    }

    Star CreateStar(int layer)
    {
        var go = new GameObject("Star");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(
            Random.Range(-ScreenBounds.HalfWidth, ScreenBounds.HalfWidth),
            Random.Range(-ScreenBounds.HalfHeight, ScreenBounds.HalfHeight),
            0f);

        float size = Random.Range(minSize, maxSize) * layerSize[layer];
        go.transform.localScale = Vector3.one * size;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = dotSprite;
        sr.sortingOrder = layerSorting[layer];

        Color tint = starTints[Random.Range(0, starTints.Length)];
        float alpha = Mathf.Clamp01(Random.Range(minAlpha, maxAlpha) * layerAlpha[layer]);
        sr.color = new Color(tint.r, tint.g, tint.b, alpha);

        Vector2 direction = Random.insideUnitCircle.normalized;
        if (direction == Vector2.zero) direction = Vector2.right;

        return new Star
        {
            transform = go.transform,
            renderer = sr,
            velocity = direction * Random.Range(minSpeed, maxSpeed) * layerSpeed[layer],
            baseAlpha = alpha,
            twinklePhase = Random.value * 10f,
            // Only the nearest layer twinkles, so the effect stays subtle.
            twinkleSpeed = layer == 2 ? Random.Range(1.2f, 3.2f) : 0f
        };
    }

    void CreateNebula()
    {
        var go = new GameObject("Nebula");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(
            Random.Range(-ScreenBounds.HalfWidth, ScreenBounds.HalfWidth),
            Random.Range(-ScreenBounds.HalfHeight, ScreenBounds.HalfHeight),
            0f);

        go.transform.localScale = Vector3.one * Random.Range(7f, 13f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = cloudSprite;
        sr.sortingOrder = -50;

        Color tint = Color.HSVToRGB(Random.value < 0.5f ? Random.Range(0.52f, 0.62f) : Random.Range(0.82f, 0.94f),
                                    0.65f, 1f);
        sr.color = new Color(tint.r, tint.g, tint.b, nebulaAlpha * Random.Range(0.6f, 1.2f));
    }

    static Sprite BuildRadialSprite(int size, float falloff)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        var pixels = new Color[size * size];
        float radius = size * 0.5f;
        Vector2 center = new Vector2(radius, radius);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center) / radius;
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), falloff));
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
    }
}
