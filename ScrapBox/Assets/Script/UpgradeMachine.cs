using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem.LowLevel;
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

    [Header("Junk to break before each upgrade unlocks (0 = unlocked from the start)")]
    [SerializeField, Min(0)] int carryJunkNeeded = 5;
    [SerializeField, Min(0)] int cooldownJunkNeeded = 10;
    [SerializeField, Min(0)] int hitJunkNeeded = 15;
    [SerializeField, Min(0)] int inventoryJunkNeeded = 25;
    [SerializeField, Min(0)] int autoPickupJunkNeeded = 30;
    [SerializeField, Min(0)] int timeJunkNeeded = 40;
    [SerializeField, Min(0)] int zoneJunkNeeded = 60;
    [SerializeField, Min(0)] int zoneSizeJunkNeeded = 80;
    [SerializeField, Min(0)] int chanceJunkNeeded = 100;
    [SerializeField] JunkSlider junkSlider;    // found automatically if left empty

    [Header("Spawned when junk unlocks each upgrade (empty = spawn nothing)")]
    [SerializeField] Transform unlockParent;   // spawned objects go under this
    [SerializeField] GameObject carryUnlockPrefab;
    [SerializeField] GameObject cooldownUnlockPrefab;
    [SerializeField] GameObject hitUnlockPrefab;
    [SerializeField] GameObject inventoryUnlockPrefab;
    [SerializeField] GameObject autoPickupUnlockPrefab;
    [SerializeField] GameObject timeUnlockPrefab;
    [SerializeField] GameObject zoneUnlockPrefab;
    [SerializeField] GameObject zoneSizeUnlockPrefab;
    [SerializeField] GameObject chanceUnlockPrefab;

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
    [SerializeField] float newBlockChanceIncrease = 5f; // percent added to the new block per upgrade
    [SerializeField] float maxNewBlockChance = 40f;   // keep both max chances under 100 total, normal blocks get the rest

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

    [Header("Auto pickup upgrade")]                   // bought once, works on every item
    [SerializeField] Button autoPickupUpgradeButton;
    [SerializeField] TMP_Text autoPickupUpgradeText;
    [SerializeField] int autoPickupUpgradeCost = 50;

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
    bool ChanceMaxed => chanceUpgradesBought >= maxChanceUpgrades
        || (scrapMachine.specialChance >= maxSpecialChance && NewBlockChanceMaxed);
    // Counts as maxed when the Scrap Machine has no new block to make
    bool NewBlockChanceMaxed => !scrapMachine.newBlockPrefab || scrapMachine.newBlockChance >= maxNewBlockChance;
    string ChanceText => scrapMachine.newBlockPrefab
        ? $"Special {scrapMachine.specialChance:0.##}%, new block {scrapMachine.newBlockChance:0.##}%"
        : $"Special chance {scrapMachine.specialChance:0.##}%";

    // Adds to a chance without passing its max (and never lowers one that already starts above it)
    static float RaiseChance(float chance, float increase, float max) =>
        Mathf.Max(chance, Mathf.Min(max, chance + increase));

    // The small extra stops float rounding from selling one last upgrade that does nothing
    bool HitCooldownMaxed => hitUpgradesBought >= maxHitUpgrades || heldClickObject.cooldown <= minHitCooldown + 0.001f;
    bool ZoneTimeMaxed => zoneUpgradesBought >= maxZoneUpgrades || playerZoneLimit.TimeOutside >= maxZoneTime;
    bool InventoryMaxed => inventoryUpgradesBought >= maxInventoryUpgrades || mainManager.MaxItems >= maxTotalSpots;
    bool ZoneSizeMaxed => zoneSizeUpgradesBought >= maxZoneSizeUpgrades || playerZoneLimit.ZoneSizePercent >= maxZoneSize;
    bool CarryMaxed => carryUpgradesBought >= maxCarryUpgrades || playerInteraction.maxHeld >= maxCarry;

    // An upgrade stays locked until enough junk has been cleared
    int JunkCleared => junkSlider ? junkSlider.Cleared : 0;
    bool Locked(int junkNeeded) => JunkCleared < junkNeeded;
    string LockedText(string upgradeName, int junkNeeded) =>
        $"{upgradeName} - Clear {junkNeeded} junk to unlock ({JunkCleared}/{junkNeeded})";

    bool StillLocked(int junkNeeded)
    {
        if (!Locked(junkNeeded)) return false;
        Debug.Log($"Not bought: clear {junkNeeded - JunkCleared} more junk first.");
        return true;
    }

    int mostJunkCleared; // highest count seen so far, so each unlock only spawns once

    void CheckForUnlocks()
    {
        int cleared = JunkCleared;
        if (cleared <= mostJunkCleared) return;

        int before = mostJunkCleared;
        mostJunkCleared = cleared;

        SpawnIfUnlocked(carryUnlockPrefab, carryJunkNeeded, before, cleared);
        SpawnIfUnlocked(cooldownUnlockPrefab, cooldownJunkNeeded, before, cleared);
        SpawnIfUnlocked(hitUnlockPrefab, hitJunkNeeded, before, cleared);
        SpawnIfUnlocked(inventoryUnlockPrefab, inventoryJunkNeeded, before, cleared);
        SpawnIfUnlocked(autoPickupUnlockPrefab, autoPickupJunkNeeded, before, cleared);
        SpawnIfUnlocked(timeUnlockPrefab, timeJunkNeeded, before, cleared);
        SpawnIfUnlocked(zoneUnlockPrefab, zoneJunkNeeded, before, cleared);
        SpawnIfUnlocked(zoneSizeUnlockPrefab, zoneSizeJunkNeeded, before, cleared);
        SpawnIfUnlocked(chanceUnlockPrefab, chanceJunkNeeded, before, cleared);
    }

    // Spawns only when the count just reached this upgrade's number (0 never spawns, it was never locked)
    void SpawnIfUnlocked(GameObject prefab, int junkNeeded, int before, int cleared)
    {
        if (before >= junkNeeded || cleared < junkNeeded) return;
        if (!prefab) return;
        if (!unlockParent) Debug.LogWarning("UpgradeMachine: Unlock Parent is empty, so this object spawned with no parent.", this);
        Instantiate(prefab, unlockParent);
    }

    bool isOpen;
    PlayerLook playerLook;
    CursorLockMode previousLockState;
    bool previousCursorVisible;

    void Awake()
    {
        // Start every run with auto pickup locked
        ItemPickup.autoPickupUnlocked = false;
    }

    void Start()
    {
        menuPanel.SetActive(false);
        if (prompt) prompt.SetActive(false);

        if (!junkSlider) junkSlider = FindAnyObjectByType<JunkSlider>();
        if (!junkSlider) Debug.LogError("UpgradeMachine: no JunkSlider in the scene, so upgrades can't unlock.", this);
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
        if (StillLocked(cooldownJunkNeeded)) return;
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
        if (StillLocked(timeJunkNeeded)) return;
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
        if (StillLocked(chanceJunkNeeded)) return;
        if (mainManager.Money < chanceUpgradeCost)
        {
            Debug.Log("Not bought: not enough money.");
            return;
        }

        mainManager.Money -= chanceUpgradeCost;
        chanceUpgradesBought++;

        // One upgrade raises both chances
        scrapMachine.specialChance = RaiseChance(scrapMachine.specialChance, chanceIncrease, maxSpecialChance);
        scrapMachine.newBlockChance = RaiseChance(scrapMachine.newBlockChance, newBlockChanceIncrease, maxNewBlockChance);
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
        if (StillLocked(hitJunkNeeded)) return;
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
        if (StillLocked(zoneJunkNeeded)) return;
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
        if (StillLocked(inventoryJunkNeeded)) return;
        if (mainManager.Money < inventoryUpgradeCost)
        {
            Debug.Log("Not bought: not enough money.");
            return;
        }

        mainManager.Money -= inventoryUpgradeCost;
        inventoryUpgradesBought++;

        mainManager.MaxItems = Mathf.Min(maxTotalSpots, mainManager.MaxItems + totalSpotsIncrease);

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
        if (StillLocked(zoneSizeJunkNeeded)) return;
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
        if (StillLocked(carryJunkNeeded)) return;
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

    // Hook your auto pickup upgrade button's OnClick to this
    public void BuyAutoPickupUpgrade()
    {
        if (ItemPickup.autoPickupUnlocked)
        {
            Debug.Log("Not bought: auto pickup is already unlocked.");
            return;
        }
        if (StillLocked(autoPickupJunkNeeded)) return;
        if (mainManager.Money < autoPickupUpgradeCost)
        {
            Debug.Log("Not bought: not enough money.");
            return;
        }

        mainManager.Money -= autoPickupUpgradeCost;

        ItemPickup.autoPickupUnlocked = true;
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
            : Locked(cooldownJunkNeeded) ? LockedText("Cooldown", cooldownJunkNeeded)
            : $"Cooldown {sellButton.cooldown:0.##}s - Upgrade ${upgradeCost}";
        if (upgradeButton) upgradeButton.interactable = !maxed && !Locked(cooldownJunkNeeded) && mainManager.Money >= upgradeCost;
        if (maxed) DeleteButton(upgradeButton);

        bool timeMaxed = TimeMaxed;
        if (timeUpgradeText) timeUpgradeText.text = timeMaxed
            ? $"Block time {scrapMachine.secondsPerBlock:0.##}s (MAX)"
            : Locked(timeJunkNeeded) ? LockedText("Block time", timeJunkNeeded)
            : $"Block time {scrapMachine.secondsPerBlock:0.##}s - Upgrade ${timeUpgradeCost}";
        if (timeUpgradeButton) timeUpgradeButton.interactable = !timeMaxed && !Locked(timeJunkNeeded) && mainManager.Money >= timeUpgradeCost;
        if (timeMaxed) DeleteButton(timeUpgradeButton);

        bool chanceMaxed = ChanceMaxed;
        if (chanceUpgradeText) chanceUpgradeText.text = chanceMaxed
            ? $"{ChanceText} (MAX)"
            : Locked(chanceJunkNeeded) ? LockedText("Special chance", chanceJunkNeeded)
            : $"{ChanceText} - Upgrade ${chanceUpgradeCost}";
        if (chanceUpgradeButton) chanceUpgradeButton.interactable = !chanceMaxed && !Locked(chanceJunkNeeded) && mainManager.Money >= chanceUpgradeCost;
        if (chanceMaxed) DeleteButton(chanceUpgradeButton);

        bool inventoryMaxed = InventoryMaxed;
        if (inventoryUpgradeText) inventoryUpgradeText.text = inventoryMaxed
            ? $"Inventory {mainManager.MaxItems} (MAX)"
            : Locked(inventoryJunkNeeded) ? LockedText("Inventory", inventoryJunkNeeded)
            : $"Inventory {mainManager.MaxItems} - Upgrade ${inventoryUpgradeCost}";
        if (inventoryUpgradeButton) inventoryUpgradeButton.interactable = !inventoryMaxed && !Locked(inventoryJunkNeeded) && mainManager.Money >= inventoryUpgradeCost;
        if (inventoryMaxed) DeleteButton(inventoryUpgradeButton);

        bool autoPickupOwned = ItemPickup.autoPickupUnlocked;
        if (autoPickupUpgradeText) autoPickupUpgradeText.text = autoPickupOwned
            ? "Auto pickup (ON)"
            : Locked(autoPickupJunkNeeded) ? LockedText("Auto pickup", autoPickupJunkNeeded)
            : $"Auto pickup - Upgrade ${autoPickupUpgradeCost}";
        if (autoPickupUpgradeButton) autoPickupUpgradeButton.interactable = !autoPickupOwned && !Locked(autoPickupJunkNeeded) && mainManager.Money >= autoPickupUpgradeCost;
        if (autoPickupOwned) DeleteButton(autoPickupUpgradeButton);

        if (playerInteraction)
        {
            bool carryMaxed = CarryMaxed;
            if (carryUpgradeText) carryUpgradeText.text = carryMaxed
                ? $"Carry {playerInteraction.maxHeld} (MAX)"
                : Locked(carryJunkNeeded) ? LockedText("Carry", carryJunkNeeded)
                : $"Carry {playerInteraction.maxHeld} - Upgrade ${carryUpgradeCost}";
            if (carryUpgradeButton) carryUpgradeButton.interactable = !carryMaxed && !Locked(carryJunkNeeded) && mainManager.Money >= carryUpgradeCost;
            if (carryMaxed) DeleteButton(carryUpgradeButton);
        }

        if (heldClickObject)
        {
            bool hitMaxed = HitCooldownMaxed;
            if (hitUpgradeText) hitUpgradeText.text = hitMaxed
                ? $"Hit cooldown {heldClickObject.cooldown:0.##}s (MAX)"
                : Locked(hitJunkNeeded) ? LockedText("Hit cooldown", hitJunkNeeded)
                : $"Hit cooldown {heldClickObject.cooldown:0.##}s - Upgrade ${hitUpgradeCost}";
            if (hitUpgradeButton) hitUpgradeButton.interactable = !hitMaxed && !Locked(hitJunkNeeded) && mainManager.Money >= hitUpgradeCost;
            if (hitMaxed) DeleteButton(hitUpgradeButton);
        }

        if (playerZoneLimit)
        {
            bool zoneMaxed = ZoneTimeMaxed;
            if (zoneUpgradeText) zoneUpgradeText.text = zoneMaxed
                ? $"Zone time {playerZoneLimit.TimeOutside:0.##}s (MAX)"
                : Locked(zoneJunkNeeded) ? LockedText("Zone time", zoneJunkNeeded)
                : $"Zone time {playerZoneLimit.TimeOutside:0.##}s - Upgrade ${zoneUpgradeCost}";
            if (zoneUpgradeButton) zoneUpgradeButton.interactable = !zoneMaxed && !Locked(zoneJunkNeeded) && mainManager.Money >= zoneUpgradeCost;
            if (zoneMaxed) DeleteButton(zoneUpgradeButton);

            bool zoneSizeMaxed = ZoneSizeMaxed;
            if (zoneSizeUpgradeText) zoneSizeUpgradeText.text = zoneSizeMaxed
                ? $"Zone size {playerZoneLimit.ZoneSizePercent}% (MAX)"
                : Locked(zoneSizeJunkNeeded) ? LockedText("Zone size", zoneSizeJunkNeeded)
                : $"Zone size {playerZoneLimit.ZoneSizePercent}% - Upgrade ${zoneSizeUpgradeCost}";
            if (zoneSizeUpgradeButton) zoneSizeUpgradeButton.interactable = !zoneSizeMaxed && !Locked(zoneSizeJunkNeeded) && mainManager.Money >= zoneSizeUpgradeCost;
            if (zoneSizeMaxed) DeleteButton(zoneSizeUpgradeButton);
        }
    }

    void Update()
    {
        CheckForUnlocks();

        bool inRange = Vector3.Distance(player.position, transform.position) <= interactRange;

        if (isOpen)
        {
            RefreshUpgradeUI();

            // Walked away, or pressed E / Escape
            if (!inRange || InteractPressed() || EscapePressed())
                CloseMenu();
        }
        else if (inRange && !MenuState.IsOpen && InteractPressed())
        {
            OpenMenu();
        }

        if (prompt) prompt.SetActive(inRange && !MenuState.IsOpen);
    }

    public void OpenMenu()
    {
        if (isOpen) return;
        isOpen = true;
        MenuState.SetOpen(this, true);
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
        MenuState.SetOpen(this, false);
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