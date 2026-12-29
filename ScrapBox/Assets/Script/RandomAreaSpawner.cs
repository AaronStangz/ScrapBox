using System.Collections.Generic;
using UnityEngine;

/// Spawns random prefabs inside a box centred on this GameObject.
/// Move or rotate the GameObject to move or rotate the area.
public class RandomAreaSpawner : MonoBehaviour
{
    [Header("What to spawn")]
    [SerializeField] private GameObject[] prefabs;
    [SerializeField, Min(0)] private int count = 20;
    [SerializeField] private bool spawnOnStart = true;

    [Header("Area (Y = 0 keeps everything on one level)")]
    [SerializeField] private Vector3 areaSize = new Vector3(10f, 0f, 10f);

    [Header("No-spawn zones")]
    [Tooltip("Empty GameObjects used as boxes. Their position, rotation and scale set the blocked area.")]
    [SerializeField] private Transform[] noSpawnZones;

    [Header("Variation")]
    [SerializeField] private bool randomYRotation = true;
    [SerializeField, Min(0.01f)] private float minScale = 0.8f;
    [SerializeField, Min(0.01f)] private float maxScale = 1.2f;

    [Header("Spacing (0 = allow overlaps)")]
    [Tooltip("Minimum distance between the centres of spawned objects.")]
    [SerializeField, Min(0f)] private float minDistance = 1f;

    private const int MaxAttemptsPerObject = 30;
    private readonly List<GameObject> spawned = new List<GameObject>();

    private void Start()
    {
        if (spawnOnStart) Spawn();
    }

    /// Removes the previous batch and spawns a new one.
    [ContextMenu("Spawn (Play Mode)")]
    public void Spawn()
    {
        if (!Application.isPlaying) return;

        if (prefabs == null || prefabs.Length == 0)
        {
            Debug.LogWarning("RandomAreaSpawner: add at least one prefab.", this);
            return;
        }

        Clear();
        var positions = new List<Vector3>();

        for (int i = 0; i < count; i++)
        {
            if (!TryGetPosition(positions, out Vector3 position))
            {
                Debug.LogWarning($"RandomAreaSpawner: only {i} of {count} objects fit. " +
                                 "Use a bigger area, smaller no-spawn zones or a smaller Min Distance.", this);
                break;
            }

            positions.Add(position);

            GameObject prefab = prefabs[Random.Range(0, prefabs.Length)];
            if (prefab == null) continue; // empty slot in the list

            Quaternion rotation = prefab.transform.rotation;
            if (randomYRotation)
                rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * rotation;

            GameObject obj = Instantiate(prefab, position, rotation);
            obj.transform.localScale *= Random.Range(minScale, maxScale);
            spawned.Add(obj);
        }
    }

    /// Destroys everything this spawner created.
    public void Clear()
    {
        foreach (GameObject obj in spawned)
            if (obj != null) Destroy(obj);

        spawned.Clear();
    }

    private bool TryGetPosition(List<Vector3> taken, out Vector3 position)
    {
        position = default;

        for (int attempt = 0; attempt < MaxAttemptsPerObject; attempt++)
        {
            Vector3 offset = new Vector3(
                Random.Range(-0.5f, 0.5f) * areaSize.x,
                Random.Range(-0.5f, 0.5f) * areaSize.y,
                Random.Range(-0.5f, 0.5f) * areaSize.z);

            position = transform.position + transform.rotation * offset;
            if (!IsInNoSpawnZone(position) && IsFarEnough(position, taken)) return true;
        }

        return false;
    }

    private bool IsInNoSpawnZone(Vector3 position)
    {
        if (noSpawnZones == null) return false;

        foreach (Transform zone in noSpawnZones)
        {
            if (zone == null || !zone.gameObject.activeInHierarchy) continue;

            // In the zone's local space, the box always runs from -0.5 to 0.5.
            Vector3 local = zone.InverseTransformPoint(position);
            if (Mathf.Abs(local.x) <= 0.5f &&
                Mathf.Abs(local.y) <= 0.5f &&
                Mathf.Abs(local.z) <= 0.5f) return true;
        }

        return false;
    }

    private bool IsFarEnough(Vector3 position, List<Vector3> taken)
    {
        foreach (Vector3 other in taken)
            if ((position - other).sqrMagnitude < minDistance * minDistance) return false;

        return true;
    }

    // Scene view: green = spawn area (when selected), red = no-spawn zones (always).
    private void OnDrawGizmos()
    {
        if (noSpawnZones == null) return;

        Gizmos.color = Color.red;
        foreach (Transform zone in noSpawnZones)
        {
            if (zone == null || !zone.gameObject.activeInHierarchy) continue;
            Gizmos.matrix = zone.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, areaSize);
    }
}