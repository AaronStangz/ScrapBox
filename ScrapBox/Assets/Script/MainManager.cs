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

    [Header("Total Limit (all items combined, not money)")]
    public int MaxItems = 100;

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
        // Items can't go below 0
        if (Scrap < 0) Scrap = 0;
        if (battier < 0) battier = 0;
        if (Wood < 0) Wood = 0;
        if (Rubber < 0) Rubber = 0;

        // Total limit: take any extra back from whatever was just picked up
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

    void RemoveExtra(ref int item, int lastAmount, ref int extra)
    {
        int gained = item - lastAmount;
        if (extra <= 0 || gained <= 0) return;

        int remove = Mathf.Min(gained, extra);
        item -= remove;
        extra -= remove;
    }

    // Adds as many as fit and returns how many were actually added
    public int AddItem(ItemPickup.ItemType type, int amount)
    {
        int space = Mathf.Max(0, MaxItems - TotalItems);
        int added = Mathf.Clamp(amount, 0, space);

        switch (type)
        {
            case ItemPickup.ItemType.Scrap: Scrap += added; return added;
            case ItemPickup.ItemType.Battery: battier += added; return added;
            case ItemPickup.ItemType.Wood: Wood += added; return added;
            case ItemPickup.ItemType.Rubber: Rubber += added; return added;
        }
        return 0;
    }

    // Removes everything except money. Called by PlayerZoneLimit when the player respawns.
    public void ClearItems()
    {
        Scrap = 0;
        battier = 0;
        Wood = 0;
        Rubber = 0;
    }

    void UpdateText()
    {
        if (ScrapText != null) ScrapText.SetText("{0}", Scrap);
        if (BatteryText != null) BatteryText.SetText("{0}", battier);
        if (WoodText != null) WoodText.SetText("{0}", Wood);
        if (RubberText != null) RubberText.SetText("{0}", Rubber);
        if (MoneyText != null) MoneyText.SetText("${0}", Money);
        if (TotalText != null) TotalText.SetText("{0}/{1}", TotalItems, MaxItems);
    }
}