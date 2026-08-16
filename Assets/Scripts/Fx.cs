using UnityEngine;

/// <summary>
/// Asset-free visual effects: sparks, flashes and shockwave rings.
/// Sprites are generated in code and particles run off a single pooled
/// update loop, so nothing has to be wired up in the Inspector.
/// </summary>
[DefaultExecutionOrder(-50)]
public class Fx : MonoBehaviour
{
    const int Capacity = 260;
    const int SortingOrder = 20;

    struct Particle
    {
        public Transform t;
        public SpriteRenderer sr;
        public Vector2 velocity;
        public float spin;
        public float age, life;
        public float sizeFrom, sizeTo;
        public float drag;
        public Color colorFrom, colorTo;
        public bool alive;
    }

    static Fx instance;
    static Sprite dotSprite;
    static Sprite ringSprite;

    readonly Particle[] particles = new Particle[Capacity];
    int nextSlot;
    int createdSlots;

    static Fx Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("~Fx");
                instance = go.AddComponent<Fx>();
            }
            return instance;
        }
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    void Update()
    {
        float dt = Time.deltaTime;

        for (int i = 0; i < createdSlots; i++)
        {
            if (!particles[i].alive) continue;

            particles[i].age += dt;
            float k = particles[i].age / particles[i].life;

            if (k >= 1f)
            {
                particles[i].alive = false;
                particles[i].t.gameObject.SetActive(false);
                continue;
            }

            particles[i].velocity *= 1f - particles[i].drag * dt;
            particles[i].t.position += (Vector3)(particles[i].velocity * dt);
            particles[i].t.Rotate(0f, 0f, particles[i].spin * dt);

            float size = Mathf.LerpUnclamped(particles[i].sizeFrom, particles[i].sizeTo, k);
            particles[i].t.localScale = new Vector3(size, size, 1f);
            particles[i].sr.color = Color.LerpUnclamped(particles[i].colorFrom, particles[i].colorTo, k);
        }
    }

    // ---------------------------------------------------------------- public API

    /// <summary>Cone or omnidirectional spray of sparks.</summary>
    public static void Burst(Vector3 position, Color color, int count, float speed,
                             float size = 0.18f, float life = 0.45f, Vector2 direction = default,
                             float spreadDegrees = 360f)
    {
        Fx fx = Instance;
        Color fade = new Color(color.r, color.g, color.b, 0f);
        float baseAngle = direction == default
            ? 0f
            : Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        for (int i = 0; i < count; i++)
        {
            float angle = baseAngle + Random.Range(-spreadDegrees * 0.5f, spreadDegrees * 0.5f);
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            float s = size * Random.Range(0.6f, 1.4f);

            fx.Emit(DotSprite, position, dir * speed * Random.Range(0.35f, 1f),
                    s, s * 0.15f, color, fade, life * Random.Range(0.6f, 1.3f), 2.2f, 0f);
        }
    }

    /// <summary>Single soft flash, e.g. a muzzle flare.</summary>
    public static void Flash(Vector3 position, Color color, float size = 0.7f, float life = 0.12f)
    {
        Color fade = new Color(color.r, color.g, color.b, 0f);
        Instance.Emit(DotSprite, position, Vector2.zero, size, size * 0.4f, color, fade, life, 0f, 0f);
    }

    /// <summary>Expanding ring, e.g. an explosion shockwave.</summary>
    public static void Shockwave(Vector3 position, Color color, float fromSize, float toSize, float life = 0.4f)
    {
        Color fade = new Color(color.r, color.g, color.b, 0f);
        Instance.Emit(RingSprite, position, Vector2.zero, fromSize, toSize, color, fade, life, 0f, 0f);
    }

    /// <summary>Drifting engine exhaust puff.</summary>
    public static void Exhaust(Vector3 position, Vector2 velocity, Color color, float size = 0.28f, float life = 0.35f)
    {
        Color fade = new Color(color.r, color.g, color.b, 0f);
        Instance.Emit(DotSprite, position, velocity, size, size * 1.8f, color, fade, life, 1.5f, 0f);
    }

    // ---------------------------------------------------------------- internals

    void Emit(Sprite sprite, Vector3 position, Vector2 velocity, float sizeFrom, float sizeTo,
              Color colorFrom, Color colorTo, float life, float drag, float spin)
    {
        int slot = AcquireSlot();
        if (slot < 0) return;

        ref Particle p = ref particles[slot];
        p.sr.sprite = sprite;
        p.sr.color = colorFrom;
        p.t.position = position;
        p.t.localScale = new Vector3(sizeFrom, sizeFrom, 1f);
        p.t.rotation = Quaternion.identity;
        p.velocity = velocity;
        p.sizeFrom = sizeFrom;
        p.sizeTo = sizeTo;
        p.colorFrom = colorFrom;
        p.colorTo = colorTo;
        p.life = Mathf.Max(0.01f, life);
        p.age = 0f;
        p.drag = drag;
        p.spin = spin;
        p.alive = true;
        p.t.gameObject.SetActive(true);
    }

    int AcquireSlot()
    {
        // Prefer a finished particle; grow the pool only while there is room.
        for (int i = 0; i < createdSlots; i++)
        {
            int idx = (nextSlot + i) % createdSlots;
            if (!particles[idx].alive)
            {
                nextSlot = (idx + 1) % createdSlots;
                return idx;
            }
        }

        if (createdSlots >= Capacity) return -1;

        int slot = createdSlots++;
        var go = new GameObject("fx");
        go.transform.SetParent(transform, false);
        go.SetActive(false);
        particles[slot].t = go.transform;
        particles[slot].sr = go.AddComponent<SpriteRenderer>();
        particles[slot].sr.sortingOrder = SortingOrder;
        return slot;
    }

    static Sprite DotSprite => dotSprite != null ? dotSprite : dotSprite = BuildRadialSprite(32, 0f, 2.0f);
    static Sprite RingSprite => ringSprite != null ? ringSprite : ringSprite = BuildRingSprite(64, 0.82f);

    /// <summary>Soft round blob; <paramref name="falloff"/> controls how tight the core is.</summary>
    static Sprite BuildRadialSprite(int size, float innerHole, float falloff)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        var pixels = new Color32[size * size];
        float radius = size * 0.5f;
        Vector2 center = new Vector2(radius, radius);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center) / radius;
                float a = d <= innerHole ? 1f : Mathf.Pow(Mathf.Clamp01(1f - d), falloff);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
    }

    /// <summary>Hollow ring with soft edges, used for shockwaves and the shield bubble.</summary>
    public static Sprite BuildRingSprite(int size, float innerRadius01)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        var pixels = new Color32[size * size];
        float radius = size * 0.5f;
        Vector2 center = new Vector2(radius, radius);
        float band = 1f - innerRadius01;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center) / radius;
                float a = 0f;

                if (d <= 1f && d >= innerRadius01)
                {
                    // Peaks in the middle of the band and fades towards both edges.
                    float t = (d - innerRadius01) / Mathf.Max(0.0001f, band);
                    a = Mathf.Sin(t * Mathf.PI);
                }

                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
    }
}
