using UnityEngine;
using UnityEngine.InputSystem;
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

    private float elapsedTime = 0f;
    private float score = 0f;
    private Label scoreText;

    [Header("References")]
    public GameObject boosterFlame;

    Rigidbody2D rb;

    float rotationInput;
    bool thrusting;

    void Start()
    {
        scoreText = uiDocument.rootVisualElement.Q<Label>("ScoreLabel");
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0;
    }

    void Update()
    {
        UpdateScore();
        ReadInput();
    }

    void FixedUpdate()
    {
        HandleRotation();
        HandleThrust();
        ClampSpeed();
    }

    void ReadInput()
    {
        rotationInput = 0;
        thrusting = false;

        // ROTATION (keyboard)
        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed)
            rotationInput = 1;

        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed)
            rotationInput = -1;

        // THRUST
        if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed)
            thrusting = true;

        // CONTROLLER SUPPORT
        if (Gamepad.current != null)
        {
            rotationInput = -Gamepad.current.leftStick.x.ReadValue();
            thrusting |= Gamepad.current.rightTrigger.ReadValue() > 0.2f;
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

    void ClampSpeed()
    {
        if (rb.linearVelocity.magnitude > maxSpeed)
        {
            rb.linearVelocity = rb.linearVelocity.normalized * maxSpeed;
        }
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        Instantiate(explosionEffect, transform.position, transform.rotation);
        Destroy(gameObject);
    }

    void UpdateScore()
    {
        elapsedTime += Time.deltaTime;
        score = Mathf.FloorToInt(elapsedTime * scoreMultiplier);
        scoreText.text = "Score: " + score;
    }
}