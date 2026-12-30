using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// Open-fronted dumpster. A piston kicks the floor up from the front and throws the load out over the back.
///
/// Everything is driven by one number, Lift: 0 is floor down, 1 is floor fully up. The piston follows by itself,
/// in the editor too, so drag the slider to see it. To make your own animation, tick Use My Own Animation and
/// animate Lift. The load rides the floor and lets go at Release At. A faster lift throws harder; a slow one just tips it out.
[ExecuteAlways]
[DisallowMultipleComponent]
public class FlingDumpster : MonoBehaviour
{
    [Header("Animate this")]
    [Range(-0.05f, 1f)] public float lift = 0f;

    [Header("Your own animation")]
    [Tooltip("Tick this to drive Lift from your own animation. The button then only calls On Launch.")]
    public bool useMyOwnAnimation = false;
    [Tooltip("Called when the button is pressed. Hook up your Animator's SetTrigger here.")]
    public UnityEvent onLaunch;

    [Header("Built-in fling")]
    [Tooltip("Seconds of rattling before the bang.")]
    public float windUp = 0.5f;
    public float riseTime = 0.3f;
    public float holdTime = 0.35f;
    public float dropTime = 1.05f;

    [Header("Throw")]
    [Range(20f, 60f)] public float maxAngle = 50f;
    [Tooltip("Lift value where the load leaves the floor.")]
    [Range(0.1f, 0.95f)] public float releaseAt = 0.62f;
    [Tooltip("Upward speed, metres per second.")]
    public float upSpeed = 6.5f;
    [Tooltip("Backward speed, metres per second.")]
    public float backSpeed = 5f;
    [Range(0f, 1f)] public float randomness = 0.2f;
    public float spin = 6f;

    [Header("What counts as inside (local space)")]
    public Vector3 insideCenter = new Vector3(0f, 1.6f, 0f);
    public Vector3 insideSize = new Vector3(4.5f, 2.1f, 5.4f);
    public LayerMask affects = ~0;

    [Header("Sound and events")]
    public AudioClip windUpSound;
    public AudioClip flingSound;
    public UnityEvent onFling;

    /// True while the floor is moving.
    public bool Busy { get { return clock >= 0f || lift > 0.02f; } }

    // Where the parts pivot, in the dumpster's local space.
    static readonly Vector3 Hinge = new Vector3(0f, 0.46f, -2.62f);
    static readonly Vector3 PlatePin = new Vector3(0f, -0.13f, 4.15f); // on the floor, measured from the hinge
    static readonly Vector3 PistonBase = new Vector3(0f, 0.27f, -0.60f);

    class Rider { public Rigidbody body; public Vector3 pos; public Quaternion rot; public Collider[] colliders; }

    Transform plate, cylinder, rod, frame;
    Vector3 frameRest;
    Collider[] walls;
    readonly List<Rider> riders = new List<Rider>();
    readonly List<KeyValuePair<Collider, float>> airborne = new List<KeyValuePair<Collider, float>>();
    float clock = -1f, lastLift, liftSpeed;
    bool armed = true;

    void OnEnable()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "dumpster_plate") plate = t;
            else if (t.name == "piston_cylinder") cylinder = t;
            else if (t.name == "piston_rod") rod = t;
            else if (t.name == "dumpster_body") { frame = t; frameRest = t.localPosition; }
        }
        walls = GetComponentsInChildren<Collider>();
        lastLift = lift;
        Pose();
    }

    void OnDisable()
    {
        // Never leave a cube frozen in mid-air.
        foreach (Rider r in riders) if (r.body) { r.body.isKinematic = false; Ignore(r.colliders, false); }
        riders.Clear();
        foreach (KeyValuePair<Collider, float> a in airborne) Ignore(a.Key, false);
        airborne.Clear();
    }

    /// Press the button, or call this yourself.
    public void Launch()
    {
        if (Busy) return;
        if (onLaunch != null) onLaunch.Invoke();
        if (useMyOwnAnimation) return;
        clock = 0f;
        if (windUpSound) AudioSource.PlayClipAtPoint(windUpSound, transform.position);
    }

    void Update()
    {
        if (!Application.isPlaying || clock < 0f) return;
        clock += Time.deltaTime;
        float t = clock - windUp;
        if (t < 0f) lift = -0.02f;
        else if (t < riseTime) lift = Mathf.Clamp01(t / Mathf.Max(0.01f, riseTime));
        else if (t < riseTime + holdTime) lift = 1f;
        else lift = 1f - Mathf.Clamp01((t - riseTime - holdTime) / Mathf.Max(0.01f, dropTime));
        if (frame) frame.localPosition = frameRest + (t < 0f ? Vector3.up * Random.Range(0f, 0.014f) : Vector3.zero);
        if (t >= riseTime + holdTime + dropTime) { clock = -1f; lift = 0f; }
    }

    // LateUpdate, so it sees the value your animation set this frame.
    void LateUpdate()
    {
        if (!Application.isPlaying) { Pose(); return; }

        if (Time.deltaTime > 0f) liftSpeed = Mathf.Max((lift - lastLift) / Time.deltaTime, liftSpeed * 0.8f);
        lastLift = lift;

        if (lift <= 0.02f) armed = true;
        else if (armed) { armed = false; PickUpLoad(); }
        Pose();

        if (riders.Count > 0)
        {
            if (lift >= releaseAt) LetGo();
            else if (lift <= 0.02f) LetDown();
            else foreach (Rider r in riders)
                if (r.body)
                {
                    r.body.transform.position = plate.TransformPoint(r.pos);
                    r.body.transform.rotation = plate.rotation * r.rot;
                }
        }

        for (int i = airborne.Count - 1; i >= 0; i--)
        {
            if (Time.time < airborne[i].Value) continue;
            Ignore(airborne[i].Key, false);
            airborne.RemoveAt(i);
        }
    }

    void Pose()
    {
        Quaternion tilt = Quaternion.Euler(-maxAngle * lift, 0f, 0f);
        if (plate) { plate.localPosition = Hinge; plate.localRotation = tilt; }
        Vector3 pin = Hinge + tilt * PlatePin, d = pin - PistonBase;
        Quaternion aim = Quaternion.Euler(-Mathf.Atan2(d.y, d.z) * Mathf.Rad2Deg, 0f, 0f);
        if (cylinder) { cylinder.localPosition = PistonBase; cylinder.localRotation = aim; }
        if (rod) { rod.localPosition = pin; rod.localRotation = aim; }
    }

    /// Everything loose in the bin right now.
    public List<Rigidbody> Contents()
    {
        var found = new List<Rigidbody>();
        Vector3 half = Vector3.Scale(insideSize, transform.lossyScale) * 0.5f;
        foreach (Collider c in Physics.OverlapBox(transform.TransformPoint(insideCenter), half, transform.rotation, affects, QueryTriggerInteraction.Ignore))
        {
            Rigidbody rb = c.attachedRigidbody;
            if (!rb || rb.isKinematic || found.Contains(rb)) continue;
            if (rb.transform == transform || rb.GetComponentInChildren<Camera>()) continue; // not the bin, not the player
            found.Add(rb);
        }
        return found;
    }

    void PickUpLoad()
    {
        if (!plate) return;
        Quaternion inverse = Quaternion.Inverse(plate.rotation);
        foreach (Rigidbody rb in Contents())
        {
            var r = new Rider { body = rb, pos = plate.InverseTransformPoint(rb.transform.position), rot = inverse * rb.transform.rotation, colliders = rb.GetComponentsInChildren<Collider>() };
            rb.isKinematic = true;
            Ignore(r.colliders, true);
            riders.Add(r);
        }
    }

    void LetGo()
    {
        // Full power at the built-in speed or faster. A slow lift tips the load out gently.
        float power = Mathf.Clamp(liftSpeed / 3f, 0.3f, 1.3f);
        foreach (Rider r in riders)
        {
            if (!r.body) continue;
            r.body.isKinematic = false;
            // The front of the floor swings fastest, so things there fly furthest.
            float reach = Mathf.Clamp01(r.pos.z / 5.2f);
            float p = power * (0.8f + 0.45f * reach) * Random.Range(1f - randomness, 1f + randomness);
            Vector3 v = transform.up * (upSpeed * p) - transform.forward * (backSpeed * p) + transform.right * (Random.Range(-1.2f, 1.2f) * power);
            r.body.WakeUp();
            r.body.AddForce(v, ForceMode.VelocityChange);
            r.body.AddTorque(Random.insideUnitSphere * (spin * power), ForceMode.VelocityChange);
            // Skip the walls for a moment so nothing snags on the way out.
            foreach (Collider c in r.colliders) airborne.Add(new KeyValuePair<Collider, float>(c, Time.time + 0.9f));
        }
        riders.Clear();
        if (flingSound) AudioSource.PlayClipAtPoint(flingSound, transform.position);
        if (onFling != null) onFling.Invoke();
    }

    // The floor went back down before it reached the release point: put everything back.
    void LetDown()
    {
        foreach (Rider r in riders) if (r.body) { r.body.isKinematic = false; Ignore(r.colliders, false); }
        riders.Clear();
    }

    void Ignore(Collider[] things, bool ignore) { foreach (Collider c in things) Ignore(c, ignore); }

    void Ignore(Collider thing, bool ignore)
    {
        if (!thing || walls == null) return;
        foreach (Collider w in walls) if (w) Physics.IgnoreCollision(w, thing, ignore);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(insideCenter, insideSize);
        Gizmos.color = Color.red;
        Gizmos.DrawLine(insideCenter, insideCenter + new Vector3(0f, upSpeed, -backSpeed) * 0.5f);
    }
}
