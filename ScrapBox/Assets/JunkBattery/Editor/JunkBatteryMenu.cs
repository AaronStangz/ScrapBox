using UnityEditor;
using UnityEngine;

public static class JunkBatteryMenu
{
    [MenuItem("Tools/Junkyard/Add Battery")]
    static void Add()
    {
        GameObject model = null;
        foreach (string guid in AssetDatabase.FindAssets("junk_battery t:Model"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith("/junk_battery.fbx")) model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        if (!model) { EditorUtility.DisplayDialog("Junkyard", "junk_battery.fbx isn't in the project.", "OK"); return; }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        go.name = "junk_battery";
        Undo.RegisterCreatedObjectUndo(go, "Add Battery");
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            RaycastHit hit;
            Transform cam = view.camera.transform;
            go.transform.position = Physics.Raycast(cam.position, cam.forward, out hit, 200f) ? hit.point : view.pivot;
        }
        var box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.18f, 0f);
        box.size = new Vector3(0.49f, 0.36f, 0.31f);
        go.AddComponent<Rigidbody>().mass = 18f;
        Selection.activeGameObject = go;
    }
}
