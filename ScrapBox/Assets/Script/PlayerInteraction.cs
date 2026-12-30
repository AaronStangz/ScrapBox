using System.Collections.Generic;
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

    [Header("Stacking")]
    [Min(1)] public int maxHeld = 5;     // most items you can carry
    public float stackGap = 0.02f;       // space between stacked items

    struct HeldItem
    {
        public Transform item;
        public bool canStack;            // true if it has the BuildMaterial script
        public Transform originalParent;
        public float top;                // height of its top, measured from the hold point
    }

    // The last one in the list is the top of the stack
    readonly List<HeldItem> held = new List<HeldItem>();

    void Start()
    {
        ShowHands(false);
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.eKey.wasPressedThisFrame) Interact();
        else if (keyboard.gKey.wasPressedThisFrame) Throw();
    }

    // Sells or picks up what you're looking at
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

        // Items with BuildMaterial can stack. Items with only SellableItem are carried one at a time.
        var material = hit.collider.GetComponentInParent<BuildMaterial>();
        bool canStack = material != null;

        Transform item;
        if (canStack)
        {
            item = material.transform;
        }
        else
        {
            var sellable = hit.collider.GetComponentInParent<SellableItem>();
            if (sellable == null) return;
            item = sellable.transform;
        }

        if (!item.TryGetComponent(out Rigidbody _))
        {
            Debug.LogError($"'{item.name}' needs a Rigidbody on the same object as its item script.", item);
            return;
        }

        RemoveDestroyed();
        if (held.Count > 0)
        {
            // Both the new item and the one you're holding have to be stackable
            if (!canStack || !held[held.Count - 1].canStack)
            {
                Debug.Log("That doesn't stack. Throw what you're holding first.");
                return;
            }
            if (held.Count >= maxHeld)
            {
                Debug.Log("Hands are full.");
                return;
            }
        }

        PickUp(item, canStack);
    }

    void PickUp(Transform item, bool canStack)
    {
        var entry = new HeldItem { item = item, canStack = canStack, originalParent = item.parent };

        var body = item.GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;

        foreach (var col in item.GetComponentsInChildren<Collider>())
            col.enabled = false;

        item.SetParent(holdPoint);
        item.localPosition = Vector3.zero;
        item.localRotation = Quaternion.identity;

        // The first item sits on the hold point. The rest sit on the item below.
        GetBottomAndTop(item, out float bottom, out float top);
        float height = held.Count == 0 ? 0f : held[held.Count - 1].top + stackGap - bottom;
        item.localPosition = Vector3.up * height;

        entry.top = height + top;
        held.Add(entry);

        ShowHands(true);
    }

    // Throws the item on top of the stack
    void Throw()
    {
        RemoveDestroyed();

        if (held.Count > 0)
        {
            HeldItem entry = held[held.Count - 1];
            held.RemoveAt(held.Count - 1);

            entry.item.SetParent(entry.originalParent);

            foreach (var col in entry.item.GetComponentsInChildren<Collider>())
                col.enabled = true;

            var body = entry.item.GetComponent<Rigidbody>();
            body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.linearVelocity = transform.forward * throwSpeed;
        }

        ShowHands(held.Count > 0);
    }

    // Forgets items that were deleted while you held them
    void RemoveDestroyed()
    {
        held.RemoveAll(entry => entry.item == null);
    }

    // Finds the item's lowest and highest points, measured along the hold point's up direction
    void GetBottomAndTop(Transform item, out float bottom, out float top)
    {
        bottom = float.MaxValue;
        top = float.MinValue;

        foreach (var rend in item.GetComponentsInChildren<Renderer>())
        {
            if (rend is ParticleSystemRenderer || rend is TrailRenderer || rend is LineRenderer) continue;

            Bounds box = rend.localBounds;
            for (int i = 0; i < 8; i++)
            {
                // Each corner of the box around the model
                Vector3 corner = box.center + Vector3.Scale(box.extents, new Vector3(
                    (i & 1) == 0 ? -1f : 1f,
                    (i & 2) == 0 ? -1f : 1f,
                    (i & 4) == 0 ? -1f : 1f));

                float y = holdPoint.InverseTransformPoint(rend.transform.TransformPoint(corner)).y;
                bottom = Mathf.Min(bottom, y);
                top = Mathf.Max(top, y);
            }
        }

        if (bottom > top) bottom = top = 0f;   // nothing visible to measure
    }

    // true = hands out and gun hidden, false = gun out and hands hidden
    void ShowHands(bool show)
    {
        if (gun != null) gun.SetActive(!show);
        if (hands != null) hands.SetActive(show);
    }
}