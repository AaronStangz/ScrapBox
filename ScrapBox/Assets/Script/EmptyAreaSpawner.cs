using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// When there is no item in the area for a set time, spawns a random number of
/// objects, each picked at random from a list, at random places in it with random rotations.
/// Keeps waiting and spawning for as long as it is in the scene.
/// Terrain, the spawner itself and anything tagged "Player" are not counted as items.
/// </summary>
public class EmptyAreaSpawner : MonoBehaviour
{
    [Tooltip("Objects to choose from. Each spawn picks one at random. Add one twice to make it more common.")]
    [SerializeField] private List<GameObject> prefabs = new List<GameObject>();

    [Tooltip("Fewest objects to spawn each time.")]
    [SerializeField, Min(1)] private int minAmount = 1;

    [Tooltip("Most objects to spawn each time.")]
    [SerializeField, Min(1)] private int maxAmount = 5;

    [Tooltip("Smallest distance in metres between spawned objects. If they don't all fit, fewer spawn.")]
    [SerializeField, Min(0f)] private float minSpacing = 1f;

    [Tooltip("Off = turn left/right only, so objects stay upright. On = tilt in every direction.")]
    [SerializeField] private bool tiltInAllDirections = false;

    [Tooltip("Raises objects above the ground, or sinks them if negative.")]
    [SerializeField] private float heightOffset = 0f;

    [Header("Spawn area (blue box): where objects can appear")]
    [Tooltip("Size in metres. You can also drag the dots on the blue box in the Scene view.")]
    [SerializeField] private Vector3 spawnAreaSize = new Vector3(10f, 5f, 10f);

    [Tooltip("Moves the blue box away from this object. 0, 0, 0 = centred on it.")]
    [SerializeField] private Vector3 spawnAreaCenter = Vector3.zero;

    [Header("Check area (green box): must be empty before spawning")]
    [Tooltip("Size in metres. You can also drag the dots on the green box in the Scene view.")]
    [SerializeField] private Vector3 areaSize = new Vector3(10f, 5f, 10f);

    [Tooltip("Moves the green box away from this object. 0, 0, 0 = centred on it.")]
    [SerializeField] private Vector3 areaCenter = Vector3.zero;

    [Header("Timing and detection")]
    [Tooltip("Seconds the area must stay empty before spawning.")]
    [SerializeField, Min(0f)] private float emptyTime = 10f;

    [Tooltip("Optional. Leave on Everything unless something that isn't an item blocks the spawn.")]
    [SerializeField] private LayerMask countedLayers = ~0;

    [Tooltip("Read only. Shows what the spawner is doing in Play mode.")]
    [SerializeField] private string status = "";

    private const float CheckInterval = 0.25f;
    private const float GroundSearchDistance = 1000f;
    private const int PlacementTries = 20;

    private readonly List<GameObject> spawned = new List<GameObject>();
    private float emptySince;
    private float nextCheckTime;

    private Vector3 CheckCenter => transform.position + transform.rotation * areaCenter;
    private Vector3 SpawnCenter => transform.position + transform.rotation * spawnAreaCenter;

    private void OnValidate()
    {
        areaSize = Vector3.Max(areaSize, Vector3.one * 0.1f);
        spawnAreaSize = Vector3.Max(spawnAreaSize, Vector3.one * 0.1f);
    }

    private void OnEnable()
    {
        emptySince = Time.time;
        nextCheckTime = Time.time;
    }

    private void Update()
    {
        if (Time.time < nextCheckTime) return;
        nextCheckTime = Time.time + CheckInterval;

        if (!prefabs.Exists(p => p != null))
        {
            status = "Waiting: add an object to Prefabs";
            emptySince = Time.time;
            return;
        }

        GameObject item = FindItemInArea();
        if (item != null)
        {
            status = "Waiting: found " + item.name;
            emptySince = Time.time;
            return;
        }

        float timeLeft = emptyTime - (Time.time - emptySince);
        if (timeLeft > 0f)
        {
            status = "Empty: spawning in " + Mathf.CeilToInt(timeLeft) + "s";
            return;
        }

        int count = SpawnGroup();
        emptySince = Time.time;
        status = "Spawned " + count + (count == 1 ? " object" : " objects");
    }

    private int SpawnGroup()
    {
        // The int version of Random.Range never returns its upper value, hence the + 1.
        int amount = Random.Range(minAmount, Mathf.Max(minAmount, maxAmount) + 1);

        // Skip empty slots in the list.
        List<GameObject> choices = prefabs.FindAll(p => p != null);

        // Choose every position first, so new objects are not mistaken for the ground.
        List<Vector3> positions = new List<Vector3>();
        for (int i = 0; i < amount; i++)
            if (TryPickPosition(positions, out Vector3 position)) positions.Add(position);

        foreach (Vector3 position in positions)
        {
            GameObject prefab = choices[Random.Range(0, choices.Count)];
            Quaternion rotation = tiltInAllDirections
                ? Random.rotation
                : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * prefab.transform.rotation;

            GameObject instance = Instantiate(prefab, position, rotation);
            RestOnGround(instance, position.y);
            spawned.Add(instance);
        }

        return positions.Count;
    }

    private bool TryPickPosition(List<Vector3> taken, out Vector3 position)
    {
        position = SpawnCenter;
        for (int i = 0; i < PlacementTries; i++)
        {
            Vector3 local = new Vector3(
                Random.Range(-0.5f, 0.5f) * spawnAreaSize.x,
                0f,
                Random.Range(-0.5f, 0.5f) * spawnAreaSize.z);
            position = PlaceOnGround(SpawnCenter + transform.rotation * local);

            bool tooClose = false;
            foreach (Vector3 other in taken)
                if ((other - position).sqrMagnitude < minSpacing * minSpacing) tooClose = true;

            if (!tooClose) return true;
        }
        return false;
    }

    // Finds the first surface below the top of the spawn area. Keeps the original height if there is none.
    private Vector3 PlaceOnGround(Vector3 position)
    {
        Vector3 start = position + Vector3.up * (spawnAreaSize.y * 0.5f);
        RaycastHit[] hits = Physics.RaycastAll(start, Vector3.down, GroundSearchDistance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;
        foreach (RaycastHit hit in hits)
        {
            if (IsPlayer(hit.collider) || hit.transform.IsChildOf(transform) && !(hit.collider is TerrainCollider)) continue;
            if (hit.distance >= nearest) continue;
            nearest = hit.distance;
            position = hit.point;
        }
        return position;
    }

    // Moves the object so its lowest visible point touches the ground, wherever its pivot is.
    private void RestOnGround(GameObject instance, float groundY)
    {
        float lift = heightOffset;
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            float lowest = float.MaxValue;
            foreach (Renderer rend in renderers) lowest = Mathf.Min(lowest, rend.bounds.min.y);
            lift += groundY - lowest;
        }
        instance.transform.position += Vector3.up * lift;
    }

    private static bool IsPlayer(Collider c)
    {
        return c.CompareTag("Player") || c.transform.root.CompareTag("Player");
    }

    private GameObject FindItemInArea()
    {
        // Objects this spawner made are tracked directly, so they don't need a collider or a layer.
        // They count in either box, otherwise groups would pile up when the boxes don't overlap.
        spawned.RemoveAll(o => o == null);
        foreach (GameObject o in spawned)
            if (o.activeInHierarchy
                && (IsInBox(o.transform.position, CheckCenter, areaSize)
                    || IsInBox(o.transform.position, SpawnCenter, spawnAreaSize))) return o;

        // Everything else is found by its collider.
        Collider[] hits = Physics.OverlapBox(CheckCenter, areaSize * 0.5f, transform.rotation,
            countedLayers, QueryTriggerInteraction.Collide);

        foreach (Collider hit in hits)
        {
            if (hit is TerrainCollider) continue;
            if (hit.transform.IsChildOf(transform)) continue;
            if (IsPlayer(hit)) continue;
            return hit.gameObject;
        }

        return null;
    }

    // Height is ignored, so an object on a slope or below the box still counts.
    private bool IsInBox(Vector3 position, Vector3 center, Vector3 size)
    {
        Vector3 local = Quaternion.Inverse(transform.rotation) * (position - center);
        return Mathf.Abs(local.x) <= size.x * 0.5f
            && Mathf.Abs(local.z) <= size.z * 0.5f;
    }

    // Blue = where objects can spawn. Green = where items are checked for.
    private void OnDrawGizmos()
    {
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(areaCenter, areaSize);
        Gizmos.color = new Color(0.2f, 0.6f, 1f);
        Gizmos.DrawWireCube(spawnAreaCenter, spawnAreaSize);
    }

#if UNITY_EDITOR
    // Adds draggable dots to both boxes while the spawner is selected.
    [UnityEditor.CustomEditor(typeof(EmptyAreaSpawner))]
    private class AreaEditor : UnityEditor.Editor
    {
        private readonly UnityEditor.IMGUI.Controls.BoxBoundsHandle checkBox =
            new UnityEditor.IMGUI.Controls.BoxBoundsHandle();
        private readonly UnityEditor.IMGUI.Controls.BoxBoundsHandle spawnBox =
            new UnityEditor.IMGUI.Controls.BoxBoundsHandle();

        private void OnSceneGUI()
        {
            EmptyAreaSpawner spawner = (EmptyAreaSpawner)target;
            DrawBox(spawner, checkBox, Color.green, ref spawner.areaCenter, ref spawner.areaSize);
            DrawBox(spawner, spawnBox, new Color(0.2f, 0.6f, 1f), ref spawner.spawnAreaCenter, ref spawner.spawnAreaSize);
        }

        private static void DrawBox(EmptyAreaSpawner spawner, UnityEditor.IMGUI.Controls.BoxBoundsHandle box,
            Color color, ref Vector3 center, ref Vector3 size)
        {
            Matrix4x4 matrix = Matrix4x4.TRS(spawner.transform.position, spawner.transform.rotation, Vector3.one);
            using (new UnityEditor.Handles.DrawingScope(color, matrix))
            {
                box.center = center;
                box.size = size;

                UnityEditor.EditorGUI.BeginChangeCheck();
                box.DrawHandle();
                if (!UnityEditor.EditorGUI.EndChangeCheck()) return;

                UnityEditor.Undo.RecordObject(spawner, "Change Spawner Area");
                center = box.center;
                size = Vector3.Max(box.size, Vector3.one * 0.1f);
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(spawner);
            }
        }
    }
#endif
}