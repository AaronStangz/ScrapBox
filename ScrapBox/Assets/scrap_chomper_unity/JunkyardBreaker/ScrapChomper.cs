using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

/// The weird tool. Hold left mouse to bite. Put it on the scrap_chomper model, as a child of the player's camera.
public class ScrapChomper : MonoBehaviour
{
    [Header("Bite")]
    [Tooltip("Where bites are aimed from. Leave empty to use the main camera.")]
    public Transform aimFrom;
    public float reach = 3f;
    [Tooltip("How forgiving the aim is, in metres.")]
    public float biteRadius = 0.3f;
    public int damage = 1;
    public float force = 3.5f;
    public LayerMask canHit = ~0;

    [Header("Feel")]
    public float biteTime = 0.6f;
    public float lunge = 0.24f;
    public float restingJaw = 14f;
    public AudioClip biteSound;

    Transform upper, lower, tongue, wheel, eye;
    Quaternion upper0, lower0, wheel0, eye0;
    Vector3 tongue0, home;
    float clock = -1f, spin;
    bool landed;

    // time (0..1 of a bite), value
    static readonly Vector2[] Jaw = { new Vector2(0f, 1f), new Vector2(.2f, 46f), new Vector2(.33f, 46f), new Vector2(.45f, 0f), new Vector2(.67f, 0f), new Vector2(1f, 1f) };
    static readonly Vector2[] Tongue = { new Vector2(0f, 0f), new Vector2(.2f, -.05f), new Vector2(.33f, .36f), new Vector2(.45f, .1f), new Vector2(.67f, 0f), new Vector2(1f, 0f) };
    static readonly Vector2[] Lunge = { new Vector2(0f, 0f), new Vector2(.2f, -.35f), new Vector2(.33f, 1f), new Vector2(.5f, .75f), new Vector2(1f, 0f) };

    void Awake()
    {
        upper = Part("chomper_jaw_upper"); lower = Part("chomper_jaw_lower"); tongue = Part("chomper_tongue");
        wheel = Part("chomper_flywheel"); eye = Part("chomper_eye");
        if (upper) upper0 = upper.localRotation;
        if (lower) lower0 = lower.localRotation;
        if (wheel) wheel0 = wheel.localRotation;
        if (eye) eye0 = eye.localRotation;
        if (tongue) tongue0 = tongue.localPosition;
        home = transform.localPosition;
        // The tool must never block its own bite or shove the player.
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
    }

    Transform Part(string partName)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name == partName) return t;
        Debug.LogWarning("ScrapChomper: can't find the part '" + partName + "'.", this);
        return null;
    }

    void Update()
    {
        if (clock < 0f && BiteHeld()) Bite();

        if (clock >= 0f)
        {
            clock += Time.deltaTime / Mathf.Max(0.05f, biteTime);
            if (!landed && clock >= 0.33f) { landed = true; Land(); }
            if (clock >= 1f) clock = -1f;
        }
        Animate();
    }

    /// Start a bite from your own input code.
    public void Bite()
    {
        if (clock >= 0f) return;
        clock = 0f;
        landed = false;
    }

    static bool BiteHeld()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return Mouse.current != null && Mouse.current.leftButton.isPressed;
#else
        return Input.GetMouseButton(0);
#endif
    }

    void Land()
    {
        if (biteSound) AudioSource.PlayClipAtPoint(biteSound, transform.position);
        Transform from = aimFrom ? aimFrom : Camera.main ? Camera.main.transform : transform;
        Vector3 dir = from.forward;

        Breakable target = null;
        Vector3 point = Vector3.zero;
        RaycastHit[] hits = Physics.SphereCastAll(from.position, biteRadius, dir, reach, canHit, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
        foreach (RaycastHit h in hits)
        {
            if (h.collider.transform.IsChildOf(transform.root) && !h.collider.GetComponentInParent<Breakable>()) continue; // that's us
            Rigidbody rb = h.rigidbody;
            Vector3 p = h.distance > 0f ? h.point : from.position + dir * 0.5f; // already touching it
            Breakable b = h.collider.GetComponentInParent<Breakable>();
            if (b) { target = b; point = p; break; }
            if (rb && !rb.isKinematic) rb.AddForceAtPosition(dir * force, p, ForceMode.VelocityChange); // knock loose pieces about
        }
        if (target) target.Hit(point, dir, damage, force);
    }

    void Animate()
    {
        float t = Mathf.Max(0f, clock);
        bool biting = clock >= 0f;
        // The first and last jaw keys mean "resting", so use the resting angle there.
        float jaw = t <= .2f ? Mathf.Lerp(restingJaw, 46f, t / .2f) : t >= .67f ? Mathf.Lerp(0f, restingJaw, (t - .67f) / .33f) : Evaluate(Jaw, t);
        if (!biting) jaw += Mathf.Sin(Time.time * 2.3f) * 3f;

        if (upper) upper.localRotation = Quaternion.Euler(-jaw, 0f, 0f) * upper0;
        if (lower) lower.localRotation = Quaternion.Euler(jaw, 0f, 0f) * lower0;
        if (tongue) tongue.localPosition = tongue0 + Vector3.forward * Evaluate(Tongue, t);
        spin = Mathf.Repeat(spin + (biting ? 1500f : 140f) * Time.deltaTime, 360f);
        if (wheel) wheel.localRotation = Quaternion.Euler(spin, 0f, 0f) * wheel0;
        // The eye wanders and peeks back at you, then snaps forward to bite.
        if (eye) eye.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.7f) * 14f, biting ? 0f : 100f + Mathf.Sin(Time.time * .9f) * 60f, 0f) * eye0;
        transform.localPosition = home + transform.localRotation * Vector3.forward * (Evaluate(Lunge, t) * lunge);
    }

    static float Evaluate(Vector2[] k, float t)
    {
        for (int i = 1; i < k.Length; i++)
            if (t <= k[i].x) return Mathf.Lerp(k[i - 1].y, k[i].y, Mathf.InverseLerp(k[i - 1].x, k[i].x, t));
        return k[k.Length - 1].y;
    }
}
