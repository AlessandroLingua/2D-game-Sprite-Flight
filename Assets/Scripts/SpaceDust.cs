using UnityEngine;

public class SpaceDust : MonoBehaviour
{
    public int dustCount = 100;
    public float minSpeed = 0.02f;
    public float maxSpeed = 0.25f;
    public float minSize = 0.03f;
    public float maxSize = 0.14f;
    [Range(0f, 1f)] public float minAlpha = 0.08f;
    [Range(0f, 1f)] public float maxAlpha = 0.55f;

    private struct Particle
    {
        public Transform transform;
        public Vector2 velocity;
    }

    private Particle[] particles;
    private float halfWidth, halfHeight;

    void Start()
    {
        Camera cam = Camera.main;
        halfHeight = cam.orthographicSize;
        halfWidth = halfHeight * cam.aspect;

        Sprite dot = CreateDotSprite();
        particles = new Particle[dustCount];

        for (int i = 0; i < dustCount; i++)
            particles[i] = CreateParticle(dot);
    }

    void Update()
    {
        for (int i = 0; i < particles.Length; i++)
        {
            if (particles[i].transform == null) continue;

            particles[i].transform.position += (Vector3)particles[i].velocity * Time.deltaTime;
            Wrap(particles[i].transform);
        }
    }

    Particle CreateParticle(Sprite dot)
    {
        GameObject go = new GameObject("Dust");
        go.transform.parent = transform;
        go.transform.position = new Vector3(
            Random.Range(-halfWidth, halfWidth),
            Random.Range(-halfHeight, halfHeight),
            0f);

        float size = Random.Range(minSize, maxSize);
        go.transform.localScale = Vector3.one * size;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = dot;
        sr.color = new Color(1f, 1f, 1f, Random.Range(minAlpha, maxAlpha));
        sr.sortingOrder = -10;

        Vector2 velocity = Random.insideUnitCircle.normalized * Random.Range(minSpeed, maxSpeed);
        return new Particle { transform = go.transform, velocity = velocity };
    }

    void Wrap(Transform t)
    {
        Vector3 p = t.position;
        if (p.x > halfWidth)  p.x = -halfWidth;
        else if (p.x < -halfWidth) p.x = halfWidth;
        if (p.y > halfHeight) p.y = -halfHeight;
        else if (p.y < -halfHeight) p.y = halfHeight;
        t.position = p;
    }

    Sprite CreateDotSprite()
    {
        const int size = 16;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Vector2 center = new Vector2(size / 2f, size / 2f);
        float radius = size / 2f;

        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), center);
                float a = Mathf.Pow(Mathf.Clamp01(1f - dist / radius), 1.8f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
    }
}
