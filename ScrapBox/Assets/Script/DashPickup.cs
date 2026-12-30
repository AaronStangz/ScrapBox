using UnityEngine;
using UnityEngine.InputSystem;

// Put this on the object that gives the player the Dash move.
public class DashPickup : MonoBehaviour
{
    [Header("Interaction")]
    [Tooltip("How close the player must be, measured from this object's pivot")]
    [SerializeField] private float interactDistance = 2.5f;
    [SerializeField] private float holdTime = 1f;

    [Header("After Pickup")]
    [SerializeField] private bool destroyOnPickup = true;

    [Header("Prompt")]
    [SerializeField] private string promptText = "Hold E to learn Dash (Q)";

    private PlayerMovement player;
    private CharacterController playerController;
    private InputAction interactAction;
    private GUIStyle promptStyle;
    private float heldTime;
    private bool inRange;

    private void Awake()
    {
        interactAction = new InputAction("Interact", InputActionType.Button);
        interactAction.AddBinding("<Keyboard>/e");
        interactAction.AddBinding("<Gamepad>/buttonWest");
    }

    private void Start()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        if (player == null)
        {
            Debug.LogWarning("DashPickup: no PlayerMovement found in the scene.", this);
            enabled = false;
            return;
        }
        playerController = player.GetComponent<CharacterController>();
    }

    private void OnEnable() => interactAction.Enable();

    private void OnDisable()
    {
        interactAction.Disable();
        inRange = false;
        heldTime = 0f;
    }

    private void OnDestroy() => interactAction.Dispose();

    private void Update()
    {
        inRange = player != null && !player.HasDash && IsPlayerClose();

        // Letting go or walking away starts the hold over.
        if (!inRange || !interactAction.IsPressed())
        {
            heldTime = 0f;
            return;
        }

        heldTime += Time.deltaTime;
        if (heldTime < holdTime) return;

        player.UnlockDash();
        inRange = false;
        if (destroyOnPickup) Destroy(gameObject);
    }

    private bool IsPlayerClose()
    {
        // Nearest point on the player's body, so the pickup can sit at any height.
        Vector3 nearest = playerController.bounds.ClosestPoint(transform.position);
        return (nearest - transform.position).sqrMagnitude <= interactDistance * interactDistance;
    }

    private void OnGUI()
    {
        if (!inRange) return;

        float scale = Screen.height / 1080f;
        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            promptStyle.normal.textColor = Color.white;
        }
        promptStyle.fontSize = Mathf.Max(12, Mathf.RoundToInt(28f * scale));

        float width = 440f * scale;
        float x = (Screen.width - width) * 0.5f;
        float y = Screen.height * 0.68f;
        float progress = holdTime > 0f ? Mathf.Clamp01(heldTime / holdTime) : 0f;

        DrawRect(new Rect(x, y, width, 70f * scale), new Color(0f, 0f, 0f, 0.6f));
        GUI.Label(new Rect(x, y, width, 56f * scale), promptText, promptStyle);
        DrawRect(new Rect(x, y + 62f * scale, width * progress, 8f * scale), Color.white);
    }

    private static void DrawRect(Rect rect, Color color)
    {
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, interactDistance);
    }
}