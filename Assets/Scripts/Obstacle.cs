using System.Collections;
using UnityEngine;

/// <summary>
/// An asteroid. Comes in three sizes; shooting one breaks it into two smaller
/// rocks until the smallest is vaporised. Art and collider are generated together
/// by <see cref="AsteroidArt"/>, so the silhouette always matches the physics.
/// </summary>
public class Obstacle : MonoBehaviour
{
    public const int TierSmall = 0;
    public const int TierMedium = 1;
    public const int TierLarge = 2;

    static readonly float[] TierScale = { 0.62f, 1.05f, 1.75f };
    static readonly int[] TierPoints = { 100, 50, 20 };
    static readonly float[] TierMinSpeed = { 2.4f, 1.7f, 1.1f };
    static readonly float[] TierMaxSpeed = { 4.0f, 2.9f, 2.0f };
    static readonly float[] TierDropChance = { 0.14f, 0.10f, 0.07f };

    [Header("Impact")]
    public GameObject bounceEffectPrefab;
    [Tooltip("Relative speed a bump needs before it spawns a bounce effect.")]
    public float bounceEffectMinSpeed = 1.5f;

    public int Tier { get; private set; } = TierLarge;
    public int Points => TierPoints[Mathf.Clamp(Tier, 0, 2)];

    Rigidbody2D rb;
    SpriteRenderer sr;
    PolygonCollider2D poly;
    Color baseColor = Color.white;
    bool configured;
    bool dying;
    float nextBounceEffectTime;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        poly = GetComponent<PolygonCollider2D>();

        if (poly == null) poly = gameObject.AddComponent<PolygonCollider2D>();
        if (GetComponent<ScreenWrapper>() == null) gameObject.AddComponent<ScreenWrapper>();

        gameObject.tag = "Obstacle";
    }

    void Start()
    {
        // Asteroids placed in the scene by hand never get Configure() called.
        // The spawner normally replaces them, so bring them in without the arrival flourish.
        if (!configured)
            Configure(Random.Range(0, 3) == 0 ? TierMedium : TierLarge, transform.position,
                      Vector2.zero, 1f, animateIn: false);
    }

    void OnEnable() => AsteroidSpawner.Register(this);
    void OnDisable() => AsteroidSpawner.Unregister(this);

    /// <summary>
    /// Sets size, look, physics and initial motion. <paramref name="inheritedVelocity"/> is
    /// added on top of the rock's own drift, which is what makes split fragments fan out.
    /// </summary>
    public void Configure(int tier, Vector2 position, Vector2 inheritedVelocity, float difficulty, bool animateIn = true)
    {
        configured = true;
        Tier = Mathf.Clamp(tier, TierSmall, TierLarge);

        transform.position = position;
        transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

        AsteroidArt.Variant art = AsteroidArt.Get(Tier, Random.Range(0, AsteroidArt.VariantsPerTier));

        if (sr != null)
        {
            sr.sprite = art.sprite;
            baseColor = Color.white;
            sr.color = baseColor;
        }

        if (poly != null)
        {
            poly.pathCount = 1;
            poly.SetPath(0, art.outline);
        }

        float scale = TierScale[Tier];
        transform.localScale = new Vector3(scale, scale, 1f);

        if (rb != null)
        {
            rb.gravityScale = 0f;
            rb.mass = scale * scale;

            float speed = Random.Range(TierMinSpeed[Tier], TierMaxSpeed[Tier]) * Mathf.Max(0.2f, difficulty);
            Vector2 direction = Random.insideUnitCircle.normalized;
            if (direction == Vector2.zero) direction = Vector2.up;

            rb.linearVelocity = direction * speed + inheritedVelocity;
            rb.angularVelocity = Random.Range(-1f, 1f) * 55f / Mathf.Max(0.4f, scale);
        }

        if (animateIn) StartCoroutine(AnimateIn(scale));
    }

    /// <summary>Grows in with a warning ring so rocks never blink into existence on top of you.</summary>
    IEnumerator AnimateIn(float targetScale)
    {
        if (poly != null) poly.enabled = false;

        Fx.Shockwave(transform.position, new Color(0.35f, 0.85f, 1f, 0.55f), targetScale * 0.4f, targetScale * 2.2f, 0.45f);

        const float duration = 0.35f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float s = Mathf.Lerp(0.05f, 1f, k * k) * targetScale;
            transform.localScale = new Vector3(s, s, 1f);

            if (sr != null) sr.color = Color.Lerp(new Color(0.6f, 0.95f, 1f, 0.35f), baseColor, k);
            yield return null;
        }

        transform.localScale = new Vector3(targetScale, targetScale, 1f);
        if (sr != null) sr.color = baseColor;
        if (poly != null) poly.enabled = true;
    }

    // ---------------------------------------------------------------- damage

    /// <summary>Destroys this rock, splits it and awards points. Called by <see cref="Bullet"/>.</summary>
    public void TakeHit(Vector2 impactDirection)
    {
        if (dying) return;
        dying = true;

        Vector3 position = transform.position;
        Vector2 velocity = rb != null ? rb.linearVelocity : Vector2.zero;
        float scale = TierScale[Tier];

        SpawnDebris(position, scale);

        Sfx.Play(ProceduralAudio.RockBreak, Mathf.Lerp(0.35f, 0.7f, Tier / 2f), 0.12f,
                 Mathf.Lerp(1.35f, 0.8f, Tier / 2f));
        CameraShake.Shake(0.06f + Tier * 0.06f);

        if (Tier > TierSmall) SplitInto(Tier - 1, position, velocity, scale);
        TryDropPowerUp(position);

        GameManager gm = GameManager.Instance;
        if (gm != null) gm.ReportAsteroidDestroyed(Points, position);

        Destroy(gameObject);
    }

    void SplitInto(int childTier, Vector3 position, Vector2 velocity, float parentScale)
    {
        // Push the two halves apart perpendicular to the parent's travel.
        Vector2 travel = velocity.sqrMagnitude > 0.01f ? velocity.normalized : Random.insideUnitCircle.normalized;
        Vector2 sideways = new Vector2(-travel.y, travel.x);
        float separation = parentScale * 0.35f;
        float difficulty = GameManager.Instance != null ? GameManager.Instance.DifficultyScale : 1f;

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1f : -1f;
            Vector2 spawnPos = (Vector2)position + sideways * side * separation;
            Vector2 inherited = velocity * 0.55f + sideways * side * 1.4f;

            Obstacle child = AsteroidSpawner.CreateAsteroid();
            if (child == null) return;

            child.bounceEffectPrefab = bounceEffectPrefab;
            child.Configure(childTier, spawnPos, inherited, difficulty, animateIn: false);
        }
    }

    void TryDropPowerUp(Vector3 position)
    {
        if (Random.value > TierDropChance[Tier]) return;
        PowerUp.Spawn(position);
    }

    void SpawnDebris(Vector3 position, float scale)
    {
        Color rock = new Color(0.85f, 0.88f, 0.95f);
        Color hot = new Color(1f, 0.78f, 0.42f);

        Fx.Flash(position, new Color(1f, 0.95f, 0.8f, 0.9f), scale * 1.6f, 0.1f);
        Fx.Shockwave(position, new Color(1f, 0.75f, 0.4f, 0.7f), scale * 0.6f, scale * 3f, 0.32f);
        Fx.Burst(position, rock, 8 + Tier * 5, 3.2f + Tier, scale * 0.18f, 0.5f);
        Fx.Burst(position, hot, 4 + Tier * 3, 2.2f, scale * 0.14f, 0.35f);
    }

    // ---------------------------------------------------------------- collisions

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (dying) return;
        if (bounceEffectPrefab == null) return;
        if (Time.time < nextBounceEffectTime) return;
        if (collision.relativeVelocity.magnitude < bounceEffectMinSpeed) return;
        if (collision.contactCount == 0) return;

        nextBounceEffectTime = Time.time + 0.12f;

        GameObject effect = Instantiate(bounceEffectPrefab, collision.GetContact(0).point, Quaternion.identity);
        Destroy(effect, 1f);
    }
}
