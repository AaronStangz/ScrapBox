using UnityEngine;
using UnityEngine.InputSystem;

public class ItemPickup : MonoBehaviour
{
    public enum ItemType { Scrap, Battery, Wood, Rubber }

    public ItemType itemType;
    public int amount = 1;
    public float pickupRange = 2f;

    public float throwForce = 4f;
    public float throwUpForce = 3f;

    private Transform player;
    private MainManager manager;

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
        if (player == null || manager == null || Keyboard.current == null) return;

        bool inRange = Vector3.Distance(transform.position, player.position) <= pickupRange;

        if (inRange && Keyboard.current.eKey.wasPressedThisFrame)
        {
            PickUp();
        }
    }

    void PickUp()
    {
        amount -= manager.AddItem(itemType, amount);

        if (amount <= 0)
            Destroy(gameObject);
        else
            Rethrow();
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