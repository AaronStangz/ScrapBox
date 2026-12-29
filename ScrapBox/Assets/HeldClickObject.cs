using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Put this on the Main Camera.
// Your hand holds one object. Tagged objects stay in the world and break when clicked.
public class HeldClickObject : MonoBehaviour
{
    [Header("In your hand")]
    [Tooltip("A different object from the breakable one. Leave empty for a test stick.")]
    [SerializeField] private GameObject handObject;
    [SerializeField] private Vector3 holdPosition = new Vector3(0.4f, -0.3f, 1f);

    [Header("Breaking")]
    [SerializeField] private string breakableTag = "Breakable";
    [SerializeField] private int clicksToBreak = 4;
    [SerializeField] private float reach = 4f;

    [Header("Hit reaction")]
    [SerializeField] private float pushForce = 3f;
    [SerializeField] private float shakeAmount = 0.05f;
    [SerializeField] private float shakeTime = 0.2f;

    private readonly Dictionary<Transform, int> clicks = new Dictionary<Transform, int>();
    private Camera cam;

    private void Start()
    {
        cam = GetComponent<Camera>();
        SetUpHand();
    }

    private void SetUpHand()
    {
        GameObject hand;

        if (handObject == null)
        {
            hand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hand.transform.localScale = new Vector3(0.08f, 0.08f, 0.5f);
        }
        else
        {
            // Use it directly if it's in the scene, or make one if it's a prefab.
            hand = handObject.scene.IsValid() ? handObject : Instantiate(handObject);
        }

        // So the hand object never blocks your click or falls.
        foreach (Collider c in hand.GetComponentsInChildren<Collider>())
            c.enabled = false;
        foreach (Rigidbody body in hand.GetComponentsInChildren<Rigidbody>())
            body.isKinematic = true;

        hand.transform.SetParent(transform, true);
        hand.transform.localPosition = holdPosition;
        hand.transform.localRotation = Quaternion.identity;
    }

    private void Update()
    {
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            Click();
    }

    private void Click()
    {
        // Screen center if the cursor is locked, otherwise wherever the mouse is.
        Ray ray = Cursor.lockState == CursorLockMode.Locked
            ? cam.ViewportPointToRay(new Vector3(0.5f, 0.5f))
            : cam.ScreenPointToRay(Mouse.current.position.ReadValue());

        if (!Physics.Raycast(ray, out RaycastHit hit, reach)) return;

        // The tag may be on a parent of the collider that was hit.
        Transform target = hit.collider.transform;
        while (target != null && !target.CompareTag(breakableTag))
            target = target.parent;

        if (target == null) return;

        clicks.TryGetValue(target, out int count);
        clicks[target] = ++count;

        if (count >= clicksToBreak)
        {
            Break(target);
            return;
        }

        Push(target, ray.direction, hit.point);
        StartCoroutine(Shake(target));
    }

    private void Break(Transform target)
    {
        // So the items don't bounce off the object that's being deleted.
        foreach (Collider c in target.GetComponentsInChildren<Collider>())
            c.enabled = false;

        if (target.TryGetComponent(out SpawnItemsOnBreak spawner))
            spawner.SpawnItems();

        clicks.Remove(target);
        Destroy(target.gameObject);
    }

    private void Push(Transform target, Vector3 direction, Vector3 point)
    {
        if (!target.TryGetComponent(out Rigidbody body))
            body = target.gameObject.AddComponent<Rigidbody>();

        body.isKinematic = false;
        body.AddForceAtPosition(direction * pushForce, point, ForceMode.Impulse);
    }

    // Adds a jitter on top of the physics movement, so the push isn't undone.
    private IEnumerator Shake(Transform target)
    {
        Vector3 offset = Vector3.zero;

        for (float time = 0f; time < shakeTime; time += Time.deltaTime)
        {
            Vector2 random = Random.insideUnitCircle * shakeAmount;
            Vector3 next = new Vector3(random.x, 0f, random.y);
            target.position += next - offset;
            offset = next;

            yield return null;

            if (target == null) yield break;   // it broke mid-shake
        }

        target.position -= offset;
    }
}