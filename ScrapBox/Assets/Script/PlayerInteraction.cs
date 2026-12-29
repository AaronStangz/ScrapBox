using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteraction : MonoBehaviour
{
    public Transform holdPoint;
    public float reach = 3f;
    public float throwSpeed = 12f;
    public MainManager mainManager;
    public GameObject gun;
    public GameObject hands;

    SellableItem held;
    Transform originalParent;

    void Start()
    {
        ShowHands(false);
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.gKey.wasPressedThisFrame)
        {
            if (held != null) Throw();
            else Interact();
        }
    }

    void Interact()
    {
        if (!Physics.Raycast(transform.position, transform.forward, out RaycastHit hit,
                reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return;

        var button = hit.collider.GetComponentInParent<SellButton>();
        if (button != null)
        {
            mainManager.Money += button.Sell();
            Debug.Log("Money: $" + mainManager.Money);
            return;
        }

        var item = hit.collider.GetComponentInParent<SellableItem>();
        if (item != null && held == null) PickUp(item);
    }

    void PickUp(SellableItem item)
    {
        held = item;
        originalParent = item.transform.parent;

        var body = item.GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;

        foreach (var col in item.GetComponentsInChildren<Collider>())
            col.enabled = false;

        item.transform.SetParent(holdPoint);
        item.transform.localPosition = Vector3.zero;
        item.transform.localRotation = Quaternion.identity;

        ShowHands(true);
    }

    void Throw()
    {
        held.transform.SetParent(originalParent);

        foreach (var col in held.GetComponentsInChildren<Collider>())
            col.enabled = true;

        var body = held.GetComponent<Rigidbody>();
        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.linearVelocity = transform.forward * throwSpeed;

        held = null;

        ShowHands(false);
    }

    // true = hands out and gun hidden, false = gun out and hands hidden
    void ShowHands(bool show)
    {
        if (gun != null) gun.SetActive(!show);
        if (hands != null) hands.SetActive(show);
    }
}