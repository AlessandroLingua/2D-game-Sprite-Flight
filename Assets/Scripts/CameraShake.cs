using UnityEngine;

/// <summary>
/// Trauma-based camera shake with an optional zoom punch.
/// Attached to the main camera automatically by <see cref="GameManager"/>.
/// </summary>
[DefaultExecutionOrder(100)]
public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance { get; private set; }

    [Header("Shake")]
    public float maxOffset = 0.55f;
    public float maxRoll = 2.2f;
    public float frequency = 22f;
    public float recovery = 1.9f;

    [Header("Zoom punch")]
    public float punchRecovery = 5f;

    Vector3 basePosition;
    Quaternion baseRotation;
    Camera cam;
    float baseOrthoSize;

    float trauma;
    float punch;
    float seed;

    void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
        basePosition = transform.localPosition;
        baseRotation = transform.localRotation;
        if (cam != null) baseOrthoSize = cam.orthographicSize;
        seed = Random.value * 100f;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void LateUpdate()
    {
        // Unscaled so the shake keeps moving through hit-stop, which sells the impact.
        float dt = Time.unscaledDeltaTime;

        if (trauma > 0f)
        {
            trauma = Mathf.Max(0f, trauma - recovery * dt);

            float amount = trauma * trauma;
            float t = Time.unscaledTime * frequency;

            float x = (Mathf.PerlinNoise(seed, t) * 2f - 1f) * maxOffset * amount;
            float y = (Mathf.PerlinNoise(seed + 11f, t) * 2f - 1f) * maxOffset * amount;
            float roll = (Mathf.PerlinNoise(seed + 23f, t) * 2f - 1f) * maxRoll * amount;

            transform.localPosition = basePosition + new Vector3(x, y, 0f);
            transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, roll);
        }
        else if (transform.localPosition != basePosition)
        {
            transform.localPosition = basePosition;
            transform.localRotation = baseRotation;
        }

        if (cam != null && punch > 0.0001f)
        {
            punch = Mathf.Max(0f, punch - punchRecovery * dt * Mathf.Max(punch, 0.15f));
            cam.orthographicSize = baseOrthoSize * (1f - punch);
        }
        else if (cam != null && !Mathf.Approximately(cam.orthographicSize, baseOrthoSize))
        {
            cam.orthographicSize = baseOrthoSize;
        }
    }

    /// <summary>Adds shake energy. 0.2 is a light tap, 1 is a full-screen slam.</summary>
    public static void Shake(float amount)
    {
        if (Instance == null) return;
        Instance.trauma = Mathf.Clamp01(Instance.trauma + amount);
    }

    /// <summary>Quick inward zoom that eases back out.</summary>
    public static void Punch(float amount)
    {
        if (Instance == null || Instance.cam == null) return;
        Instance.punch = Mathf.Clamp(Instance.punch + amount, 0f, 0.12f);
    }
}
