using UnityEngine;
using UnityEngine.UI;

// Put this on the Player.
public class PlayerZoneLimit : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Collider zone;          // area the player must stay in
    [SerializeField] private Transform respawnPoint; // where the player is sent
    [SerializeField] private Slider timeSlider;      // shows the time left

    [Header("Timer")]
    [SerializeField, Min(0.1f)] private float timeOutside = 5f; // seconds allowed outside
    [SerializeField, Min(0f)] private float refillSpeed = 2f;   // seconds regained per second inside

    public float TimeOutside => timeOutside;

    private float timeLeft;
    private CharacterController characterController;
    private Rigidbody body;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        body = GetComponent<Rigidbody>();
    }

    private void Start()
    {
        timeLeft = timeOutside;
        timeSlider.minValue = 0f;
        timeSlider.maxValue = timeOutside;
        timeSlider.interactable = false;
        timeSlider.value = timeLeft;
    }

    private void Update()
    {
        if (IsInZone())
            timeLeft = Mathf.Min(timeLeft + refillSpeed * Time.deltaTime, timeOutside);
        else
            timeLeft -= Time.deltaTime;

        if (timeLeft <= 0f)
            Respawn();

        timeSlider.value = timeLeft;
    }

    // Called by UpgradeMachine. The new seconds can be used right away.
    public void SetTimeOutside(float seconds)
    {
        timeLeft = Mathf.Min(timeLeft + Mathf.Max(0f, seconds - timeOutside), seconds);
        timeOutside = seconds;
        timeSlider.maxValue = timeOutside;
        timeSlider.value = timeLeft;
    }

    private bool IsInZone()
    {
        // ClosestPoint returns the same point when that point is inside the collider.
        Vector3 position = transform.position;
        return (zone.ClosestPoint(position) - position).sqrMagnitude < 0.0001f;
    }

    private void Respawn()
    {
        // A CharacterController overrides teleporting unless it is off.
        if (characterController != null)
            characterController.enabled = false;

        if (body != null)
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero; // use body.velocity before Unity 6
                body.angularVelocity = Vector3.zero;
            }
            body.position = respawnPoint.position;
            body.rotation = respawnPoint.rotation;
        }

        transform.SetPositionAndRotation(respawnPoint.position, respawnPoint.rotation);

        if (characterController != null)
            characterController.enabled = true;

        timeLeft = timeOutside;
    }
}