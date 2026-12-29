using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SellButton : MonoBehaviour
{
    public BoxCollider sellZone;
    public Slider cooldownSlider;
    public TMP_Text zoneValueText;
    public float cooldown = 3f;

    float nextSaleTime;

    void Start()
    {
        cooldownSlider.minValue = 0f;
        cooldownSlider.maxValue = 1f;
        cooldownSlider.interactable = false;
        cooldownSlider.gameObject.SetActive(false);
    }

    void Update()
    {
        int value = 0;
        foreach (var item in ItemsInZone()) value += item.price;
        zoneValueText.text = "$" + value;

        if (!cooldownSlider.gameObject.activeSelf) return;

        float timeLeft = nextSaleTime - Time.time;
        if (timeLeft <= 0f) cooldownSlider.gameObject.SetActive(false);
        else cooldownSlider.value = timeLeft / cooldown;
    }

    HashSet<SellableItem> ItemsInZone()
    {
        Transform zone = sellZone.transform;
        Vector3 center = zone.TransformPoint(sellZone.center);
        Vector3 halfSize = Vector3.Scale(sellZone.size, zone.lossyScale) * 0.5f;

        var items = new HashSet<SellableItem>(); // counts each object once
        foreach (var col in Physics.OverlapBox(center, halfSize, zone.rotation,
                     Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            var item = col.GetComponentInParent<SellableItem>();
            if (item != null && item.gameObject.activeSelf) items.Add(item);
        }
        return items;
    }

    public int Sell()
    {
        if (Time.time < nextSaleTime) return 0;

        int total = 0;
        foreach (var item in ItemsInZone())
        {
            total += item.price;
            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
        }

        if (total > 0 && cooldown > 0f)
        {
            nextSaleTime = Time.time + cooldown;
            cooldownSlider.value = 1f;
            cooldownSlider.gameObject.SetActive(true);
        }
        return total;
    }
}