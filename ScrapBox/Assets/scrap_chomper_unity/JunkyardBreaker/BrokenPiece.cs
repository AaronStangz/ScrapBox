using System.Collections.Generic;
using UnityEngine;

/// Added to each piece automatically. Shrinks old pieces away and limits how many exist at once.
public class BrokenPiece : MonoBehaviour
{
    public static int maxPieces = 250;
    static readonly LinkedList<BrokenPiece> live = new LinkedList<BrokenPiece>();

    Mesh mesh;
    float dieAt = float.PositiveInfinity;
    const float ShrinkTime = 0.6f;

    public void Begin(Mesh ownedMesh, float lifetime)
    {
        mesh = ownedMesh;
        if (lifetime > 0f) dieAt = Time.time + lifetime * Random.Range(0.8f, 1.2f);
        live.AddLast(this);
        if (live.Count > maxPieces)
        {
            BrokenPiece oldest = live.First.Value;
            live.RemoveFirst();
            if (oldest) oldest.dieAt = Mathf.Min(oldest.dieAt, Time.time);
        }
    }

    void Update()
    {
        if (Time.time < dieAt) return;
        float k = 1f - (Time.time - dieAt) / ShrinkTime;
        if (k <= 0f) Destroy(gameObject);
        else transform.localScale = Vector3.one * k;
    }

    void OnDestroy()
    {
        live.Remove(this);
        if (mesh) Destroy(mesh);
    }
}
