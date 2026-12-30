using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class CrushedCarStacksMenu
{
    class Piece
    {
        public string name; public bool stacks; public Vector3 top; public float turn; public float[][] boxes;
        public Piece(string n, bool s, Vector3 t, float y, params float[][] b) { name = n; stacks = s; top = t; turn = y; boxes = b; }
    }

    // Name, does it stack, where the next one sits, how the top car is turned.
    // Colliders: centre, turn, size.
    static readonly Piece[] Pieces =
    {
        new Piece("crushed_stack_neat", true, new Vector3(0.06f, 1.141f, 0.1f), -4f,
            new[] { 0.004f, 0.258f, -0.003f, 0f, 0f, 0f, 1.927f, 0.51f, 4.39f }, new[] { -0.088f, 0.651f, -0.118f, 0f, -176f, -1f, 1.742f, 0.501f, 3.555f }, new[] { 0.063f, 1.025f, 0.101f, 0f, -4f, 0.5f, 1.933f, 0.501f, 4.364f }),
        new Piece("crushed_stack_messy", true, new Vector3(-0.12f, 1.496f, 0.05f), 9f,
            new[] { -0.015f, 0.256f, 0.031f, 0f, 0f, 0f, 2.052f, 0.507f, 4.657f }, new[] { -0.146f, 0.644f, 0.217f, 0f, 14f, -2f, 1.933f, 0.501f, 4.364f }, new[] { 0.19f, 1.005f, -0.15f, 1f, -22f, 3f, 1.742f, 0.501f, 3.555f }, new[] { -0.115f, 1.382f, 0.046f, 0f, 9f, -0.5f, 1.927f, 0.51f, 4.39f }),
        new Piece("crushed_stack_tall", true, new Vector3(-0.02f, 2.171f, 0.1f), -10f,
            new[] { 0.005f, 0.253f, 0.001f, 0f, 0f, 0f, 1.933f, 0.501f, 4.364f }, new[] { 0.13f, 0.638f, 0.02f, 0f, -183f, -1.5f, 2.052f, 0.507f, 4.657f }, new[] { -0.143f, 1.012f, -0.179f, 1f, -7f, 1.5f, 1.927f, 0.51f, 4.39f }, new[] { 0.148f, 1.381f, 0.208f, -1f, -170f, -2f, 1.742f, 0.501f, 3.555f }, new[] { -0.163f, 1.724f, -0.047f, 0.5f, 5f, 2f, 1.933f, 0.501f, 4.364f }, new[] { -0.038f, 2.074f, 0.128f, 0f, -10f, -0.5f, 2.052f, 0.507f, 4.657f }),
        new Piece("crushed_car_blue", true, new Vector3(0f, 0.388f, 0f), 0f,
            new[] { 0.005f, 0.253f, 0.001f, 0f, 0f, 0f, 1.933f, 0.501f, 4.364f }),
        new Piece("crushed_car_yellow", true, new Vector3(0f, 0.389f, 0f), 0f,
            new[] { 0.004f, 0.253f, -0.001f, 0f, 0f, 0f, 1.742f, 0.501f, 3.555f }),
        new Piece("crushed_car_red", true, new Vector3(0f, 0.395f, 0f), 0f,
            new[] { -0.015f, 0.256f, 0.031f, 0f, 0f, 0f, 2.052f, 0.507f, 4.657f }),
        new Piece("crushed_car_green", true, new Vector3(0f, 0.401f, 0f), 0f,
            new[] { 0.004f, 0.258f, -0.003f, 0f, 0f, 0f, 1.927f, 0.51f, 4.39f }),
        new Piece("crushed_sign", false, Vector3.zero, 0f,
            new[] { 0f, 0.56f, 0f, 0f, 0f, 0f, 0.62f, 1.12f, 0.12f }),
        new Piece("crushed_tyre", false, Vector3.zero, 0f,
            new[] { 0f, 0.1f, 0f, 0f, 0f, 0f, 0.6f, 0.2f, 0.6f }),
        new Piece("crushed_stack_neat_2", true, new Vector3(0.06f, 1.141f, 0.1f), -4f,
            new[] { 0.004f, 0.258f, -0.003f, 0f, 0f, 0f, 1.927f, 0.51f, 4.39f }, new[] { -0.088f, 0.651f, -0.118f, 0f, -176f, -1f, 1.742f, 0.501f, 3.555f }, new[] { 0.063f, 1.025f, 0.101f, 0f, -4f, 0.5f, 1.933f, 0.501f, 4.364f }),
        new Piece("crushed_stack_messy_2", true, new Vector3(-0.12f, 1.496f, 0.05f), 9f,
            new[] { -0.015f, 0.256f, 0.031f, 0f, 0f, 0f, 2.052f, 0.507f, 4.657f }, new[] { -0.146f, 0.644f, 0.217f, 0f, 14f, -2f, 1.933f, 0.501f, 4.364f }, new[] { 0.19f, 1.005f, -0.15f, 1f, -22f, 3f, 1.742f, 0.501f, 3.555f }, new[] { -0.115f, 1.382f, 0.046f, 0f, 9f, -0.5f, 1.927f, 0.51f, 4.39f }),
        new Piece("crushed_stack_tall_2", true, new Vector3(-0.02f, 2.171f, 0.1f), -10f,
            new[] { 0.005f, 0.253f, 0.001f, 0f, 0f, 0f, 1.933f, 0.501f, 4.364f }, new[] { 0.13f, 0.638f, 0.02f, 0f, -183f, -1.5f, 2.052f, 0.507f, 4.657f }, new[] { -0.143f, 1.012f, -0.179f, 1f, -7f, 1.5f, 1.927f, 0.51f, 4.39f }, new[] { 0.148f, 1.381f, 0.208f, -1f, -170f, -2f, 1.742f, 0.501f, 3.555f }, new[] { -0.163f, 1.724f, -0.047f, 0.5f, 5f, 2f, 1.933f, 0.501f, 4.364f }, new[] { -0.038f, 2.074f, 0.128f, 0f, -10f, -0.5f, 2.052f, 0.507f, 4.657f }),
        new Piece("crushed_car_pink", true, new Vector3(0f, 0.388f, 0f), 0f,
            new[] { 0.005f, 0.253f, 0.001f, 0f, 0f, 0f, 1.933f, 0.501f, 4.364f }),
        new Piece("crushed_car_teal", true, new Vector3(0f, 0.389f, 0f), 0f,
            new[] { 0.004f, 0.253f, -0.001f, 0f, 0f, 0f, 1.742f, 0.501f, 3.555f }),
        new Piece("crushed_car_white", true, new Vector3(0f, 0.395f, 0f), 0f,
            new[] { -0.015f, 0.256f, 0.031f, 0f, 0f, 0f, 2.052f, 0.507f, 4.657f }),
        new Piece("crushed_car_purple", true, new Vector3(0f, 0.401f, 0f), 0f,
            new[] { 0.004f, 0.258f, -0.003f, 0f, 0f, 0f, 1.927f, 0.51f, 4.39f }),
        new Piece("crushed_sign_2", false, Vector3.zero, 0f,
            new[] { 0f, 0.56f, 0f, 0f, 0f, 0f, 0.62f, 1.12f, 0.12f }),
        new Piece("crushed_tyre_2", false, Vector3.zero, 0f,
            new[] { 0f, 0.1f, 0f, 0f, 0f, 0f, 0.6f, 0.2f, 0.6f }),
    };

    [MenuItem("Tools/Junkyard/Add Crushed Car Stacks")]
    static void AddStacks()
    {
        Place("crushed_stack_neat", "crushed_stack_messy", "crushed_stack_tall", "crushed_sign", "crushed_tyre");
    }

    [MenuItem("Tools/Junkyard/Add Crushed Car Stacks (Set 2)")]
    static void AddStacks2()
    {
        Place("crushed_stack_neat_2", "crushed_stack_messy_2", "crushed_stack_tall_2", "crushed_sign_2", "crushed_tyre_2");
    }

    [MenuItem("Tools/Junkyard/Add Single Crushed Cars")]
    static void AddCars()
    {
        Place("crushed_car_blue", "crushed_car_yellow", "crushed_car_red", "crushed_car_green",
              "crushed_car_pink", "crushed_car_teal", "crushed_car_white", "crushed_car_purple");
    }

    [MenuItem("Tools/Junkyard/Stack Selected Cars")]
    static void StackSelected()
    {
        var cars = new List<StackableCar>();
        foreach (GameObject go in Selection.gameObjects)
        {
            StackableCar c = go.GetComponentInParent<StackableCar>();
            if (!c) c = SetUp(go); // dragged in by hand
            if (c && !cars.Contains(c)) cars.Add(c);
        }
        if (cars.Count < 2) { EditorUtility.DisplayDialog("Junkyard", "Select two or more crushed cars or stacks first.", "OK"); return; }

        // The lowest one stays where it is. The others go on top.
        cars.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));
        for (int i = 1; i < cars.Count; i++)
        {
            if (cars[i].below) continue; // already standing on something, it comes along with that
            Undo.RecordObject(cars[i].transform, "Stack Cars");
            Undo.RecordObject(cars[i], "Stack Cars");
            StackableCar under = cars[0].Top();
            Undo.RecordObject(under, "Stack Cars");
            if (!cars[i].StackOn(under, false)) continue;
            EditorUtility.SetDirty(cars[i]);
            EditorUtility.SetDirty(under);
            // Bring along whatever stood on it.
            for (StackableCar c = cars[i]; c.above; c = c.above)
            {
                Undo.RecordObject(c.above.transform, "Stack Cars");
                c.above.transform.position = c.transform.TransformPoint(c.topPoint);
                c.above.transform.rotation = Quaternion.Euler(0f, c.transform.eulerAngles.y + c.topTurn + c.above.turnOnTop, 0f);
            }
        }
    }

    static void Place(params string[] names)
    {
        Vector3 at = Vector3.zero;
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            RaycastHit hit;
            Transform cam = view.camera.transform;
            at = Physics.Raycast(cam.position, cam.forward, out hit, 200f) ? hit.point : view.pivot;
        }
        var made = new List<GameObject>();
        float x = 0f;
        foreach (string n in names)
        {
            GameObject model = Find(n);
            if (!model) { EditorUtility.DisplayDialog("Junkyard", n + ".fbx isn't in the project.", "OK"); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = n;
            Undo.RegisterCreatedObjectUndo(go, "Add Crushed Cars");
            go.transform.position = at + new Vector3(x, 0f, 0f);
            SetUp(go);
            made.Add(go);
            x += n.StartsWith("crushed_sign") || n.StartsWith("crushed_tyre") ? 1f : n.StartsWith("crushed_stack_tall") ? 2.4f : 3.8f;
        }
        Selection.objects = made.ToArray();
    }

    static StackableCar SetUp(GameObject go)
    {
        foreach (Piece p in Pieces)
        {
            if (go.name != p.name && !go.name.StartsWith(p.name + " ")) continue;
            if (!go.GetComponentInChildren<Collider>())
                foreach (float[] b in p.boxes)
                {
                    var c = new GameObject("collider");
                    Undo.RegisterCreatedObjectUndo(c, "Add Collider");
                    c.transform.SetParent(go.transform, false);
                    c.transform.localPosition = new Vector3(b[0], b[1], b[2]);
                    c.transform.localRotation = Quaternion.AngleAxis(b[4], Vector3.up) * Quaternion.AngleAxis(b[5], Vector3.forward) * Quaternion.AngleAxis(b[3], Vector3.right);
                    c.AddComponent<BoxCollider>().size = new Vector3(b[6], b[7], b[8]);
                }
            if (!p.stacks) return null;
            StackableCar s = go.GetComponent<StackableCar>();
            if (!s) s = Undo.AddComponent<StackableCar>(go);
            s.topPoint = p.top;
            s.topTurn = p.turn;
            return s;
        }
        return null;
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
