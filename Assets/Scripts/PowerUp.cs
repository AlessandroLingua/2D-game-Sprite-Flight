using UnityEngine;

public enum PowerUpType { Shield, RapidFire, TripleShot, ExtraLife }

/// <summary>
/// Pickup dropped by destroyed asteroids. The whole object — sprite, collider,
/// motion — is built in code, so no prefab needs to exist or be wired up.
/// </summary>
public class PowerUp : MonoBehaviour
{
    public const float RapidFireDuration = 9f;
    public const float TripleShotDuration = 11f;

    public float lifetime = 13f;
    public float driftSpeed = 0.9f;

    public PowerUpType Type { get; private set; }

    static Sprite[] icons;

    SpriteRenderer sr;
    Vector2 drift;
    float age;
    float spinPhase;

    public static Color ColorOf(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.Shield: return new Color(0.30f, 0.82f, 1.00f);
            case PowerUpType.RapidFire: return new Color(1.00f, 0.80f, 0.25f);
            case PowerUpType.TripleShot: return new Color(1.00f, 0.36f, 0.68f);
            default: return new Color(0.44f, 1.00f, 0.55f);
        }
    }

    public static string LabelOf(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.Shield: return "SHIELD";
            case PowerUpType.RapidFire: return "RAPID FIRE";
            case PowerUpType.TripleShot: return "TRIPLE SHOT";
            default: return "EXTRA LIFE";
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => icons = null;

    public static PowerUp Spawn(Vector3 position)
    {
        return Spawn(position, RollType());
    }

    public static PowerUp Spawn(Vector3 position, PowerUpType type)
    {
        var go = new GameObject("PowerUp " + type);
        go.transform.position = position;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = IconFor(type);
        sr.color = ColorOf(type);
        sr.sortingOrder = 8;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.42f;

        go.AddComponent<ScreenWrapper>();

        var powerUp = go.AddComponent<PowerUp>();
        powerUp.Type = type;
        return powerUp;
    }

    static PowerUpType RollType()
    {
        // Extra lives are the rare one; the rest show up at roughly the same rate.
        float roll = Random.value;
        if (roll < 0.14f) return PowerUpType.ExtraLife;
        if (roll < 0.44f) return PowerUpType.Shield;
        if (roll < 0.72f) return PowerUpType.RapidFire;
        return PowerUpType.TripleShot;
    }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        drift = Random.insideUnitCircle.normalized * driftSpeed;
        spinPhase = Random.value * 10f;
        transform.localScale = Vector3.zero;
    }

    void Update()
    {
        age += Time.deltaTime;

        if (age >= lifetime)
        {
            Fx.Burst(transform.position, ColorOf(Type), 6, 1.8f, 0.1f, 0.3f);
            Destroy(gameObject);
            return;
        }

        transform.position += (Vector3)(drift * Time.deltaTime);

        // Pop in, then breathe. The last 3 seconds blink as a warning.
        float popIn = Mathf.Clamp01(age / 0.25f);
        float breathe = 1f + Mathf.Sin((Time.time + spinPhase) * 4f) * 0.09f;
        float scale = Mathf.SmoothStep(0f, 1f, popIn) * breathe;
        transform.localScale = new Vector3(scale, scale, 1f);
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin((Time.time + spinPhase) * 1.7f) * 18f);

        if (sr != null)
        {
            float remaining = lifetime - age;
            float alpha = remaining > 3f ? 1f : (Mathf.Sin(remaining * 14f) * 0.5f + 0.5f) * 0.75f + 0.25f;
            Color c = ColorOf(Type);
            sr.color = new Color(c.r, c.g, c.b, alpha);
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        var player = other.GetComponentInParent<PlayerController>();
        if (player == null) return;

        player.ApplyPowerUp(Type);

        Fx.Flash(transform.position, ColorOf(Type), 1.3f, 0.16f);
        Fx.Shockwave(transform.position, ColorOf(Type), 0.4f, 2.4f, 0.35f);
        Fx.Burst(transform.position, ColorOf(Type), 12, 3f, 0.14f, 0.4f);
        Sfx.Play(ProceduralAudio.Pickup, 0.5f, 0.05f);

        GameManager gm = GameManager.Instance;
        if (gm != null && gm.UI != null)
            gm.UI.ShowPickupToast(transform.position, LabelOf(Type), ColorOf(Type));

        Destroy(gameObject);
    }

    // ---------------------------------------------------------------- icon drawing

    static Sprite IconFor(PowerUpType type)
    {
        if (icons == null) icons = new Sprite[4];

        int index = (int)type;
        if (icons[index] == null) icons[index] = BuildIcon(type);
        return icons[index];
    }

    static Sprite BuildIcon(PowerUpType type)
    {
        const int size = 64;
        var pixels = new Color[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                float d = p.magnitude / half;

                float alpha = 0f;

                // Outer capsule ring shared by every pickup.
                alpha = Mathf.Max(alpha, Band(d, 0.80f, 0.98f, 0.06f));
                // Faint inner fill so the glyph sits on something.
                alpha = Mathf.Max(alpha, d < 0.78f ? 0.16f : 0f);
                alpha = Mathf.Max(alpha, Glyph(type, p / half));

                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
        }

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
    }

    /// <summary>Anti-aliased annulus between two normalised radii.</summary>
    static float Band(float d, float inner, float outer, float feather)
    {
        float rise = Mathf.SmoothStep(0f, 1f, (d - inner) / feather);
        float fall = 1f - Mathf.SmoothStep(0f, 1f, (d - outer) / feather);
        return Mathf.Clamp01(Mathf.Min(rise, fall));
    }

    /// <summary>Per-type symbol drawn in the middle, in normalised -1..1 space.</summary>
    static float Glyph(PowerUpType type, Vector2 p)
    {
        switch (type)
        {
            case PowerUpType.Shield:
                // Concentric ring: a bubble.
                return Band(p.magnitude, 0.34f, 0.52f, 0.07f);

            case PowerUpType.RapidFire:
                // Three stacked bars.
                for (int i = -1; i <= 1; i++)
                    if (InRect(p, new Vector2(0f, i * 0.26f), new Vector2(0.42f, 0.075f)) > 0f)
                        return 1f;
                return 0f;

            case PowerUpType.TripleShot:
                // Three pellets fanning outwards.
                if (InDot(p, new Vector2(0f, 0.28f), 0.11f) > 0f) return 1f;
                if (InDot(p, new Vector2(-0.30f, -0.14f), 0.11f) > 0f) return 1f;
                if (InDot(p, new Vector2(0.30f, -0.14f), 0.11f) > 0f) return 1f;
                return 0f;

            default:
                // Plus sign.
                if (InRect(p, Vector2.zero, new Vector2(0.42f, 0.11f)) > 0f) return 1f;
                if (InRect(p, Vector2.zero, new Vector2(0.11f, 0.42f)) > 0f) return 1f;
                return 0f;
        }
    }

    static float InRect(Vector2 p, Vector2 center, Vector2 halfSize)
        => Mathf.Abs(p.x - center.x) <= halfSize.x && Mathf.Abs(p.y - center.y) <= halfSize.y ? 1f : 0f;

    static float InDot(Vector2 p, Vector2 center, float radius)
        => (p - center).magnitude <= radius ? 1f : 0f;
}
