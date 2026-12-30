using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Changes the ground anywhere the player walks. It gets darker with every visit, then slowly fades back
/// once the player has stayed away for a while.
/// A visit counts once the player has been in a spot long enough. They must leave and come back for the next one.
/// Needs GrowOverTime.cs in the project: it draws the path together with the rings and the empty-area material.
/// The terrain's original painting comes back when Play mode stops.
/// </summary>
public class WalkedPathPainter : MonoBehaviour
{
    [Tooltip("The player. Empty = finds the object tagged Player.")]
    [SerializeField] private Transform player;

    [Tooltip("The material the ground turns into. Use a dark one, so more walking looks darker. Must already be in the terrain's Paint Texture layer list.")]
    [SerializeField] private TerrainLayer walkedLayer;

    [Header("Path")]
    [Tooltip("How many times the player must visit a spot for the full change.")]
    [FormerlySerializedAs("walksToFullColor")]
    [SerializeField, Min(1)] private int timesNeeded = 10;

    [Tooltip("Seconds the player must be in a spot for the visit to count. Walking straight through takes well under a second.")]
    [SerializeField, Min(0f)] private float secondsNeeded = 0.2f;

    [Tooltip("The strongest the change can get.")]
    [SerializeField, Range(0f, 1f)] private float maxColor = 1f;

    [Tooltip("Width in metres of the walked path, including its soft edges.")]
    [SerializeField, Min(0.1f)] private float pathWidth = 2f;

    [Tooltip("How far above the ground, in metres, the player's centre can be and still count as walking.")]
    [SerializeField, Min(0f)] private float maxHeight = 1.5f;

    [Header("Fade away")]
    [Tooltip("Seconds after the player leaves a spot before it starts to fade.")]
    [SerializeField, Min(0f)] private float fadeDelay = 20f;

    [Tooltip("Seconds a fully dark spot takes to fade away. Lighter spots are gone sooner. 0 = never fades.")]
    [SerializeField, Min(0f)] private float fadeDuration = 30f;

    [Header("Info")]
    [Tooltip("Read only. Shows what the script is doing in Play mode.")]
    [SerializeField, TextArea(2, 4)] private string status = "";

    private const float StepInterval = 0.1f;
    private const float TeleportDistance = 10f;
    private const int TileSize = 32;          // the map fades in small tiles, a few per frame
    private const float FadeSweepTime = 0.5f; // seconds to get through all the tiles

    private class Track
    {
        public Terrain terrain;
        public TerrainData data;
        public float[,] wear;    // [z, x], 0 = untouched, 1 = fully changed
        public float[,] time;    // seconds in the spot during this visit
        public float[,] credit;  // how much of this visit has been added to wear
        public int[,] lastStamp; // when the player was last in the spot
        public float[,] lastVisit;
        public int tilesX, tilesZ;
        public bool[] tileWorn;
        public float[] tileTime; // when each tile was last faded
        public int nextTile;
    }

    private readonly Dictionary<TerrainData, Track> tracks = new Dictionary<TerrainData, Track>();
    private Vector3 lastPosition;
    private bool hasLastPosition;
    private float lastStepTime;
    private int stamp = 10;
    private float nextStepTime;

    private void OnEnable()
    {
        hasLastPosition = false;
        nextStepTime = 0f;
    }

    private void OnDisable()
    {
        foreach (Track track in tracks.Values)
            if (track.data != null) GrowOverTime.DetachPath(track.data);
        tracks.Clear();
    }

    private void Update()
    {
        if (fadeDuration > 0f)
            foreach (Track t in tracks.Values)
                if (t.data != null && t.terrain != null) FadeTiles(t);

        if (Time.time < nextStepTime) return;
        nextStepTime = Time.time + StepInterval;

        if (player == null)
        {
            hasLastPosition = false;
            GameObject found = GameObject.FindGameObjectWithTag("Player");
            if (found == null)
            {
                SetProblem("No player found. Drag the player into the Player slot, or tag it Player.");
                return;
            }
            player = found.transform;
        }

        Vector3 position = player.position;
        Track track = GetTrack(position);
        if (track == null)
        {
            hasLastPosition = false;
            return;
        }

        float height = position.y - track.terrain.SampleHeight(position) - track.terrain.transform.position.y;
        if (height > maxHeight)
        {
            hasLastPosition = false;
            status = "The player is " + height.ToString("0.0") + " m above the ground, so it doesn't count as walking.";
            return;
        }

        if (hasLastPosition) Walk(track, lastPosition, position, Time.time - lastStepTime);
        else stamp++; // leaves a gap, so this starts a new visit
        lastStepTime = Time.time;
        lastPosition = position;
        hasLastPosition = true;
    }

    private void Walk(Track track, Vector3 from, Vector3 to, float seconds)
    {
        from.y = to.y = 0f;
        float distance = Vector3.Distance(from, to);
        if (distance > TeleportDistance)
        {
            stamp++;
            return;
        }

        float cellX = track.data.size.x / track.wear.GetLength(1);
        float cellZ = track.data.size.z / track.wear.GetLength(0);

        // Never narrower than the terrain's paint detail, or the path would have gaps.
        float radius = Mathf.Max(pathWidth * 0.5f, cellX, cellZ);

        // Split long moves into short ones, so running leaves a continuous path.
        int steps = Mathf.Max(1, Mathf.CeilToInt(distance / (radius * 0.25f)));
        bool changed = false;
        for (int i = 1; i <= steps; i++)
            changed |= Stamp(track, Vector3.Lerp(from, to, (float)i / steps), radius, seconds / steps, cellX, cellZ);

        if (changed) GrowOverTime.RepaintPath(track.data, (from + to) * 0.5f, distance * 0.5f + radius);
        ShowProgress(track, to, cellX, cellZ);
    }

    // Adds time to every cell the player is in. Returns true if any cell changed color.
    private bool Stamp(Track track, Vector3 center, float radius, float seconds, float cellX, float cellZ)
    {
        stamp++;
        bool changed = false;
        Vector3 origin = track.terrain.transform.position;
        int minX = Mathf.Max(0, Mathf.FloorToInt((center.x - radius - origin.x) / cellX));
        int maxX = Mathf.Min(track.wear.GetLength(1) - 1, Mathf.FloorToInt((center.x + radius - origin.x) / cellX));
        int minZ = Mathf.Max(0, Mathf.FloorToInt((center.z - radius - origin.z) / cellZ));
        int maxZ = Mathf.Min(track.wear.GetLength(0) - 1, Mathf.FloorToInt((center.z + radius - origin.z) / cellZ));

        for (int z = minZ; z <= maxZ; z++)
            for (int x = minX; x <= maxX; x++)
            {
                float dx = origin.x + (x + 0.5f) * cellX - center.x;
                float dz = origin.z + (z + 0.5f) * cellZ - center.z;
                float distance = Mathf.Sqrt(dx * dx + dz * dz);
                if (distance >= radius) continue;

                // The player wasn't here a moment ago, so this is a new visit.
                if (track.lastStamp[z, x] != stamp - 1)
                {
                    track.time[z, x] = 0f;
                    track.credit[z, x] = 0f;
                }
                track.lastStamp[z, x] = stamp;
                track.time[z, x] += seconds;
                if (track.time[z, x] < secondsNeeded) continue;
                track.lastVisit[z, x] = Time.time;

                // Strongest in the middle of the path, fading out at the sides.
                // One visit never adds more than one share, however long the player stays.
                float strength = Mathf.SmoothStep(1f, 0f, distance / radius);
                float gain = strength - track.credit[z, x];
                if (gain <= 0f) continue;
                track.credit[z, x] = strength;

                float wear = Mathf.Min(maxColor, track.wear[z, x] + gain * maxColor / timesNeeded);
                if (wear <= track.wear[z, x]) continue;
                track.wear[z, x] = wear;
                track.tileWorn[z / TileSize * track.tilesX + x / TileSize] = true;
                changed = true;
            }

        return changed;
    }

    // Fades a few tiles each frame, so a long path doesn't cause a stutter.
    private void FadeTiles(Track track)
    {
        int total = track.tileWorn.Length;
        int count = Mathf.Clamp(Mathf.CeilToInt(total * Time.deltaTime / FadeSweepTime), 1, total);
        for (int i = 0; i < count; i++)
        {
            int tile = track.nextTile;
            track.nextTile = (tile + 1) % total;

            float elapsed = Time.time - track.tileTime[tile];
            track.tileTime[tile] = Time.time;
            if (track.tileWorn[tile]) FadeTile(track, tile, elapsed / fadeDuration);
        }
    }

    private void FadeTile(Track track, int tile, float amount)
    {
        int minX = tile % track.tilesX * TileSize;
        int minZ = tile / track.tilesX * TileSize;
        int endX = Mathf.Min(minX + TileSize, track.wear.GetLength(1));
        int endZ = Mathf.Min(minZ + TileSize, track.wear.GetLength(0));
        bool changed = false;
        bool stillWorn = false;

        for (int z = minZ; z < endZ; z++)
            for (int x = minX; x < endX; x++)
            {
                if (track.wear[z, x] <= 0f) continue;
                if (Time.time - track.lastVisit[z, x] > fadeDelay)
                {
                    track.wear[z, x] = Mathf.Max(0f, track.wear[z, x] - amount);
                    changed = true;
                }
                if (track.wear[z, x] > 0f) stillWorn = true;
            }

        track.tileWorn[tile] = stillWorn;
        if (!changed) return;

        float cellX = track.data.size.x / track.wear.GetLength(1);
        float cellZ = track.data.size.z / track.wear.GetLength(0);
        Vector3 center = track.terrain.transform.position
            + new Vector3((minX + endX) * 0.5f * cellX, 0f, (minZ + endZ) * 0.5f * cellZ);
        float radius = Mathf.Max((endX - minX) * cellX, (endZ - minZ) * cellZ) * 0.5f;
        GrowOverTime.RepaintPath(track.data, center, radius);
    }

    private Track GetTrack(Vector3 position)
    {
        Terrain terrain = null;
        foreach (Terrain t in Terrain.activeTerrains)
        {
            if (t.terrainData == null) continue;
            Vector3 local = position - t.transform.position;
            Vector3 size = t.terrainData.size;
            if (local.x >= 0f && local.z >= 0f && local.x <= size.x && local.z <= size.z) terrain = t;
        }

        if (terrain == null)
        {
            status = "The player is not over a terrain.";
            return null;
        }

        TerrainData data = terrain.terrainData;
        if (tracks.TryGetValue(data, out Track track)) return track;

        if (walkedLayer == null)
        {
            SetProblem("Walked Layer is not set. Drag a Terrain Layer into it.");
            return null;
        }

        int index = System.Array.IndexOf(data.terrainLayers, walkedLayer);
        if (index < 0)
        {
            SetProblem("'" + walkedLayer.name + "' is not in this terrain's layer list. Stop playing and add it in Paint Texture.");
            return null;
        }

        track = new Track
        {
            terrain = terrain,
            data = data,
            wear = new float[data.alphamapHeight, data.alphamapWidth],
            time = new float[data.alphamapHeight, data.alphamapWidth],
            credit = new float[data.alphamapHeight, data.alphamapWidth],
            lastStamp = new int[data.alphamapHeight, data.alphamapWidth],
            lastVisit = new float[data.alphamapHeight, data.alphamapWidth],
            tilesX = Mathf.CeilToInt((float)data.alphamapWidth / TileSize),
            tilesZ = Mathf.CeilToInt((float)data.alphamapHeight / TileSize)
        };
        track.tileWorn = new bool[track.tilesX * track.tilesZ];
        track.tileTime = new float[track.tilesX * track.tilesZ];
        for (int i = 0; i < track.tileTime.Length; i++) track.tileTime[i] = Time.time;

        GrowOverTime.AttachPath(terrain, track.wear, index);
        tracks.Add(data, track);
        return track;
    }

    private void ShowProgress(Track track, Vector3 position, float cellX, float cellZ)
    {
        Vector3 origin = track.terrain.transform.position;
        int x = Mathf.Clamp(Mathf.FloorToInt((position.x - origin.x) / cellX), 0, track.wear.GetLength(1) - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt((position.z - origin.z) / cellZ), 0, track.wear.GetLength(0) - 1);
        status = "In this spot for " + track.time[z, x].ToString("0.0") + " s (needs " + secondsNeeded.ToString("0.0##")
            + " s). The ground here is " + Mathf.RoundToInt(track.wear[z, x] * 100f) + "% changed.";
    }

    private void SetProblem(string message)
    {
        message = "Waiting: " + message;
        if (status != message) Debug.LogWarning(message, this);
        status = message;
    }
}