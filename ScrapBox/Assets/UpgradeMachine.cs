using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Put this on the object the player walks up to.
public class UpgradeMachine : MonoBehaviour
{
    [SerializeField] Transform player;
    [SerializeField] GameObject menuPanel;
    [SerializeField] GameObject prompt;        // optional "Press E" text
    [SerializeField] float interactRange = 3f;

    [Header("Cooldown upgrade")]
    [SerializeField] SellButton sellButton;
    [SerializeField] MainManager mainManager;
    [SerializeField] Button upgradeButton;
    [SerializeField] TMP_Text upgradeText;
    [SerializeField] int upgradeCost = 50;
    [SerializeField] float costMultiplier = 1.5f;
    [SerializeField] float cooldownReduction = 0.25f;
    [SerializeField] float minCooldown = 0.5f;

    bool isOpen;
    CursorLockMode previousLockState;
    bool previousCursorVisible;

    void Start()
    {
        menuPanel.SetActive(false);
        if (prompt) prompt.SetActive(false);
    }

    // Hook your upgrade button's OnClick to this
    public void BuyUpgrade()
    {
        Debug.Log($"BuyUpgrade clicked. Money: {mainManager.Money}, cost: {upgradeCost}, cooldown: {sellButton.cooldown}");

        if (sellButton.cooldown <= minCooldown)
        {
            Debug.Log("Not bought: cooldown is already at the minimum.");
            return;
        }
        if (mainManager.Money < upgradeCost)
        {
            Debug.Log("Not bought: not enough money.");
            return;
        }

        mainManager.Money -= upgradeCost;

        sellButton.cooldown = Mathf.Max(minCooldown, sellButton.cooldown - cooldownReduction);
        upgradeCost = Mathf.CeilToInt(upgradeCost * costMultiplier);
        RefreshUpgradeUI();
    }

    void RefreshUpgradeUI()
    {
        bool maxed = sellButton.cooldown <= minCooldown;
        if (upgradeText) upgradeText.text = maxed
            ? $"Cooldown {sellButton.cooldown:0.##}s (MAX)"
            : $"Cooldown {sellButton.cooldown:0.##}s - Upgrade ${upgradeCost}";
        if (upgradeButton) upgradeButton.interactable = !maxed && mainManager.Money >= upgradeCost;
    }

    void Update()
    {
        bool inRange = Vector3.Distance(player.position, transform.position) <= interactRange;

        if (isOpen)
        {
            RefreshUpgradeUI();

            // Walked away, or pressed E / Escape
            if (!inRange || InteractPressed() || EscapePressed())
                CloseMenu();
        }
        else if (inRange && InteractPressed())
        {
            OpenMenu();
        }

        if (prompt) prompt.SetActive(inRange && !isOpen);
    }

    public void OpenMenu()
    {
        if (isOpen) return;
        isOpen = true;
        menuPanel.SetActive(true);
        RefreshUpgradeUI();

        // Free the mouse so the buttons can be clicked
        previousLockState = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // Hook your Close button's OnClick to this
    public void CloseMenu()
    {
        if (!isOpen) return;
        isOpen = false;
        if (menuPanel) menuPanel.SetActive(false);

        Cursor.lockState = previousLockState;
        Cursor.visible = previousCursorVisible;
    }

    void OnDisable()
    {
        CloseMenu();
        if (prompt) prompt.SetActive(false);
    }

    static bool InteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.E);
#endif
    }

    static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    // Shows the range in the Scene view when the object is selected
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, interactRange);
    }
}