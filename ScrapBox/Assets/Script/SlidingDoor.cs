using UnityEngine;

public class SlidingDoor : MonoBehaviour
{
    [Tooltip("Leave empty to find the object tagged \"Player\".")]
    [SerializeField] private Transform player;

    [Tooltip("How close the player must be for the door to open.")]
    [SerializeField] private float openDistance = 3f;

    [Tooltip("How far the door slides. Use a negative number to slide left.")]
    [SerializeField] private float slideDistance = 2f;

    [Tooltip("Slide speed in units per second.")]
    [SerializeField] private float slideSpeed = 3f;

    private Vector3 closedPosition;
    private Vector3 openPosition;

    private void Start()
    {
        closedPosition = transform.position;
        openPosition = closedPosition + transform.right * slideDistance;

        if (player == null)
        {
            GameObject found = GameObject.FindGameObjectWithTag("Player");
            if (found != null)
                player = found.transform;
            else
                Debug.LogWarning("SlidingDoor: no player assigned and nothing is tagged \"Player\".", this);
        }
    }

    private void Update()
    {
        if (player == null) return;

        // Measure from the closed position so the door's own movement doesn't affect the check.
        bool isClose = Vector3.Distance(player.position, closedPosition) <= openDistance;
        Vector3 target = isClose ? openPosition : closedPosition;

        transform.position = Vector3.MoveTowards(transform.position, target, slideSpeed * Time.deltaTime);
    }
}