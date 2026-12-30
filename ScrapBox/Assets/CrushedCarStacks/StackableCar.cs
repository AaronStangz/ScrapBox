using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

/// A crushed car, or a whole stack of them, that sits neatly on top of any other.
/// Look at a pile and press E to lift the top one. Look at another pile and press E to drop it there,
/// or look away from the piles and press E to put it on the ground.
[DisallowMultipleComponent]
public class StackableCar : MonoBehaviour
{
    [Tooltip("Can the player lift this one?")]
    public bool canLift = true;
    [Tooltip("How far away the player can be.")]
    public float reach = 6f;
    [Tooltip("How far in front of the player it floats while carried.")]
    public float holdDistance = 3.2f;
    [Tooltip("Most pieces in one pile. 0 means no limit.")]
    public int maxPile = 0;
    [Tooltip("Leave empty to use the main camera.")]
    public Transform cam;

    [Header("Sound")]
    public AudioClip liftSound;
    public AudioClip landSound;

    [Header("Set by the menu")]
    [Tooltip("Where the next piece sits.")]
    public Vector3 topPoint = new Vector3(0f, 0.39f, 0f);
    [Tooltip("Which way the top car is turned, in degrees.")]
    public float topTurn;
    public StackableCar below;
    public StackableCar above;
    public float turnOnTop;

    /// The piece the player is carrying, or null.
    public static StackableCar Carried { get; private set; }

    static int pressFrame = -1;
    const float Gravity = 14f;
    float fallSpeed;
    bool falling;
    float groundY;

    void Awake() { if (!cam && Camera.main) cam = Camera.main.transform; }

    void OnDisable() { if (Carried == this) { Carried = null; SetSolid(true); } }

    /// The highest piece of the pile this one is in.
    public StackableCar Top()
    {
        StackableCar t = this;
        for (int i = 0; i < 200 && Alive(t.above); i++) t = t.above;
        return t;
    }

    /// How many pieces are in this pile.
    public int PileCount()
    {
        int n = 1;
        StackableCar t = this;
        for (int i = 0; i < 200 && Alive(t.above); i++) { t = t.above; n++; }
        t = this;
        for (int i = 0; i < 200 && Alive(t.below); i++) { t = t.below; n++; }
        return n;
    }

    /// Put this piece, and anything on it, on top of another pile. With drop it falls the last bit.
    public bool StackOn(StackableCar pile, bool drop)
    {
        if (!Alive(pile)) return false;
        StackableCar t = pile;
        for (int i = 0; i < 200 && t; i++) { if (t == this) return false; t = t.below; } // already standing on us
        t = pile.Top();
        if (t == this) return false;
        if (pile.maxPile > 0 && t.PileCount() + 1 > pile.maxPile) return false;

        Unstack();
        below = t;
        t.above = this;
        turnOnTop = BestTurn(t);
        Vector3 spot = t.TopSpot();
        transform.rotation = Quaternion.Euler(0f, t.TopYaw() + turnOnTop, 0f);
        transform.position = drop ? spot + Vector3.up * 0.5f : spot;
        falling = drop;
        fallSpeed = 0f;
        return true;
    }

    /// Take this piece off whatever it stands on.
    public void Unstack()
    {
        if (below && below.above == this) below.above = null;
        below = null;
    }

    Vector3 TopSpot() { return transform.TransformPoint(topPoint); }
    float TopYaw() { return transform.eulerAngles.y + topTurn; }

    // Nose to nose or nose to tail, whichever is closer to how it's facing now, and never perfectly straight.
    float BestTurn(StackableCar t)
    {
        float off = Mathf.DeltaAngle(t.TopYaw(), transform.eulerAngles.y);
        return (Mathf.Abs(off) > 90f ? 180f : 0f) + Random.Range(-6f, 6f);
    }

    static bool Alive(StackableCar c) { return c && c.gameObject.activeInHierarchy; }

    void Update()
    {
        if (Carried == null && canLift && Pressed() && pressFrame != Time.frameCount)
        {
            StackableCar aimed = Aimed();
            // Every piece runs this, so only the one that would be lifted acts on it.
            if (aimed && aimed.Top() == this) { pressFrame = Time.frameCount; Lift(); }
        }
        else if (Carried == this && Pressed() && pressFrame != Time.frameCount)
        {
            pressFrame = Time.frameCount;
            PutDown();
        }

        if (Carried == this) return;
        if (!ReferenceEquals(below, null) && !Alive(below)) { below = null; FindSupport(); } // the one underneath is gone
        if (below) Settle(below.TopSpot(), true);
        else if (falling) Settle(new Vector3(transform.position.x, groundY, transform.position.z), false);
    }

    void Settle(Vector3 spot, bool onCar)
    {
        Vector3 p = transform.position;
        if (onCar) transform.rotation = Quaternion.Euler(0f, below.TopYaw() + turnOnTop, 0f);
        if (p.y > spot.y + 0.002f)
        {
            falling = true;
            fallSpeed += Gravity * Time.deltaTime;
            spot.y = Mathf.Max(spot.y, p.y - fallSpeed * Time.deltaTime);
            transform.position = spot;
            if (p.y - fallSpeed * Time.deltaTime > spot.y - 0.0001f) return;
        }
        else if (onCar || falling) transform.position = spot;
        if (falling && landSound) AudioSource.PlayClipAtPoint(landSound, transform.position);
        falling = false;
        fallSpeed = 0f;
    }

    /// Lift this piece from your own code. It has to be the top one.
    public void Lift()
    {
        if (Carried != null || Alive(above) || !cam) return;
        Unstack();
        falling = false;
        Carried = this;
        SetSolid(false);
        if (liftSound) AudioSource.PlayClipAtPoint(liftSound, transform.position);
    }

    /// Put down what the player is carrying: on the pile they're looking at, or on the ground.
    public void PutDown()
    {
        if (Carried != this) return;
        StackableCar pile = Aimed();
        if (pile && !StackOn(pile, true)) return; // that pile is full, keep holding it
        Carried = null;
        if (!pile) FindSupport();
        SetSolid(true);
    }

    // LateUpdate, so it follows the camera after the player has moved.
    void LateUpdate()
    {
        if (Carried != this || !cam) return;
        Vector3 spot;
        float yaw;
        StackableCar pile = Aimed();
        if (pile)
        {
            // Hover over the pile, so the player can see where it's going to land.
            StackableCar t = pile.Top();
            spot = t.TopSpot() + Vector3.up * 0.5f;
            yaw = t.TopYaw() + (Mathf.Abs(Mathf.DeltaAngle(t.TopYaw(), transform.eulerAngles.y)) > 90f ? 180f : 0f);
        }
        else
        {
            Vector3 ahead = cam.forward;
            ahead.y = 0f;
            spot = cam.position + ahead.normalized * holdDistance + Vector3.down * 1.15f;
            yaw = cam.eulerAngles.y + 90f;
        }
        float k = 1f - Mathf.Exp(-10f * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, spot, k);
        transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(transform.eulerAngles.y, yaw, k), 0f);
    }

    // What's under us? Another car: stack on it. Anything else: fall onto it.
    void FindSupport()
    {
        Vector3 from = transform.position + Vector3.up * 1.5f;
        float nearest = float.MaxValue;
        RaycastHit best = new RaycastHit();
        foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= nearest || IsPlayer(h.collider)) continue;
            StackableCar c = h.collider.GetComponentInParent<StackableCar>();
            if (c && (c == this || IsAbove(c))) continue;
            nearest = h.distance;
            best = h;
        }
        if (nearest == float.MaxValue) { groundY = transform.position.y; return; }
        StackableCar car = best.collider.GetComponentInParent<StackableCar>();
        if (car && StackOn(car, true)) return;
        groundY = best.point.y;
        falling = true;
        fallSpeed = 0f;
        if (transform.position.y <= groundY)
            transform.position = new Vector3(transform.position.x, groundY + 0.01f, transform.position.z);
    }

    bool IsAbove(StackableCar c)
    {
        StackableCar t = above;
        for (int i = 0; i < 200 && t; i++) { if (t == c) return true; t = t.above; }
        return false;
    }

    // The nearest thing the player is looking at, if it's one of these.
    StackableCar Aimed()
    {
        if (!cam) return null;
        float nearest = float.MaxValue;
        StackableCar best = null;
        foreach (RaycastHit h in Physics.SphereCastAll(cam.position, 0.12f, cam.forward, reach, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= nearest || IsPlayer(h.collider)) continue;
            nearest = h.distance;
            best = h.collider.GetComponentInParent<StackableCar>();
        }
        return best == Carried ? null : best;
    }

    bool IsPlayer(Collider c) { return cam && cam.IsChildOf(c.transform); }

    void SetSolid(bool solid)
    {
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = solid;
    }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
    static bool Pressed() { return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame; }
#else
    static bool Pressed() { return Input.GetKeyDown(KeyCode.E); }
#endif
}
