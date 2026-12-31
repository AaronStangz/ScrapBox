using UnityEngine;

// Spawns an object under a parent once enough junk has been cleared.
// Needs a JunkSlider in the scene, because that script does the counting.
public class NoteJunkSpawner : MonoBehaviour
{
    [Tooltip("The JunkSlider in your scene. Leave empty to find it automatically.")]
    [SerializeField] private JunkSlider junkSlider;

    [Tooltip("How many pieces of junk must be cleared.")]
    [SerializeField, Min(1)] private int junkNeeded = 10;

    [Tooltip("The prefab to spawn. Drag it from the Project window.")]
    [SerializeField] private GameObject prefab;

    [Tooltip("The spawned object becomes a child of this. Drag it from the Hierarchy.")]
    [SerializeField] private Transform parent;

    [Tooltip("Position relative to the parent. 0,0,0 = exactly on the parent.")]
    [SerializeField] private Vector3 offset = Vector3.zero;

    [Tooltip("Off = spawn once. On = spawn again every time that much more junk is cleared.")]
    [SerializeField] private bool repeat = false;

    private int nextSpawnAt;

    private void Start()
    {
        if (junkSlider == null) junkSlider = FindAnyObjectByType<JunkSlider>();

        if (junkSlider == null || prefab == null || parent == null)
        {
            Debug.LogError("NotJunkSpawner: needs a JunkSlider in the scene, plus the Prefab and Parent boxes filled in.", this);
            enabled = false;
            return;
        }

        nextSpawnAt = junkNeeded;
    }

    private void Update()
    {
        // A loop, in case enough junk for several spawns is cleared at once.
        while (junkSlider.Cleared >= nextSpawnAt)
        {
            Spawn();

            if (!repeat)
            {
                enabled = false; // done, stop checking
                return;
            }
            nextSpawnAt += junkNeeded;
        }
    }

    private void Spawn()
    {
        if (parent == null)
        {
            Debug.LogWarning("NotJunkSpawner: the parent was destroyed, so nothing was spawned.", this);
            return;
        }

        GameObject spawned = Instantiate(prefab, parent);
        spawned.transform.localPosition = offset;
    }
}