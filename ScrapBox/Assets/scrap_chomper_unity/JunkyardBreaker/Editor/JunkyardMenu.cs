using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// Tools > Junkyard: one-click setup.
public static class JunkyardMenu
{
    [MenuItem("Tools/Junkyard/Make Selected Props Breakable")]
    static void MakeBreakable()
    {
        var reimport = new HashSet<string>();
        var done = new HashSet<GameObject>();
        int unreadable = 0;
        foreach (GameObject root in Selection.gameObjects)
        {
            if (EditorUtility.IsPersistent(root)) continue; // only objects in the scene or an open prefab
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                GameObject go = mf.gameObject;
                if (!mf.sharedMesh || !go.GetComponent<MeshRenderer>() || !done.Add(go)) continue;
                if (go.name.StartsWith("compactor") || go.name.StartsWith("yard_ground") || go.GetComponentInParent<ScrapChomper>()) continue;

                if (!go.GetComponentInParent<Breakable>()) Undo.AddComponent<Breakable>(go);
                if (!go.GetComponentInParent<Collider>()) Undo.AddComponent<MeshCollider>(go).sharedMesh = mf.sharedMesh;

                // Static batching merges meshes at play time, which would stop props breaking one by one.
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
                if ((flags & StaticEditorFlags.BatchingStatic) != 0)
                {
                    Undo.RecordObject(go, "Make Breakable");
                    GameObjectUtility.SetStaticEditorFlags(go, flags & ~StaticEditorFlags.BatchingStatic);
                }

                string path = AssetDatabase.GetAssetPath(mf.sharedMesh);
                if (AssetImporter.GetAtPath(path) is ModelImporter) reimport.Add(path);
                else if (!mf.sharedMesh.isReadable) unreadable++;
            }
        }
        foreach (string path in reimport)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer.isReadable) continue;
            importer.isReadable = true;
            importer.SaveAndReimport();
        }
        string message = done.Count == 0 ? "Select some props in the Hierarchy first." : "Set up " + done.Count + " object(s).";
        if (unreadable > 0) message += "\n\n" + unreadable + " mesh(es) can't be read by scripts, so they will break into plain box pieces. Use the OBJ versions from the junkyard kit to get proper pieces.";
        EditorUtility.DisplayDialog("Junkyard", message, "OK");
    }

    [MenuItem("Tools/Junkyard/Give Player The Scrap Chomper")]
    static void GiveTool()
    {
        Camera cam = Selection.activeGameObject ? Selection.activeGameObject.GetComponentInChildren<Camera>() : null;
        if (!cam) cam = Camera.main;
        GameObject model = null;
        foreach (string guid in AssetDatabase.FindAssets("scrap_chomper t:Model"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith("scrap_chomper.fbx")) model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        if (!cam || !model)
        {
            EditorUtility.DisplayDialog("Junkyard", !cam ? "No camera found. Select your player's camera and try again." : "scrap_chomper.fbx isn't in the project.", "OK");
            return;
        }
        var tool = (GameObject)PrefabUtility.InstantiatePrefab(model);
        Undo.RegisterCreatedObjectUndo(tool, "Give Scrap Chomper");
        tool.transform.SetParent(cam.transform, false);
        tool.transform.localPosition = new Vector3(0.46f, -0.40f, 0.62f);
        tool.transform.localRotation = Quaternion.Euler(-9f, -28f, 0f);
        tool.AddComponent<ScrapChomper>().aimFrom = cam.transform;
        if (cam.nearClipPlane > 0.1f) { Undo.RecordObject(cam, "Near clip"); cam.nearClipPlane = 0.1f; }
        Selection.activeGameObject = tool;
    }
}
