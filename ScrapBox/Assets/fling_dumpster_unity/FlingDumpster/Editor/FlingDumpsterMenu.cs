using UnityEditor;
using UnityEngine;

public static class FlingDumpsterMenu
{
    [MenuItem("Tools/Junkyard/Add Fling Dumpster And Button")]
    static void Add()
    {
        GameObject binModel = Find("fling_dumpster"), buttonModel = Find("launch_button");
        if (!binModel || !buttonModel) { EditorUtility.DisplayDialog("Junkyard", "fling_dumpster.fbx or launch_button.fbx isn't in the project.", "OK"); return; }

        Vector3 spot = Vector3.zero;
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            RaycastHit hit;
            Transform cam = view.camera.transform;
            spot = Physics.Raycast(cam.position, cam.forward, out hit, 200f) ? hit.point : view.pivot;
        }

        var bin = (GameObject)PrefabUtility.InstantiatePrefab(binModel);
        bin.name = "fling_dumpster";
        Undo.RegisterCreatedObjectUndo(bin, "Add Fling Dumpster");
        bin.transform.position = spot;
        // Plain boxes, open at the front. The walls are thick so fast cubes can't slip through.
        Box(bin, new Vector3(0f, 0.40f, 0f), new Vector3(4.7f, 0.30f, 5.6f));
        Box(bin, new Vector3(-2.47f, 1.20f, -0.05f), new Vector3(0.25f, 1.7f, 5.6f));
        Box(bin, new Vector3(2.47f, 1.20f, -0.05f), new Vector3(0.25f, 1.7f, 5.6f));
        Box(bin, new Vector3(0f, 0.90f, -2.95f), new Vector3(5.1f, 1.15f, 0.30f));
        Box(bin, new Vector3(-2.47f, 1.50f, 2.68f), new Vector3(0.22f, 3.0f, 0.24f));
        Box(bin, new Vector3(2.47f, 1.50f, 2.68f), new Vector3(0.22f, 3.0f, 0.24f));
        Box(bin, new Vector3(0f, 3.02f, 2.68f), new Vector3(5.3f, 0.34f, 0.30f));
        Box(bin, new Vector3(-2.95f, 0.50f, -0.75f), new Vector3(0.62f, 0.95f, 1.3f));
        // Loading ramp: a tilted box on its own child, so the player can walk up.
        var ramp = new GameObject("ramp collider");
        ramp.transform.SetParent(bin.transform, false);
        ramp.transform.localPosition = new Vector3(0f, 0.22f, 3.35f);
        ramp.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
        Box(ramp, Vector3.zero, new Vector3(4.5f, 0.10f, 1.42f));
        var launcher = bin.AddComponent<FlingDumpster>();

        var button = (GameObject)PrefabUtility.InstantiatePrefab(buttonModel);
        button.name = "launch_button";
        Undo.RegisterCreatedObjectUndo(button, "Add Launch Button");
        button.transform.position = spot + new Vector3(5f, 0f, 2f);
        button.transform.rotation = Quaternion.identity;
        Box(button, new Vector3(0f, 0.10f, 0f), new Vector3(0.6f, 0.2f, 0.6f));
        Box(button, new Vector3(0f, 0.62f, 0f), new Vector3(0.46f, 1.05f, 0.46f));
        Box(button, new Vector3(0f, 1.27f, -0.2f), new Vector3(0.62f, 0.34f, 0.06f));
        button.AddComponent<LaunchButton>().dumpster = launcher;
        Selection.activeGameObject = bin;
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
