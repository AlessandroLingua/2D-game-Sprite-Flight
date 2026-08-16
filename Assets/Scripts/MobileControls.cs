using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Touch input: drag anywhere to fly towards your finger, tap to shoot, or hold
/// the on-screen FIRE button. Falls back to the mouse when forced on, so the
/// touch scheme can be tested in the editor.
/// </summary>
public class MobileControls : MonoBehaviour
{
    [Tooltip("Force the touch scheme on, useful for testing in the editor.")]
    [SerializeField] bool forceMobileControls = false;

    public bool IsActive { get; private set; }
    public bool IsDragging { get; private set; }
    public Vector2 DragWorldPos { get; private set; }
    public bool FireTap { get; private set; }
    public bool FireHeld { get; private set; }

    const float TapMaxMovePixels = 20f;
    const float TapMaxSeconds = 0.3f;

    Camera mainCam;
    bool pointerWasDown;
    Vector2 pointerDownScreenPos;
    float pointerDownTime;
    bool movedBeyondTapThreshold;
    bool fireButtonHeld;

    void Awake()
    {
        mainCam = Camera.main;
        IsActive = forceMobileControls
            || Application.platform == RuntimePlatform.Android
            || Application.platform == RuntimePlatform.IPhonePlayer
            || SystemInfo.deviceType == DeviceType.Handheld;
    }

    /// <summary>Driven by the on-screen FIRE button.</summary>
    public void SetFireButtonHeld(bool held) => fireButtonHeld = held;

    void Update()
    {
        FireTap = false;
        IsDragging = false;
        FireHeld = fireButtonHeld;

        if (!IsActive) return;
        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null) return;

        // A second finger anywhere on screen counts as "hold to fire".
        Touchscreen touchscreen = Touchscreen.current;
        if (touchscreen != null && touchscreen.touches.Count > 1)
        {
            var second = touchscreen.touches[1];
            if (second.press.isPressed) FireHeld = true;
        }

        if (!ReadPointer(out bool pressed, out bool justPressed, out bool justReleased, out Vector2 screenPos))
            return;

        if (justPressed)
        {
            pointerDownScreenPos = screenPos;
            pointerDownTime = Time.unscaledTime;
            pointerWasDown = true;
            movedBeyondTapThreshold = false;
        }

        if (pressed)
        {
            if (Vector2.Distance(screenPos, pointerDownScreenPos) > TapMaxMovePixels)
                movedBeyondTapThreshold = true;

            if (movedBeyondTapThreshold)
            {
                IsDragging = true;
                DragWorldPos = ScreenToWorld(screenPos);
            }
        }

        if (justReleased && pointerWasDown)
        {
            float heldFor = Time.unscaledTime - pointerDownTime;
            if (!movedBeyondTapThreshold && heldFor <= TapMaxSeconds) FireTap = true;
            pointerWasDown = false;
        }
    }

    bool ReadPointer(out bool pressed, out bool justPressed, out bool justReleased, out Vector2 screenPos)
    {
        Touchscreen touchscreen = Touchscreen.current;
        if (touchscreen != null && (touchscreen.primaryTouch.press.isPressed ||
                                    touchscreen.primaryTouch.press.wasReleasedThisFrame))
        {
            var touch = touchscreen.primaryTouch;
            pressed = touch.press.isPressed;
            justPressed = touch.press.wasPressedThisFrame;
            justReleased = touch.press.wasReleasedThisFrame;
            screenPos = touch.position.ReadValue();
            return true;
        }

        // Editor / desktop fallback so the touch scheme is testable without a device.
        Mouse mouse = Mouse.current;
        if (forceMobileControls && mouse != null)
        {
            pressed = mouse.leftButton.isPressed;
            justPressed = mouse.leftButton.wasPressedThisFrame;
            justReleased = mouse.leftButton.wasReleasedThisFrame;
            screenPos = mouse.position.ReadValue();
            return true;
        }

        pressed = justPressed = justReleased = false;
        screenPos = default;
        return false;
    }

    Vector2 ScreenToWorld(Vector2 screen)
    {
        Vector3 world = mainCam.ScreenToWorldPoint(
            new Vector3(screen.x, screen.y, -mainCam.transform.position.z));

        return new Vector2(world.x, world.y);
    }
}
