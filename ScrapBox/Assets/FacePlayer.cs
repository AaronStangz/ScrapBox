using UnityEngine;

public class FacePlayer : MonoBehaviour
{
    [SerializeField] Transform player;   // drag your player or camera here
    [SerializeField] bool onlyYaw = true; // turn left/right only, no tilting

    void LateUpdate()
    {
        if (player == null) return;

        Vector3 direction = player.position - transform.position;
        if (onlyYaw) direction.y = 0f;

        if (direction.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(direction);
    }
}