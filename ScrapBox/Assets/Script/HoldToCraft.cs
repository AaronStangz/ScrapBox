using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Put this on the object the player walks up to.
// The object needs a collider with Is Trigger ticked: that collider is the area.
public class HoldToCraft : MonoBehaviour
{
    [Header("References")]
    public MainManager Manager;     // Found automatically if empty
    public Transform Player;        // Found by the "Player" tag if empty

    [Header("Crafting")]
    public int ScrapCost = 10;
    public float HoldTime = 1.5f;
    public bool DeleteAfterCraft = true;    // Deletes this object once the item spawns

    [Header("Spawning")]
    public GameObject ItemPrefab;
    public Transform SpawnPoint;    // Spawns 1 unit above this object if empty

    [Header("UI (optional)")]
    public TMP_Text PromptText;
    public Slider ProgressBar;      // Fills while E is held

    float holdTimer;
    bool mustRelease;               // Stops one long hold from crafting again and again
    int collidersInside;            // How many of the player's colliders are in the area

    void Start()
    {
        if (Manager == null) Manager = FindAnyObjectByType<MainManager>();

        if (Player == null)
        {
            GameObject found = GameObject.FindGameObjectWithTag("Player");
            if (found != null) Player = found.transform;
        }

        if (Manager == null) Debug.LogError("HoldToCraft: no MainManager in the scene.", this);
        if (Player == null) Debug.LogError("HoldToCraft: no Player set, and nothing is tagged Player.", this);
        if (ItemPrefab == null) Debug.LogError("HoldToCraft: Item Prefab is not set.", this);

        if (Manager == null || Player == null || ItemPrefab == null)
            enabled = false;

        // Display only: the player can't drag it
        if (ProgressBar != null) ProgressBar.interactable = false;

        HideUI();
    }

    void Update()
    {
        bool holding = IsHoldingE();
        if (!holding) mustRelease = false;

        if (collidersInside <= 0) return;

        bool canAfford = Manager.Scrap >= ScrapCost;

        if (holding && canAfford && !mustRelease)
        {
            holdTimer += Time.deltaTime;
            if (holdTimer >= HoldTime)
            {
                Craft();
                if (DeleteAfterCraft) return;   // Object is going away, so don't show the UI again
            }
        }
        else
        {
            holdTimer = 0f;
        }

        ShowUI(canAfford);
    }

    // 3D colliders
    void OnTriggerEnter(Collider other) { if (IsPlayer(other.transform)) EnterArea(); }
    void OnTriggerExit(Collider other) { if (IsPlayer(other.transform)) ExitArea(); }

    // 2D colliders
    void OnTriggerEnter2D(Collider2D other) { if (IsPlayer(other.transform)) EnterArea(); }
    void OnTriggerExit2D(Collider2D other) { if (IsPlayer(other.transform)) ExitArea(); }

    bool IsPlayer(Transform other)
    {
        return Player != null && other.IsChildOf(Player);
    }

    void EnterArea()
    {
        collidersInside++;
    }

    void ExitArea()
    {
        collidersInside = Mathf.Max(0, collidersInside - 1);
        if (collidersInside > 0) return;

        holdTimer = 0f;
        HideUI();
    }

    void Craft()
    {
        holdTimer = 0f;
        mustRelease = true;

        Manager.Scrap -= ScrapCost;

        Vector3 position = SpawnPoint != null ? SpawnPoint.position : transform.position + Vector3.up;
        Quaternion rotation = SpawnPoint != null ? SpawnPoint.rotation : Quaternion.identity;
        Instantiate(ItemPrefab, position, rotation);

        if (DeleteAfterCraft)
        {
            HideUI();
            Destroy(gameObject);
        }
    }

    // Works with both the new Input System and the old Input Manager
    bool IsHoldingE()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.isPressed;
#else
        return Input.GetKey(KeyCode.E);
#endif
    }

    void ShowUI(bool canAfford)
    {
        if (PromptText != null)
        {
            PromptText.enabled = true;
            PromptText.text = canAfford
                ? $"Hold E ({ScrapCost} Scrap)"
                : $"Need {ScrapCost} Scrap";
        }

        if (ProgressBar != null)
        {
            ProgressBar.gameObject.SetActive(holdTimer > 0f);
            ProgressBar.normalizedValue = HoldTime > 0f ? holdTimer / HoldTime : 0f;
        }
    }

    void HideUI()
    {
        if (PromptText != null) PromptText.enabled = false;
        if (ProgressBar != null) ProgressBar.gameObject.SetActive(false);
    }
}