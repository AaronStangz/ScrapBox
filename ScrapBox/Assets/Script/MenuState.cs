using System.Collections.Generic;
using UnityEngine;

// Knows if any menu is open. Don't put this on an object, it just needs to be in your project.
// To block another script while a menu is open, add this at the top of its Update:
//     if (MenuState.IsOpen) return;
public static class MenuState
{
    private static readonly HashSet<MonoBehaviour> openMenus = new HashSet<MonoBehaviour>();
    private static int lastCloseFrame = -1;

    // Still true on the frame a menu closes, so the same key press can't also do something else.
    public static bool IsOpen => openMenus.Count > 0 || Time.frameCount == lastCloseFrame;

    // Each menu calls this when it opens and closes.
    public static void SetOpen(MonoBehaviour menu, bool open)
    {
        if (open) openMenus.Add(menu);
        else if (openMenus.Remove(menu)) lastCloseFrame = Time.frameCount;
    }

    // Start fresh every time you press Play.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        openMenus.Clear();
        lastCloseFrame = -1;
    }
}