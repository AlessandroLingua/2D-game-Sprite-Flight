using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float thrustForce = 12f;
    public float rotationSpeed = 200f;
    public float maxSpeed = 7f;
    public float scoreMultiplier = 10f;
    public UIDocument uiDocument;
    public GameObject explosionEffect;
    public GameObject bulletPrefab;
    public Transform firePoint;
    public float fireCooldown = 0.3f;
    public MobileControls mobileControls;

    private float nextFireTime = 0f;
    private bool isDead = false;
    private bool inputEnabled = false;

    bool    _hasMobileDragTarget;
    Vector2 _mobileDragTarget;

    private float elapsedTime = 0f;
    private int score = 0;
    private int highScore = 0;
    private Label scoreText;
    private Label highScoreText;
    private Button restartButton;

    [Header("Audio")]
    public AudioClip shootSound;
    public AudioClip explosionSound;

    [Header("References")]
    public GameObject boosterFlame;

    Rigidbody2D rb;
    AudioSource audioSource;

    float rotationInput;
    bool thrusting;

    void Start()
    {
        scoreText = uiDocument.rootVisualElement.Q<Label>("ScoreLabel");
        highScoreText = uiDocument.rootVisualElement.Q<Label>("HighScoreLabel");
        
        restartButton = uiDocument.rootVisualElement.Q<Button>("RestartButton");
        restartButton.clicked += ReloadScene;
        restartButton.style.display = DisplayStyle.None;

        highScore = PlayerPrefs.GetInt("HighScore", 0);
        highScoreText.style.display = DisplayStyle.None;

        rb = GetComponent<Rigidbody2D>();
        audioSource = GetComponent<AudioSource>();
        rb.gravityScale = 0;
        StartCoroutine(EnableInputNextFrame());
    }

    void Update()
    {
        if (isDead) return;
        UpdateScore();
        ReadInput();
    }

    void FixedUpdate()
    {
        if (_hasMobileDragTarget)
            HandleDragMovement();
        else
        {
            HandleRotation();
            HandleThrust();
        }
        ClampSpeed();
    }

    System.Collections.IEnumerator EnableInputNextFrame()
    {
        yield return null;
        inputEnabled = true;
    }

    void ReadInput()
    {
        if (!inputEnabled) return;
        rotationInput = 0;
        thrusting = false;

        // KEYBOARD
        if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed)
                rotationInput = 1;

            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed)
                rotationInput = -1;

            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed)
                thrusting = true;

            if (Keyboard.current.spaceKey.wasPressedThisFrame)
                TryShoot();
        }

        // CONTROLLER SUPPORT
        if (Gamepad.current != null)
        {
            rotationInput = -Gamepad.current.leftStick.x.ReadValue();
            thrusting |= Gamepad.current.rightTrigger.ReadValue() > 0.2f;

            if (Gamepad.current.buttonSouth.wasPressedThisFrame)
                TryShoot();
        }

        // MOBILE TOUCH CONTROLS
        if (mobileControls != null && mobileControls.IsActive)
        {
            if (mobileControls.IsDragging)
            {
                _mobileDragTarget    = mobileControls.DragWorldPos;
                _hasMobileDragTarget = true;
                rotationInput        = 0;
                thrusting            = false;
            }
            else
            {
                _hasMobileDragTarget = false;
            }

            if (mobileControls.FireTap) TryShoot();
        }
        else
        {
            _hasMobileDragTarget = false;
        }
    }

    void HandleRotation()
    {
        float rotationAmount = rotationInput * rotationSpeed * Time.fixedDeltaTime;
        rb.MoveRotation(rb.rotation + rotationAmount);
    }

    void HandleThrust()
    {
        if (thrusting)
        {
            boosterFlame.SetActive(true);
            rb.AddForce(transform.up * thrustForce);
        }
        else
        {
            boosterFlame.SetActive(false);
        }
    }

    void HandleDragMovement()
    {
        Vector2 delta = _mobileDragTarget - (Vector2)transform.position;
        float dist = delta.magnitude;

        if (dist > 0.1f)
        {
            // Ruota la navicella verso la direzione del movimento
            float targetAngle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg - 90f;
            float newAngle = Mathf.MoveTowardsAngle(rb.rotation, targetAngle, rotationSpeed * Time.fixedDeltaTime);
            rb.MoveRotation(newAngle);

            // Muovi verso il dito (decelera avvicinandosi)
            float speed = Mathf.Min(dist * 5f, maxSpeed);
            rb.linearVelocity = delta.normalized * speed;

            boosterFlame.SetActive(true);
        }
        else
        {
            rb.linearVelocity = Vector2.Lerp(rb.linearVelocity, Vector2.zero, 0.3f);
            boosterFlame.SetActive(false);
        }
    }

    void ClampSpeed()
    {
        if (rb.linearVelocity.magnitude > maxSpeed)
        {
            rb.linearVelocity = rb.linearVelocity.normalized * maxSpeed;
        }
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        isDead = true;
        if (explosionSound != null)
            AudioSource.PlayClipAtPoint(explosionSound, transform.position);
        Instantiate(explosionEffect, transform.position, transform.rotation);
        restartButton.style.display = DisplayStyle.Flex;
        highScoreText.text = "High Score: " + highScore;
        highScoreText.style.display = DisplayStyle.Flex;
        Destroy(gameObject);
    }

    void UpdateScore()
    {
        elapsedTime += Time.deltaTime;
        score = Mathf.FloorToInt(elapsedTime * scoreMultiplier);
        scoreText.text = "Score: " + score;
        UpdateHighScore();
    }

    private void UpdateHighScore()
    {
        if (score > highScore)
        {
            highScore = score;
            PlayerPrefs.SetInt("HighScore", highScore);
            PlayerPrefs.Save();
            highScoreText.text = "High Score: " + highScore;
        }
    }

    void TryShoot()
    {
        if (Time.time < nextFireTime) return;
        if (bulletPrefab == null) return;
        nextFireTime = Time.time + fireCooldown;
        Instantiate(bulletPrefab, firePoint.position, firePoint.rotation);
        if (shootSound != null && audioSource != null)
            audioSource.PlayOneShot(shootSound);
    }

    void ReloadScene()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}