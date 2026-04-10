using UnityEngine;
using UnityEngine.InputSystem;

public class MobileControls : MonoBehaviour
{
    [Tooltip("Force mobile controls visible (useful for testing in the editor)")]
    [SerializeField] bool forceMobileControls = false;

    public bool    IsActive     { get; private set; }
    public bool    IsDragging   { get; private set; }
    public Vector2 DragWorldPos { get; private set; }
    public bool    FireTap      { get; private set; }

    const float TAP_MAX_MOVE_PX = 20f;
    const float TAP_MAX_SECS    = 0.3f;

    Camera  mainCam;
    bool    touchWasDown;
    Vector2 touchDownScreenPos;
    float   touchDownTime;
    bool    movedBeyondTapThreshold;

    void Start()
    {
        mainCam  = Camera.main;
        IsActive = forceMobileControls
            || Application.platform == RuntimePlatform.Android
            || Application.platform == RuntimePlatform.IPhonePlayer
            || SystemInfo.deviceType == DeviceType.Handheld;
    }

    void Update()
    {
        FireTap    = false;
        IsDragging = false;

        if (!IsActive) return;

        var ts = Touchscreen.current;
        if (ts == null) return;

        var touch = ts.primaryTouch;

        if (touch.press.wasPressedThisFrame)
        {
            touchDownScreenPos      = touch.position.ReadValue();
            touchDownTime           = Time.unscaledTime;
            touchWasDown            = true;
            movedBeyondTapThreshold = false;
        }

        if (touch.press.isPressed)
        {
            Vector2 cur = touch.position.ReadValue();
            if (Vector2.Distance(cur, touchDownScreenPos) > TAP_MAX_MOVE_PX)
                movedBeyondTapThreshold = true;

            if (movedBeyondTapThreshold)
            {
                IsDragging   = true;
                DragWorldPos = ScreenToWorld(cur);
            }
        }

        if (touch.press.wasReleasedThisFrame && touchWasDown)
        {
            float dt = Time.unscaledTime - touchDownTime;
            if (!movedBeyondTapThreshold && dt <= TAP_MAX_SECS)
                FireTap = true;

            touchWasDown = false;
        }
    }

    Vector2 ScreenToWorld(Vector2 screen)
    {
        Vector3 w = mainCam.ScreenToWorldPoint(
            new Vector3(screen.x, screen.y, -mainCam.transform.position.z));
        return new Vector2(w.x, w.y);
    }

    public void HideControls() { }
}
