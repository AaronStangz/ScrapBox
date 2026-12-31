using System.Collections.Generic;
using UnityEngine;

/// A flying robot that picks up objects in one area and sets them down in another.
///
/// Quick start: add this to an empty GameObject and press Play. It collects every
/// BuildMaterial of the chosen kind in the scene. If there are none, it builds a demo.
///
/// To set the two areas yourself, tick Set Areas, then drag the yellow (pickup) and red
/// (drop) boxes in the Scene view while the robot is selected, or type in the numbers.
///
/// Otherwise it finds the areas by name, such as "Pickup Area" and "Drop Area" (or zone, spot,
/// pad...). You can also drag them into the boxes yourself. With no pickup area it
/// searches the whole scene, and with no drop area it makes one where it starts.
///
/// If it isn't picking something up, the Console says why.
public class FlyingRobot : MonoBehaviour
{
    [Header("Set the two areas here")]
    [Tooltip("Use the two boxes below as the areas, and ignore the objects further down. Drag the boxes in the Scene view")]
    public bool setAreas = false;
    [Tooltip("Middle of the yellow box that it picks up from. It settles on the floor below")]
    public Vector3 pickupPosition = DefaultPickup;
    [Tooltip("Width and depth of the yellow box")]
    public Vector2 pickupSize = new Vector2(6.5f, 6.5f);
    [Tooltip("Middle of the red box that it drops into. It settles on the floor below")]
    public Vector3 dropPosition = DefaultDrop;
    [Tooltip("Width and depth of the red box")]
    public Vector2 dropSize = new Vector2(6.5f, 6.5f);
    [Tooltip("Show a coloured pad on the floor for each box in the game")]
    public bool showAreas = true;

    [Header("Or use objects as areas (found by name if left empty)")]
    public Transform pickupArea;
    public Transform dropArea;
    [Tooltip("Width and depth of an area that is an empty object. Visible ones use their own size")]
    public Vector2 areaSize = new Vector2(6.5f, 6.5f);

    [Header("Flying")]
    public float flySpeed = 7f;
    public float acceleration = 14f;
    [Tooltip("Height above the areas that it flies at")]
    public float cruiseHeight = 4.5f;

    [Tooltip("How fast it can turn, in degrees per second")]
    public float turnSpeed = 300f;
    [Tooltip("How far it wanders when there's nothing to pick up")]
    public float roamRadius = 8f;
    [Tooltip("Top speed while wandering")]
    public float roamSpeed = 4f;

    [Header("Objects")]
    [Tooltip("The only kind of BuildMaterial that it picks up")]
    public MaterialKind pickUpKind = MaterialKind.TrashBlock;
    [Tooltip("Space given to each object in the drop area. Bigger objects get more")]
    public float slotSpacing = 1.25f;
    [Tooltip("Number of objects in the demo")]
    public int demoObjects = 8;

    [Header("Robot")]
    [Tooltip("Turn off to use your own model as a child of this object. Its front should point along Z (blue arrow)")]
    public bool buildRobot = true;
    [Tooltip("Distance from the robot's centre down to the top of what it holds")]
    public float clawLength = 0.72f;
    [Tooltip("How much it rattles and dips. 0 is smooth")]
    [Range(0, 2)] public float shake = 1f;
    [Tooltip("Leave a trail of dust and smoke")]
    public bool dusty = true;

    [Header("Sound")]
    [Range(0, 1)] public float volume = 0.7f;
    [Tooltip("Loops while it flies. Leave empty for a built-in propeller buzz")]
    public AudioClip flySound;
    [Tooltip("Leave empty for a built-in metal clank")]
    public AudioClip pickUpSound;
    [Tooltip("Leave empty for a built-in thud")]
    public AudioClip dropSound;
    [Tooltip("How close you can be before it stops getting louder. Raise it if the robot is too quiet from far away")]
    public float hearingDistance = 10f;

    public enum State { Look, Approach, Descend, Grab, Lift, Carry, Lower, Release, Rise }
    public State CurrentState { get; private set; }

    Vector3 target, velocity, dropPoint, roamPoint;
    float nextRoam;
    float yaw, wantedYaw, yawSpeed, grabYaw;
    Quaternion lean = Quaternion.identity;
    BuildMaterial item;
    Rigidbody itemBody;   // null if the object has no Rigidbody
    Transform mover;      // the part of the object that gets carried
    bool oldKinematic;
    float floorHeight, nextSearch, nextAreaSearch;
    bool madeDropArea;
    static readonly Vector3 DefaultPickup = new Vector3(-5.5f, 0, 0), DefaultDrop = new Vector3(5.5f, 0, 0);
    [SerializeField, HideInInspector] bool boxesPlaced;
    Transform pickupBox, dropBox;          // made from the settings when Set Areas is ticked
    Vector3 pickupPlaced, dropPlaced;      // the settings they were last placed with
    readonly Dictionary<Transform, Zone> zones = new Dictionary<Transform, Zone>();
    string lastReport;
    Transform oldParent;
    RigidbodyInterpolation oldInterpolation;
    bool holding;
    float holdDepth, timer, grip;
    readonly List<Transform> props = new List<Transform>();
    readonly List<Transform> fingers = new List<Transform>();

    // The worn-out look
    Transform model, exhaust;
    Material eye;
    int coughing, paintCount;
    float nextCough = 2f, coughEnds, nextPuff;
    readonly Dictionary<string, Texture2D> paints = new Dictionary<string, Texture2D>();
    readonly List<Transform> puffs = new List<Transform>();
    readonly List<float> puffAges = new List<float>();
    readonly List<Vector3> puffDrift = new List<Vector3>();

    AudioSource engine, claw;   // separate, because the engine's pitch keeps changing
    readonly List<AudioClip> madeClips = new List<AudioClip>();

    void Start()
    {
        // A Rigidbody on the robot would pull it down while it tries to fly
        Rigidbody own = GetComponent<Rigidbody>();
        if (own != null) own.isKinematic = true;

        FindAreas();
        if (pickupArea == null && dropArea == null && AllOfKind().Count == 0) BuildDemo();
        if (dropArea == null) MakeDropArea();
        floorHeight = ZoneOf(dropArea).center.y;
        if (buildRobot) BuildRobot();
        SetUpSound();
        transform.position = Above(Middle());
        target = transform.position;
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0)
        {
            engine.volume = 0;   // the game is paused
            return;
        }
        if (dropArea == null)
        {
            // It was deleted, so look for another
            FindAreas();
            if (dropArea == null) MakeDropArea();
        }
        Think(dt);
        Fly(dt);
        Animate(dt);
        Hum(dt);
    }

    void OnDisable()
    {
        if (engine != null) engine.Stop();
        // If the whole object is switched off, it keeps its load and carries on later
        if (!gameObject.activeInHierarchy) return;
        if (holding) LetGo();
        item = null;
        CurrentState = State.Look;
    }

    /// Makes the robot carry everything back the other way.
    [ContextMenu("Swap Areas")]
    public void SwapAreas()
    {
        if (setAreas)
        {
            Vector3 position = pickupPosition;
            pickupPosition = dropPosition;
            dropPosition = position;
            Vector2 size = pickupSize;
            pickupSize = dropSize;
            dropSize = size;
            if (Application.isPlaying) UseBoxes();
            return;
        }
        if (pickupArea == null)
        {
            Report("Assign a Pickup Area before swapping.");
            return;
        }
        Transform t = pickupArea;
        pickupArea = dropArea;
        dropArea = t;
    }

    // ---------- Brain ----------

    void Think(float dt)
    {
        // The object can be destroyed by another script at any time
        if (item == null && CurrentState != State.Look && CurrentState != State.Rise)
        {
            holding = false;
            Go(State.Rise, Above(transform.position));
        }

        // Someone else may move the object before the robot gets to it
        bool chasing = CurrentState == State.Approach || CurrentState == State.Descend || CurrentState == State.Grab;
        if (chasing && !Wanted(item))
        {
            item = null;
            Go(State.Rise, Above(transform.position));
        }

        bool there = Vector3.Distance(transform.position, target) < 0.1f && velocity.magnitude < 0.5f;
        timer += dt;

        switch (CurrentState)
        {
            case State.Look:
                target = RoamPoint();
                if (Time.time < nextSearch) break;
                nextSearch = Time.time + 0.25f;
                zones.Clear();   // the areas may have moved
                if (setAreas) UseBoxes();   // the settings may have changed
                else if ((pickupArea == null || madeDropArea) && Time.time > nextAreaSearch)
                {
                    // They may turn up after the game starts
                    nextAreaSearch = Time.time + 2f;
                    FindAreas();
                }
                if (FindObject(out item)) Go(State.Approach, Above(BoundsOf(item).center));
                break;

            case State.Approach:
                target = Above(BoundsOf(item).center);
                if (there) Go(State.Descend, target);
                break;

            case State.Descend:
                Bounds b = BoundsOf(item);
                target = new Vector3(b.center.x, b.max.y + clawLength, b.center.z);
                if (there) Go(State.Grab, target);
                break;

            case State.Grab:
                if (timer < 0.4f) break;
                PickUp();
                PlayOnce(pickUpSound);
                Go(State.Lift, Above(transform.position));
                break;

            case State.Lift:
                if (there) Go(State.Carry, Above(dropPoint));
                break;

            case State.Carry:
                if (there) Go(State.Lower, dropPoint + Vector3.up * (holdDepth + 0.02f));
                break;

            case State.Lower:
                if (!there || Mathf.Abs(Mathf.DeltaAngle(yaw, wantedYaw)) > 2f) break;
                LetGo();
                PlayOnce(dropSound);
                // Rest it exactly on the floor
                mover.position += Vector3.up * (dropPoint.y + 0.005f - BoundsOf(item).min.y);
                Go(State.Release, target);
                break;

            case State.Release:
                if (timer > 0.35f) Go(State.Rise, Above(transform.position));
                break;

            case State.Rise:
                if (!there) break;
                item = null;
                Go(State.Look, target);
                break;
        }
    }

    void Go(State next, Vector3 point)
    {
        CurrentState = next;
        target = point;
        timer = 0;
    }

    Vector3 Above(Vector3 p)
    {
        return new Vector3(p.x, floorHeight + cruiseHeight, p.z);
    }

    Vector3 Middle()
    {
        Vector3 drop = ZoneOf(dropArea).center;
        return pickupArea == null ? drop : (ZoneOf(pickupArea).center + drop) / 2;
    }

    /// With nothing to do, it wanders between random points around the areas.
    Vector3 RoamPoint()
    {
        Vector3 gap = roamPoint - transform.position;
        // Choose the next point before reaching this one, so that it never stops
        if (Time.time > nextRoam || gap.magnitude < 1.5f)
        {
            Vector2 around = Random.insideUnitCircle * roamRadius;
            roamPoint = Above(Middle() + new Vector3(around.x, 0, around.y)) + Vector3.up * Random.Range(-0.5f, 2f);
            nextRoam = Time.time + Random.Range(2f, 5f);
        }
        return roamPoint;
    }

    List<BuildMaterial> AllOfKind()
    {
#if UNITY_2023_1_OR_NEWER
        BuildMaterial[] all = FindObjectsByType<BuildMaterial>(FindObjectsSortMode.None);
#else
        BuildMaterial[] all = FindObjectsOfType<BuildMaterial>();
#endif
        var list = new List<BuildMaterial>();
        foreach (BuildMaterial m in all)
            if (m.kind == pickUpKind && !m.transform.IsChildOf(transform)) list.Add(m);
        return list;
    }

    /// Is it in the pickup area (if there is one) and not yet delivered?
    bool Wanted(BuildMaterial thing)
    {
        Vector3 p = BoundsOf(thing).center;
        return (pickupArea == null || Inside(pickupArea, p)) && !Inside(dropArea, p);
    }

    /// Finds the next object with room to put it: the top of any pile first, then the nearest.
    bool FindObject(out BuildMaterial best)
    {
        best = null;
        List<BuildMaterial> all = AllOfKind();
        int delivered = 0, outside = 0, isStatic = 0;
        float bestScore = float.MaxValue;

        foreach (BuildMaterial thing in all)
        {
            Bounds b = BoundsOf(thing);
            if (Inside(dropArea, b.center)) { delivered++; continue; }
            if (!Wanted(thing)) { outside++; continue; }
            if (thing.gameObject.isStatic) { isStatic++; continue; }

            float layer = Mathf.Round(b.min.y / Mathf.Max(b.size.y, 0.1f));
            float score = Vector3.Distance(b.center, transform.position) - layer * 1000f;
            if (score < bestScore) { bestScore = score; best = thing; }
        }

        if (best == null)
        {
            Report("Nothing to pick up. Found " + all.Count + " " + pickUpKind + " in the scene: "
                + delivered + " already in the drop area, " + outside + " outside the pickup area, "
                + isStatic + " marked Static.");
            return false;
        }

        Bounds size = BoundsOf(best);
        if (!FindFreeSpot(Mathf.Max(size.size.x, size.size.z), out dropPoint))
        {
            Report("The drop area is full. Make it bigger or clear some space.");
            best = null;
            return false;
        }
        floorHeight = Mathf.Max(dropPoint.y, size.min.y);
        Report("Picking up " + best.name + ".");
        return true;
    }

    /// Writes to the Console, but only when there's something new to say.
    void Report(string message)
    {
        if (message == lastReport) return;
        lastReport = message;
        Debug.Log("Flying robot: " + message, this);
    }

    /// Finds an empty space on the drop area's grid.
    bool FindFreeSpot(float objectSize, out Vector3 spot)
    {
        float spacing = Mathf.Max(slotSpacing, objectSize * 1.15f);
        Zone zone = ZoneOf(dropArea);
        int columns = Mathf.Max(1, Mathf.FloorToInt(zone.size.x / spacing));
        int rows = Mathf.Max(1, Mathf.FloorToInt(zone.size.y / spacing));
        BuildMaterial[] others = FindObjectsInDropArea();

        for (int row = rows - 1; row >= 0; row--)
            for (int column = 0; column < columns; column++)
            {
                Vector3 offset = new Vector3((column - (columns - 1) / 2f) * spacing, 0,
                    (row - (rows - 1) / 2f) * spacing);
                spot = zone.center + zone.rotation * offset;

                bool free = true;
                foreach (BuildMaterial other in others)
                {
                    Bounds b = BoundsOf(other);
                    Vector3 gap = b.center - spot;
                    if (Mathf.Abs(gap.x) < (b.size.x + objectSize) / 2 && Mathf.Abs(gap.z) < (b.size.z + objectSize) / 2)
                        free = false;
                }
                if (!free) continue;
                spot.y = FloorUnder(spot);
                return true;
            }
        spot = Vector3.zero;
        return false;
    }

    BuildMaterial[] FindObjectsInDropArea()
    {
        List<BuildMaterial> list = AllOfKind();
        Zone zone = ZoneOf(dropArea);
        Vector3 half = new Vector3(zone.size.x, cruiseHeight, zone.size.y);
        foreach (Collider hit in Physics.OverlapBox(zone.center, half, zone.rotation))
        {
            BuildMaterial m = hit.GetComponentInParent<BuildMaterial>();
            if (m != null && !list.Contains(m)) list.Add(m);
        }
        return list.ToArray();
    }

    /// The real height of the floor, in case the drop area's object is a little above or below it.
    float FloorUnder(Vector3 spot)
    {
        float best = float.MinValue;
        Vector3 start = new Vector3(spot.x, ZoneOf(dropArea).center.y + 2f, spot.z);
        foreach (RaycastHit hit in Physics.RaycastAll(start, Vector3.down, 6f))
        {
            if (hit.collider.isTrigger || hit.collider.attachedRigidbody != null) continue;
            if (hit.collider.GetComponentInParent<BuildMaterial>() != null) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;
            best = Mathf.Max(best, hit.point.y);
        }
        return best > float.MinValue ? best : ZoneOf(dropArea).center.y;
    }

    // ---------- Finding the areas ----------

    static readonly string[] AreaWords = { "area", "zone", "spot", "pad", "point", "place", "location", "site", "box", "bin" };

    /// Uses the two boxes set in the Inspector as the areas.
    void UseBoxes()
    {
        if (madeDropArea && dropArea != null) Destroy(dropArea.gameObject);
        madeDropArea = false;
        PlaceBox(ref pickupBox, ref pickupPlaced, "Pickup (set on robot)", pickupPosition, pickupSize, new Color(1f, 0.75f, 0.2f));
        PlaceBox(ref dropBox, ref dropPlaced, "Drop (set on robot)", dropPosition, dropSize, new Color(1f, 0.48f, 0.35f));
        pickupArea = pickupBox;
        dropArea = dropBox;
        zones.Clear();
    }

    void PlaceBox(ref Transform box, ref Vector3 placed, string label, Vector3 position, Vector2 size, Color color)
    {
        bool isNew = box == null;
        if (isNew)
        {
            box = Pivot(label, null, position);
            Part(PrimitiveType.Cube, box, Vector3.up * 0.01f, Vector3.one, color);
        }
        if (isNew || placed != position)
        {
            placed = position;
            box.position = new Vector3(position.x, FloorBelow(position), position.z);
        }
        Transform pad = box.GetChild(0);
        size = BoxSize(size);
        pad.localScale = new Vector3(size.x, 0.02f, size.y);
        pad.gameObject.SetActive(showAreas);
    }

    static Vector2 BoxSize(Vector2 size)
    {
        return new Vector2(Mathf.Max(0.5f, size.x), Mathf.Max(0.5f, size.y));
    }

    /// The floor under a point, or the point's own height if there's nothing below it.
    float FloorBelow(Vector3 point)
    {
        float best = float.MinValue;
        foreach (RaycastHit hit in Physics.RaycastAll(point + Vector3.up * 2, Vector3.down, 200f))
        {
            if (hit.collider.isTrigger || hit.collider.attachedRigidbody != null) continue;
            if (!Belongs(hit.collider.transform)) continue;
            best = Mathf.Max(best, hit.point.y);
        }
        return best > float.MinValue ? best : point.y;
    }

    /// The first time Set Areas is ticked, starts the boxes on the current areas, or beside the robot.
    void OnValidate()
    {
        if (!setAreas || boxesPlaced || Application.isPlaying) return;
        boxesPlaced = true;
        if (pickupPosition != DefaultPickup || dropPosition != DefaultDrop) return;   // already typed in
        zones.Clear();
        pickupPosition += transform.position;
        dropPosition += transform.position;
        if (pickupArea != null)
        {
            pickupPosition = ZoneOf(pickupArea).center;
            pickupSize = ZoneOf(pickupArea).size;
        }
        if (dropArea != null)
        {
            dropPosition = ZoneOf(dropArea).center;
            dropSize = ZoneOf(dropArea).size;
        }
    }

    /// Fills in whichever area is missing, going by the names of the objects in the scene.
    void FindAreas()
    {
        if (setAreas)
        {
            UseBoxes();
            return;
        }
        bool needDrop = dropArea == null || madeDropArea;
        if (pickupArea != null && !needDrop) return;

        Transform pick = null, drop = null;
        int pickScore = 0, dropScore = 0;
#if UNITY_2023_1_OR_NEWER
        Transform[] all = FindObjectsByType<Transform>(FindObjectsSortMode.None);
#else
        Transform[] all = FindObjectsOfType<Transform>();
#endif
        foreach (Transform t in all)
        {
            if (t.IsChildOf(transform) || t is RectTransform) continue;
            if (madeDropArea && dropArea != null && t.IsChildOf(dropArea)) continue;
            if (t.GetComponentInParent<BuildMaterial>() != null) continue;

            string label = "";
            foreach (char c in t.name.ToLowerInvariant()) if (char.IsLetter(c)) label += c;
            int asPick = NameScore(label, "pick"), asDrop = NameScore(label, "drop");
            if (asPick > pickScore && t != dropArea) { pickScore = asPick; pick = t; }
            if (asDrop > dropScore && t != pickupArea) { dropScore = asDrop; drop = t; }
        }

        if (pickupArea == null && pick != null)
        {
            pickupArea = pick;
            Debug.Log("Flying robot: Using \"" + pick.name + "\" as the pickup area.", this);
        }
        if (needDrop && drop != null)
        {
            if (madeDropArea && dropArea != null) Destroy(dropArea.gameObject);
            madeDropArea = false;
            dropArea = drop;
            Debug.Log("Flying robot: Using \"" + drop.name + "\" as the drop area.", this);
        }
        zones.Clear();
    }

    /// 3 for "Drop Area", 2 for plain "Drop" or "Dropoff", and 0 for things like "Raindrop".
    static int NameScore(string label, string word)
    {
        if (label == word || label == word + "up" || label == word + "off") return 2;
        int at = label.IndexOf(word);
        if (at < 0) return 0;
        foreach (string area in AreaWords)
            if (label.EndsWith(area) && at + word.Length <= label.Length - area.Length) return 3;
        return 0;
    }

    struct Zone
    {
        public Vector3 center;      // y is the floor
        public Quaternion rotation;
        public Vector2 size;
    }

    /// Where an area is and how big. A visible one, or one with a Collider, uses its own size.
    Zone ZoneOf(Transform area)
    {
        Zone zone;
        if (zones.TryGetValue(area, out zone)) return zone;

        zone.center = area.position;
        zone.rotation = area.rotation;
        zone.size = areaSize;
        if (area == pickupBox || area == dropBox)
        {
            zone.size = BoxSize(area == pickupBox ? pickupSize : dropSize);
            zones[area] = zone;
            return zone;
        }

        Bounds b = new Bounds(area.position, Vector3.zero);
        bool any = false;
        foreach (Renderer part in area.GetComponentsInChildren<Renderer>())
            if (Belongs(part.transform)) Grow(ref b, ref any, part.bounds);
        if (!any)
            foreach (Collider part in area.GetComponentsInChildren<Collider>())
                if (Belongs(part.transform)) Grow(ref b, ref any, part.bounds);

        if (any && b.size.x > 0.5f && b.size.z > 0.5f)
        {
            // A thin pad is stood on, while a tall box marks the space inside it
            zone.center = new Vector3(b.center.x, b.size.y < 1 ? b.max.y : b.min.y, b.center.z);
            zone.rotation = Quaternion.identity;
            zone.size = new Vector2(b.size.x, b.size.z);
        }
        zones[area] = zone;
        return zone;
    }

    /// False for the robot and for any blocks kept under the area in the Hierarchy.
    bool Belongs(Transform part)
    {
        return !part.IsChildOf(transform) && part.GetComponentInParent<BuildMaterial>() == null;
    }

    static void Grow(ref Bounds all, ref bool any, Bounds one)
    {
        if (any) all.Encapsulate(one);
        else all = one;
        any = true;
    }

    bool Inside(Transform area, Vector3 point)
    {
        Zone zone = ZoneOf(area);
        Vector3 p = Quaternion.Inverse(zone.rotation) * (point - zone.center);
        return Mathf.Abs(p.x) <= zone.size.x / 2 && Mathf.Abs(p.z) <= zone.size.y / 2;
    }

    static Bounds BoundsOf(BuildMaterial thing)
    {
        Bounds b = new Bounds(thing.transform.position, Vector3.zero);
        bool first = true;
        foreach (Collider c in thing.GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger || !c.enabled) continue;
            if (first) { b = c.bounds; first = false; }
            else b.Encapsulate(c.bounds);
        }
        if (!first) return b;

        // No Collider, so go by what can be seen
        foreach (Renderer r in thing.GetComponentsInChildren<Renderer>())
        {
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    void PickUp()
    {
        grabYaw = yaw;
        holdDepth = transform.position.y - BoundsOf(item).min.y;
        itemBody = item.GetComponentInParent<Rigidbody>();
        mover = itemBody != null ? itemBody.transform : item.transform;
        oldParent = mover.parent;
        if (itemBody != null)
        {
            oldInterpolation = itemBody.interpolation;
            oldKinematic = itemBody.isKinematic;
            itemBody.interpolation = RigidbodyInterpolation.None;
            itemBody.isKinematic = true;
        }
        mover.SetParent(transform, true);
        holding = true;
    }

    void LetGo()
    {
        holding = false;
        if (item == null || mover == null) return;
        mover.SetParent(oldParent, true);
        if (itemBody == null) return;
        itemBody.interpolation = oldInterpolation;
        itemBody.isKinematic = oldKinematic;
    }

    // ---------- Flying ----------

    void Fly(float dt)
    {
        Vector3 gap = target - transform.position;
        float distance = gap.magnitude;
        // Fast when far away, slowing in time to stop on the target
        float speed = Mathf.Min(CurrentState == State.Look ? roamSpeed : flySpeed, Mathf.Sqrt(acceleration * distance), distance * 5f);
        Vector3 wanted = distance > 0.0001f ? gap / distance * speed : Vector3.zero;
        velocity = Vector3.MoveTowards(velocity, wanted, acceleration * 2f * dt);
        transform.position += velocity * dt;

        // Turn to face the way it's going, unless it's only moving up, down or a tiny bit
        if (CurrentState == State.Lower)
            wantedYaw = grabYaw + 90f * Mathf.Round(Mathf.DeltaAngle(grabYaw, yaw) / 90f);   // sets blocks down straight
        else if (new Vector2(velocity.x, velocity.z).magnitude > 0.7f)
            wantedYaw = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg + (buildRobot ? 180f : 0f);   // its eye is on the back (-Z) side
        yaw = Mathf.SmoothDampAngle(yaw, wantedYaw, ref yawSpeed, 0.18f, turnSpeed, dt);

        // Lean into the direction of travel
        Quaternion wantedLean = Quaternion.Euler(velocity.z * 2.5f, 0, -velocity.x * 2.5f);
        lean = Quaternion.Slerp(lean, wantedLean, 1 - Mathf.Exp(-8f * dt));
        transform.rotation = lean * Quaternion.Euler(0, yaw, 0);
    }

    void Animate(float dt)
    {
        bool closed = holding || CurrentState == State.Grab;
        grip = Mathf.MoveTowards(grip, closed ? 1 : 0, dt * 4f);
        foreach (Transform finger in fingers)
            finger.localRotation = Quaternion.Euler(-25f * (1 - grip), 0, 0);

        // Now and then one motor coughs, and the drone dips on that side
        if (Time.time > nextCough)
        {
            coughing = Random.Range(0, 4);
            coughEnds = Time.time + Random.Range(0.15f, 0.5f);
            nextCough = Time.time + Random.Range(2f, 6f);
        }
        bool cough = Time.time < coughEnds;
        for (int i = 0; i < props.Count; i++)
        {
            float speed = cough && i == coughing ? 250f : 1500f + i * 170f;
            props[i].Rotate(0, (i % 2 == 0 ? speed : -speed) * dt, 0, Space.Self);
        }

        if (model == null) return;
        float t = Time.time;
        Vector3 rattle = new Vector3(Mathf.Sin(t * 47f), 0, Mathf.Sin(t * 39f)) * 0.6f * shake;
        Vector3 dip = cough ? Quaternion.Euler(0, 45 + coughing * 90, 0) * new Vector3(7f * shake, 0, 0) : Vector3.zero;
        model.localRotation = Quaternion.Slerp(model.localRotation,
            Quaternion.Euler(dip + rattle + new Vector3(0, 0, 2f * shake)), 1 - Mathf.Exp(-14f * dt));

        // The eye flickers like a bad bulb
        bool dim = cough || Mathf.PerlinNoise(t * 6f, 3.7f) < 0.25f;
        eye.color = dim ? new Color(0.45f, 0.25f, 0.08f) : new Color(1f, 0.72f, 0.25f);

        AnimateDust(dt, cough);
    }

    void AnimateDust(float dt, bool cough)
    {
        const float Life = 1.6f;
        nextPuff -= dt * (cough ? 5f : 1f);
        for (int i = 0; i < puffs.Count; i++)
        {
            puffAges[i] += dt;
            if (puffAges[i] >= Life && nextPuff <= 0)
            {
                nextPuff = 0.09f;
                puffAges[i] = 0;
                // Half comes out of the exhaust and half shakes off the body
                bool smoke = Random.value < 0.5f;
                puffs[i].position = smoke ? exhaust.position : transform.position + new Vector3(
                    Random.Range(-0.7f, 0.7f), Random.Range(-0.4f, 0f), Random.Range(-0.7f, 0.7f));
                puffDrift[i] = new Vector3(Random.Range(-0.3f, 0.3f), smoke ? 0.7f : -0.8f, Random.Range(-0.3f, 0.3f));
            }
            float age = puffAges[i] / Life;
            puffs[i].position += puffDrift[i] * dt;
            puffs[i].localScale = Vector3.one * (age < 1 ? 0.15f * Mathf.Sin(age * 3.14f) : 0);
        }
    }

    // ---------- Sound ----------

    void SetUpSound()
    {
        if (flySound == null) flySound = MakeClip("Propeller Buzz", BuzzSamples());
        if (pickUpSound == null) pickUpSound = MakeClip("Clank", ClankSamples());
        if (dropSound == null) dropSound = MakeClip("Thud", ThudSamples());

        engine = MakeSource();
        engine.clip = flySound;
        engine.loop = true;
        engine.volume = 0;   // Hum fades it in
        claw = MakeSource();
    }

    AudioSource MakeSource()
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1;   // quieter when far away
        source.dopplerLevel = 0;
        source.minDistance = hearingDistance;
        source.maxDistance = hearingDistance * 10f;
        return source;
    }

    /// The propellers get louder and higher the faster it goes, and sag when a motor coughs.
    void Hum(float dt)
    {
        if (!engine.isPlaying) engine.Play();
        float effort = Mathf.Clamp01(velocity.magnitude / Mathf.Max(flySpeed, 0.1f));
        float pitch = 0.85f + 0.35f * effort;
        if (holding) pitch -= 0.08f;   // working harder with a load
        if (Time.time < coughEnds) pitch -= 0.2f;
        float blend = 1 - Mathf.Exp(-8f * dt);
        engine.pitch = Mathf.Lerp(engine.pitch, pitch, blend);
        engine.volume = Mathf.Lerp(engine.volume, volume * (0.35f + 0.25f * effort), blend);
    }

    void PlayOnce(AudioClip clip)
    {
        claw.pitch = Random.Range(0.92f, 1.08f);   // so that it isn't the same every time
        claw.PlayOneShot(clip, volume);
    }

    // The built-in sounds are worked out in code, so no audio files are needed
    const int SampleRate = 44100;

    AudioClip MakeClip(string label, float[] samples)
    {
        float peak = 0.0001f;
        foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
        for (int i = 0; i < samples.Length; i++) samples[i] *= 0.9f / peak;

        AudioClip clip = AudioClip.Create(label, samples.Length, 1, SampleRate, false);
        clip.SetData(samples, 0);
        madeClips.Add(clip);
        return clip;
    }

    static float Wave(float cyclesPerSecond, float time)
    {
        return Mathf.Sin(2 * Mathf.PI * Mathf.Repeat(cyclesPerSecond * time, 1));
    }

    /// Four motors slightly out of tune, plus rushing air. Whole-number pitches make it loop without a click.
    static float[] BuzzSamples()
    {
        int[] motors = { 88, 91, 95, 98 };
        var samples = new float[SampleRate * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / SampleRate;
            foreach (int motor in motors)
                for (int k = 1; k <= 8; k++) samples[i] += Wave(motor * k, t) / k * 0.2f;
        }

        var random = new System.Random(1);
        var noise = new float[samples.Length];
        for (int i = 0; i < noise.Length; i++) noise[i] = (float)random.NextDouble() * 2 - 1;
        float air = 0;
        // Going round twice makes the end of the air noise run smoothly into its start
        for (int i = 0; i < noise.Length * 2; i++)
        {
            int at = i % noise.Length;
            air += (noise[at] - air) * 0.12f;
            if (i >= noise.Length) samples[at] += air * 0.7f;
        }
        return samples;
    }

    /// The claw snapping shut: a click, then ringing metal.
    static float[] ClankSamples()
    {
        float[] pitches = { 620, 1130, 1790, 2650 };
        var random = new System.Random(2);
        var samples = new float[(int)(SampleRate * 0.4f)];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / SampleRate;
            for (int k = 0; k < pitches.Length; k++)
                samples[i] += Wave(pitches[k], t) * Mathf.Exp(-t * (12 + k * 7)) * 0.4f / (k + 1);
            samples[i] += ((float)random.NextDouble() * 2 - 1) * Mathf.Exp(-t * 120f) * 0.5f;
            samples[i] *= Edges(i, samples.Length);
        }
        return samples;
    }

    /// Something heavy set down: a falling low note, a scuff and a little rattle.
    static float[] ThudSamples()
    {
        var random = new System.Random(3);
        var samples = new float[(int)(SampleRate * 0.45f)];
        float turn = 0, scuff = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / SampleRate;
            turn += (75f + 110f * Mathf.Exp(-t * 28f)) / SampleRate;
            scuff += ((float)random.NextDouble() * 2 - 1 - scuff) * 0.2f;
            samples[i] = Wave(1, turn) * Mathf.Exp(-t * 11f)
                + scuff * Mathf.Exp(-t * 35f) * 1.2f
                + Wave(410, t) * Mathf.Exp(-t * 30f) * 0.25f;
            samples[i] *= Edges(i, samples.Length);
        }
        return samples;
    }

    /// Fades the very start and end of a sound, because a sudden edge makes a pop.
    static float Edges(int i, int length)
    {
        return Mathf.Clamp01(i / (SampleRate * 0.002f)) * Mathf.Clamp01((length - 1 - i) / (SampleRate * 0.02f));
    }

    // ---------- Building the robot and the demo ----------

    static readonly Color Rust = new Color(0.45f, 0.22f, 0.11f);
    static readonly Color Steel = new Color(0.42f, 0.41f, 0.38f);
    static readonly Color OldYellow = new Color(0.72f, 0.52f, 0.16f);
    static readonly Color OldGreen = new Color(0.36f, 0.43f, 0.33f);
    static readonly Color OldRed = new Color(0.52f, 0.2f, 0.15f);
    static readonly Color Grime = new Color(0.17f, 0.15f, 0.13f);
    static readonly Color Dust = new Color(0.66f, 0.57f, 0.43f);

    void BuildRobot()
    {
        const PrimitiveType Box = PrimitiveType.Cube, Ball = PrimitiveType.Sphere, Tube = PrimitiveType.Cylinder;
        model = Pivot("Scrap Drone", transform, Vector3.zero);

        // The body is a dented old drum with ribs and a lid that doesn't fit
        Scrap(Tube, model, 0, 0.02f, 0, 1.1f, 0.36f, 1.1f, OldYellow);
        Scrap(Tube, model, 0, 0.2f, 0, 1.16f, 0.025f, 1.16f, Rust);
        Scrap(Tube, model, 0, -0.16f, 0, 1.16f, 0.025f, 1.16f, Rust);
        Scrap(Tube, model, 0.03f, 0.4f, 0.02f, 1.18f, 0.035f, 1.18f, Steel, 4, 0, -3);
        Scrap(Tube, model, 0, -0.36f, 0, 0.9f, 0.05f, 0.9f, Grime);

        // Patches bolted over the holes
        Patch(-38, 0.05f, 0.42f, 0.4f, OldGreen, 7);
        Patch(48, -0.02f, 0.36f, 0.5f, Steel, -9);
        Patch(125, 0.05f, 0.5f, 0.36f, OldRed, 5);
        Patch(215, 0, 0.44f, 0.44f, Rust, -6);

        // One big working eye, and a small one that died long ago
        Scrap(Tube, model, -0.06f, 0.06f, -0.56f, 0.5f, 0.13f, 0.5f, Steel, 90, 0, 0);
        Scrap(Tube, model, -0.06f, 0.06f, -0.68f, 0.56f, 0.03f, 0.56f, Rust, 90, 0, 0);
        Scrap(Ball, model, -0.06f, 0.06f, -0.67f, 0.42f, 0.42f, 0.16f, Grime);
        eye = Part(Ball, model, new Vector3(-0.06f, 0.06f, -0.73f), new Vector3(0.2f, 0.2f, 0.09f), Color.white)
            .GetComponent<Renderer>().material;
        Scrap(Tube, model, 0.3f, 0.2f, -0.52f, 0.2f, 0.06f, 0.2f, Rust, 90, 0, -12);
        Scrap(Ball, model, 0.31f, 0.2f, -0.575f, 0.14f, 0.14f, 0.05f, Grime);
        // A drooping metal eyebrow
        Scrap(Box, model, -0.06f, 0.33f, -0.7f, 0.62f, 0.04f, 0.2f, OldRed, 18, 0, 9);

        // Junk on top: a battery held on by straps, a bent aerial and an exhaust
        Scrap(Box, model, 0.12f, 0.53f, 0.08f, 0.5f, 0.24f, 0.36f, OldGreen, 0, 14, -3);
        Scrap(Box, model, 0.02f, 0.54f, 0.1f, 0.06f, 0.27f, 0.39f, Grime, 0, 14, -3);
        Scrap(Box, model, 0.24f, 0.53f, 0.05f, 0.06f, 0.27f, 0.39f, Grime, 0, 14, -3);
        Scrap(Tube, model, -0.32f, 0.62f, 0.1f, 0.03f, 0.22f, 0.03f, Steel, 0, 0, 8);
        Scrap(Tube, model, -0.45f, 0.95f, 0.1f, 0.025f, 0.17f, 0.025f, Steel, 0, 0, 42);
        Scrap(Ball, model, -0.57f, 1.08f, 0.1f, 0.08f, 0.08f, 0.08f, OldRed);
        Scrap(Tube, model, 0.2f, 0.25f, 0.62f, 0.17f, 0.3f, 0.17f, Rust, -14, 0, 0);
        exhaust = Pivot("Exhaust", model, new Vector3(0.2f, 0.58f, 0.55f));
        Scrap(Tube, exhaust, 0, 0, 0, 0.23f, 0.04f, 0.23f, Grime, -14, 0, 0);

        // Four arms from four different machines
        Color[] arms = { Steel, OldRed, OldYellow, OldGreen };
        Color[] motors = { Rust, Steel, OldGreen, OldRed };
        float[] droop = { 0, 5, -3, 7 };
        for (int i = 0; i < 4; i++)
        {
            Transform arm = Pivot("Arm", model, new Vector3(0, 0.1f, 0));
            arm.localRotation = Quaternion.Euler(droop[i], 45 + i * 90, 0);
            if (i % 2 == 0) Scrap(Box, arm, 0, 0, 0.78f, 0.13f, 0.1f, 0.72f, arms[i]);
            else Scrap(Tube, arm, 0, 0, 0.78f, 0.11f, 0.36f, 0.11f, arms[i], 90, 0, 0);
            Scrap(Box, arm, 0, 0.01f, 0.62f, 0.19f, 0.15f, 0.12f, Rust, 0, 6, 0);
            Scrap(Tube, arm, 0, 0.05f, 1.12f, 0.27f, 0.15f, 0.27f, motors[i]);
            Scrap(Tube, arm, 0, 0.22f, 1.12f, 0.07f, 0.06f, 0.07f, Grime);

            Transform prop = Pivot("Propeller", arm, new Vector3(0, 0.27f, 1.12f));
            // One blade snapped off, and nobody replaced it
            if (i == 2) Scrap(Box, prop, 0.2f, 0, 0, 0.4f, 0.025f, 0.11f, Steel, 8, 0, 0);
            else Scrap(Box, prop, 0, 0, 0, 0.88f, 0.025f, 0.11f, i == 1 ? OldRed : Steel, 6, 0, i == 3 ? 4 : 0);
            props.Add(prop);

            // Two blade guards are left, both with pieces missing
            if (i == 1 || i == 3)
                for (int k = 0; k < (i == 1 ? 10 : 7); k++)
                {
                    Transform piece = Pivot("Guard", arm, new Vector3(0, 0.2f, 1.12f));
                    piece.localRotation = Quaternion.Euler(0, k * 30 + i * 40, 0);
                    Scrap(Box, piece, 0, 0, 0.5f, 0.28f, 0.07f, 0.03f, k % 4 == 1 ? Steel : Rust);
                }

            Transform mount = Pivot("Claw", model, new Vector3(0, -clawLength + 0.1f, 0));
            mount.localRotation = Quaternion.Euler(0, i * 90, 0);
            Transform finger = Pivot("Finger", mount, Vector3.zero);
            Color metal = i == 1 ? OldYellow : i == 2 ? Steel : Rust;
            Scrap(Box, finger, 0, 0, 0.27f, 0.1f, 0.07f, 0.54f, metal);
            Scrap(Box, finger, 0, -0.2f, 0.53f, 0.1f, 0.42f, 0.06f, metal);
            Scrap(Ball, finger, 0, 0, 0.53f, 0.13f, 0.13f, 0.13f, Grime);
            fingers.Add(finger);
        }
        Scrap(Tube, model, 0, -clawLength / 2 - 0.1f, 0, 0.2f, clawLength / 4, 0.2f, Grime);

        // Loose cables hanging underneath
        Scrap(Tube, model, 0.33f, -0.5f, -0.22f, 0.035f, 0.17f, 0.035f, Grime, 8, 0, 10);
        Scrap(Tube, model, -0.36f, -0.46f, 0.12f, 0.035f, 0.13f, 0.035f, OldRed, -6, 0, -14);

        for (int i = 0; i < 24 && dusty; i++)
        {
            Transform puff = Part(Ball, null, transform.position, Vector3.zero, Dust).transform;
            puff.name = "Dust";
            puff.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            puffs.Add(puff);
            puffAges.Add(99);
            puffDrift.Add(Vector3.zero);
        }
    }

    /// A plate bolted to the side of the drum, at an angle around it.
    void Patch(float angle, float y, float width, float height, Color color, float crooked)
    {
        Transform side = Pivot("Patch", model, new Vector3(0, y, 0));
        side.localRotation = Quaternion.Euler(0, angle + 180, 0);
        Transform plate = Pivot("Plate", side, new Vector3(0, 0, 0.53f));
        plate.localRotation = Quaternion.Euler(0, 0, crooked);
        Scrap(PrimitiveType.Cube, plate, 0, 0, 0, width, height, 0.06f, color);
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                Scrap(PrimitiveType.Sphere, plate, x * (width / 2 - 0.05f), z * (height / 2 - 0.05f), 0.035f,
                    0.055f, 0.055f, 0.04f, Grime);
    }

    /// A worn piece of the drone. Its paint is drawn in code, so no image files are needed.
    void Scrap(PrimitiveType type, Transform parent, float x, float y, float z,
        float width, float height, float depth, Color color, float turnX = 0, float turnY = 0, float turnZ = 0)
    {
        GameObject g = Part(type, parent, new Vector3(x, y, z), new Vector3(width, height, depth), Color.white);
        g.transform.localRotation = Quaternion.Euler(turnX, turnY, turnZ);
        Material m = g.GetComponent<Renderer>().material;
        m.mainTexture = WornPaint(color);
        // Old metal is dull. The name depends on the render pipeline
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.08f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.08f);
    }

    /// Paint in this color with rust showing through, scratches and a layer of dust.
    Texture2D WornPaint(Color color)
    {
        const int Size = 64, Kinds = 3;
        string key = color.ToString() + (paintCount++ % Kinds);
        Texture2D paint;
        if (paints.TryGetValue(key, out paint)) return paint;

        paint = new Texture2D(Size, Size);
        float seed = 10 + paints.Count * 17.3f;
        var pixels = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float big = Mathf.PerlinNoise(seed + x * 0.07f, seed + y * 0.07f);
                float small = Mathf.PerlinNoise(seed + x * 0.31f, seed * 2 + y * 0.31f);
                float streak = Mathf.PerlinNoise(seed * 3 + x * 0.45f, seed + y * 0.04f);

                float rust = Mathf.Clamp01((big * 0.7f + small * 0.45f - 0.56f) * 7f);
                Color c = Color.Lerp(color, Rust * (0.6f + small * 0.8f), rust * 0.9f);
                c = Color.Lerp(c, Grime, Mathf.Clamp01((streak - 0.62f) * 3f) * 0.7f);
                c = Color.Lerp(c, Dust, 0.24f + 0.4f * Mathf.Clamp01(1.3f - big * 1.6f - small * 0.4f));
                c.a = 1;
                pixels[y * Size + x] = c;
            }
        paint.SetPixels(pixels);
        paint.Apply();
        paints[key] = paint;
        return paint;
    }

    void OnDestroy()
    {
        if (pickupBox != null) Destroy(pickupBox.gameObject);
        if (dropBox != null) Destroy(dropBox.gameObject);
        foreach (Texture2D paint in paints.Values) Destroy(paint);
        foreach (AudioClip clip in madeClips) Destroy(clip);
        foreach (Transform puff in puffs) if (puff != null) Destroy(puff.gameObject);
    }

    void BuildDemo()
    {
        GameObject floor = Shape(PrimitiveType.Cube, null, new Vector3(0, -0.5f, 0), new Vector3(60, 1, 60),
            new Color(0.35f, 0.68f, 0.66f));
        floor.name = "Demo Floor";
        pickupArea = DemoArea("Pickup Area", -5.5f, new Color(1f, 0.75f, 0.2f));
        dropArea = DemoArea("Drop Area", 5.5f, new Color(1f, 0.48f, 0.35f));

        PrimitiveType[] shapes = { PrimitiveType.Cube, PrimitiveType.Cylinder };
        int side = Mathf.Max(1, Mathf.FloorToInt(Mathf.Min(areaSize.x, areaSize.y) / slotSpacing));
        var spots = new List<int>();
        for (int i = 0; i < side * side; i++) spots.Add(i);

        for (int i = 0; i < demoObjects && spots.Count > 0; i++)
        {
            int pick = Random.Range(0, spots.Count);
            int spot = spots[pick];
            spots.RemoveAt(pick);
            PrimitiveType shape = shapes[Random.Range(0, shapes.Length)];
            float s = Random.Range(0.5f, 0.7f);
            // Unity's cylinder is 2 units tall, so halve its height
            Vector3 size = new Vector3(s, shape == PrimitiveType.Cylinder ? s / 2 : s, s);
            Vector3 place = pickupArea.position + new Vector3((spot % side - (side - 1) / 2f) * slotSpacing,
                s / 2 + 0.02f, (spot / side - (side - 1) / 2f) * slotSpacing);
            GameObject thing = Shape(shape, null, place, size, Color.HSVToRGB(Random.value, 0.65f, 0.85f));
            thing.name = "Object " + (i + 1);
            thing.AddComponent<Rigidbody>();
            thing.AddComponent<BuildMaterial>().kind = pickUpKind;
        }

        if (Camera.main != null)
        {
            Camera.main.transform.position = new Vector3(0, 11, -17);
            Camera.main.transform.LookAt(new Vector3(0, 1.2f, 0));
        }
        Physics.SyncTransforms();
    }

    /// Makes a drop area where the robot starts, moved sideways if there are objects there.
    void MakeDropArea()
    {
        dropArea = Pivot("Drop Area (automatic)", null, transform.position);
        madeDropArea = true;
        Debug.Log("Flying robot: No drop area found, so I made one. To use your own, name it \"Drop Area\".", this);
        Physics.SyncTransforms();
        for (int tries = 0; tries < 20; tries++)
        {
            bool clear = pickupArea == null || !Inside(pickupArea, dropArea.position);
            foreach (BuildMaterial m in AllOfKind())
                if (Inside(dropArea, BoundsOf(m).center)) clear = false;
            if (clear) break;
            dropArea.position += Vector3.right * (areaSize.x + 1);
            zones.Clear();
        }

        // Stand it on whatever floor is below
        float best = float.MinValue;
        foreach (RaycastHit hit in Physics.RaycastAll(dropArea.position + Vector3.up * 2, Vector3.down, 200f))
            if (!hit.collider.isTrigger && !hit.collider.transform.IsChildOf(transform)) best = Mathf.Max(best, hit.point.y);
        if (best > float.MinValue) dropArea.position = new Vector3(dropArea.position.x, best, dropArea.position.z);
        Part(PrimitiveType.Cube, dropArea, Vector3.up * 0.01f, new Vector3(areaSize.x, 0.02f, areaSize.y),
            new Color(1f, 0.48f, 0.35f));
        zones.Clear();
    }

    Transform DemoArea(string label, float x, Color color)
    {
        Transform area = Pivot(label, null, new Vector3(x, 0.1f, 0));
        Shape(PrimitiveType.Cube, area, new Vector3(0, -0.05f, 0), new Vector3(areaSize.x, 0.1f, areaSize.y), color);
        return area;
    }

    static Transform Pivot(string label, Transform parent, Vector3 position)
    {
        Transform t = new GameObject(label).transform;
        t.SetParent(parent, false);
        t.localPosition = position;
        return t;
    }

    static GameObject Shape(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Color color)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = position;
        g.transform.localScale = scale;
        if (type == PrimitiveType.Cylinder && parent == null)
        {
            // A flat-bottomed collider, so that cylinders stand up
            Destroy(g.GetComponent<Collider>());
            g.AddComponent<BoxCollider>();
        }
        g.GetComponent<Renderer>().material.color = color;
        return g;
    }

    /// A piece of the robot, with no collider so that it never knocks anything over.
    static GameObject Part(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Color color)
    {
        GameObject g = Shape(type, parent, position, scale, color);
        Collider c = g.GetComponent<Collider>();
        c.enabled = false;
        Destroy(c);
        return g;
    }

    /// Outlines both areas in the Scene view.
    void OnDrawGizmos()
    {
        if (setAreas)
        {
            DrawBox(pickupPosition, pickupSize, Color.yellow);
            DrawBox(dropPosition, dropSize, Color.red);
            return;
        }
        DrawArea(pickupArea, Color.yellow);
        DrawArea(dropArea, Color.red);
    }

    static void DrawBox(Vector3 position, Vector2 size, Color color)
    {
        size = BoxSize(size);
        Gizmos.color = color;
        Gizmos.DrawWireCube(position + Vector3.up * 0.5f, new Vector3(size.x, 1, size.y));
    }

    void DrawArea(Transform area, Color color)
    {
        if (area == null) return;
        Gizmos.color = color;
        if (!Application.isPlaying) zones.Clear();
        Zone zone = ZoneOf(area);
        Gizmos.matrix = Matrix4x4.TRS(zone.center, zone.rotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.up * 0.5f, new Vector3(zone.size.x, 1, zone.size.y));
        Gizmos.matrix = Matrix4x4.identity;
    }
}

#if UNITY_EDITOR
/// Lets you drag the two areas in the Scene view while the robot is selected.
[UnityEditor.CustomEditor(typeof(FlyingRobot)), UnityEditor.CanEditMultipleObjects]
public class FlyingRobotEditor : UnityEditor.Editor
{
    readonly UnityEditor.IMGUI.Controls.BoxBoundsHandle pickupEdges = new UnityEditor.IMGUI.Controls.BoxBoundsHandle();
    readonly UnityEditor.IMGUI.Controls.BoxBoundsHandle dropEdges = new UnityEditor.IMGUI.Controls.BoxBoundsHandle();

    void OnSceneGUI()
    {
        FlyingRobot robot = (FlyingRobot)target;
        if (!robot.setAreas) return;
        Edit(robot, pickupEdges, "Pickup", Color.yellow, ref robot.pickupPosition, ref robot.pickupSize);
        Edit(robot, dropEdges, "Drop", Color.red, ref robot.dropPosition, ref robot.dropSize);
    }

    /// Arrows move the box, and the dots on its edges resize it.
    static void Edit(FlyingRobot robot, UnityEditor.IMGUI.Controls.BoxBoundsHandle edges, string label, Color color,
        ref Vector3 position, ref Vector2 size)
    {
        UnityEditor.Handles.Label(position + Vector3.up * 1.5f, label);

        UnityEditor.EditorGUI.BeginChangeCheck();
        Vector3 moved = UnityEditor.Handles.PositionHandle(position, Quaternion.identity);
        if (UnityEditor.EditorGUI.EndChangeCheck())
        {
            UnityEditor.Undo.RecordObject(robot, "Move " + label + " Area");
            position = moved;
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(robot);
        }

        edges.axes = UnityEditor.IMGUI.Controls.PrimitiveBoundsHandle.Axes.X | UnityEditor.IMGUI.Controls.PrimitiveBoundsHandle.Axes.Z;
        edges.SetColor(color);
        edges.center = position;
        edges.size = new Vector3(size.x, 0, size.y);
        UnityEditor.EditorGUI.BeginChangeCheck();
        edges.DrawHandle();
        if (UnityEditor.EditorGUI.EndChangeCheck())
        {
            UnityEditor.Undo.RecordObject(robot, "Resize " + label + " Area");
            position = new Vector3(edges.center.x, position.y, edges.center.z);
            size = new Vector2(Mathf.Max(0.5f, edges.size.x), Mathf.Max(0.5f, edges.size.z));
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(robot);
        }
    }
}
#endif