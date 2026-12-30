using UnityEditor;
using UnityEngine;

public static class NailGooseMenu
{
    [MenuItem("Tools/Junkyard/Give Player The Nail Goose")]
    static void Give()
    {
        Camera cam = Selection.activeGameObject ? Selection.activeGameObject.GetComponentInChildren<Camera>() : null;
        if (!cam) cam = Camera.main;
        GameObject model = Find("nail_goose");
        if (!cam || !model)
        {
            EditorUtility.DisplayDialog("Junkyard", !cam ? "No camera found. Select your player's camera and try again." : "nail_goose.fbx isn't in the project.", "OK");
            return;
        }
        if (cam.GetComponentInChildren<NailGoose>(true)) { EditorUtility.DisplayDialog("Junkyard", "This camera already has a goose.", "OK"); return; }

        var goose = (GameObject)PrefabUtility.InstantiatePrefab(model);
        Undo.RegisterCreatedObjectUndo(goose, "Give Nail Goose");
        goose.transform.SetParent(cam.transform, false);
        goose.transform.localPosition = new Vector3(0.47f, -0.48f, 0.62f);
        goose.transform.localRotation = Quaternion.Euler(-6f, -25f, 0f);
        var script = goose.AddComponent<NailGoose>();
        script.peckSound = Sound("goose_peck");
        script.honkSound = Sound("goose_honk");
        if (cam.nearClipPlane > 0.05f) { Undo.RecordObject(cam, "Near clip"); cam.nearClipPlane = 0.05f; }
        Selection.activeGameObject = goose;
    }

    static AudioClip Sound(string assetName)
    {
        foreach (string guid in AssetDatabase.FindAssets(assetName + " t:AudioClip")) return AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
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
