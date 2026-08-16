using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The ship: movement, weapons, power-ups and the death/respawn cycle.
/// Score, lives and run state live in <see cref="GameManager"/>; this class only
/// reports what happened to it.
/// </summary>
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [Tooltip("Acceleration applied while thrusting.")]
    public float thrustForce = 12f;
    [Tooltip("Degrees per second.")]
    public float rotationSpeed = 200f;
    [Tooltip("Speed cap. Raise this if the ship feels sluggish.")]
    public float maxSpeed = 7f;

    [Header("Weapon")]
    public GameObject bulletPrefab;
    public Transform firePoint;
    [Tooltip("Seconds between shots.")]
    public float fireCooldown = 0.3f;
    [Tooltip("How much the cooldown shrinks while Rapid Fire is active.")]
    [Range(0.2f, 1f)] public float rapidFireCooldownScale = 0.45f;
    [Tooltip("Angle between the outer barrels of a Triple Shot, in degrees.")]
    public float tripleShotSpread = 15f;
    public float recoilImpulse = 0.55f;

    [Header("References")]
    public GameObject boosterFlame;
    public GameObject explosionEffect;
    public MobileControls mobileControls;

    [Header("Audio")]
    public AudioClip shootSound;
    public AudioClip explosionSound;
    [Range(0f, 1f)] public float thrusterVolume = 0.32f;

    // ---------------------------------------------------------------- state

    public bool IsAlive { get; private set; }
    public bool IsInvulnerable => invulnerableUntil > Time.time;
    public bool HasShield { get; private set; }
    public float RapidFireRemaining { get; private set; }
    public float TripleShotRemaining { get; private set; }

    Rigidbody2D rb;
    AudioSource thrusterSource;
    Collider2D[] hitboxes;
    SpriteRenderer[] shipRenderers;
    Color[] shipBaseColors;
    Transform shieldVisual;
    SpriteRenderer shieldRenderer;
    float shieldWorldDiameter = 1.6f;

    float rotationInput;
    bool thrusting;
    bool hasDragTarget;
    Vector2 dragTarget;

    float nextFireTime;
    float invulnerableUntil;
    float nextExhaustTime;
    Vector3 spawnPosition;

    // ---------------------------------------------------------------- lifecycle

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        spawnPosition = transform.position;

        // A stray bullet prefab instance was left parented under the ship in the scene.
        foreach (Bullet stray in GetComponentsInChildren<Bullet>(true))
        {
            stray.gameObject.SetActive(false);
            Destroy(stray.gameObject);
        }

        CacheVisuals();
        SetupAudio();
        BuildShieldVisual();

        if (mobileControls == null) mobileControls = FindAnyObjectByType<MobileControls>();
        if (mobileControls == null) mobileControls = gameObject.AddComponent<MobileControls>();

        if (boosterFlame != null) boosterFlame.SetActive(false);
        SetShipVisible(false);
        IsAlive = false;
    }

    void CacheVisuals()
    {
        var colliders = new List<Collider2D>(GetComponentsInChildren<Collider2D>(true));
        colliders.RemoveAll(c => c == null || c.isTrigger);
        hitboxes = colliders.ToArray();

        var renderers = new List<SpriteRenderer>(GetComponentsInChildren<SpriteRenderer>(true));
        if (boosterFlame != null)
            renderers.RemoveAll(r => r != null && r.transform.IsChildOf(boosterFlame.transform));

        shipRenderers = renderers.ToArray();
        shipBaseColors = new Color[shipRenderers.Length];
        for (int i = 0; i < shipRenderers.Length; i++)
            shipBaseColors[i] = shipRenderers[i].color;
    }

    void SetupAudio()
    {
        // Reuse the AudioSource already on the ship; one-shots go through the Sfx pool.
        thrusterSource = GetComponent<AudioSource>();
        if (thrusterSource == null) thrusterSource = gameObject.AddComponent<AudioSource>();

        thrusterSource.clip = ProceduralAudio.Thruster;
        thrusterSource.loop = true;
        thrusterSource.playOnAwake = false;
        thrusterSource.spatialBlend = 0f;
        thrusterSource.volume = 0f;
        thrusterSource.Play();
    }

    void BuildShieldVisual()
    {
        // Size the bubble from the ship's own footprint so it hugs the hull.
        float shipRadius = 0.35f;
        foreach (SpriteRenderer renderer in shipRenderers)
            if (renderer != null)
                shipRadius = Mathf.Max(shipRadius, Mathf.Max(renderer.bounds.extents.x, renderer.bounds.extents.y));

        shieldWorldDiameter = shipRadius * 2f * 1.55f;

        var go = new GameObject("ShieldBubble");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.zero;

        shieldRenderer = go.AddComponent<SpriteRenderer>();
        shieldRenderer.sprite = Fx.BuildRingSprite(96, 0.80f);
        shieldRenderer.color = PowerUp.ColorOf(PowerUpType.Shield);
        shieldRenderer.sortingOrder = 12;

        shieldVisual = go.transform;
        go.SetActive(false);
    }

    void Update()
    {
        TickPowerUps();
        UpdateShieldVisual();

        GameManager gm = GameManager.Instance;
        bool canAct = IsAlive && gm != null && gm.State == GameState.Playing;

        if (!canAct)
        {
            rotationInput = 0f;
            thrusting = false;
            hasDragTarget = false;
            if (boosterFlame != null && boosterFlame.activeSelf) boosterFlame.SetActive(false);
            FadeThruster(0f);
            return;
        }

        ReadInput();
        UpdateInvulnerabilityBlink();
        FadeThruster(thrusting || hasDragTarget ? thrusterVolume : 0f);
    }

    void FixedUpdate()
    {
        GameManager gm = GameManager.Instance;
        if (!IsAlive || gm == null || gm.State != GameState.Playing) return;

        if (hasDragTarget)
        {
            HandleDragMovement();
        }
        else
        {
            HandleRotation();
            HandleThrust();
        }

        ClampSpeed();
        SpawnExhaust();
    }

    // ---------------------------------------------------------------- input

    void ReadInput()
    {
        rotationInput = 0f;
        thrusting = false;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) rotationInput += 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) rotationInput -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) thrusting = true;
            if (keyboard.spaceKey.isPressed) TryShoot();
        }

        Gamepad gamepad = Gamepad.current;
        if (gamepad != null)
        {
            float stick = gamepad.leftStick.x.ReadValue();
            if (Mathf.Abs(stick) > 0.15f) rotationInput = -stick;

            thrusting |= gamepad.rightTrigger.ReadValue() > 0.2f
                      || gamepad.leftStick.y.ReadValue() > 0.5f;

            if (gamepad.buttonSouth.isPressed || gamepad.rightShoulder.isPressed) TryShoot();
        }

        // Touch: drag anywhere to fly towards your finger, tap to shoot.
        hasDragTarget = false;
        if (mobileControls != null && mobileControls.IsActive)
        {
            if (mobileControls.IsDragging)
            {
                dragTarget = mobileControls.DragWorldPos;
                hasDragTarget = true;
                rotationInput = 0f;
                thrusting = false;
            }

            if (mobileControls.FireTap || mobileControls.FireHeld) TryShoot();
        }
    }

    // ---------------------------------------------------------------- movement

    void HandleRotation()
    {
        if (Mathf.Approximately(rotationInput, 0f)) return;
        rb.MoveRotation(rb.rotation + rotationInput * rotationSpeed * Time.fixedDeltaTime);
    }

    void HandleThrust()
    {
        if (boosterFlame != null && boosterFlame.activeSelf != thrusting)
            boosterFlame.SetActive(thrusting);

        if (thrusting) rb.AddForce(transform.up * thrustForce);
    }

    void HandleDragMovement()
    {
        Vector2 delta = dragTarget - (Vector2)transform.position;
        float distance = delta.magnitude;

        if (distance > 0.12f)
        {
            float targetAngle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg - 90f;
            rb.MoveRotation(Mathf.MoveTowardsAngle(rb.rotation, targetAngle, rotationSpeed * 1.6f * Time.fixedDeltaTime));

            // Ease off as the ship reaches the finger so it settles instead of jittering.
            rb.linearVelocity = delta.normalized * Mathf.Min(distance * 5f, maxSpeed);
            if (boosterFlame != null && !boosterFlame.activeSelf) boosterFlame.SetActive(true);
        }
        else
        {
            rb.linearVelocity = Vector2.Lerp(rb.linearVelocity, Vector2.zero, 0.3f);
            if (boosterFlame != null && boosterFlame.activeSelf) boosterFlame.SetActive(false);
        }
    }

    void ClampSpeed()
    {
        if (rb.linearVelocity.sqrMagnitude > maxSpeed * maxSpeed)
            rb.linearVelocity = rb.linearVelocity.normalized * maxSpeed;
    }

    void SpawnExhaust()
    {
        bool burning = boosterFlame != null && boosterFlame.activeSelf;
        if (!burning || Time.time < nextExhaustTime) return;

        nextExhaustTime = Time.time + 0.035f;

        Vector3 origin = boosterFlame != null ? boosterFlame.transform.position : transform.position;
        Vector2 backwards = -transform.up * Random.Range(1.4f, 2.6f);
        Color glow = Color.Lerp(new Color(1f, 0.72f, 0.28f, 0.75f), new Color(1f, 0.35f, 0.15f, 0.6f), Random.value);

        Fx.Exhaust(origin, backwards + Random.insideUnitCircle * 0.5f, glow, Random.Range(0.14f, 0.24f), 0.3f);
    }

    void FadeThruster(float target)
    {
        if (thrusterSource == null) return;

        thrusterSource.volume = Mathf.MoveTowards(thrusterSource.volume, target, Time.unscaledDeltaTime * 3.5f);
        thrusterSource.pitch = Mathf.Lerp(0.85f, 1.15f, rb != null ? rb.linearVelocity.magnitude / Mathf.Max(0.01f, maxSpeed) : 0f);
    }

    // ---------------------------------------------------------------- weapon

    void TryShoot()
    {
        if (!IsAlive || Time.time < nextFireTime || bulletPrefab == null) return;

        float cooldown = RapidFireRemaining > 0f ? fireCooldown * rapidFireCooldownScale : fireCooldown;
        nextFireTime = Time.time + cooldown;

        Transform muzzle = firePoint != null ? firePoint : transform;

        if (TripleShotRemaining > 0f)
        {
            FireBullet(muzzle, -tripleShotSpread);
            FireBullet(muzzle, 0f);
            FireBullet(muzzle, tripleShotSpread);
        }
        else
        {
            FireBullet(muzzle, 0f);
        }

        Fx.Flash(muzzle.position, new Color(0.6f, 0.95f, 1f, 0.9f), 0.7f, 0.09f);
        if (rb != null) rb.AddForce(-transform.up * recoilImpulse, ForceMode2D.Impulse);
        CameraShake.Shake(0.035f);

        if (shootSound != null)
            Sfx.Play(shootSound, 0.55f, 0.09f, RapidFireRemaining > 0f ? 1.15f : 1f);
    }

    void FireBullet(Transform muzzle, float angleOffset)
    {
        Quaternion rotation = muzzle.rotation * Quaternion.Euler(0f, 0f, angleOffset);
        Instantiate(bulletPrefab, muzzle.position, rotation);
    }

    // ---------------------------------------------------------------- power-ups

    public void ApplyPowerUp(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.Shield:
                HasShield = true;
                break;

            case PowerUpType.RapidFire:
                RapidFireRemaining = PowerUp.RapidFireDuration;
                break;

            case PowerUpType.TripleShot:
                TripleShotRemaining = PowerUp.TripleShotDuration;
                break;

            case PowerUpType.ExtraLife:
                GameManager gm = GameManager.Instance;
                if (gm != null) gm.GrantExtraLife();
                break;
        }
    }

    void TickPowerUps()
    {
        if (RapidFireRemaining > 0f) RapidFireRemaining = Mathf.Max(0f, RapidFireRemaining - Time.deltaTime);
        if (TripleShotRemaining > 0f) TripleShotRemaining = Mathf.Max(0f, TripleShotRemaining - Time.deltaTime);
    }

    void UpdateShieldVisual()
    {
        if (shieldVisual == null) return;

        bool shouldShow = HasShield && IsAlive;
        if (shieldVisual.gameObject.activeSelf != shouldShow) shieldVisual.gameObject.SetActive(shouldShow);
        if (!shouldShow) return;

        // Counter-rotate so the bubble does not spin with the ship.
        shieldVisual.rotation = Quaternion.identity;

        float pulse = 1f + Mathf.Sin(Time.time * 5f) * 0.05f;
        shieldVisual.localScale = Vector3.one * shieldWorldDiameter * pulse / Mathf.Max(0.01f, transform.localScale.x);

        Color c = PowerUp.ColorOf(PowerUpType.Shield);
        shieldRenderer.color = new Color(c.r, c.g, c.b, 0.55f + Mathf.Sin(Time.time * 5f) * 0.15f);
    }

    // ---------------------------------------------------------------- damage

    void OnCollisionEnter2D(Collision2D collision) => HandleContact(collision.collider);

    void OnTriggerEnter2D(Collider2D other) => HandleContact(other);

    void HandleContact(Collider2D other)
    {
        if (!IsAlive || other == null) return;
        if (other.GetComponentInParent<Obstacle>() == null) return;
        if (IsInvulnerable) return;

        if (HasShield)
        {
            HasShield = false;
            invulnerableUntil = Time.time + 1.1f;

            Fx.Shockwave(transform.position, PowerUp.ColorOf(PowerUpType.Shield), 1f, 4f, 0.4f);
            Fx.Burst(transform.position, PowerUp.ColorOf(PowerUpType.Shield), 16, 5f, 0.16f, 0.45f);
            Sfx.Play(ProceduralAudio.ShieldHit, 0.55f, 0.05f);
            CameraShake.Shake(0.35f);

            GameManager gm = GameManager.Instance;
            if (gm != null && gm.UI != null)
                gm.UI.ShowBanner("SHIELD DOWN", null, 0.9f);

            return;
        }

        Die();
    }

    void Die()
    {
        IsAlive = false;

        if (explosionEffect != null)
        {
            GameObject explosion = Instantiate(explosionEffect, transform.position, transform.rotation);
            Destroy(explosion, 3f);
        }

        if (explosionSound != null) Sfx.Play(explosionSound, 0.7f, 0.06f);

        Fx.Flash(transform.position, new Color(1f, 0.85f, 0.55f, 1f), 2.4f, 0.14f);
        Fx.Shockwave(transform.position, new Color(1f, 0.6f, 0.25f, 0.9f), 0.6f, 6f, 0.5f);
        Fx.Burst(transform.position, new Color(1f, 0.8f, 0.4f), 30, 6.5f, 0.22f, 0.7f);
        Fx.Burst(transform.position, new Color(0.6f, 0.9f, 1f), 16, 4.5f, 0.16f, 0.55f);

        HasShield = false;
        RapidFireRemaining = 0f;
        TripleShotRemaining = 0f;

        SetShipVisible(false);
        if (boosterFlame != null) boosterFlame.SetActive(false);
        if (rb != null) rb.linearVelocity = Vector2.zero;

        GameManager gm = GameManager.Instance;
        if (gm != null) gm.ReportPlayerDestroyed();
    }

    public void ScheduleRespawn(float delay, float invulnerability)
    {
        StartCoroutine(RespawnAfter(delay, invulnerability));
    }

    IEnumerator RespawnAfter(float delay, float invulnerability)
    {
        yield return new WaitForSeconds(delay);

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.State != GameState.Playing) yield break;

        Respawn(invulnerability);
    }

    void Respawn(float invulnerability)
    {
        // Come back at the centre only once it is reasonably clear.
        transform.position = FindSafeSpawnPoint();
        transform.rotation = Quaternion.identity;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        IsAlive = true;
        invulnerableUntil = Time.time + invulnerability;
        nextFireTime = 0f;

        SetShipVisible(true);
        // Apply invulnerability immediately: waiting for Update leaves one frame solid.
        UpdateInvulnerabilityBlink();

        Fx.Shockwave(transform.position, new Color(0.5f, 0.9f, 1f, 0.9f), 0.5f, 4f, 0.45f);
    }

    Vector3 FindSafeSpawnPoint()
    {
        const float clearance = 2.6f;
        if (IsClear(spawnPosition, clearance)) return spawnPosition;

        for (int attempt = 0; attempt < 20; attempt++)
        {
            Vector2 candidate = new Vector2(
                Random.Range(-ScreenBounds.HalfWidth + 2f, ScreenBounds.HalfWidth - 2f),
                Random.Range(-ScreenBounds.HalfHeight + 2f, ScreenBounds.HalfHeight - 2f));

            if (IsClear(candidate, clearance)) return candidate;
        }

        return spawnPosition;
    }

    static bool IsClear(Vector2 point, float radius)
    {
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(point, radius))
            if (hit != null && hit.GetComponentInParent<Obstacle>() != null) return false;

        return true;
    }

    void UpdateInvulnerabilityBlink()
    {
        bool invulnerable = IsInvulnerable;

        foreach (Collider2D hitbox in hitboxes)
            if (hitbox != null && hitbox.isTrigger != invulnerable) hitbox.isTrigger = invulnerable;

        float alpha = invulnerable ? 0.35f + Mathf.PingPong(Time.time * 4f, 0.55f) : 1f;
        SetShipAlpha(alpha);
    }

    // ---------------------------------------------------------------- run control

    /// <summary>Parks the ship off-stage while the menu is up.</summary>
    public void HideForMenu()
    {
        StopAllCoroutines();

        IsAlive = false;
        HasShield = false;
        RapidFireRemaining = 0f;
        TripleShotRemaining = 0f;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        SetShipVisible(false);
        if (boosterFlame != null) boosterFlame.SetActive(false);
    }

    public void ResetForNewRun()
    {
        StopAllCoroutines();

        HasShield = false;
        RapidFireRemaining = 0f;
        TripleShotRemaining = 0f;
        nextFireTime = 0f;

        transform.position = spawnPosition;
        transform.rotation = Quaternion.identity;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        IsAlive = true;
        invulnerableUntil = Time.time + 1.8f;
        SetShipVisible(true);
        UpdateInvulnerabilityBlink();
    }

    /// <summary>Shows or hides the hull and turns its physics on with it.</summary>
    void SetShipVisible(bool visible)
    {
        foreach (SpriteRenderer renderer in shipRenderers)
            if (renderer != null) renderer.enabled = visible;

        // A hidden ship must not shove asteroids around.
        foreach (Collider2D hitbox in hitboxes)
            if (hitbox != null) hitbox.enabled = visible;

        if (!visible) SetShipAlpha(1f);
    }

    void SetShipAlpha(float alpha)
    {
        for (int i = 0; i < shipRenderers.Length; i++)
        {
            if (shipRenderers[i] == null) continue;

            Color c = shipBaseColors[i];
            shipRenderers[i].color = new Color(c.r, c.g, c.b, c.a * alpha);
        }
    }
}
