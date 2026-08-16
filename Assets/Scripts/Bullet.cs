using UnityEngine;

/// <summary>
/// Player shot. Breaks the asteroid it touches and gives the surrounding rocks a
/// small shove, so a well-placed shot opens up the field instead of just deleting one rock.
/// </summary>
public class Bullet : MonoBehaviour
{
    public float speed = 15f;
    [Tooltip("Rocks inside this radius get shoved when the shot lands.")]
    public float blastRadius = 2.6f;
    [Tooltip("Speed in units/sec added to a rock at the centre of the blast, independent of its mass.")]
    public float blastKnockback = 2.2f;
    [Tooltip("Shots wrap around the screen, so keep this short or they come back to haunt you.")]
    public float lifeSeconds = 1.5f;

    [Tooltip("Colour of the trail and impact sparks.")]
    public Color tint = new Color(0.45f, 0.95f, 1f);

    Rigidbody2D rb;
    ScreenWrapper wrapper;
    float age;
    float nextTrailTime;
    bool spent;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        wrapper = GetComponent<ScreenWrapper>();
        if (wrapper == null) wrapper = gameObject.AddComponent<ScreenWrapper>();
    }

    void Start()
    {
        if (rb != null) rb.linearVelocity = transform.up * speed;
        Fx.Flash(transform.position, tint, 0.5f, 0.08f);
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= lifeSeconds)
        {
            Fade();
            return;
        }

        if (Time.time >= nextTrailTime)
        {
            nextTrailTime = Time.time + 0.02f;
            Fx.Exhaust(transform.position, -transform.up * 0.6f,
                       new Color(tint.r, tint.g, tint.b, 0.55f), 0.13f, 0.18f);
        }
    }

    void OnCollisionEnter2D(Collision2D collision) => TryHit(collision.collider);

    void OnTriggerEnter2D(Collider2D other) => TryHit(other);

    void TryHit(Collider2D other)
    {
        if (spent || other == null) return;

        var obstacle = other.GetComponentInParent<Obstacle>();
        if (obstacle == null) return;

        spent = true;

        Vector2 direction = rb != null && rb.linearVelocity.sqrMagnitude > 0.01f
            ? rb.linearVelocity.normalized
            : (Vector2)transform.up;

        Explode(direction);
        obstacle.TakeHit(direction);
        Destroy(gameObject);
    }

    void Explode(Vector2 direction)
    {
        Fx.Flash(transform.position, Color.white, 0.65f, 0.08f);
        Fx.Burst(transform.position, tint, 7, 4f, 0.11f, 0.22f, -direction, 130f);

        // Nudge nearby rocks so a hit ripples outwards a little.
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, blastRadius);
        foreach (Collider2D hit in hits)
        {
            if (!hit.CompareTag("Obstacle")) continue;

            var body = hit.attachedRigidbody;
            if (body == null) continue;

            Vector2 away = (Vector2)(hit.transform.position - transform.position);
            float distance = away.magnitude;
            if (distance < 0.001f) continue;

            // Scale by mass so heavy rocks and pebbles get the same change in speed.
            float falloff = 1f - Mathf.Clamp01(distance / blastRadius);
            body.AddForce(away.normalized * blastKnockback * falloff * body.mass, ForceMode2D.Impulse);
        }
    }

    void Fade()
    {
        Fx.Burst(transform.position, new Color(tint.r, tint.g, tint.b, 0.5f), 3, 1.2f, 0.08f, 0.2f);
        Destroy(gameObject);
    }
}
