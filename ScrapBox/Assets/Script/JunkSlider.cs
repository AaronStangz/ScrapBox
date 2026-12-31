using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Put this on any object and drag a UI Slider into the Slider box.
// Full = all junk still there, empty = all gone.
// To add one to the scene: top menu > Tools > Add Junk Slider To Scene.
public class JunkSlider : MonoBehaviour
{
    [Tooltip("Drag the UI Slider from the Hierarchy into here.")]
    [SerializeField] private UnityEngine.UI.Slider slider;

    [Tooltip("Name of the layer to count. Capitals don't matter.")]
    [SerializeField] private string layerName = "junk";

    [Tooltip("How long to wait before the first count, in seconds.")]
    [SerializeField, Min(0f)] private float startDelay = 2f;

    [Tooltip("How often to search the scene for new junk, in seconds.")]
    [SerializeField, Min(1f)] private float checkEvery = 60f;

    [System.Serializable]
    private class Unlock
    {
        [Tooltip("How many pieces of junk must be cleared.")]
        [Min(1)] public int junkCleared = 10;

        [Tooltip("Scene objects to turn on when that much junk is gone.")]
        public GameObject[] items;

        [System.NonSerialized] public bool done;
    }

    [Tooltip("Items that turn on once enough junk is cleared. They are hidden when the game starts.")]
    [SerializeField] private Unlock[] unlocks = new Unlock[0];

    public int Total { get; private set; }
    public int Left { get; private set; }

    // Junk cleared so far. Only goes up, even when new junk appears. Unlocks upgrades.
    public int Cleared { get; private set; }

    private List<GameObject> junk = new List<GameObject>();
    // Everything already counted, so picking up and dropping one piece can't count twice.
    private readonly HashSet<GameObject> clearedJunk = new HashSet<GameObject>();
    private int layer;
    private float nextCheck;
    private bool hasCounted;

    private void Awake()
    {
        // If the box is empty, use a slider on this same object.
        if (slider == null) slider = GetComponent<UnityEngine.UI.Slider>();
        if (slider == null)
        {
            Debug.LogError("JunkSlider: drag a UI Slider into the Slider box in the Inspector.", this);
            enabled = false;
            return;
        }
        slider.interactable = false; // display only, the player can't drag it

        // Hide every locked item until enough junk is cleared.
        foreach (Unlock unlock in unlocks)
            SetItems(unlock, false);
    }

    private void Start()
    {
        layer = FindLayer();
        if (layer == -1)
        {
            Debug.LogError($"JunkSlider: there is no layer named \"{layerName}\".", this);
            enabled = false;
            return;
        }

        // Show a full bar until the first count happens.
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.value = 1;
        nextCheck = Time.time + startDelay;
    }

    // Searches the whole scene again, so junk added during play gets counted.
    private void Recount()
    {
        junk.RemoveAll(IsCleared); // count anything cleared since the last frame
        hasCounted = true;
        nextCheck = Time.time + checkEvery;
        junk = FindJunk(layer);
        Left = junk.Count;
        Total = Mathf.Max(Total, Left); // only grows if there's more junk than ever before

        slider.maxValue = Mathf.Max(1, Total);
        slider.value = Left;
        CheckUnlocks();
    }

    private void Update()
    {
        if (Time.time >= nextCheck)
        {
            Recount();
            return;
        }
        if (!hasCounted) return; // still waiting for the first count

        // Every frame: drop anything destroyed, disabled, or moved to another layer.
        junk.RemoveAll(IsCleared);

        if (junk.Count == Left) return;
        Left = junk.Count;
        slider.value = Left;
        CheckUnlocks();
    }

    // Turns on each group once, when enough junk has been cleared.
    private void CheckUnlocks()
    {
        foreach (Unlock unlock in unlocks)
        {
            if (unlock.done || Cleared < unlock.junkCleared) continue;
            unlock.done = true;
            SetItems(unlock, true);
        }
    }

    private static void SetItems(Unlock unlock, bool active)
    {
        foreach (GameObject item in unlock.items)
            if (item != null) item.SetActive(active); // skips empty boxes and destroyed items
    }

    private bool IsCleared(GameObject o)
    {
        if (o != null && o.activeInHierarchy && o.layer == layer) return false;
        if (clearedJunk.Add(o)) Cleared++;
        return true;
    }

    private int FindLayer()
    {
        for (int i = 0; i < 32; i++)
            if (string.Equals(LayerMask.LayerToName(i), layerName.Trim(), System.StringComparison.OrdinalIgnoreCase)
                && layerName.Trim().Length > 0)
                return i;
        return -1;
    }

    // Every active object on the layer, in all loaded scenes.
    private static List<GameObject> FindJunk(int layer)
    {
        var found = new List<GameObject>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;

            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>())
                    if (t.gameObject.layer == layer)
                        found.Add(t.gameObject);
        }
        return found;
    }

#if UNITY_EDITOR
    // Everything below only exists in the Unity Editor, not in your built game.

    private string CountText()
    {
        if (Application.isPlaying && hasCounted) return $"Junk left: {Left} / {Total}";
        if (Application.isPlaying && enabled) return "Waiting to count...";
        int found = FindLayer();
        return found == -1
            ? $"No layer named \"{layerName}\""
            : $"Junk in scene: {FindJunk(found).Count}";
    }

    [UnityEditor.CustomEditor(typeof(JunkSlider))]
    private class JunkSliderEditor : UnityEditor.Editor
    {
        public override UnityEngine.UIElements.VisualElement CreateInspectorGUI()
        {
            var root = new UnityEngine.UIElements.VisualElement();

            var count = new UnityEngine.UIElements.Label();
            count.style.fontSize = 18;
            count.style.marginTop = 6;
            count.style.marginBottom = 6;
            root.Add(count);

            UnityEditor.UIElements.InspectorElement.FillDefaultInspector(root, serializedObject, this);

            // Refresh the number twice a second, in and out of Play mode.
            void Refresh()
            {
                if (target != null) count.text = ((JunkSlider)target).CountText();
            }
            Refresh();
            root.schedule.Execute(Refresh).Every(500);
            return root;
        }
    }

    [UnityEditor.MenuItem("Tools/Add Junk Slider To Scene")]
    private static void AddToScene()
    {
        var canvasObject = new GameObject("JunkCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
        canvasObject.layer = LayerMask.NameToLayer("UI");
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

        var scaler = canvasObject.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var sprites = new UnityEngine.UI.DefaultControls.Resources
        {
            standard = UnityEditor.AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
            background = UnityEditor.AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
            knob = UnityEditor.AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd")
        };
        GameObject sliderObject = UnityEngine.UI.DefaultControls.CreateSlider(sprites);
        sliderObject.name = "JunkSlider";
        sliderObject.transform.SetParent(canvasObject.transform, false);

        // Top centre of the screen.
        var rect = sliderObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0, -40);
        rect.sizeDelta = new Vector2(600, 40);

        // Remove the drag handle and let the fill cover the whole bar.
        var bar = sliderObject.GetComponent<UnityEngine.UI.Slider>();
        GameObject handleArea = bar.handleRect.parent.gameObject;
        bar.targetGraphic = null;
        bar.handleRect = null;
        DestroyImmediate(handleArea);

        var fillArea = (RectTransform)bar.fillRect.parent;
        fillArea.offsetMin = fillArea.offsetMax = Vector2.zero;
        bar.fillRect.sizeDelta = Vector2.zero;
        bar.fillRect.GetComponent<UnityEngine.UI.Image>().color = new Color(0.3f, 0.8f, 0.35f);
        bar.value = bar.maxValue;

        sliderObject.AddComponent<JunkSlider>().slider = bar;

        UnityEditor.Undo.RegisterCreatedObjectUndo(canvasObject, "Add Junk Slider");
        UnityEditor.Selection.activeGameObject = sliderObject;
    }
#endif
}