using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem.LowLevel;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

// Put this on your player, NOT on the menu (the menu gets turned off, which would stop the script).
// Left click opens your menu. Pressing a button spawns something and closes it. Esc closes it.
public class SpawnMenu : MonoBehaviour
{
    [Header("Your menu")]
    [Tooltip("The panel that holds the two buttons.")]
    [SerializeField] private GameObject menu;
    [SerializeField] private Button button1;
    [SerializeField] private Button button2;

    [Header("What each button spawns")]
    [SerializeField] private GameObject prefab1;
    [SerializeField] private GameObject prefab2;

    [Header("Where it spawns")]
    [Tooltip("Optional. If empty, things spawn in front of this object.")]
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private float spawnDistance = 3f;

    [Header("Turned off while the menu is open")]
    [Tooltip("Drag in your camera/look script, and anything else that locks the mouse.")]
    [SerializeField] private MonoBehaviour[] disableWhileOpen = new MonoBehaviour[0];

    private readonly List<MonoBehaviour> pausedScripts = new List<MonoBehaviour>();
    private bool isOpen;
    private CursorLockMode previousLockMode;
    private bool previousCursorVisible;

    private void Awake()
    {
        if (menu == null || button1 == null || button2 == null)
        {
            Debug.LogError("SpawnMenu: drag your menu and both buttons into the Inspector.", this);
            enabled = false;
            return;
        }

        button1.onClick.AddListener(OnButton1);
        button2.onClick.AddListener(OnButton2);
        menu.SetActive(false);
    }

    private void Update()
    {
        if (!isOpen && !MenuState.IsOpen && LeftClickPressed())
        {
            OpenMenu();
        }
        else if (isOpen && EscapePressed())
        {
            CloseMenu();
        }
    }

    // Runs after every Update, so if another script locked the mouse this frame, this unlocks it.
    private void LateUpdate()
    {
        if (!isOpen) return;

        if (Cursor.lockState != CursorLockMode.None)
        {
            // Remember the lock so it can be put back when the menu closes.
            previousLockMode = Cursor.lockState;
            previousCursorVisible = false;
            Cursor.lockState = CursorLockMode.None;
        }
        Cursor.visible = true;
    }

    private void OnButton1()
    {
        Spawn(prefab1);
        CloseMenu();
    }

    private void OnButton2()
    {
        Spawn(prefab2);
        CloseMenu();
    }

    private void Spawn(GameObject prefab)
    {
        if (prefab == null)
        {
            Debug.LogWarning("SpawnMenu: no prefab set for that button. Drag one in from the Inspector.", this);
            return;
        }

        Vector3 position = spawnPoint != null
            ? spawnPoint.position
            : transform.position + transform.forward * spawnDistance;
        Quaternion rotation = spawnPoint != null ? spawnPoint.rotation : Quaternion.identity;

        Instantiate(prefab, position, rotation);
    }

    private void OpenMenu()
    {
        isOpen = true;
        MenuState.SetOpen(this, true);
        menu.SetActive(true);
        previousLockMode = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        foreach (MonoBehaviour script in disableWhileOpen)
        {
            if (script != null && script != this && script.enabled)
            {
                script.enabled = false;
                pausedScripts.Add(script);
            }
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void CloseMenu()
    {
        if (!isOpen) return;

        isOpen = false;
        MenuState.SetOpen(this, false);
        if (menu != null) menu.SetActive(false);

        foreach (MonoBehaviour script in pausedScripts)
        {
            if (script != null) script.enabled = true;
        }
        pausedScripts.Clear();

        Cursor.lockState = previousLockMode;
        Cursor.visible = previousCursorVisible;
    }

    private void OnDisable()
    {
        CloseMenu();
    }

    private void OnDestroy()
    {
        if (button1 != null) button1.onClick.RemoveListener(OnButton1);
        if (button2 != null) button2.onClick.RemoveListener(OnButton2);
    }

    // Works with either of Unity's input systems.
    private static bool LeftClickPressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    private static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }
}