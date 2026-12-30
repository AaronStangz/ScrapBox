using UnityEngine;
using TMPro;

public class MainManager : MonoBehaviour
{
    [Header("Items")]
    public int Scrap;
    public int battier;
    public int Wood;
    public int Rubber;
    public int Money;

    [Header("Big Limit (all items combined, not money)")]
    public int MaxItems = 100;

    [Header("Small Limit (each item)")]
    public int MaxScrap = 40;
    public int MaxBattery = 40;
    public int MaxWood = 40;
    public int MaxRubber = 40;

    [Header("Item Text")]
    public TMP_Text ScrapText;
    public TMP_Text BatteryText;
    public TMP_Text WoodText;
    public TMP_Text RubberText;
    public TMP_Text MoneyText;
    public TMP_Text TotalText;

    // Item amounts from the end of the last frame
    int lastScrap, lastBattery, lastWood, lastRubber;

    public int TotalItems => Scrap + battier + Wood + Rubber;
    public bool IsFull => TotalItems >= MaxItems;

    // Runs after other scripts' Update
    void LateUpdate()
    {
        LimitItems();
        UpdateText();
    }

    void LimitItems()
    {
        // Small limit: cap each item
        Scrap = Mathf.Clamp(Scrap, 0, MaxScrap);
        battier = Mathf.Clamp(battier, 0, MaxBattery);
        Wood = Mathf.Clamp(Wood, 0, MaxWood);
        Rubber = Mathf.Clamp(Rubber, 0, MaxRubber);

        // Big limit: take any extra back from whatever was just picked up
        int extra = TotalItems - MaxItems;
        RemoveExtra(ref Scrap, lastScrap, ref extra);
        RemoveExtra(ref battier, lastBattery, ref extra);
        RemoveExtra(ref Wood, lastWood, ref extra);
        RemoveExtra(ref Rubber, lastRubber, ref extra);

        lastScrap = Scrap;
        lastBattery = battier;
        lastWood = Wood;
        lastRubber = Rubber;
    }

    // Adds as many as fit and returns how many were actually added
    public int AddItem(ItemPickup.ItemType type, int amount)
    {
        int space = Mathf.Max(0, MaxItems - TotalItems);

        switch (type)
        {
            case ItemPickup.ItemType.Scrap: return AddTo(ref Scrap, MaxScrap, amount, space);
            case ItemPickup.ItemType.Battery: return AddTo(ref battier, MaxBattery, amount, space);
            case ItemPickup.ItemType.Wood: return AddTo(ref Wood, MaxWood, amount, space);
            case ItemPickup.ItemType.Rubber: return AddTo(ref Rubber, MaxRubber, amount, space);
        }
        return 0;
    }

    int AddTo(ref int item, int max, int amount, int space)
    {
        int added = Mathf.Clamp(amount, 0, Mathf.Min(space, Mathf.Max(0, max - item)));
        item += added;
        return added;
    }

    void RemoveExtra(ref int item, int lastAmount, ref int extra)
    {
        int gained = item - lastAmount;
        if (extra <= 0 || gained <= 0) return;

        int remove = Mathf.Min(gained, extra);
        item -= remove;
        extra -= remove;
    }

    void UpdateText()
    {
        if (ScrapText != null) ScrapText.SetText("", Scrap, MaxScrap);
        if (BatteryText != null) BatteryText.SetText("", battier, MaxBattery);
        if (WoodText != null) WoodText.SetText("", Wood, MaxWood);
        if (RubberText != null) RubberText.SetText("", Rubber, MaxRubber);
        if (MoneyText != null) MoneyText.SetText("${0}", Money);
        if (TotalText != null) TotalText.SetText("{0}/{1}", TotalItems, MaxItems);
    }
}