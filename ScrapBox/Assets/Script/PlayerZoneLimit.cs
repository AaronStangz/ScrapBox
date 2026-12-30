using UnityEngine;
using UnityEngine.UI;

// Put this on the Player.
public class PlayerZoneLimit : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Collider zone;          // area the player must stay in
    [SerializeField] private Transform respawnPoint; // where the player is sent
    [SerializeField] private Slider timeSlider;      // shows the time left
    [SerializeField] private GameObject outsideText; // shown while the player is outside the zone

    [Header("Timer")]
    [SerializeField, Min(0.1f)] private float timeOutside = 5f; // seconds allowed outside
    [SerializeField, Min(0f)] private float refillSpeed = 2f;   // seconds regained per second inside

    public float TimeOutside => timeOutside;

    public float TimeLeftPercent => Mathf.Clamp01(timeLeft / timeOutside); // 1 = full bar, 0 = empty
    public int ZoneSizePercent { get; private set; } = 100; // 100 is the size set in the scene

    private float timeLeft;
    private CharacterController characterController;
    private Rigidbody body;

    // The zone's size at the start of the game
    private Vector3 startSize;
    private float startRadius, startHeight;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        body = GetComponent<Rigidbody>();
        SaveZoneSize();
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
        bool inZone = IsInZone();

        if (inZone)
            timeLeft = Mathf.Min(timeLeft + refillSpeed * Time.deltaTime, timeOutside);
        else
            timeLeft -= Time.deltaTime;

        if (timeLeft <= 0f)
        {
            Respawn();
            inZone = IsInZone(); // the player has moved, so check again
        }

        timeSlider.value = timeLeft;

        // Only change it when needed
        if (outsideText.activeSelf == inZone)
            outsideText.SetActive(!inZone);
    }

    // Called by UpgradeMachine. The new seconds can be used right away.
    public void SetTimeOutside(float seconds)
    {
        timeLeft = Mathf.Min(timeLeft + Mathf.Max(0f, seconds - timeOutside), seconds);
        timeOutside = seconds;
        timeSlider.maxValue = timeOutside;
        timeSlider.value = timeLeft;
    }

    private void SaveZoneSize()
    {
        if (zone is BoxCollider box) startSize = box.size;
        else if (zone is SphereCollider sphere) startRadius = sphere.radius;
        else if (zone is CapsuleCollider capsule)
        {
            startRadius = capsule.radius;
            startHeight = capsule.height;
        }
        else if (zone != null) startSize = zone.transform.localScale;
    }

    // Called by UpgradeMachine. 150 makes the zone one and a half times its starting size.
    public void SetZoneSize(int percent)
    {
        ZoneSizePercent = percent;
        float scale = percent / 100f;

        if (zone is BoxCollider box) box.size = startSize * scale;
        else if (zone is SphereCollider sphere) sphere.radius = startRadius * scale;
        else if (zone is CapsuleCollider capsule)
        {
            capsule.radius = startRadius * scale;
            capsule.height = startHeight * scale;
        }
        else zone.transform.localScale = startSize * scale; // a mesh collider has no size of its own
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