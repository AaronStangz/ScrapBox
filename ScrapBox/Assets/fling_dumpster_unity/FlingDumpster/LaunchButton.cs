using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

/// A big red button. Look at it and press E, or throw something at it.
/// It launches the linked dumpster, and On Pressed can trigger anything else you like.
[DisallowMultipleComponent]
public class LaunchButton : MonoBehaviour
{
    public FlingDumpster dumpster;
    public float reach = 3f;
    [Tooltip("Things hitting the button harder than this also press it. 0 turns this off.")]
    public float hitSpeed = 2f;
    public float cooldown = 0.5f;
    public AudioClip pressSound;
    public UnityEvent onPressed;

    Transform cap;
    Vector3 capRest;
    float pressedAt = -99f;

    void Awake()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name == "launch_button_cap") { cap = t; capRest = t.localPosition; }
    }

    public void Press()
    {
        if (Time.time < pressedAt + cooldown) return;
        pressedAt = Time.time;
        if (pressSound) AudioSource.PlayClipAtPoint(pressSound, transform.position);
        if (dumpster) dumpster.Launch();
        if (onPressed != null) onPressed.Invoke();
    }

    void Update()
    {
        if (PressKey() && LookedAt()) Press();
        if (cap)
        {
            bool down = Time.time < pressedAt + 0.25f || (dumpster && dumpster.Busy && Time.time < pressedAt + dumpster.windUp);
            Vector3 target = capRest + (down ? Vector3.down * 0.05f : Vector3.zero);
            cap.localPosition = Vector3.MoveTowards(cap.localPosition, target, Time.deltaTime * 0.8f);
        }
    }

    bool LookedAt()
    {
        Camera cam = Camera.main;
        if (!cam) return false;
        Transform eye = cam.transform;
        // Nearest thing in view that isn't part of the player.
        float nearest = float.MaxValue;
        bool mine = false;
        foreach (RaycastHit h in Physics.SphereCastAll(eye.position, 0.12f, eye.forward, reach, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= nearest || eye.IsChildOf(h.collider.transform)) continue;
            nearest = h.distance;
            mine = h.collider.transform.IsChildOf(transform);
        }
        return mine;
    }

    void OnCollisionEnter(Collision c)
    {
        if (hitSpeed > 0f && c.relativeVelocity.magnitude > hitSpeed) Press();
    }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
    static bool PressKey() { return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame; }
#else
    static bool PressKey() { return Input.GetKeyDown(KeyCode.E); }
#endif
}
