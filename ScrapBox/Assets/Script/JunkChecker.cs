using UnityEngine;

public class JunkChecker : MonoBehaviour
{
    [SerializeField] private GameObject objectToActivate;
    [SerializeField] private float checkRadius = 5f;
    [SerializeField] private LayerMask junkLayer;
    [Tooltip("Area must stay clear this many seconds before activating")]
    [SerializeField] private float clearTime = 1f;

    private float timer;
    private string lastFound;

    private void Start()
    {
        if (junkLayer.value == 0)
        {
            Debug.LogError("JunkChecker: Junk Layer is set to Nothing! Set it in the Inspector.", this);
            enabled = false;
        }
    }

    private void FixedUpdate()
    {
        GameObject junk = FindJunk();

        if (junk != null)
        {
            timer = 0f;
            if (lastFound != junk.name)
            {
                lastFound = junk.name;
                Debug.Log("JunkChecker: found junk: " + junk.name, junk);
            }
            return;
        }

        timer += Time.fixedDeltaTime;
        if (timer < clearTime) return;

        Debug.Log("JunkChecker: no junk found, activating object", this);
        if (objectToActivate != null)
            objectToActivate.SetActive(true);
        enabled = false;
    }

    private GameObject FindJunk()
    {
        // 3D colliders
        foreach (Collider hit in Physics.OverlapSphere(
            transform.position, checkRadius, junkLayer, QueryTriggerInteraction.Collide))
        {
            if (hit.gameObject != gameObject) return hit.gameObject;
        }

        // 2D colliders
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(
            transform.position, checkRadius, junkLayer))
        {
            if (hit.gameObject != gameObject) return hit.gameObject;
        }

        return null;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, checkRadius);
    }
}