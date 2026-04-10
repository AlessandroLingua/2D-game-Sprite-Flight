using UnityEngine;

public class Bullet : MonoBehaviour
{
    public float speed = 15f;
    public float blastRadius = 3f;
    public float blastForce = 10f;
    public float lifetime = 3f;

    void Start()
    {
        GetComponent<Rigidbody2D>().linearVelocity = transform.up * speed;
        Destroy(gameObject, lifetime);
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        Explode();
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Obstacle"))
            Explode();
    }

    void Explode()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, blastRadius);
        foreach (Collider2D hit in hits)
        {
            if (!hit.CompareTag("Obstacle")) continue;

            Rigidbody2D rb = hit.GetComponent<Rigidbody2D>();
            if (rb == null) continue;

            Vector2 dir = (hit.transform.position - transform.position).normalized;
            float distance = Vector2.Distance(transform.position, hit.transform.position);
            float falloff = 1f - Mathf.Clamp01(distance / blastRadius);
            rb.AddForce(dir * blastForce * falloff, ForceMode2D.Impulse);
        }

        Destroy(gameObject);
    }
}
