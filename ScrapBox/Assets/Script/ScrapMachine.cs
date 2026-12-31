using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem.LowLevel;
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
    public TMP_Text promptText;        // shows while looking at the machine (type the text in Unity)
    public Slider scrapSlider;         // inside the menu, fills as scrap is added for the next block
    public Slider progressSlider2;     // second progress slider, put it anywhere (leave empty to turn this off)
    public TMP_Text canMakeText;       // how many blocks the scrap in the machine can make, put it anywhere (leave empty to turn this off)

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

    [Header("New Block")]
    public Button unlockButton;        // inside the menu, hidden until enough blocks are made
    public TMP_Text newBlockText;      // inside the menu, explains the button (keep it outside the button)
    public GameObject newBlockPrefab;  // can be made after pressing the button
    [Range(0f, 100f)]
    public float newBlockChance = 25f; // percent chance to make it instead of a block
    public int blocksToUnlock = 10;    // blocks made before the button shows up

    [Header("Sounds (leave any empty for no sound)")]
    public AudioClip openSound;
    public AudioClip closeSound;
    public AudioClip[] addScrapSounds; // one is picked at random each time scrap goes in
    public AudioClip noScrapSound;     // clicked Add Scrap with no scrap
    public AudioClip unlockSound;
    public AudioClip workingLoop;      // repeats while blocks are being made
    public AudioClip throwSound;
    public AudioClip newBlockSound;    // new block thrown (empty = uses Throw Sound)
    public AudioClip specialSound;     // special item thrown (empty = uses Throw Sound)
    [Range(0f, 1f)] public float menuVolume = 1f;
    [Range(0f, 1f)] public float loopVolume = 0.5f;
    [Range(0f, 1f)] public float throwVolume = 1f;
    [Range(0f, 0.5f)] public float throwPitchChange = 0.1f;  // random pitch so throws don't all sound the same
    public float soundRange = 20f;     // how far away the machine can be heard

    int stored;            // scrap inside the machine (can't be taken out)
    bool working;
    int blocksMade;
    float timeLeft;
    float blockTime = 1f;  // full time of the block being made now
    bool newBlockUnlocked;
    Camera cam;
    AudioSource menuAudio;   // same volume everywhere
    AudioSource loopAudio;   // comes from the machine
    AudioSource throwAudio;  // comes from the machine

    void Awake()
    {
        menuAudio = AddAudio(false);
        loopAudio = AddAudio(true);
        throwAudio = AddAudio(true);
        loopAudio.loop = true;
    }

    // Makes the Audio Sources by itself, so there is nothing to add in Unity
    AudioSource AddAudio(bool fromMachine)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = fromMachine ? 1f : 0f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.maxDistance = Mathf.Max(1.1f, soundRange);
        return source;
    }

    void PlayMenuSound(AudioClip clip)
    {
        if (clip != null) menuAudio.PlayOneShot(clip, menuVolume);
    }

    AudioClip PickRandom(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;
        return clips[Random.Range(0, clips.Length)];
    }

    void PlayThrowSound(GameObject prefab)
    {
        AudioClip clip = throwSound;
        if (prefab == specialPrefab && specialSound != null) clip = specialSound;
        else if (prefab == newBlockPrefab && newBlockSound != null) clip = newBlockSound;
        if (clip == null) return;

        throwAudio.pitch = 1f + Random.Range(-throwPitchChange, throwPitchChange);
        throwAudio.PlayOneShot(clip, throwVolume);
    }

    void StartLoop()
    {
        if (workingLoop == null) return;

        loopAudio.clip = workingLoop;
        loopAudio.volume = loopVolume;
        loopAudio.Play();
    }

    void Start()
    {
        SetUpSlider(progressSlider);
        SetUpSlider(outsideSlider);
        if (scrapSlider != null) SetUpSlider(scrapSlider);
        if (progressSlider2 != null) SetUpSlider(progressSlider2);

        if (promptText != null) promptText.gameObject.SetActive(false);
        UpdateUnlockButton();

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

        // Opening needs you to look at the machine, closing does not
        bool canOpen = inRange && !MenuState.IsOpen && LookingAtMachine();

        if (EPressed())
        {
            if (menuPanel.activeSelf) CloseMenu();
            else if (canOpen) OpenMenu();
        }

        // Esc closes the menu
        if (menuPanel.activeSelf && EscPressed())
            CloseMenu();

        // Walking away closes the menu (crafting keeps going)
        if (!inRange && menuPanel.activeSelf)
            CloseMenu();

        if (menuPanel.activeSelf)
            RefreshUI();

        if (promptText != null)
            promptText.gameObject.SetActive(canOpen && !menuPanel.activeSelf);

        UpdateSlider();
    }

    // Shoots a ray from the middle of the screen and checks if it hits this machine
    bool LookingAtMachine()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return false;

        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        return Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<ScrapMachine>() == this;
    }

    void UpdateSlider()
    {
        float progress = working ? 1f - Mathf.Clamp01(timeLeft / blockTime) : 0f;

        // The menu slider shows and hides with the menu panel
        progressSlider.value = progress;
        if (progressSlider2 != null) progressSlider2.value = progress;

        // Full means there is enough scrap waiting for the next block
        if (scrapSlider != null)
            scrapSlider.value = Mathf.Clamp01((float)stored / scrapPerBlock);

        // Only counts scrap in the machine (not the block being made now)
        if (canMakeText != null)
            canMakeText.text = $"Can make: {stored / scrapPerBlock}";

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
        MenuState.SetOpen(this, true);
        PlayMenuSound(openSound);
        SetPlayerScripts(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // Hook this to the X button's On Click
    public void CloseMenu()
    {
        if (menuPanel.activeSelf) PlayMenuSound(closeSound);
        menuPanel.SetActive(false);
        MenuState.SetOpen(this, false);
        SetPlayerScripts(true);
        // Delete these two lines if your game does not lock the mouse
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // So the guns aren't left blocked if this machine is deleted or turned off
    void OnDisable()
    {
        MenuState.SetOpen(this, false);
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
            PlayMenuSound(noScrapSound);
            return;
        }

        manager.Scrap -= amount;
        stored += amount;
        PlayMenuSound(PickRandom(addScrapSounds));

        // Starts by itself as soon as there is enough for a block
        if (!working && stored >= scrapPerBlock)
            StartCoroutine(MakeBlocks());

        RefreshUI();
    }

    IEnumerator MakeBlocks()
    {
        working = true;
        StartLoop();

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
            UpdateUnlockButton();
        }

        working = false;
        loopAudio.Stop();
    }

    // The button is hidden until enough blocks are made
    void UpdateUnlockButton()
    {
        if (unlockButton == null) return;

        bool ready = blocksMade >= blocksToUnlock;
        unlockButton.gameObject.SetActive(ready);
        unlockButton.interactable = ready;
    }

    // Hook this to the unlock button's On Click
    // Deletes the button and lets the machine sometimes make the new block
    public void UnlockNewBlock()
    {
        if (newBlockUnlocked || blocksMade < blocksToUnlock) return;

        if (newBlockPrefab == null)
        {
            Debug.LogWarning("New Block Prefab is empty, so there is nothing to unlock.", this);
            return;
        }

        newBlockUnlocked = true;
        PlayMenuSound(unlockSound);
        if (unlockButton != null) Destroy(unlockButton.gameObject);
    }

    // Rolls once: sometimes the special item or the new block, otherwise the normal block
    GameObject PickPrefab()
    {
        float roll = Random.value * 100f;

        if (specialPrefab != null)
        {
            if (roll < specialChance) return specialPrefab;
            roll -= specialChance;   // so both chances stay exactly what you set
        }

        if (newBlockUnlocked && roll < newBlockChance) return newBlockPrefab;
        return blockPrefab;
    }

    void ThrowBlock()
    {
        GameObject prefab = PickPrefab();
        PlayThrowSound(prefab);
        GameObject block = Instantiate(prefab, spawnPoint.position, Random.rotation);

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

        if (newBlockText != null)
        {
            string unlockState = newBlockUnlocked ? "(UNLOCKED)"
                : blocksMade >= blocksToUnlock ? "- Click to unlock"
                : $"- Blocks made {blocksMade}/{blocksToUnlock}";

            newBlockText.text = $"New block {newBlockChance:0.##}% chance {unlockState}";
        }

        string state = working
            ? $"Next block in {Mathf.Max(0f, timeLeft):0.0}s"
            : $"Needs {scrapPerBlock - stored} more scrap";

        statusText.text = $"{state}\nYour scrap: {manager.Scrap}";
    }
}