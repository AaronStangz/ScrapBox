using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// Put this on the root of the BLUEPRINT prefab (the one you spawn).
/// It is see-through and slides along the ground, following the center of the screen.
/// Scroll wheel turns it, left click swaps it for "Object To Place", right click cancels it.
public class BlueprintPlacement : MonoBehaviour
{
    [Header("Placement")]
    [Tooltip("The real object that appears when you left click. It should not have this script on it.")]
    [SerializeField] private GameObject objectToPlace;
    [SerializeField] private float maxDistance = 10f;
    [Tooltip("Degrees turned per scroll step. Use a negative number to reverse the direction.")]
    [SerializeField] private float rotationStep = 15f;

    [Header("Ground")]
    [Tooltip("Layers that count as ground or walls. Leave out the player's layer.")]
    [SerializeField] private LayerMask groundLayers = Physics.DefaultRaycastLayers;
    [Tooltip("Can't place on these layers, or overlapping anything on them.")]
    [SerializeField] private LayerMask blockedLayers = 0;
    [Tooltip("Surfaces steeper than this count as walls, not ground.")]
    [SerializeField, Range(0f, 89f)] private float maxGroundAngle = 45f;
    [Tooltip("How far below the aim point to look for ground.")]
    [SerializeField] private float maxDropDistance = 50f;
    [Tooltip("Tilt to match slopes. Off keeps the object upright.")]
    [SerializeField] private bool tiltWithGround = false;
    [Tooltip("Fine-tune the height. Negative lowers the object, positive raises it.")]
    [SerializeField] private float heightOffset = 0f;

    [Header("Look")]
    [SerializeField] private Color validColor = new Color(0.2f, 0.6f, 1f, 0.4f);
    [SerializeField] private Color invalidColor = new Color(1f, 0.2f, 0.2f, 0.4f);
    [Tooltip("Optional. Leave empty to use a simple transparent material.")]
    [SerializeField] private Material blueprintMaterial;

    private Material ghostMaterial;
    private Camera cam;
    private Quaternion baseRotation;
    private Quaternion tilt = Quaternion.identity;
    private Quaternion turn = Quaternion.identity;
    private Vector3 groundPoint;
    private Vector3 bottomOffset;
    private Vector3 extents;
    private bool canPlace;
    private int spawnFrame;

    private static int activeCount;

    /// True while any blueprint is being placed. Other scripts can check this to ignore input.
    public static bool IsPlacing => activeCount > 0;

    private void OnEnable() => activeCount++;
    private void OnDisable() => activeCount--;

    private void Awake()
    {
        spawnFrame = Time.frameCount;
        cam = Camera.main;
        BecomeBlueprint();

        if (objectToPlace == null)
            Debug.LogError("BlueprintPlacement: assign 'Object To Place' in the Inspector.", this);
    }

    // Runs in Start so any rotation or scale set by your spawn code is included.
    private void Start()
    {
        // Keep only the left/right turn from the spawn rotation. Spawning with the camera's
        // rotation would otherwise make the object lean forward when you look down.
        Quaternion prefabRotation = objectToPlace != null ? objectToPlace.transform.rotation : Quaternion.identity;
        Quaternion upright = Quaternion.Inverse(YawOnly(prefabRotation)) * prefabRotation;
        baseRotation = YawOnly(transform.rotation) * upright;

        transform.rotation = baseRotation; // Must be set before measuring.
        bottomOffset = GetBottomOffset(gameObject, out extents);
    }

    private static Quaternion YawOnly(Quaternion rotation)
    {
        Vector3 forward = rotation * Vector3.forward;
        forward.y = 0f;
        return forward.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(forward, Vector3.up)
            : Quaternion.identity;
    }

    // LateUpdate runs after the camera has moved, so the blueprint doesn't jitter.
    private void LateUpdate()
    {
        if (cam == null)
        {
            cam = Camera.main;
            if (cam == null) return; // Your camera needs the "MainCamera" tag.
        }

        float scroll = ScrollAmount();
        if (scroll != 0f)
            turn = Quaternion.AngleAxis(Mathf.Sign(scroll) * rotationStep, Vector3.up) * turn;

        FollowGround();

        // Ignore the click that spawned this object.
        if (Time.frameCount <= spawnFrame) return;

        if (RightClicked())
            Destroy(gameObject);
        else if (LeftClicked() && canPlace)
            Place();
    }

    private void FollowGround()
    {
        bool onGround = FindGround(out groundPoint, out Vector3 normal, out int groundLayer);

        tilt = onGround && tiltWithGround
            ? Quaternion.FromToRotation(Vector3.up, normal)
            : Quaternion.identity;

        transform.SetPositionAndRotation(groundPoint + tilt * (turn * bottomOffset + Vector3.up * heightOffset), tilt * turn * baseRotation);

        canPlace = onGround
            && objectToPlace != null
            && !IsBlockedLayer(groundLayer)
            && !OverlapsBlockedLayer();
        SetGhostColor(canPlace ? validColor : invalidColor);
    }

    private bool FindGround(out Vector3 point, out Vector3 normal, out int layer)
    {
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 dropFrom;

        // Blocked layers are included so the blueprint lands on them and turns red,
        // instead of passing through to whatever is behind.
        int mask = groundLayers.value | blockedLayers.value;

        if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, mask, QueryTriggerInteraction.Ignore))
        {
            if (IsGround(hit.normal))
            {
                point = hit.point;
                normal = hit.normal;
                layer = hit.collider.gameObject.layer;
                return true;
            }

            // Aiming at a wall: step back so the object fits in front of it, then drop down.
            Vector3 n = hit.normal;
            Vector3 side = Quaternion.Inverse(turn) * n; // Account for the scroll wheel turn.
            float push = Mathf.Abs(side.x) * extents.x + Mathf.Abs(side.z) * extents.z;
            dropFrom = hit.point + n * 0.05f + new Vector3(n.x, 0f, n.z) * push;
        }
        else
        {
            // Aiming at the sky or past the max distance: drop down from there.
            dropFrom = ray.GetPoint(maxDistance);
        }

        if (Physics.Raycast(dropFrom, Vector3.down, out hit, maxDropDistance, mask, QueryTriggerInteraction.Ignore)
            && IsGround(hit.normal))
        {
            point = hit.point;
            normal = hit.normal;
            layer = hit.collider.gameObject.layer;
            return true;
        }

        point = dropFrom;
        normal = Vector3.up;
        layer = 0;
        return false;
    }

    private bool IsBlockedLayer(int layer)
    {
        return (blockedLayers.value & (1 << layer)) != 0;
    }

    private bool OverlapsBlockedLayer()
    {
        if (blockedLayers.value == 0) return false;

        // A box around the blueprint, slightly smaller so just touching doesn't count.
        // Triggers count too, so a trigger collider can be used as a no-build zone.
        Vector3 center = groundPoint + tilt * (Vector3.up * (extents.y + heightOffset));
        return Physics.CheckBox(center, extents * 0.95f, tilt * turn, blockedLayers, QueryTriggerInteraction.Collide);
    }

    private bool IsGround(Vector3 normal)
    {
        return Vector3.Angle(normal, Vector3.up) <= maxGroundAngle;
    }

    private void Place()
    {
        // Measure the real object itself, since its size and pivot can differ from the blueprint's.
        GameObject placed = Instantiate(objectToPlace, groundPoint, baseRotation);
        Vector3 offset = GetBottomOffset(placed, out _);
        placed.transform.SetPositionAndRotation(groundPoint + tilt * (turn * offset + Vector3.up * heightOffset), tilt * turn * baseRotation);

        Destroy(gameObject);
    }

    // The offset from the bottom center of the object's visible shape to its pivot.
    private static Vector3 GetBottomOffset(GameObject obj, out Vector3 size)
    {
        Bounds bounds = new Bounds(obj.transform.position, Vector3.zero);
        bool hasBounds = false;

        foreach (Renderer r in obj.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || !TryGetShape(r, out Bounds shape)) continue;
            if (hasBounds) bounds.Encapsulate(shape);
            else { bounds = shape; hasBounds = true; }
        }

        size = bounds.extents;
        Vector3 bottomCenter = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        return obj.transform.position - bottomCenter;
    }

    // Uses the real mesh points when possible. Renderer.bounds is often bigger than
    // the model (rotated or animated meshes), which would leave it floating.
    private static bool TryGetShape(Renderer r, out Bounds shape)
    {
        shape = r.bounds;
        Mesh mesh = null;
        Mesh baked = null;

        if (r is SkinnedMeshRenderer skinned)
        {
            if (skinned.sharedMesh == null) return false;
            if (skinned.sharedMesh.isReadable)
            {
                baked = new Mesh();
                skinned.BakeMesh(baked, true);
                mesh = baked;
            }
        }
        else if (r is MeshRenderer)
        {
            // No MeshFilter (3D text, for example): use the renderer bounds.
            if (r.TryGetComponent(out MeshFilter filter))
            {
                if (filter.sharedMesh == null) return false;
                if (filter.sharedMesh.isReadable) mesh = filter.sharedMesh;
            }
        }
        else if (!(r is SpriteRenderer))
        {
            return false; // Skip particles, trails and lines.
        }

        if (mesh != null)
        {
            Vector3[] points = mesh.vertices;
            if (points.Length > 0)
            {
                Matrix4x4 toWorld = r.transform.localToWorldMatrix;
                shape = new Bounds(toWorld.MultiplyPoint3x4(points[0]), Vector3.zero);
                for (int i = 1; i < points.Length; i++)
                    shape.Encapsulate(toWorld.MultiplyPoint3x4(points[i]));
            }
        }

        if (baked != null) Destroy(baked);
        return true;
    }

    private void BecomeBlueprint()
    {
        ghostMaterial = blueprintMaterial != null
            ? new Material(blueprintMaterial)
            : new Material(Shader.Find("Sprites/Default"));

        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            Material[] ghosts = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < ghosts.Length; i++) ghosts[i] = ghostMaterial;
            r.sharedMaterials = ghosts;
        }

        // Colliders off, so the blueprint can't block the ray or push the player.
        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = false;

        foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>())
            rb.isKinematic = true;
    }

    private void SetGhostColor(Color color)
    {
        if (ghostMaterial.HasProperty("_BaseColor")) ghostMaterial.SetColor("_BaseColor", color);
        if (ghostMaterial.HasProperty("_Color")) ghostMaterial.SetColor("_Color", color);
    }

    private void OnDestroy()
    {
        if (ghostMaterial != null) Destroy(ghostMaterial);
    }

    // Works with both the new Input System and the old Input Manager.
    private static bool LeftClicked()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    private static bool RightClicked()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(1);
#endif
    }

    private static float ScrollAmount()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
#else
        return Input.mouseScrollDelta.y;
#endif
    }
}