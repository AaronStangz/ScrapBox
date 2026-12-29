using UnityEngine;

/// <summary>
/// Slowly fades a Terrain Layer onto every part of the terrain that has none of the chosen objects on it.
/// Areas under those objects keep the terrain's original painting.
/// Runs in Play mode and restores the original painting when it is disabled.
/// </summary>
[RequireComponent(typeof(Terrain))]
public class TerrainEmptyAreaPainter : MonoBehaviour
{
    [Header("Which objects count")]
    [Tooltip("Only colliders on these layers count. Do not include the terrain's own layer.")]
    [SerializeField] private LayerMask objectLayers;

    [Header("Material for empty areas")]
    [Tooltip("Must already be in the terrain's Paint Texture layer list.")]
    [SerializeField] private TerrainLayer emptyAreaLayer;

    [Header("Detection")]
    [Tooltip("Extra space, in metres, to protect around each object.")]
    [SerializeField, Min(0f)] private float padding = 0.5f;

    [Tooltip("How far above the ground, in metres, an object still counts as being on the terrain.")]
    [SerializeField, Min(0.1f)] private float checkHeight = 3f;

    [Tooltip("Seconds between automatic updates. 0 = only at start and when Refresh() is called.")]
    [SerializeField, Min(0f)] private float updateInterval = 0f;

    [Header("Fade")]
    [Tooltip("Seconds for a full fade in or out. 0 = change at once.")]
    [SerializeField, Min(0f)] private float fadeDuration = 3f;

    [Tooltip("Seconds between fade steps. Lower is smoother but costs more.")]
    [SerializeField, Min(0f)] private float fadeStepInterval = 0.05f;

    private const float DepthBelowGround = 0.5f;

    private Terrain terrain;
    private TerrainData data;
    private float[,,] original;
    private float[,,] painted;
    private bool[,] occupied;
    private float[,] blend; // 0 = original painting, 1 = empty-area layer
    private int emptyIndex;
    private bool fading;
    private float lastFadeTime;
    private bool hasPainted;
    private bool refreshPending;
    private float nextRefreshTime;

    private void OnEnable()
    {
        terrain = GetComponent<Terrain>();
        data = terrain.terrainData;

        if (data == null)
        {
            Debug.LogError("The Terrain has no Terrain Data.", this);
            enabled = false;
            return;
        }

        int width = data.alphamapWidth;
        int height = data.alphamapHeight;
        original = GrowOverTime.GetGroundWithoutRings(data);
        painted = (float[,,])original.Clone();
        occupied = new bool[height, width];
        blend = new float[height, width];
        fading = false;
        hasPainted = false;
        refreshPending = true;
    }

    private void Update()
    {
        bool intervalElapsed = updateInterval > 0f && Time.time >= nextRefreshTime;
        if (refreshPending || intervalElapsed)
        {
            refreshPending = false;
            nextRefreshTime = Time.time + updateInterval;

            if (!ValidateSettings())
            {
                enabled = false;
                return;
            }

            FindOccupiedCells();
            if (!fading)
            {
                fading = true;
                lastFadeTime = Time.time;
            }
        }

        if (fading && Time.time - lastFadeTime >= fadeStepInterval)
        {
            float elapsed = Time.time - lastFadeTime;
            lastFadeTime = Time.time;
            StepFade(fadeDuration > 0f ? elapsed / fadeDuration : 1f);
        }
    }

    private void OnDisable()
    {
        // Terrain Data is an asset, so Play mode changes would otherwise be kept.
        if (hasPainted && data != null) Apply(original);
        hasPainted = false;
    }

    /// <summary>Call after adding, moving or removing an object. The fade starts on the next Update.</summary>
    public void Refresh()
    {
        refreshPending = true;
    }

    private bool ValidateSettings()
    {
        emptyIndex = System.Array.IndexOf(data.terrainLayers, emptyAreaLayer);
        if (emptyAreaLayer == null || emptyIndex < 0)
        {
            Debug.LogError("Assign an Empty Area Layer that is already in this terrain's layer list.", this);
            return false;
        }

        if ((objectLayers.value & (1 << gameObject.layer)) != 0)
        {
            Debug.LogError("Object Layers includes the terrain's own layer. Put your objects on a separate layer.", this);
            return false;
        }

        return true;
    }

    private void FindOccupiedCells()
    {
        System.Array.Clear(occupied, 0, occupied.Length);
        Physics.SyncTransforms();

        int width = data.alphamapWidth;
        int height = data.alphamapHeight;
        Vector3 origin = terrain.transform.position;
        Vector3 size = data.size;
        float cellX = size.x / width;
        float cellZ = size.z / height;

        // Find the objects first, then test only the cells near them.
        Vector3 areaHalf = size * 0.5f + new Vector3(padding, checkHeight + DepthBelowGround, padding);
        Collider[] objects = Physics.OverlapBox(origin + size * 0.5f, areaHalf, Quaternion.identity,
            objectLayers, QueryTriggerInteraction.Ignore);

        Vector3 cellHalf = new Vector3(
            cellX * 0.5f + padding,
            (checkHeight + DepthBelowGround) * 0.5f,
            cellZ * 0.5f + padding);

        foreach (Collider obj in objects)
        {
            Bounds b = obj.bounds;
            int minX = Mathf.Clamp(Mathf.FloorToInt((b.min.x - padding - origin.x) / cellX), 0, width - 1);
            int maxX = Mathf.Clamp(Mathf.FloorToInt((b.max.x + padding - origin.x) / cellX), 0, width - 1);
            int minZ = Mathf.Clamp(Mathf.FloorToInt((b.min.z - padding - origin.z) / cellZ), 0, height - 1);
            int maxZ = Mathf.Clamp(Mathf.FloorToInt((b.max.z + padding - origin.z) / cellZ), 0, height - 1);

            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    if (occupied[z, x]) continue;

                    float u = (x + 0.5f) / width;
                    float v = (z + 0.5f) / height;
                    float ground = origin.y + data.GetInterpolatedHeight(u, v);
                    Vector3 center = new Vector3(
                        origin.x + u * size.x,
                        ground + (checkHeight - DepthBelowGround) * 0.5f,
                        origin.z + v * size.z);

                    occupied[z, x] = Physics.CheckBox(center, cellHalf, Quaternion.identity,
                        objectLayers, QueryTriggerInteraction.Ignore);
                }
            }
        }
    }

    // Keeps any GrowOverTime rings on top of the ground.
    private void Apply(float[,,] map)
    {
        if (!GrowOverTime.PaintUnderRings(data, map)) data.SetAlphamaps(0, 0, map);
    }

    /// <summary>Moves every cell towards its target and stops once all cells have arrived.</summary>
    private void StepFade(float step)
    {
        // Alphamaps are indexed [z, x, layer].
        int layers = painted.GetLength(2);
        bool changed = false;
        bool finished = true;

        for (int z = 0; z < painted.GetLength(0); z++)
        {
            for (int x = 0; x < painted.GetLength(1); x++)
            {
                float target = occupied[z, x] ? 0f : 1f;
                if (blend[z, x] == target) continue;

                float t = Mathf.MoveTowards(blend[z, x], target, step);
                blend[z, x] = t;
                changed = true;
                if (t != target) finished = false;

                for (int i = 0; i < layers; i++)
                    painted[z, x, i] = Mathf.Lerp(original[z, x, i], i == emptyIndex ? 1f : 0f, t);
            }
        }

        if (changed)
        {
            Apply(painted);
            hasPainted = true;
        }

        fading = !finished;
    }
}