using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// Put this on a prop. Each hit dents it; the last hit smashes it into pieces cut from its own mesh.
/// The mesh needs Read/Write turned on (the Tools > Junkyard menu does this for you).
[DisallowMultipleComponent]
public class Breakable : MonoBehaviour
{
    [Header("Toughness")]
    [Min(1)] public int hitsToBreak = 3;

    [Header("Dents")]
    public bool dentOnHit = true;
    [Tooltip("Dent size compared to the prop's longest side.")]
    [Range(0.05f, 1f)] public float dentSize = 0.38f;
    [Range(0f, 1f)] public float dentDepth = 0.3f;

    [Header("Pieces")]
    [Range(3, 40)] public int pieces = 14;
    [Tooltip("Seconds before pieces shrink away. 0 keeps them forever.")]
    [Min(0f)] public float pieceLifetime = 15f;
    public float pieceMass = 4f;
    [Tooltip("Optional: extra prefabs to drop, such as your loose scrap for the compactor.")]
    public GameObject[] drops;

    [Header("Sound and events")]
    public AudioClip hitSound;
    public AudioClip breakSound;
    public UnityEvent onBroken;

    int hitsTaken;
    bool broken;
    readonly Dictionary<MeshFilter, Mesh> dented = new Dictionary<MeshFilter, Mesh>();

    struct Vert { public Vector3 p; public Vector2 uv; }
    struct Tri { public Vert a, b, c; public Vector3 Center { get { return (a.p + b.p + c.p) / 3f; } } }

    /// Call this from any weapon or script.
    public void Hit(Vector3 point, Vector3 direction, int damage = 1, float force = 3f)
    {
        if (broken) return;
        direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        hitsTaken += Mathf.Max(1, damage);
        if (hitsTaken >= hitsToBreak) { Break(point, direction, force); return; }
        if (hitSound) AudioSource.PlayClipAtPoint(hitSound, point);
        if (dentOnHit) Dent(point, direction);
    }

    void Dent(Vector3 point, Vector3 direction)
    {
        Bounds bounds;
        if (!TryGetBounds(out bounds)) return;
        float radius = LongestSide(bounds) * dentSize;
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
        {
            Mesh mesh;
            if (!dented.TryGetValue(mf, out mesh))
            {
                if (!mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                mesh = Instantiate(mf.sharedMesh);
                mf.sharedMesh = mesh;
                dented[mf] = mesh;
            }
            Matrix4x4 toWorld = mf.transform.localToWorldMatrix, toLocal = mf.transform.worldToLocalMatrix;
            Vector3[] v = mesh.vertices;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 w = toWorld.MultiplyPoint3x4(v[i]);
                float k = Mathf.Exp(-(w - point).sqrMagnitude / (radius * radius) * 2.2f);
                if (k > 0.02f) v[i] = toLocal.MultiplyPoint3x4(w + direction * (radius * dentDepth * k));
            }
            mesh.vertices = v;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }

    public void Break(Vector3 point, Vector3 direction, float force = 3f)
    {
        if (broken) return;
        broken = true;
        Bounds bounds;
        if (TryGetBounds(out bounds))
        {
            // Hide the real prop first so the pieces don't collide with it.
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

            MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>();
            float longest = LongestSide(bounds);
            foreach (MeshRenderer r in renderers)
            {
                if (!r.enabled) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                int count = Mathf.Max(3, Mathf.RoundToInt(pieces * LongestSide(r.bounds) / longest));
                Shatter(ReadTriangles(mf, r), r, count, Mathf.Max(0.05f, longest * 0.2f), point, direction, force);
                r.enabled = false;
            }
            if (drops != null)
                foreach (GameObject d in drops)
                    if (d) Instantiate(d, bounds.center + Random.insideUnitSphere * 0.3f, Random.rotation);
        }
        if (breakSound) AudioSource.PlayClipAtPoint(breakSound, point);
        if (onBroken != null) onBroken.Invoke();
        Destroy(gameObject);
    }

    static List<List<Tri>> ReadTriangles(MeshFilter mf, MeshRenderer r)
    {
        var result = new List<List<Tri>>();
        Mesh mesh = mf.sharedMesh;
        if (!mesh.isReadable)
        {
            Debug.LogWarning("Breakable: turn on Read/Write for the mesh '" + mesh.name + "' to get proper pieces. Using plain box pieces for now.", mf);
            result.Add(BoxTriangles(r.bounds));
            return result;
        }
        Matrix4x4 m = mf.transform.localToWorldMatrix;
        bool mirrored = m.determinant < 0f;
        Vector3[] v = mesh.vertices;
        Vector2[] uv = mesh.uv;
        bool hasUv = uv.Length == v.Length;
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            var list = new List<Tri>();
            if (mesh.GetTopology(s) == MeshTopology.Triangles)
            {
                int[] t = mesh.GetTriangles(s);
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    int i0 = t[i], i1 = t[mirrored ? i + 2 : i + 1], i2 = t[mirrored ? i + 1 : i + 2];
                    list.Add(new Tri {
                        a = new Vert { p = m.MultiplyPoint3x4(v[i0]), uv = hasUv ? uv[i0] : Vector2.zero },
                        b = new Vert { p = m.MultiplyPoint3x4(v[i1]), uv = hasUv ? uv[i1] : Vector2.zero },
                        c = new Vert { p = m.MultiplyPoint3x4(v[i2]), uv = hasUv ? uv[i2] : Vector2.zero } });
                }
            }
            result.Add(list);
        }
        return result;
    }

    static List<Tri> BoxTriangles(Bounds b)
    {
        var list = new List<Tri>();
        for (int axis = 0; axis < 3; axis++)
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 n = Vector3.zero, u = Vector3.zero, w = Vector3.zero;
                n[axis] = side; u[(axis + 1) % 3] = side; w[(axis + 2) % 3] = 1f;
                System.Func<float, float, Vert> corner = (x, y) => new Vert {
                    p = b.center + Vector3.Scale(n + u * x + w * y, b.extents), uv = new Vector2(x * 0.5f + 0.5f, y * 0.5f + 0.5f) };
                Vert a = corner(-1, -1), c1 = corner(1, -1), c2 = corner(1, 1), c3 = corner(-1, 1);
                list.Add(new Tri { a = a, b = c1, c = c2 });
                list.Add(new Tri { a = a, b = c2, c = c3 });
            }
        return list;
    }

    void Shatter(List<List<Tri>> subMeshes, MeshRenderer source, int count, float maxEdge, Vector3 point, Vector3 direction, float force)
    {
        // 1. Cut big low-poly triangles down so the pieces get jagged edges.
        var all = new List<Vector3>();
        for (int s = 0; s < subMeshes.Count; s++)
        {
            subMeshes[s] = Subdivide(subMeshes[s], maxEdge);
            foreach (Tri t in subMeshes[s]) all.Add(t.Center);
        }
        if (all.Count == 0) return;

        // 2. Pick random seeds on the surface; every triangle joins its nearest seed.
        var seeds = new Vector3[count];
        for (int i = 0; i < count; i++) seeds[i] = all[Random.Range(0, all.Count)];
        Material[] mats = source.sharedMaterials;
        for (int i = 0; i < count; i++)
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>();
            var tris = new List<int>[subMeshes.Count];
            Vector3 center = Vector3.zero; int n = 0;
            var mine = new List<Tri>[subMeshes.Count];
            for (int s = 0; s < subMeshes.Count; s++)
            {
                mine[s] = new List<Tri>();
                foreach (Tri t in subMeshes[s])
                    if (Nearest(seeds, t.Center) == i) { mine[s].Add(t); center += t.Center; n++; }
            }
            if (n == 0) continue;
            center /= n;
            for (int s = 0; s < mine.Length; s++)
            {
                tris[s] = new List<int>();
                foreach (Tri t in mine[s])
                {
                    // Front, plus a slightly offset back so thin metal is never see-through.
                    Vector3 back = Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p).normalized * 0.012f;
                    AddTri(verts, uvs, tris[s], t.a, t.b, t.c, center);
                    AddTri(verts, uvs, tris[s], t.c, t.b, t.a, center + back);
                }
            }
            SpawnPiece(verts, uvs, tris, center, source, mats, point, direction, force);
        }
    }

    static int Nearest(Vector3[] seeds, Vector3 p)
    {
        int best = 0; float d = float.MaxValue;
        for (int i = 0; i < seeds.Length; i++)
        {
            float e = (seeds[i] - p).sqrMagnitude;
            if (e < d) { d = e; best = i; }
        }
        return best;
    }

    static void AddTri(List<Vector3> v, List<Vector2> uv, List<int> t, Vert a, Vert b, Vert c, Vector3 origin)
    {
        t.Add(v.Count); t.Add(v.Count + 1); t.Add(v.Count + 2);
        v.Add(a.p - origin); v.Add(b.p - origin); v.Add(c.p - origin);
        uv.Add(a.uv); uv.Add(b.uv); uv.Add(c.uv);
    }

    static List<Tri> Subdivide(List<Tri> list, float maxEdge)
    {
        float max = maxEdge * maxEdge;
        for (int pass = 0; pass < 8 && list.Count < 6000; pass++)
        {
            bool cut = false;
            var next = new List<Tri>(list.Count * 2);
            foreach (Tri t in list)
            {
                float ab = (t.a.p - t.b.p).sqrMagnitude, bc = (t.b.p - t.c.p).sqrMagnitude, ca = (t.c.p - t.a.p).sqrMagnitude;
                if (Mathf.Max(ab, Mathf.Max(bc, ca)) <= max) { next.Add(t); continue; }
                Tri r = t; // rotate so the longest edge is a-b
                if (bc >= ab && bc >= ca) r = new Tri { a = t.b, b = t.c, c = t.a };
                else if (ca >= ab && ca >= bc) r = new Tri { a = t.c, b = t.a, c = t.b };
                var mid = new Vert { p = (r.a.p + r.b.p) * 0.5f, uv = (r.a.uv + r.b.uv) * 0.5f };
                next.Add(new Tri { a = r.a, b = mid, c = r.c });
                next.Add(new Tri { a = mid, b = r.b, c = r.c });
                cut = true;
            }
            list = next;
            if (!cut) break;
        }
        return list;
    }

    void SpawnPiece(List<Vector3> verts, List<Vector2> uvs, List<int>[] tris, Vector3 center, MeshRenderer source, Material[] mats, Vector3 point, Vector3 direction, float force)
    {
        var mesh = new Mesh { name = name + " piece" };
        if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = tris.Length;
        for (int s = 0; s < tris.Length; s++) mesh.SetTriangles(tris[s], s);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        var go = new GameObject(name + " piece");
        go.layer = gameObject.layer;
        go.transform.position = center;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = mats;
        mr.shadowCastingMode = source.shadowCastingMode;

        var box = go.AddComponent<BoxCollider>();
        box.center = mesh.bounds.center;
        // Slightly smaller than the piece, so neighbours don't explode apart.
        box.size = Vector3.Max(mesh.bounds.size * 0.75f, Vector3.one * 0.03f);

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = pieceMass;
        Vector3 away = center - point;
        Vector3 push = direction * Random.Range(0.4f, 1f) + away.normalized * (Random.Range(0.4f, 1f) / Mathf.Max(0.5f, away.magnitude)) + Vector3.up * Random.Range(0.4f, 1f);
        rb.AddForce(push * force, ForceMode.VelocityChange);
        rb.AddTorque(Random.insideUnitSphere * 8f, ForceMode.VelocityChange);

        go.AddComponent<BrokenPiece>().Begin(mesh, pieceLifetime);
    }

    bool TryGetBounds(out Bounds b)
    {
        b = new Bounds(transform.position, Vector3.zero);
        bool any = false;
        foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>())
        {
            if (!any) b = r.bounds; else b.Encapsulate(r.bounds);
            any = true;
        }
        return any;
    }

    static float LongestSide(Bounds b) { return Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)); }

    void OnDestroy()
    {
        foreach (Mesh m in dented.Values) if (m) Destroy(m);
    }
}
