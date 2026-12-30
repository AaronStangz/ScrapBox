using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Grows a chosen object over time (or this one, if none is chosen) and paints two rings on the terrain around it.
/// The 1st (outer) ring starts first and gets bigger. The 2nd (inner) ring starts later, on top of it.
/// Both rings get wider and stronger in color as the object grows.
/// The terrain's original painting comes back when the object is removed or Play mode stops.
/// </summary>
public class GrowOverTime : MonoBehaviour
{
    [Header("Growth")]
    [Tooltip("The object to grow. Empty = this object. A prefab from the Project window is created here first.")]
    [SerializeField] private Transform objectToGrow;

    [Tooltip("How much bigger it gets per second. 0.1 = 10% of its starting size.")]
    [SerializeField] private float growthPerSecond = 0.1f;

    [Tooltip("Stops growing at this many times its starting size.")]
    [SerializeField] private float maxMultiplier = 3f;

    [Header("1st ring (outer, starts first)")]
    [Tooltip("Must already be in the terrain's Paint Texture layer list.")]
    [SerializeField] private TerrainLayer ring1Layer;

    [Tooltip("Distance in metres from the object to the ring's edge when fully grown.")]
    [SerializeField, Min(0f)] private float ring1MaxRadius = 6f;

    [Tooltip("Color strength when fully grown.")]
    [SerializeField, Range(0f, 1f)] private float ring1MaxColor = 1f;

    [Header("2nd ring (inner, starts later)")]
    [Tooltip("Must already be in the terrain's Paint Texture layer list.")]
    [SerializeField] private TerrainLayer ring2Layer;

    [Tooltip("Distance in metres from the object to the ring's edge when fully grown. Can't be larger than ring 1.")]
    [SerializeField, Min(0f)] private float ring2MaxRadius = 3f;

    [Tooltip("Color strength when fully grown.")]
    [SerializeField, Range(0f, 1f)] private float ring2MaxColor = 1f;

    [Tooltip("How far through its growth the object is when ring 2 appears. 0.4 = 40%.")]
    [SerializeField, Range(0f, 0.95f)] private float ring2StartsAt = 0.4f;

    [Header("Painting")]
    [Tooltip("Width in metres of the soft edge on both rings.")]
    [SerializeField, Min(0f)] private float edgeSoftness = 1f;

    [Tooltip("Seconds between terrain updates. Raise it if the game stutters.")]
    [SerializeField, Min(0.02f)] private float paintInterval = 0.1f;

    private Transform grown;
    private Vector3 startScale;
    private float multiplier = 1f;

    private RingCanvas canvas;
    private int ring1Index = -1;
    private int ring2Index = -1;
    private float nextPaintTime;

    // What is currently painted.
    private Vector3 paintedCenter;
    private float paintedGrowth = -1f;
    private float ring1Radius, ring1Color, ring2Radius, ring2Color;

    private void Awake()
    {
        grown = objectToGrow != null ? objectToGrow : transform;

        // A prefab asset isn't in a scene. Grow a copy, so the asset itself is never changed.
        if (!grown.gameObject.scene.IsValid())
            grown = Instantiate(grown, transform.position, transform.rotation, transform);

        startScale = grown.localScale;
    }

    private void OnValidate()
    {
        ring2MaxRadius = Mathf.Min(ring2MaxRadius, ring1MaxRadius);
    }

    private void OnEnable()
    {
        paintedGrowth = -1f;
        ring1Radius = ring1Color = ring2Radius = ring2Color = 0f;
        nextPaintTime = Time.time;

        if (grown == null) return;
        Terrain terrain = FindTerrain(grown.position);
        if (terrain == null)
        {
            Debug.LogWarning("No terrain under this object, so no rings will be painted.", this);
            return;
        }

        ring1Index = FindLayer(terrain, ring1Layer, "Ring 1 Layer");
        ring2Index = FindLayer(terrain, ring2Layer, "Ring 2 Layer");
        paintedCenter = grown.position;
        canvas = RingCanvas.Join(terrain, this);
    }

    private void OnDisable()
    {
        RemoveRings();
    }

    private void RemoveRings()
    {
        if (canvas == null) return;
        canvas.Leave(this);
        canvas = null;
    }

    private void Update()
    {
        // The object was destroyed, so its rings go too.
        if (grown == null)
        {
            RemoveRings();
            return;
        }

        multiplier = Mathf.MoveTowards(multiplier, maxMultiplier, growthPerSecond * Time.deltaTime);
        grown.localScale = startScale * multiplier;

        if (canvas == null || Time.time < nextPaintTime) return;
        nextPaintTime = Time.time + paintInterval;
        UpdateRings();
    }

    private void UpdateRings()
    {
        // 0 = starting size, 1 = fully grown.
        float growth = Mathf.InverseLerp(1f, maxMultiplier, multiplier);
        Vector3 center = grown.position;
        bool moved = (center - paintedCenter).sqrMagnitude > 0.0001f;
        if (!moved && Mathf.Approximately(growth, paintedGrowth)) return;

        Vector3 oldCenter = paintedCenter;
        float oldRadius = OuterRadius;
        float ring2Growth = Mathf.InverseLerp(ring2StartsAt, 1f, growth);

        paintedCenter = center;
        paintedGrowth = growth;
        ring1Radius = ring1MaxRadius * growth;
        ring1Color = ring1MaxColor * growth;
        ring2Radius = ring2MaxRadius * ring2Growth;
        ring2Color = ring2MaxColor * ring2Growth;

        if (moved) canvas.Repaint(oldCenter, oldRadius);
        canvas.Repaint(paintedCenter, OuterRadius);
    }

    private float OuterRadius => Mathf.Max(ring1Radius, ring2Radius);

    // How strongly a ring covers a point: full in the middle, fading out at the edge.
    private float Coverage(float distance, float radius, float color)
    {
        if (radius <= 0f || distance >= radius) return 0f;
        float solidRadius = Mathf.Max(0f, radius - edgeSoftness);
        if (distance <= solidRadius) return color;
        return color * Mathf.SmoothStep(1f, 0f, (distance - solidRadius) / (radius - solidRadius));
    }

    /// <summary>
    /// For other scripts that paint the same terrain: replaces the ground under the rings and keeps the rings on top.
    /// Returns false if there are no rings, in which case the caller should paint the terrain itself.
    /// </summary>
    public static bool PaintUnderRings(TerrainData data, float[,,] ground)
    {
        return RingCanvas.PaintGround(data, ground);
    }

    /// <summary>Returns a copy of the terrain's painting without any rings.</summary>
    public static float[,,] GetGroundWithoutRings(TerrainData data)
    {
        return RingCanvas.GetGround(data);
    }

    /// <summary>Adds a walked path between the ground and the rings. wear is indexed [z, x], from 0 to 1.</summary>
    public static void AttachPath(Terrain terrain, float[,] wear, int layer)
    {
        RingCanvas.AttachPath(terrain, wear, layer);
    }

    /// <summary>Redraws part of the terrain after its path has changed.</summary>
    public static void RepaintPath(TerrainData data, Vector3 center, float radius)
    {
        RingCanvas.RepaintPath(data, center, radius);
    }

    /// <summary>Removes the walked path from the terrain.</summary>
    public static void DetachPath(TerrainData data)
    {
        RingCanvas.DetachPath(data);
    }

    private static Terrain FindTerrain(Vector3 position)
    {
        foreach (Terrain t in Terrain.activeTerrains)
        {
            if (t.terrainData == null) continue;
            Vector3 local = position - t.transform.position;
            Vector3 size = t.terrainData.size;
            if (local.x >= 0f && local.z >= 0f && local.x <= size.x && local.z <= size.z) return t;
        }
        return null;
    }

    private int FindLayer(Terrain terrain, TerrainLayer layer, string label)
    {
        int index = layer == null ? -1 : System.Array.IndexOf(terrain.terrainData.terrainLayers, layer);
        if (index < 0)
            Debug.LogWarning(label + " is empty or not in the terrain's layer list, so that ring won't show.", this);
        return index;
    }

    /// <summary>
    /// Shared by every growing object on one terrain, so overlapping rings don't erase each other.
    /// Always paints from a copy of the ground without rings, which is what restores the terrain afterwards.
    /// </summary>
    private class RingCanvas
    {
        private static readonly Dictionary<TerrainData, RingCanvas> All = new Dictionary<TerrainData, RingCanvas>();

        private readonly List<GrowOverTime> members = new List<GrowOverTime>();
        private readonly TerrainData data;
        private readonly Vector3 origin;
        private readonly float[,,] baseMap;
        private float[,] wear;
        private int wearLayer = -1;

        private RingCanvas(Terrain terrain)
        {
            data = terrain.terrainData;
            origin = terrain.transform.position;
            baseMap = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
        }

        private static RingCanvas GetOrCreate(Terrain terrain)
        {
            if (!All.TryGetValue(terrain.terrainData, out RingCanvas canvas))
            {
                canvas = new RingCanvas(terrain);
                All.Add(terrain.terrainData, canvas);
            }
            return canvas;
        }

        public static RingCanvas Join(Terrain terrain, GrowOverTime member)
        {
            RingCanvas canvas = GetOrCreate(terrain);
            canvas.members.Add(member);
            return canvas;
        }

        public static void AttachPath(Terrain terrain, float[,] wear, int layer)
        {
            RingCanvas canvas = GetOrCreate(terrain);
            canvas.wear = wear;
            canvas.wearLayer = layer;
        }

        public static void RepaintPath(TerrainData data, Vector3 center, float radius)
        {
            if (All.TryGetValue(data, out RingCanvas canvas)) canvas.Repaint(center, radius);
        }

        public static void DetachPath(TerrainData data)
        {
            if (!All.TryGetValue(data, out RingCanvas canvas)) return;
            canvas.wear = null;
            canvas.wearLayer = -1;
            if (data != null) PaintGround(data, canvas.baseMap);
            canvas.RemoveIfUnused();
        }

        private void RemoveIfUnused()
        {
            if (members.Count == 0 && wear == null) All.Remove(data);
        }

        public static float[,,] GetGround(TerrainData data)
        {
            return All.TryGetValue(data, out RingCanvas canvas)
                ? (float[,,])canvas.baseMap.Clone()
                : data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
        }

        public static bool PaintGround(TerrainData data, float[,,] ground)
        {
            if (!All.TryGetValue(data, out RingCanvas canvas)) return false;
            System.Array.Copy(ground, canvas.baseMap, ground.Length);

            // Add the rings before sending anything to the terrain, so it is never shown without them.
            float[,,] map = (float[,,])ground.Clone();
            if (canvas.wear != null)
                for (int z = 0; z < map.GetLength(0); z++)
                    for (int x = 0; x < map.GetLength(1); x++)
                        Blend(map, z, x, map.GetLength(2), canvas.wearLayer, canvas.wear[z, x]);

            foreach (GrowOverTime m in canvas.members)
                canvas.BlendRing(map, m, m.ring1Index, m.ring1Radius, m.ring1Color);
            foreach (GrowOverTime m in canvas.members)
                canvas.BlendRing(map, m, m.ring2Index, m.ring2Radius, m.ring2Color);

            data.SetAlphamaps(0, 0, map);
            return true;
        }

        private void BlendRing(float[,,] map, GrowOverTime m, int layer, float radius, float color)
        {
            if (!GetCells(m.paintedCenter, radius, out int minX, out int maxX, out int minZ, out int maxZ)) return;
            float cellX = data.size.x / baseMap.GetLength(1);
            float cellZ = data.size.z / baseMap.GetLength(0);

            for (int z = minZ; z <= maxZ; z++)
                for (int x = minX; x <= maxX; x++)
                {
                    float distance = Distance(m, origin.x + (x + 0.5f) * cellX, origin.z + (z + 0.5f) * cellZ);
                    Blend(map, z, x, map.GetLength(2), layer, m.Coverage(distance, radius, color));
                }
        }

        // Finds the block of cells that a circle touches. Returns false if there are none.
        private bool GetCells(Vector3 center, float radius, out int minX, out int maxX, out int minZ, out int maxZ)
        {
            int mapWidth = baseMap.GetLength(1);
            int mapHeight = baseMap.GetLength(0);
            float cellX = data.size.x / mapWidth;
            float cellZ = data.size.z / mapHeight;
            minX = Mathf.Max(0, Mathf.FloorToInt((center.x - radius - origin.x) / cellX));
            maxX = Mathf.Min(mapWidth - 1, Mathf.FloorToInt((center.x + radius - origin.x) / cellX));
            minZ = Mathf.Max(0, Mathf.FloorToInt((center.z - radius - origin.z) / cellZ));
            maxZ = Mathf.Min(mapHeight - 1, Mathf.FloorToInt((center.z + radius - origin.z) / cellZ));
            return radius > 0f && maxX >= minX && maxZ >= minZ;
        }

        public void Leave(GrowOverTime member)
        {
            members.Remove(member);
            if (data != null) Repaint(member.paintedCenter, member.OuterRadius);
            RemoveIfUnused();
        }

        public void Repaint(Vector3 center, float radius)
        {
            if (!GetCells(center, radius, out int minX, out int maxX, out int minZ, out int maxZ)) return;

            int layers = baseMap.GetLength(2);
            float cellX = data.size.x / baseMap.GetLength(1);
            float cellZ = data.size.z / baseMap.GetLength(0);

            // Alphamaps are indexed [z, x, layer].
            float[,,] patch = new float[maxZ - minZ + 1, maxX - minX + 1, layers];
            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    int pz = z - minZ;
                    int px = x - minX;
                    float worldX = origin.x + (x + 0.5f) * cellX;
                    float worldZ = origin.z + (z + 0.5f) * cellZ;

                    for (int i = 0; i < layers; i++) patch[pz, px, i] = baseMap[z, x, i];
                    if (wear != null) Blend(patch, pz, px, layers, wearLayer, wear[z, x]);

                    // All outer rings first, so inner rings always show on top.
                    foreach (GrowOverTime m in members)
                        Blend(patch, pz, px, layers, m.ring1Index,
                            m.Coverage(Distance(m, worldX, worldZ), m.ring1Radius, m.ring1Color));
                    foreach (GrowOverTime m in members)
                        Blend(patch, pz, px, layers, m.ring2Index,
                            m.Coverage(Distance(m, worldX, worldZ), m.ring2Radius, m.ring2Color));
                }
            }

            data.SetAlphamaps(minX, minZ, patch);
        }

        private static float Distance(GrowOverTime m, float x, float z)
        {
            float dx = x - m.paintedCenter.x;
            float dz = z - m.paintedCenter.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static void Blend(float[,,] patch, int z, int x, int layers, int layer, float amount)
        {
            if (layer < 0 || amount <= 0f) return;
            for (int i = 0; i < layers; i++)
                patch[z, x, i] = Mathf.Lerp(patch[z, x, i], i == layer ? 1f : 0f, amount);
        }
    }
}