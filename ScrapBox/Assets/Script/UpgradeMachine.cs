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
    [SerializeField] int maxUpgrades = 5; // how many times it can be bought
    [SerializeField] float costMultiplier = 1.5f;
    [SerializeField] float cooldownReduction = 0.25f;
    [SerializeField] float minCooldown = 0.5f;

    [Header("Block time upgrade")]
    [SerializeField] ScrapMachine scrapMachine;
    [SerializeField] Button timeUpgradeButton;
    [SerializeField] TMP_Text timeUpgradeText;
    [SerializeField] int timeUpgradeCost = 50;
    [SerializeField] int maxTimeUpgrades = 5; // how many times it can be bought
    [SerializeField] float timeCostMultiplier = 1.5f;
    [SerializeField] float timeReduction = 0.25f;     // seconds taken off per upgrade
    [SerializeField] float minSecondsPerBlock = 0.5f;

    [Header("Special item chance upgrade")]           // uses the Scrap Machine slot above
    [SerializeField] Button chanceUpgradeButton;
    [SerializeField] TMP_Text chanceUpgradeText;
    [SerializeField] int chanceUpgradeCost = 50;
    [SerializeField] int maxChanceUpgrades = 5; // how many times it can be bought
    [SerializeField] float chanceCostMultiplier = 1.5f;
    [SerializeField] float chanceIncrease = 5f;       // percent added per upgrade
    [SerializeField] float maxSpecialChance = 50f;    // highest percent it can reach

    [Header("Hit cooldown upgrade")]
    [SerializeField] HeldClickObject heldClickObject; // on the Main Camera
    [SerializeField] Button hitUpgradeButton;
    [SerializeField] TMP_Text hitUpgradeText;
    [SerializeField] int hitUpgradeCost = 50;
    [SerializeField] int maxHitUpgrades = 5; // how many times it can be bought
    [SerializeField] float hitCostMultiplier = 1.5f;
    [SerializeField] float hitCooldownReduction = 0.05f; // seconds taken off per upgrade
    [SerializeField] float minHitCooldown = 0.3f;        // the built-in swing can't go faster than its Swing Time

    [Header("Zone time upgrade")]
    [SerializeField] PlayerZoneLimit playerZoneLimit; // on the Player
    [SerializeField] Button zoneUpgradeButton;
    [SerializeField] TMP_Text zoneUpgradeText;
    [SerializeField] int zoneUpgradeCost = 50;
    [SerializeField] int maxZoneUpgrades = 5; // how many times it can be bought
    [SerializeField] float zoneCostMultiplier = 1.5f;
    [SerializeField] float zoneTimeIncrease = 1f;     // seconds added per upgrade
    [SerializeField] float maxZoneTime = 15f;         // most seconds allowed outside

    [Header("Inventory upgrade")]                     // uses the Main Manager slot above
    [SerializeField] Button inventoryUpgradeButton;
    [SerializeField] TMP_Text inventoryUpgradeText;
    [SerializeField] int inventoryUpgradeCost = 50;
    [SerializeField] int maxInventoryUpgrades = 5; // how many times it can be bought
    [SerializeField] float inventoryCostMultiplier = 1.5f;
    [SerializeField] int totalSpotsIncrease = 20;     // added to the big limit per upgrade
    [SerializeField] int itemSpotsIncrease = 10;      // added to each item's small limit per upgrade
    [SerializeField] int maxTotalSpots = 300;         // highest the big limit can reach

    [Header("Zone size upgrade")]                     // uses the Player Zone Limit slot above
    [SerializeField] Button zoneSizeUpgradeButton;
    [SerializeField] TMP_Text zoneSizeUpgradeText;
    [SerializeField] int zoneSizeUpgradeCost = 50;
    [SerializeField] int maxZoneSizeUpgrades = 5; // how many times it can be bought
    [SerializeField] float zoneSizeCostMultiplier = 1.5f;
    [SerializeField] int zoneSizeIncrease = 10;       // percent of the starting size added per upgrade
    [SerializeField] int maxZoneSize = 200;           // biggest percent it can reach

    [Header("Carry upgrade")]
    [SerializeField] PlayerInteraction playerInteraction; // the object with the Player Interaction script
    [SerializeField] Button carryUpgradeButton;
    [SerializeField] TMP_Text carryUpgradeText;
    [SerializeField] int carryUpgradeCost = 50;
    [SerializeField] int maxCarryUpgrades = 5; // how many times it can be bought
    [SerializeField] float carryCostMultiplier = 1.5f;
    [SerializeField] int carryIncrease = 1;           // extra items per upgrade
    [SerializeField] int maxCarry = 10;               // most items you can ever hold

    // How many of each upgrade have been bought so far
    int upgradesBought;
    int timeUpgradesBought;
    int chanceUpgradesBought;
    int hitUpgradesBought;
    int zoneUpgradesBought;
    int inventoryUpgradesBought;
    int zoneSizeUpgradesBought;
    int carryUpgradesBought;

    // An upgrade is done when it was bought the max number of times, or its value hit its limit
    bool CooldownMaxed => upgradesBought >= maxUpgrades || sellButton.cooldown <= minCooldown;
    bool TimeMaxed => timeUpgradesBought >= maxTimeUpgrades || scrapMachine.secondsPerBlock <= minSecondsPerBlock;
    bool ChanceMaxed => chanceUpgradesBought >= maxChanceUpgrades || scrapMachine.specialChance >= maxSpecialChance;
    // The small extra stops float rounding from selling one last upgrade that does nothing
    bool HitCooldownMaxed => hitUpgradesBought >= maxHitUpgrades || heldClickObject.cooldown <= minHitCooldown + 0.001f;
    bool ZoneTimeMaxed => zoneUpgradesBought >= maxZoneUpgrades || playerZoneLimit.TimeOutside >= maxZoneTime;
    bool InventoryMaxed => inventoryUpgradesBought >= maxInventoryUpgrades || mainManager.MaxItems >= maxTotalSpots;
    bool ZoneSizeMaxed => zoneSizeUpgradesBought >= maxZoneSizeUpgrades || playerZoneLimit.ZoneSizePercent >= maxZoneSize;
    bool CarryMaxed => carryUpgradesBought >= maxCarryUpgrades || playerInteraction.maxHeld >= maxCarry;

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

        if (CooldownMaxed)
        {
            Debug.Log("Not bought: this upgrade is already maxed out.");
            return;
        }
        if (mainManager.Money < upgradeCost)
        {
            Debug.Log("Not bought: not enough money.");
            return;
        }

        mainManager.Money -= upgradeCost;
        upgradesBought++;

        sellButton.cooldown = Mathf.Max(minCooldown, sellButton.cooldown - cooldownReduction);
        upgradeCost = Mathf.CeilToInt(upgradeCost * costMultiplier);
        RefreshUpgradeUI();
    }

    // Hook your block time upgrade button's OnClick to this
    public void BuyTimeUpgrade()
    {
        if (TimeMaxed)
        {
            Debug.Log("Not bought: this upgrade is already maxed out.");
            return;
        }
        if (mainManager.Money < timeUpgradeCost)
        {
            Debug.Log("Not bought: not enough money.");
            return;
        }

        mainManager.Money -= timeUpgradeCost;
        timeUpgradesBought++;

        scrapMachine.secondsPerBlock = Mathf.Max(minSecondsPerBlock, scrapMachine.secondsPerBlock - timeReduction);
        timeUpgradeCost = Mathf.CeilToInt(timeUpgradeCost * timeCostMultiplier);
        RefreshUpgradeUI();
    }

    // Hook your special chance upgrade button's OnClick to this
    public void BuyChanceUpgrade()
    {
        if (ChanceMaxed)
        {
            Debug.Log("Not bought: this upgrade is already maxed out.");
            return;
        }
        if (mainManager.Money < chanceUpgradeCost)
        {
            Debug.Log("Not bought: not enough money.");
            return;
        }

        mainManager.Money -= chanceUpgradeCost;
        chanceUpgradesBought++;

        scrapMachine.specialChance = Mathf.Min(maxSpecialChance, scrapMachine.specialChance + chanceIncrease);
        chanceUpgradeCost = Mathf.CeilToInt(chanceUpgradeCost * chanceCostMultiplier);
        RefreshUpgradeUI();
    }

    // Hook your hit cooldown upgrade button's OnClick to this
    public void BuyHitCooldownUpgrade()
    {
        if (!heldClickObject)
        {
            Debug.LogError("UpgradeMachine: drag the Main Camera into the Held Click Object slot.", this);
            return;
        }
        if (HitCooldownMaxed)
        {
            Debug.Log("Not bought: this upgrade is already maxed out.");
            return;
        }
        if (mainManager.Money < hitUpgradeCost)
        {
            Debug.Log("Not bought: not enough money.");
            return;
        }

        mainManager.Money -= hitUpgradeCost;
        hitUpgradesBought++;

        heldClickObject.cooldown = Mathf.Max(minHitCooldown, heldClickObject.cooldown - hitCooldownReduction);
        hitUpgradeCost = Mathf.CeilToInt(hitUpgradeCost * hitCostMultiplier);
        RefreshUpgradeUI();
    }

    // Hook your zone time upgrade button's OnClick to this
    public void BuyZoneTimeUpgrade()
    {
        if (!playerZoneLimit)
        {
            Debug.LogError("UpgradeMachine: drag the Player into the Player Zone Limit slot.", this);
            return;
        }
        if (ZoneTimeMaxed)
        {
            Debug.Log("Not bought: this upgrade is already maxed out.");
            return;
        }
        if (mainManager.Money < zoneUpgradeCost)
        {
            Debug.Log("Not bought: not enough money.");
            return;
        }

        mainManager.Money -= zoneUpgradeCost;
        zoneUpgradesBought++;

        playerZoneLimit.SetTimeOutside(Mathf.Min(maxZoneTime, playerZoneLimit.TimeOutside + zoneTimeIncrease));
        zoneUpgradeCost = Mathf.CeilToInt(zoneUpgradeCost * zoneCostMultiplier);
        RefreshUpgradeUI();
    }

    // Hook your inventory upgrade button's OnClick to this
    public void BuyInventoryUpgrade()
    {
        if (InventoryMaxed)
        {
            Debug.Log("Not bought: this upgrade is already maxed out.");
            return;
        }
        if (mainManager.Money < inventoryUpgradeCost)
        {
            Debug.Log("Not bought: not enough money.");
            return;
        }

        mainManager.Money -= inventoryUpgradeCost;
        inventoryUpgradesBought++;

        mainManager.MaxItems = Mathf.Min(maxTotalSpots, mainManager.MaxItems + totalSpotsIncrease);
        mainManager.MaxScrap += itemSpotsIncrease;
        mainManager.MaxBattery += itemSpotsIncrease;
        mainManager.MaxWood += itemSpotsIncrease;
        mainManager.MaxRubber += itemSpotsIncrease;

        inventoryUpgradeCost = Mathf.CeilToInt(inventoryUpgradeCost * inventoryCostMultiplier);
        RefreshUpgradeUI();
    }

    // Hook your zone size upgrade button's OnClick to this
    public void BuyZoneSizeUpgrade()
    {
        if (!playerZoneLimit)
        {
            Debug.LogError("UpgradeMachine: drag the Player into the Player Zone Limit slot.", this);
            return;
        }
        if (ZoneSizeMaxed)
        {
            Debug.Log("Not bought: this upgrade is already maxed out.");
            return;
        }
        if (mainManager.Money < zoneSizeUpgradeCost)
        {
            Debug.Log("Not bought: not enough money.");
            return;
        }

        mainManager.Money -= zoneSizeUpgradeCost;
        zoneSizeUpgradesBought++;

        playerZoneLimit.SetZoneSize(Mathf.Min(maxZoneSize, playerZoneLimit.ZoneSizePercent + zoneSizeIncrease));
        zoneSizeUpgradeCost = Mathf.CeilToInt(zoneSizeUpgradeCost * zoneSizeCostMultiplier);
        RefreshUpgradeUI();
    }

    // Hook your carry upgrade button's OnClick to this
    public void BuyCarryUpgrade()
    {
        if (!playerInteraction)
        {
            Debug.LogError("UpgradeMachine: fill in the Player Interaction slot.", this);
            return;
        }
        if (CarryMaxed)
        {
            Debug.Log("Not bought: this upgrade is already maxed out.");
            return;
        }
        if (mainManager.Money < carryUpgradeCost)
        {
            Debug.Log("Not bought: not enough money.");
            return;
        }

        mainManager.Money -= carryUpgradeCost;
        carryUpgradesBought++;

        playerInteraction.maxHeld = Mathf.Min(maxCarry, playerInteraction.maxHeld + carryIncrease);
        carryUpgradeCost = Mathf.CeilToInt(carryUpgradeCost * carryCostMultiplier);
        RefreshUpgradeUI();
    }

    // Removes a finished upgrade's button (and anything inside it, like its text)
    static void DeleteButton(Button button)
    {
        if (button) Destroy(button.gameObject);
    }

    void RefreshUpgradeUI()
    {
        bool maxed = CooldownMaxed;
        if (upgradeText) upgradeText.text = maxed
            ? $"Cooldown {sellButton.cooldown:0.##}s (MAX)"
            : $"Cooldown {sellButton.cooldown:0.##}s - Upgrade ${upgradeCost}";
        if (upgradeButton) upgradeButton.interactable = !maxed && mainManager.Money >= upgradeCost;
        if (maxed) DeleteButton(upgradeButton);

        bool timeMaxed = TimeMaxed;
        if (timeUpgradeText) timeUpgradeText.text = timeMaxed
            ? $"Block time {scrapMachine.secondsPerBlock:0.##}s (MAX)"
            : $"Block time {scrapMachine.secondsPerBlock:0.##}s - Upgrade ${timeUpgradeCost}";
        if (timeUpgradeButton) timeUpgradeButton.interactable = !timeMaxed && mainManager.Money >= timeUpgradeCost;
        if (timeMaxed) DeleteButton(timeUpgradeButton);

        bool chanceMaxed = ChanceMaxed;
        if (chanceUpgradeText) chanceUpgradeText.text = chanceMaxed
            ? $"Special chance {scrapMachine.specialChance:0.##}% (MAX)"
            : $"Special chance {scrapMachine.specialChance:0.##}% - Upgrade ${chanceUpgradeCost}";
        if (chanceUpgradeButton) chanceUpgradeButton.interactable = !chanceMaxed && mainManager.Money >= chanceUpgradeCost;
        if (chanceMaxed) DeleteButton(chanceUpgradeButton);

        bool inventoryMaxed = InventoryMaxed;
        if (inventoryUpgradeText) inventoryUpgradeText.text = inventoryMaxed
            ? $"Inventory {mainManager.MaxItems} (MAX)"
            : $"Inventory {mainManager.MaxItems} - Upgrade ${inventoryUpgradeCost}";
        if (inventoryUpgradeButton) inventoryUpgradeButton.interactable = !inventoryMaxed && mainManager.Money >= inventoryUpgradeCost;
        if (inventoryMaxed) DeleteButton(inventoryUpgradeButton);

        if (playerInteraction)
        {
            bool carryMaxed = CarryMaxed;
            if (carryUpgradeText) carryUpgradeText.text = carryMaxed
                ? $"Carry {playerInteraction.maxHeld} (MAX)"
                : $"Carry {playerInteraction.maxHeld} - Upgrade ${carryUpgradeCost}";
            if (carryUpgradeButton) carryUpgradeButton.interactable = !carryMaxed && mainManager.Money >= carryUpgradeCost;
            if (carryMaxed) DeleteButton(carryUpgradeButton);
        }

        if (heldClickObject)
        {
            bool hitMaxed = HitCooldownMaxed;
            if (hitUpgradeText) hitUpgradeText.text = hitMaxed
                ? $"Hit cooldown {heldClickObject.cooldown:0.##}s (MAX)"
                : $"Hit cooldown {heldClickObject.cooldown:0.##}s - Upgrade ${hitUpgradeCost}";
            if (hitUpgradeButton) hitUpgradeButton.interactable = !hitMaxed && mainManager.Money >= hitUpgradeCost;
            if (hitMaxed) DeleteButton(hitUpgradeButton);
        }

        if (playerZoneLimit)
        {
            bool zoneMaxed = ZoneTimeMaxed;
            if (zoneUpgradeText) zoneUpgradeText.text = zoneMaxed
                ? $"Zone time {playerZoneLimit.TimeOutside:0.##}s (MAX)"
                : $"Zone time {playerZoneLimit.TimeOutside:0.##}s - Upgrade ${zoneUpgradeCost}";
            if (zoneUpgradeButton) zoneUpgradeButton.interactable = !zoneMaxed && mainManager.Money >= zoneUpgradeCost;
            if (zoneMaxed) DeleteButton(zoneUpgradeButton);

            bool zoneSizeMaxed = ZoneSizeMaxed;
            if (zoneSizeUpgradeText) zoneSizeUpgradeText.text = zoneSizeMaxed
                ? $"Zone size {playerZoneLimit.ZoneSizePercent}% (MAX)"
                : $"Zone size {playerZoneLimit.ZoneSizePercent}% - Upgrade ${zoneSizeUpgradeCost}";
            if (zoneSizeUpgradeButton) zoneSizeUpgradeButton.interactable = !zoneSizeMaxed && mainManager.Money >= zoneSizeUpgradeCost;
            if (zoneSizeMaxed) DeleteButton(zoneSizeUpgradeButton);
        }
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