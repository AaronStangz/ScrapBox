using System.Collections.Generic;
using UnityEngine;
#if !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

public class ScrollSelector : MonoBehaviour
{
    [SerializeField] private List<GameObject> objects = new List<GameObject>();
    [SerializeField] private int currentIndex = 0;

    private void Start()
    {
        Select(currentIndex);
    }

    private void Update()
    {
        // The scroll wheel rotates the blueprint while placing, so don't switch objects.
        if (BlueprintPlacement.IsPlacing) return;

        float scroll = ReadScroll();

        if (scroll > 0f) Select(currentIndex + 1);
        else if (scroll < 0f) Select(currentIndex - 1);
    }

    public void Select(int index)
    {
        if (objects.Count == 0) return;

        // Wrap around at both ends of the list
        currentIndex = (index % objects.Count + objects.Count) % objects.Count;

        // Only the selected object stays active
        for (int i = 0; i < objects.Count; i++)
        {
            if (objects[i] != null) objects[i].SetActive(i == currentIndex);
        }
    }

    private static float ReadScroll()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.mouseScrollDelta.y;
#else
        return Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
#endif
    }
}