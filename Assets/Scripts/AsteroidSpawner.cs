using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds asteroids from a runtime template and drives the wave structure:
/// clear the field, get a bonus, and the next wave arrives bigger and faster.
/// Also runs a slow drifting field behind the main menu.
/// </summary>
[DefaultExecutionOrder(-150)]
public class AsteroidSpawner : MonoBehaviour
{
    [Header("Waves")]
    public int firstWaveCount = 3;
    public int maxWaveCount = 7;
    [Tooltip("Breather between clearing a wave and the next one arriving.")]
    public float betweenWaveDelay = 2.2f;
    [Tooltip("Asteroids never spawn closer than this to the player.")]
    public float playerSafeRadius = 5f;
    [Tooltip("Overall pace of the asteroid field. Raise for a faster, harder game.")]
    public float speedMultiplier = 1f;

    [Header("Menu backdrop")]
    public int attractCount = 5;

    static readonly List<Obstacle> live = new List<Obstacle>();
    static AsteroidSpawner instance;

    GameObject template;
    int currentWave;
    bool waveInProgress;
    float clearGraceTimer;

    public static int LiveCount => live.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        live.Clear();
        instance = null;
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }

        instance = this;
        BuildTemplate();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // ---------------------------------------------------------------- registry

    public static void Register(Obstacle obstacle)
    {
        if (obstacle == null || live.Contains(obstacle)) return;
        live.Add(obstacle);
    }

    public static void Unregister(Obstacle obstacle)
    {
        live.Remove(obstacle);
    }

    /// <summary>Spawns a fresh, unconfigured asteroid. Call Configure() on the result.</summary>
    public static Obstacle CreateAsteroid()
    {
        AsteroidSpawner spawner = instance;
        if (spawner == null)
        {
            GameManager gm = GameManager.Instance;
            spawner = gm != null ? gm.Spawner : null;
            if (spawner == null) return null;
        }

        if (spawner.template == null) spawner.BuildTemplate();
        if (spawner.template == null) return null;

        GameObject go = Instantiate(spawner.template);
        go.name = "Asteroid";
        go.SetActive(true);
        return go.GetComponent<Obstacle>();
    }

    /// <summary>
    /// Assembles an inactive asteroid prototype in code, borrowing the sprite material,
    /// physics material and bounce effect from any asteroid already sitting in the scene.
    /// </summary>
    void BuildTemplate()
    {
        if (template != null) return;

        Obstacle sample = FindAnyObjectByType<Obstacle>(FindObjectsInactive.Include);

        var go = new GameObject("~AsteroidTemplate");
        go.SetActive(false);                       // keeps Awake from firing on the template itself
        go.transform.SetParent(transform, false);
        go.tag = "Obstacle";

        var sr = go.AddComponent<SpriteRenderer>();
        var rb = go.AddComponent<Rigidbody2D>();
        var col = go.AddComponent<PolygonCollider2D>();
        go.AddComponent<ScreenWrapper>();
        var obstacle = go.AddComponent<Obstacle>();

        rb.gravityScale = 0f;
        rb.linearDamping = 0f;
        rb.angularDamping = 0.05f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        if (sample != null)
        {
            var sampleRenderer = sample.GetComponent<SpriteRenderer>();
            if (sampleRenderer != null)
            {
                sr.sharedMaterial = sampleRenderer.sharedMaterial;
                sr.sortingLayerID = sampleRenderer.sortingLayerID;
                sr.sortingOrder = sampleRenderer.sortingOrder;
            }

            var sampleCollider = sample.GetComponent<Collider2D>();
            if (sampleCollider != null) col.sharedMaterial = sampleCollider.sharedMaterial;

            obstacle.bounceEffectPrefab = sample.bounceEffectPrefab;
        }

        template = go;
    }

    // ---------------------------------------------------------------- run control

    public void BeginRun()
    {
        StopAllCoroutines();
        DespawnAll();

        currentWave = 0;
        waveInProgress = false;
        clearGraceTimer = 0f;

        StartWave(1);
    }

    public void BeginAttractMode()
    {
        StopAllCoroutines();
        DespawnAll();

        currentWave = 0;
        waveInProgress = false;

        Vector2 nowhere = new Vector2(9999f, 9999f);
        for (int i = 0; i < attractCount; i++)
        {
            Obstacle rock = CreateAsteroid();
            if (rock == null) return;

            int tier = i % 2 == 0 ? Obstacle.TierLarge : Obstacle.TierMedium;
            rock.Configure(tier, ScreenBounds.RandomInteriorPoint(nowhere, 0f, 1.5f), Vector2.zero,
                           0.4f * speedMultiplier, animateIn: false);
        }
    }

    public void DespawnAll()
    {
        var snapshot = new List<Obstacle>(live);
        foreach (Obstacle rock in snapshot)
            if (rock != null) Destroy(rock.gameObject);

        live.Clear();
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.State != GameState.Playing || !waveInProgress) return;

        if (live.Count > 0)
        {
            clearGraceTimer = 0f;
            return;
        }

        // Short grace period: fragments register a frame after their parent dies.
        clearGraceTimer += Time.deltaTime;
        if (clearGraceTimer < 0.25f) return;

        waveInProgress = false;
        gm.OnWaveCleared(currentWave);
        StartCoroutine(NextWaveAfterDelay());
    }

    IEnumerator NextWaveAfterDelay()
    {
        yield return new WaitForSeconds(betweenWaveDelay);

        GameManager gm = GameManager.Instance;
        if (gm != null && gm.State == GameState.Playing)
            StartWave(currentWave + 1);
    }

    void StartWave(int wave)
    {
        currentWave = wave;
        waveInProgress = true;
        clearGraceTimer = 0f;

        GameManager gm = GameManager.Instance;
        if (gm != null) gm.OnWaveStarted(wave);

        int count = Mathf.Min(firstWaveCount + (wave - 1), maxWaveCount);
        float difficulty = (gm != null ? gm.DifficultyScale : 1f) * speedMultiplier;
        Vector2 playerPosition = gm != null && gm.Player != null
            ? (Vector2)gm.Player.transform.position
            : Vector2.zero;

        for (int i = 0; i < count; i++)
        {
            Obstacle rock = CreateAsteroid();
            if (rock == null) return;

            // Later waves lean more heavily on big rocks, which split into more targets.
            int tier = i < Mathf.CeilToInt(count * 0.65f) ? Obstacle.TierLarge : Obstacle.TierMedium;
            Vector2 position = ScreenBounds.RandomInteriorPoint(playerPosition, playerSafeRadius, 1.2f);

            rock.Configure(tier, position, Vector2.zero, difficulty);
        }
    }
}
