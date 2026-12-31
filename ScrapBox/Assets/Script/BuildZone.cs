using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Put this on an empty GameObject with a BoxCollider. The box is the drop area.
[RequireComponent(typeof(BoxCollider))]
public class BuildZone : MonoBehaviour
{
    [Header("Amount needed (0 = not needed)")]
    [Min(0)] public int trashBlocksNeeded = 5;
    [Min(0)] public int woodScrapNeeded = 5;

    [Header("Building")]
    public GameObject buildingPrefab;
    public Transform buildSpot;
    [Tooltip("On: can only build once. Off: can be filled and used again.")]
    public bool buildOnlyOnce = true;

    [Header("Button")]
    public Transform button;
    public float pressDistance = 3f;

    [Header("Optional")]
    public TMP_Text statusText;

    readonly List<BuildMaterial> trash = new List<BuildMaterial>();
    readonly List<BuildMaterial> wood = new List<BuildMaterial>();

    Transform player;
    BoxCollider box;
    Renderer buttonRenderer;
    float nextCheck;
    bool finished;

    bool IsFull => trash.Count >= trashBlocksNeeded && wood.Count >= woodScrapNeeded;

    void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    void Awake()
    {
        box = GetComponent<BoxCollider>();
        box.isTrigger = true;
        if (button != null) buttonRenderer = button.GetComponentInChildren<Renderer>();
    }

    // Finds the player by itself, even if they spawn late or respawn.
    void FindPlayer()
    {
        if (player != null && player.gameObject.activeInHierarchy) return;
        player = null;

        // 1. An object tagged "Player"
        GameObject tagged = GameObject.FindWithTag("Player");
        if (tagged != null)
        {
            player = tagged.transform;
            return;
        }

        // 2. Anything with a CharacterController
        CharacterController controller = FindAnyObjectByType<CharacterController>();
        if (controller != null) player = controller.transform;
    }

    void Update()
    {
        if (finished) return;

        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + 0.2f;
            FindPlayer();
            CountMaterials();
            UpdateDisplay();
        }

        if (PlayerIsNearButton() && PressedE()) Build();
    }

    // Also works from a UI Button's OnClick.
    public void Build()
    {
        if (finished) return;

        CountMaterials();
        if (!IsFull) return;

        if (buildingPrefab == null || buildSpot == null)
        {
            Debug.LogWarning("BuildZone: set Building Prefab and Build Spot.", this);
            return;
        }

        // Use up only what is needed. Extras stay in the area.
        UseUp(trash, trashBlocksNeeded);
        UseUp(wood, woodScrapNeeded);

        Instantiate(buildingPrefab, buildSpot.position, buildSpot.rotation);
        finished = buildOnlyOnce;

        if (finished)
        {
            // Built: remove the button, the text and this zone.
            if (button != null) Destroy(button.gameObject);
            if (statusText != null) Destroy(statusText.gameObject);
            Destroy(gameObject);
            return;
        }

        CountMaterials();
        UpdateDisplay();
    }

    void CountMaterials()
    {
        trash.Clear();
        wood.Clear();

        Vector3 scale = transform.lossyScale;
        Vector3 halfSize = Vector3.Scale(box.size * 0.5f,
            new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));

        Collider[] hits = Physics.OverlapBox(transform.TransformPoint(box.center), halfSize,
            transform.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);

        foreach (Collider hit in hits)
        {
            BuildMaterial item = hit.GetComponentInParent<BuildMaterial>();
            if (item == null) continue;

            // An object with several colliders only counts once.
            List<BuildMaterial> list = item.kind == MaterialKind.TrashBlock ? trash : wood;
            if (!list.Contains(item)) list.Add(item);
        }
    }

    static void UseUp(List<BuildMaterial> items, int amount)
    {
        for (int i = 0; i < amount; i++)
        {
            items[i].gameObject.SetActive(false);
            Destroy(items[i].gameObject);
        }
    }

    void UpdateDisplay()
    {
        if (buttonRenderer != null)
            buttonRenderer.material.color = IsFull && !finished ? Color.green : Color.red;

        if (statusText == null) return;

        if (finished) statusText.text = "Built!";
        else if (IsFull) statusText.text = "Press E to build";
        else statusText.text =
            $"Trash Block {Mathf.Min(trash.Count, trashBlocksNeeded)}/{trashBlocksNeeded}\n" +
            $"Wood Scrap {Mathf.Min(wood.Count, woodScrapNeeded)}/{woodScrapNeeded}";
    }

    bool PlayerIsNearButton()
    {
        if (button == null) return false;

        // 3. No player found: use the main camera's position
        Transform who = player;
        if (who == null && Camera.main != null) who = Camera.main.transform;

        return who != null && Vector3.Distance(who.position, button.position) <= pressDistance;
    }

    // Works with either the old or the new Unity input system.
    static bool PressedE()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.E);
#elif ENABLE_INPUT_SYSTEM
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        return keyboard != null && keyboard.eKey.wasPressedThisFrame;
#else
        return false;
#endif
    }
}