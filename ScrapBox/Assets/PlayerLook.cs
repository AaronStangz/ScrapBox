using UnityEngine;
using UnityEngine.InputSystem;

// Put this on the Player root. Turns the body left/right and the camera holder up/down.
public class PlayerLook : MonoBehaviour
{
    [Header("Sensitivity")]
    [SerializeField] private float mouseSensitivity = 0.1f;   // degrees per mouse count
    [SerializeField] private float gamepadSpeed = 180f;       // degrees per second
    [SerializeField] private bool invertY;
    [SerializeField, Range(0f, 90f)] private float maxPitch = 85f;

    private InputAction mouseAction, stickAction;
    private Transform cameraTransform;
    private float pitch;
    private float yaw;

    private void Awake()
    {
        mouseAction = new InputAction("MouseLook", InputActionType.Value, "<Mouse>/delta");
        stickAction = new InputAction("StickLook", InputActionType.Value, "<Gamepad>/rightStick");

        yaw = transform.eulerAngles.y;

        Camera cam = GetComponentInChildren<Camera>();
        if (cam == null)
        {
            Debug.LogError("PlayerLook needs the Camera to be a child of this object.", this);
            return;
        }

        cameraTransform = cam.transform;

        // Remove any sideways offset so the camera doesn't orbit the player.
        for (Transform t = cameraTransform; t != transform; t = t.parent)
            t.localPosition = new Vector3(0f, t.localPosition.y, 0f);
    }

    private void OnEnable()
    {
        mouseAction.Enable();
        stickAction.Enable();
        SetCursorLocked(true);
    }

    private void OnDisable()
    {
        mouseAction.Disable();
        stickAction.Disable();
        SetCursorLocked(false);
    }

    private void OnDestroy()
    {
        mouseAction.Dispose();
        stickAction.Dispose();
    }

    // Face the given heading (world degrees) and look level.
    public void ResetLook(float newYaw)
    {
        yaw = newYaw;
        pitch = 0f;
        if (cameraTransform != null)
            cameraTransform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    private void Update()
    {
        // Esc frees the cursor, left click captures it again.
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            SetCursorLocked(false);
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            SetCursorLocked(true);

        // Mouse delta is already per-frame, so only the stick is scaled by deltaTime.
        Vector2 look = stickAction.ReadValue<Vector2>() * (gamepadSpeed * Time.deltaTime);
        if (Cursor.lockState == CursorLockMode.Locked)
            look += mouseAction.ReadValue<Vector2>() * mouseSensitivity;

        if (Time.timeScale == 0f) return;

        yaw = Mathf.Repeat(yaw + look.x, 360f);
        pitch = Mathf.Clamp(pitch + (invertY ? look.y : -look.y), -maxPitch, maxPitch);

        // World rotations with roll fixed at zero, so the horizon always stays level.
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (cameraTransform != null)
            cameraTransform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}