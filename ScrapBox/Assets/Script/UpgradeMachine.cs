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

    [Header("Block time upgrade")]
    [SerializeField] ScrapMachine scrapMachine;
    [SerializeField] Button timeUpgradeButton;
    [SerializeField] TMP_Text timeUpgradeText;
    [SerializeField] int timeUpgradeCost = 50;
    [SerializeField] float timeCostMultiplier = 1.5f;
    [SerializeField] float timeReduction = 0.25f;     // seconds taken off per upgrade
    [SerializeField] float minSecondsPerBlock = 0.5f;

    [Header("Special item chance upgrade")]           // uses the Scrap Machine slot above
    [SerializeField] Button chanceUpgradeButton;
    [SerializeField] TMP_Text chanceUpgradeText;
    [SerializeField] int chanceUpgradeCost = 50;
    [SerializeField] float chanceCostMultiplier = 1.5f;
    [SerializeField] float chanceIncrease = 5f;       // percent added per upgrade
    [SerializeField] float maxSpecialChance = 50f;    // highest percent it can reach

    bool isOpen;
    PlayerLook playerLook;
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

    // Hook your block time upgrade button's OnClick to this
    public void BuyTimeUpgrade()
    {
        if (scrapMachine.secondsPerBlock <= minSecondsPerBlock)
        {
            Debug.Log("Not bought: block time is already at the minimum.");
            return;
        }
        if (mainManager.Money < timeUpgradeCost)
        {
            Debug.Log("Not bought: not enough money.");
            return;
        }

        mainManager.Money -= timeUpgradeCost;

        scrapMachine.secondsPerBlock = Mathf.Max(minSecondsPerBlock, scrapMachine.secondsPerBlock - timeReduction);
        timeUpgradeCost = Mathf.CeilToInt(timeUpgradeCost * timeCostMultiplier);
        RefreshUpgradeUI();
    }

    // Hook your special chance upgrade button's OnClick to this
    public void BuyChanceUpgrade()
    {
        if (scrapMachine.specialChance >= maxSpecialChance)
        {
            Debug.Log("Not bought: special chance is already at the maximum.");
            return;
        }
        if (mainManager.Money < chanceUpgradeCost)
        {
            Debug.Log("Not bought: not enough money.");
            return;
        }

        mainManager.Money -= chanceUpgradeCost;

        scrapMachine.specialChance = Mathf.Min(maxSpecialChance, scrapMachine.specialChance + chanceIncrease);
        chanceUpgradeCost = Mathf.CeilToInt(chanceUpgradeCost * chanceCostMultiplier);
        RefreshUpgradeUI();
    }

    void RefreshUpgradeUI()
    {
        bool maxed = sellButton.cooldown <= minCooldown;
        if (upgradeText) upgradeText.text = maxed
            ? $"Cooldown {sellButton.cooldown:0.##}s (MAX)"
            : $"Cooldown {sellButton.cooldown:0.##}s - Upgrade ${upgradeCost}";
        if (upgradeButton) upgradeButton.interactable = !maxed && mainManager.Money >= upgradeCost;

        bool timeMaxed = scrapMachine.secondsPerBlock <= minSecondsPerBlock;
        if (timeUpgradeText) timeUpgradeText.text = timeMaxed
            ? $"Block time {scrapMachine.secondsPerBlock:0.##}s (MAX)"
            : $"Block time {scrapMachine.secondsPerBlock:0.##}s - Upgrade ${timeUpgradeCost}";
        if (timeUpgradeButton) timeUpgradeButton.interactable = !timeMaxed && mainManager.Money >= timeUpgradeCost;

        bool chanceMaxed = scrapMachine.specialChance >= maxSpecialChance;
        if (chanceUpgradeText) chanceUpgradeText.text = chanceMaxed
            ? $"Special chance {scrapMachine.specialChance:0.##}% (MAX)"
            : $"Special chance {scrapMachine.specialChance:0.##}% - Upgrade ${chanceUpgradeCost}";
        if (chanceUpgradeButton) chanceUpgradeButton.interactable = !chanceMaxed && mainManager.Money >= chanceUpgradeCost;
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

        previousLockState = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        // PlayerLook locks the mouse on every left click, so turn it off while the menu is open
        if (!playerLook) playerLook = FindAnyObjectByType<PlayerLook>();
        if (playerLook) playerLook.enabled = false;
        else Debug.LogError("UpgradeMachine could not find PlayerLook in the scene.", this);

        // Free the mouse so the buttons can be clicked
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        RefreshUpgradeUI();
    }

    // Hook your Close button's OnClick to this
    public void CloseMenu()
    {
        if (!isOpen) return;
        isOpen = false;
        if (menuPanel) menuPanel.SetActive(false);

        if (playerLook) playerLook.enabled = true;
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