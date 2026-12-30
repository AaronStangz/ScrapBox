using UnityEngine;

public class GarageDoor : MonoBehaviour
{
    [Tooltip("Leave empty to find the object tagged \"Player\".")]
    [SerializeField] private Transform player;

    [Tooltip("How close the player must be to the door for it to open.")]
    [SerializeField] private float openDistance = 5f;

    [Tooltip("How far the door swings, in degrees. Use a negative number to swing the other way.")]
    [SerializeField] private float openAngle = 90f;

    [Tooltip("Swing speed in degrees per second.")]
    [SerializeField] private float swingSpeed = 60f;

    private Bounds closedBounds;
    private Vector3 hingePoint;
    private Vector3 hingeAxis;
    private Vector3 closedPosition;
    private Quaternion closedRotation;
    private float currentAngle;

    private void Start()
    {
        closedPosition = transform.position;
        closedRotation = transform.rotation;
        hingeAxis = transform.right;

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            Debug.LogWarning("GarageDoor: no visible mesh found on this object or its children.", this);
            enabled = false;
            return;
        }

        closedBounds = renderers[0].bounds;
        foreach (Renderer r in renderers)
            closedBounds.Encapsulate(r.bounds);

        // Hinge along the top edge, wherever the model's own pivot is.
        hingePoint = new Vector3(closedBounds.center.x, closedBounds.max.y, closedBounds.center.z);

        if (player == null)
        {
            GameObject found = GameObject.FindGameObjectWithTag("Player");
            if (found != null)
                player = found.transform;
            else
                Debug.LogWarning("GarageDoor: no player assigned and nothing is tagged \"Player\".", this);
        }
    }

    private void Update()
    {
        if (player == null) return;

        // Measure to the nearest part of the closed door, so wide doors work from either end.
        Vector3 nearestPoint = closedBounds.ClosestPoint(player.position);
        bool isClose = Vector3.Distance(player.position, nearestPoint) <= openDistance;

        float targetAngle = isClose ? openAngle : 0f;
        currentAngle = Mathf.MoveTowards(currentAngle, targetAngle, swingSpeed * Time.deltaTime);

        // Negative so a positive openAngle swings the bottom toward the door's forward (blue) arrow.
        Quaternion swing = Quaternion.AngleAxis(-currentAngle, hingeAxis);
        transform.SetPositionAndRotation(
            hingePoint + swing * (closedPosition - hingePoint),
            swing * closedRotation);
    }
}