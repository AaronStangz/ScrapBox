using UnityEngine;

public class FacePlayer : MonoBehaviour
{
    [SerializeField] Transform player;    // optional: found automatically if empty
    [SerializeField] string playerTag = "Player";
    [SerializeField] bool onlyYaw = true; // turn left/right only, no tilting

    const float SearchInterval = 0.5f;
    float nextSearchTime;

    void LateUpdate()
    {
        if (player == null)
        {
            FindPlayer();
            if (player == null) return;
        }

        Vector3 direction = player.position - transform.position;
        if (onlyYaw) direction.y = 0f;

        if (direction.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(direction);
    }

    void FindPlayer()
    {
        if (Time.time < nextSearchTime) return;
        nextSearchTime = Time.time + SearchInterval;

        GameObject found = GameObject.FindWithTag(playerTag);
        if (found != null) player = found.transform;
    }
}