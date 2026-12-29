using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class ScrapMachine : MonoBehaviour
{
    [Header("References")]
    public MainManager manager;
    public Transform player;
    public GameObject blockPrefab;
    public Transform spawnPoint;
    public MonoBehaviour[] disableWhileOpen;   // camera look / shooting scripts

    [Header("UI")]
    public GameObject menuPanel;
    public TMP_Text statusText;
    public TMP_Text storedText;        // scrap in the machine
    public TMP_Text madeText;          // blocks made so far
    public Slider progressSlider;      // inside the menu
    public Slider outsideSlider;       // on screen when the menu is closed
    public TMP_Text queueText;         // on screen when the menu is closed

    [Header("Settings")]
    public float interactDistance = 3f;
    public int scrapPerBlock = 3;
    public float secondsPerBlock = 2f;
    public int scrapPerClick = 1;
    public float throwForce = 5f;      // forward speed
    public float throwUp = 3f;         // upward speed
    public float minSpeed = 0.7f;      // slowest throw (1 = normal)
    public float maxSpeed = 1.3f;      // fastest throw

    [Header("Special Item")]
    public GameObject specialPrefab;   // the different item (leave empty to turn this off)
    [Range(0f, 100f)]
    public float specialChance = 10f;  // percent chance to make it instead of a block

    int stored;            // scrap inside the machine (can't be taken out)
    bool working;
    int blocksMade;
    float timeLeft;
    float blockTime = 1f;  // full time of the block being made now

    void Start()
    {
        SetUpSlider(progressSlider);
        SetUpSlider(outsideSlider);

        menuPanel.SetActive(false);
        outsideSlider.gameObject.SetActive(false);
        queueText.gameObject.SetActive(false);
    }

    // The sliders are only displays, the player can't drag them
    void SetUpSlider(Slider slider)
    {
        slider.interactable = false;
        slider.wholeNumbers = false;
        slider.minValue = 0f;
        slider.maxValue = 1f;
    }

    void Update()
    {
        bool inRange = Vector3.Distance(player.position, transform.position) <= interactDistance;

        if (inRange && EPressed())
        {
            if (menuPanel.activeSelf) CloseMenu();
            else OpenMenu();
        }

        // Esc closes the menu
        if (menuPanel.activeSelf && EscPressed())
            CloseMenu();

        // Walking away closes the menu (crafting keeps going)
        if (!inRange && menuPanel.activeSelf)
            CloseMenu();

        if (menuPanel.activeSelf)
            RefreshUI();

        UpdateSlider();
    }

    void UpdateSlider()
    {
        float progress = working ? 1f - Mathf.Clamp01(timeLeft / blockTime) : 0f;

        // The menu slider shows and hides with the menu panel
        progressSlider.value = progress;

        // The outside slider only shows while making a block with the menu closed
        outsideSlider.gameObject.SetActive(working && !menuPanel.activeSelf);
        outsideSlider.value = progress;

        // Same rule as the outside slider. Counts scrap in the machine, plus the block being made
        queueText.gameObject.SetActive(working && !menuPanel.activeSelf);
        queueText.text = $"{stored / scrapPerBlock + (working ? 1 : 0)}";
    }

    // Runs after other scripts, so the mouse stays free while the menu is open
    void LateUpdate()
    {
        if (!menuPanel.activeSelf) return;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void SetPlayerScripts(bool on)
    {
        if (disableWhileOpen == null) return;

        foreach (MonoBehaviour script in disableWhileOpen)
            if (script != null) script.enabled = on;
    }

    bool EPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.E);
#endif
    }

    bool EscPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    void OpenMenu()
    {
        menuPanel.SetActive(true);
        SetPlayerScripts(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // Hook this to the X button's On Click
    public void CloseMenu()
    {
        menuPanel.SetActive(false);
        SetPlayerScripts(true);
        // Delete these two lines if your game does not lock the mouse
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // Hook this to the Add Scrap button's On Click
    // One way only: scrap goes in and never comes back out
    public void AddScrap()
    {
        Debug.Log($"AddScrap clicked. Player scrap: {manager.Scrap}, per click: {scrapPerClick}", manager);

        int amount = Mathf.Min(scrapPerClick, manager.Scrap);
        if (amount <= 0)
        {
            Debug.LogWarning("Nothing added: the MainManager in this slot has no Scrap (or Scrap Per Click is 0).", manager);
            return;
        }

        manager.Scrap -= amount;
        stored += amount;

        // Starts by itself as soon as there is enough for a block
        if (!working && stored >= scrapPerBlock)
            StartCoroutine(MakeBlocks());

        RefreshUI();
    }

    IEnumerator MakeBlocks()
    {
        working = true;

        while (stored >= scrapPerBlock)
        {
            stored -= scrapPerBlock;
            blockTime = secondsPerBlock;   // upgrades apply from the next block
            timeLeft = blockTime;

            while (timeLeft > 0f)
            {
                timeLeft -= Time.deltaTime;
                yield return null;
            }

            ThrowBlock();
            blocksMade++;
        }

        working = false;
    }

    // Rolls the chance: usually the normal block, sometimes the special item
    GameObject PickPrefab()
    {
        bool special = specialPrefab != null && Random.value * 100f < specialChance;
        return special ? specialPrefab : blockPrefab;
    }

    void ThrowBlock()
    {
        GameObject block = Instantiate(PickPrefab(), spawnPoint.position, Random.rotation);

        // The block needs a Rigidbody to fly, so add one if the prefab has none
        if (!block.TryGetComponent(out Rigidbody body))
            body = block.AddComponent<Rigidbody>();

        Vector3 velocity = spawnPoint.forward * throwForce + Vector3.up * throwUp;
        velocity *= Random.Range(minSpeed, maxSpeed);   // changes speed, not direction
        body.AddForce(velocity, ForceMode.VelocityChange);
    }

    void RefreshUI()
    {
        storedText.text = $"In machine: {stored}";
        madeText.text = $"Blocks made: {blocksMade}";


        string state = working
            ? $"Next block in {Mathf.Max(0f, timeLeft):0.0}s"
            : $"Needs {scrapPerBlock - stored} more scrap";

        statusText.text = $"{state}\nYour scrap: {manager.Scrap}";
    }
}