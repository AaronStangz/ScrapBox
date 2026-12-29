using UnityEngine;
using UnityEngine.InputSystem;

public class ItemPickup : MonoBehaviour
{
    public enum ItemType { Scrap, Battery, Wood, Rubber }

    public ItemType itemType;
    public int amount = 1;
    public float pickupRange = 2f;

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
        switch (itemType)
        {
            case ItemType.Scrap: manager.Scrap += amount; break;
            case ItemType.Battery: manager.battier += amount; break;
            case ItemType.Wood: manager.Wood += amount; break;
            case ItemType.Rubber: manager.Rubber += amount; break;
        }

        Destroy(gameObject);
    }

    // Shows the pickup range in the Scene view when the item is selected
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, pickupRange);
    }
}