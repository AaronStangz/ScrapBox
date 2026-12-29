using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Put this on any object with a collider. HeldClickObject calls Hit() when you strike it.
// It counts down, explodes, throws everything nearby and digs a crater in the terrain.
public class ExplodeOnHit : MonoBehaviour
{
    [Header("Countdown")]
    [SerializeField] private float countdown = 3f;
    [Tooltip("How much it swells with each pulse.")]
    [SerializeField] private float pulseSize = 0.15f;

    [Header("Throwing things")]
    [SerializeField] private float blastRadius = 8f;
    [SerializeField] private float throwSpeed = 12f;
    [Tooltip("Higher throws things more upward.")]
    [SerializeField] private float upwardLift = 1f;
    [Tooltip("Objects with this tag get thrown even if they have no Rigidbody yet.")]
    [SerializeField] private string breakableTag = "Breakable";

    [Header("Chain reaction")]
    [Tooltip("This blast sets off other explosive objects inside its Blast Radius.")]
    [SerializeField] private bool setsOffOthers = true;
    [Tooltip("Seconds before an explosive caught in this blast goes off.")]
    [SerializeField] private float chainDelay = 0.4f;

    [Header("Flying chunks")]
    [SerializeField] private int chunkCount = 15;
    [SerializeField] private float chunkSize = 0.25f;
    [SerializeField] private float chunkLifetime = 6f;

    [Header("Hole in the terrain")]
    [SerializeField] private float craterRadius = 5f;
    [SerializeField] private float craterDepth = 2f;

    [Header("Optional effects")]
    [SerializeField] private GameObject explosionEffect;
    [SerializeField] private AudioClip explosionSound;

    // Terrains already swapped to a temporary copy, so your saved terrain is never changed.
    private static readonly HashSet<TerrainData> copies = new HashSet<TerrainData>();

    private bool counting;
    private float timeLeft;
    private GUIStyle numberStyle;

    public void Hit()
    {
        if (counting) return;   // hitting it again doesn't restart the timer
        StartCountdown(countdown);
    }

    // Called by another explosion. Cuts the timer short if it's already counting.
    public void SetOff(float delay)
    {
        if (counting) timeLeft = Mathf.Min(timeLeft, delay);
        else StartCountdown(delay);
    }

    private void StartCountdown(float seconds)
    {
        counting = true;
        timeLeft = seconds;
        StartCoroutine(CountDown());
    }

    private IEnumerator CountDown()
    {
        Vector3 normalScale = transform.localScale;
        float pulse = 0f;

        for (; timeLeft > 0f; timeLeft -= Time.deltaTime)
        {
            // Pulses faster as time runs out.
            float speed = Mathf.Lerp(8f, 2f, timeLeft / countdown);
            pulse += speed * Time.deltaTime;
            float swell = Mathf.Abs(Mathf.Sin(pulse * Mathf.PI)) * pulseSize;
            transform.localScale = normalScale * (1f + swell);
            yield return null;
        }

        transform.localScale = normalScale;
        Explode();
    }

    // Draws the number above the object.
    private void OnGUI()
    {
        Camera cam = Camera.main;
        if (!counting || cam == null) return;

        Bounds bounds = GetBounds();
        Vector3 top = bounds.center + Vector3.up * (bounds.extents.y + 0.4f);
        Vector3 screen = cam.WorldToScreenPoint(top);
        if (screen.z <= 0f) return;   // behind the camera

        if (numberStyle == null)
        {
            numberStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 48,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            numberStyle.normal.textColor = Color.red;
        }

        Rect area = new Rect(screen.x - 50f, Screen.height - screen.y - 40f, 100f, 80f);
        GUI.Label(area, Mathf.CeilToInt(timeLeft).ToString(), numberStyle);
    }

    private void Explode()
    {
        Vector3 center = GetBounds().center;

        // So nothing bounces off the object that's being deleted.
        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = false;

        // Dropped items and chunks come first, so the blast throws them too.
        if (TryGetComponent(out SpawnItemsOnBreak spawner))
            spawner.SpawnItems();
        SpawnChunks(center);

        DigCrater(center);
        ThrowThings(center);

        if (explosionEffect != null)
            Destroy(Instantiate(explosionEffect, center, Quaternion.identity), 10f);
        if (explosionSound != null)
            AudioSource.PlayClipAtPoint(explosionSound, center);

        Destroy(gameObject);
    }

    private void SpawnChunks(Vector3 center)
    {
        Renderer look = GetComponentInChildren<Renderer>();

        for (int i = 0; i < chunkCount; i++)
        {
            GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chunk.name = "Explosion Chunk";
            chunk.transform.position = center + Random.insideUnitSphere * 0.5f;
            chunk.transform.rotation = Random.rotation;
            chunk.transform.localScale = Vector3.one * (chunkSize * Random.Range(0.5f, 1.2f));

            if (look != null)
                chunk.GetComponent<Renderer>().sharedMaterial = look.sharedMaterial;

            chunk.AddComponent<Rigidbody>().mass = 0.2f;
            Destroy(chunk, chunkLifetime);
        }
    }

    private void ThrowThings(Vector3 center)
    {
        Physics.SyncTransforms();   // so objects made this frame are found
        HashSet<Rigidbody> thrown = new HashSet<Rigidbody>();
        HashSet<ExplodeOnHit> setOff = new HashSet<ExplodeOnHit>();

        foreach (Collider c in Physics.OverlapSphere(center, blastRadius))
        {
            // The delay varies a little, so a group goes off one after another.
            ExplodeOnHit other = setsOffOthers ? c.GetComponentInParent<ExplodeOnHit>() : null;
            if (other != null && other != this && setOff.Add(other))
                other.SetOff(chainDelay * Random.Range(0.6f, 1.4f));

            Rigidbody body = GetBody(c);
            if (body == null || body.isKinematic || !thrown.Add(body)) continue;

            // VelocityChange ignores mass, so heavy objects fly as well as light ones.
            body.AddExplosionForce(throwSpeed, center, blastRadius, upwardLift, ForceMode.VelocityChange);
            body.AddTorque(Random.insideUnitSphere * throwSpeed, ForceMode.VelocityChange);
        }
    }

    // Breakable objects only get a Rigidbody once they've been hit, so add it here if needed.
    private Rigidbody GetBody(Collider c)
    {
        Transform target = c.transform;
        while (target != null && target.tag != breakableTag)
            target = target.parent;

        if (target == null) return c.attachedRigidbody;

        // Unity can't move a Mesh Collider unless Convex is ticked.
        foreach (MeshCollider mesh in target.GetComponentsInChildren<MeshCollider>())
            if (!mesh.convex) return null;

        if (!target.TryGetComponent(out Rigidbody body))
            body = target.gameObject.AddComponent<Rigidbody>();

        body.isKinematic = false;
        return body;
    }

    private void DigCrater(Vector3 center)
    {
        if (craterRadius <= 0f || craterDepth <= 0f) return;

        // Checks every terrain, so a crater can cross the edge between two.
        foreach (Terrain terrain in Terrain.activeTerrains)
            DigCrater(terrain, center);
    }

    private void DigCrater(Terrain terrain, Vector3 center)
    {
        TerrainData data = terrain.terrainData;
        if (data == null) return;

        // No crater if it blew up high in the air.
        float ground = terrain.SampleHeight(center) + terrain.transform.position.y;
        if (Mathf.Abs(center.y - ground) > craterRadius) return;

        // The square of height points around the crater.
        Vector3 local = center - terrain.transform.position;
        int last = data.heightmapResolution - 1;
        float stepX = data.size.x / last;
        float stepZ = data.size.z / last;
        int minX = Mathf.Max(0, Mathf.CeilToInt((local.x - craterRadius) / stepX));
        int maxX = Mathf.Min(last, Mathf.FloorToInt((local.x + craterRadius) / stepX));
        int minZ = Mathf.Max(0, Mathf.CeilToInt((local.z - craterRadius) / stepZ));
        int maxZ = Mathf.Min(last, Mathf.FloorToInt((local.z + craterRadius) / stepZ));
        if (minX > maxX || minZ > maxZ) return;   // not on this terrain

        data = UseCopy(terrain);
        int width = maxX - minX + 1;
        int length = maxZ - minZ + 1;
        float[,] heights = data.GetHeights(minX, minZ, width, length);

        float lowest = 1f;
        foreach (float h in heights) lowest = Mathf.Min(lowest, h);
        if (lowest * data.size.y < craterDepth)
        {
            MakeRoomBelow(terrain, data);
            heights = data.GetHeights(minX, minZ, width, length);
        }

        for (int z = 0; z < length; z++)
        {
            for (int x = 0; x < width; x++)
            {
                float dx = (minX + x) * stepX - local.x;
                float dz = (minZ + z) * stepZ - local.z;
                float edge = (dx * dx + dz * dz) / (craterRadius * craterRadius);
                if (edge >= 1f) continue;

                // Deepest in the middle, smooth at the edge.
                float dig = craterDepth * (1f - edge) * (1f - edge);
                heights[z, x] = Mathf.Max(0f, heights[z, x] - dig / data.size.y);
            }
        }

        data.SetHeights(minX, minZ, heights);
    }

    // Changes to terrain in Play mode are normally permanent, so work on a copy.
    private static TerrainData UseCopy(Terrain terrain)
    {
        if (copies.Contains(terrain.terrainData)) return terrain.terrainData;

        TerrainData copy = Instantiate(terrain.terrainData);
        copies.Add(copy);
        terrain.terrainData = copy;
        if (terrain.TryGetComponent(out TerrainCollider terrainCollider))
            terrainCollider.terrainData = copy;
        return copy;
    }

    // Terrain can't go below height 0, and a new flat terrain is already there.
    // This raises all the heights and lowers the terrain to match, so it looks the same.
    private void MakeRoomBelow(Terrain terrain, TerrainData data)
    {
        int size = data.heightmapResolution;
        float[,] all = data.GetHeights(0, 0, size, size);

        float highest = 0f;
        foreach (float h in all) highest = Mathf.Max(highest, h);
        float raise = Mathf.Min(craterDepth / data.size.y, 1f - highest);
        if (raise <= 0f) return;

        for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
                all[z, x] += raise;
        data.SetHeights(0, 0, all);

        Vector3 drop = Vector3.up * (raise * data.size.y);
        terrain.transform.position -= drop;
        foreach (Transform child in terrain.transform)
            child.position += drop;   // objects parented to the terrain stay put
    }

    private Bounds GetBounds()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(transform.position, Vector3.one);

        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
        return bounds;
    }

    // Shows the blast (red) and crater (yellow) size when selected in the Scene view.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, blastRadius);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, craterRadius);
    }
}