using UnityEngine;
using UnityEngine.InputSystem;

public class ItemPickup : MonoBehaviour
{
    public enum ItemType { Scrap, Battery, Wood, Rubber }

    public ItemType itemType;
    public int amount = 1;
    public float pickupRange = 2f;

    [Tooltip("Collect automatically when the player is in range. If off, press E.")]
    public bool autoPickup = true;

    // Turned on for every item by the Upgrade Machine
    public static bool autoPickupUnlocked = false;

    public float throwForce = 4f;
    public float throwUpForce = 3f;

    [Header("Spawn On Pickup")]
    [Tooltip("Prefab to create when this item is picked up.")]
    public GameObject spawnPrefab;

    [Tooltip("Exact name of the scene object to put the new object under.")]
    public string spawnParentName = "SpawnParent";

    private Transform player;
    private MainManager manager;
    private bool waitForExit; // Blocks auto pickup until the player leaves range

    void Start()
    {
        GameObject playerObject = GameObject.FindWithTag("Player");
        if (playerObject != null) player = playerObject.transform;

        manager = FindAnyObjectByType<MainManager>();

        if (player == null) Debug.LogError("ItemPickup: no object tagged 'Player' found.");
        if (manager == null) Debug.LogError("ItemPickup: no MainManager found in the scene.");
    }

    void Update()
    {
        if (player == null || manager == null) return;

        bool inRange = Vector3.Distance(transform.position, player.position) <= pickupRange;

        if (!inRange)
        {
            waitForExit = false;
            return;
        }

        bool pressedE = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        bool shouldAutoPickup = autoPickup && autoPickupUnlocked && !waitForExit;

        if (pressedE || shouldAutoPickup)
        {
            PickUp();
        }
    }

    void PickUp()
    {
        amount -= manager.AddItem(itemType, amount);

        if (amount <= 0)
        {
            SpawnObject();
            Destroy(gameObject);
        }
        else
        {
            // Inventory is full: don't auto-retry until the player leaves range
            waitForExit = true;
            Rethrow();
        }
    }

    void SpawnObject()
    {
        if (spawnPrefab == null) return;

        GameObject parentObject = GameObject.Find(spawnParentName);
        if (parentObject == null)
        {
            Debug.LogWarning("ItemPickup: no active object named '" + spawnParentName + "' found.");
            return;
        }

        // Uses the prefab's own position/rotation, relative to the parent
        Instantiate(spawnPrefab, parentObject.transform);
    }

    void Rethrow()
    {
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            Debug.LogWarning("ItemPickup: add a Rigidbody to " + name + " so it can be thrown.");
            return;
        }

        // Throw away from the player
        Vector3 direction = transform.position - player.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f) direction = player.forward;

        Vector3 velocity = direction.normalized * throwForce + Vector3.up * throwUpForce;
        rb.AddForce(velocity, ForceMode.VelocityChange);
    }

    // Shows the pickup range in the Scene view when the item is selected
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, pickupRange);
    }
}