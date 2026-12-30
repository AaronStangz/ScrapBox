using UnityEditor;
using UnityEngine;

public static class RadioTowerMenu
{
    // Measurements of the model, in metres.
    const float Pad = 0.15f, Rise = 2.4f, Inner = 1.6f, Middle = 2.1f, DeckY = Pad + 5f * Rise;
    // The corners in the order the stairs visit them.
    static readonly Vector3[] Corners = { new Vector3(Middle, 0f, Middle), new Vector3(-Middle, 0f, Middle), new Vector3(-Middle, 0f, -Middle), new Vector3(Middle, 0f, -Middle) };

    [MenuItem("Tools/Junkyard/Add Radio Tower")]
    static void Add()
    {
        GameObject model = Find("radio_tower");
        if (!model) { EditorUtility.DisplayDialog("Junkyard", "radio_tower.fbx isn't in the project.", "OK"); return; }
        var tower = (GameObject)PrefabUtility.InstantiatePrefab(model);
        tower.name = "radio_tower";
        Undo.RegisterCreatedObjectUndo(tower, "Add Radio Tower");
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            RaycastHit hit;
            Transform cam = view.camera.transform;
            tower.transform.position = Physics.Raycast(cam.position, cam.forward, out hit, 200f) ? hit.point : view.pivot;
        }
        var root = new GameObject("colliders");
        root.transform.SetParent(tower.transform, false);
        Build(root);
        tower.AddComponent<RadioTower>();
        Selection.activeGameObject = tower;
    }

    public static void Build(GameObject go)
    {
        Box(go, new Vector3(0f, -0.20f, 0f), new Vector3(6.4f, 0.70f, 6.4f));
        // The ground level is open: just the four legs, so the player can walk under the tower.
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
                Box(go, new Vector3(sx * 1.4f, 1.30f, sz * 1.4f), new Vector3(0.24f, 2.30f, 0.24f));
        // Above that the lattice is one solid block, so nobody gets stuck between the bars.
        Box(go, new Vector3(0f, 8.58f, 0f), new Vector3(3.0f, 12.24f, 3.0f));

        for (int i = 0; i < 5; i++)
        {
            Vector3 from = Corners[i % 4], to = Corners[(i + 1) % 4], along = (to - from).normalized;
            Vector3 outward = ((from + to) * 0.5f).normalized;
            float y = Pad + Rise * i;
            // A smooth ramp through the middle of the steps: easy to walk up with any controller.
            Vector3 a = from + along * 0.34f + Vector3.up * y;
            Vector3 b = to - along * 0.66f + Vector3.up * (y + Rise);
            Quaternion tilt = Quaternion.LookRotation(b - a);
            Vector3 up = tilt * Vector3.up;
            Tilted(go, "stairs " + (i + 1), (a + b) * 0.5f - up * 0.1f, tilt, new Vector3(1.0f, 0.2f, (b - a).magnitude + 0.1f));
            Tilted(go, "rail " + (i + 1), (a + b) * 0.5f + outward * 0.54f + Vector3.up * 0.55f, tilt, new Vector3(0.08f, 1.0f, (b - a).magnitude));
            if (i == 0)
            {
                // Nothing solid beside the first flight now, so its inner rail needs a collider too.
                Tilted(go, "inner rail", (a + b) * 0.5f - outward * 0.54f + Vector3.up * 0.55f, tilt, new Vector3(0.08f, 1.0f, (b - a).magnitude));
                continue;
            }
            // Corner landing with rails on its two outer sides.
            float px = Mathf.Sign(from.x), pz = Mathf.Sign(from.z);
            Box(go, new Vector3(from.x, y - 0.06f, from.z), new Vector3(1.34f, 0.12f, 1.34f));
            Box(go, new Vector3(px * 2.64f, y + 0.55f, from.z), new Vector3(0.08f, 1.1f, 1.40f));
            Box(go, new Vector3(from.x, y + 0.55f, pz * 2.64f), new Vector3(1.40f, 1.1f, 0.08f));
        }

        // Deck, open where the last flight comes up, and its rails.
        Box(go, new Vector3(0f, DeckY - 0.07f, -0.70f), new Vector3(6.0f, 0.14f, 4.6f));
        Box(go, new Vector3(-2.22f, DeckY - 0.07f, 2.3f), new Vector3(1.56f, 0.14f, 1.4f));
        float rail = DeckY + 0.55f;
        Box(go, new Vector3(3.0f, rail, -0.70f), new Vector3(0.08f, 1.1f, 4.6f));
        Box(go, new Vector3(0f, rail, -3.0f), new Vector3(6.0f, 1.1f, 0.08f));
        Box(go, new Vector3(-3.0f, rail, 0f), new Vector3(0.08f, 1.1f, 6.0f));
        Box(go, new Vector3(-2.3f, rail, 3.0f), new Vector3(1.4f, 1.1f, 0.08f));
        Box(go, new Vector3(0.7f, rail, 1.6f), new Vector3(4.6f, 1.1f, 0.08f));
        // The DJ's tyre chair.
        Box(go, new Vector3(-2.15f, DeckY + 0.21f, -0.55f), new Vector3(0.60f, 0.42f, 0.60f));
    }

    static void Tilted(GameObject parent, string title, Vector3 position, Quaternion rotation, Vector3 size)
    {
        var child = new GameObject(title);
        child.transform.SetParent(parent.transform, false);
        child.transform.localPosition = position;
        child.transform.localRotation = rotation;
        Box(child, Vector3.zero, size);
    }

    static void Box(GameObject go, Vector3 center, Vector3 size)
    {
        var b = go.AddComponent<BoxCollider>();
        b.center = center;
        b.size = size;
    }

    static GameObject Find(string assetName)
    {
        foreach (string guid in AssetDatabase.FindAssets(assetName + " t:Model"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith("/" + assetName + ".fbx")) return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        return null;
    }
}
