using System.Collections;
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
    public Animator animator;
    public string sellTrigger = "Sell";

    [Header("Fling sold items")]
    [Tooltip("Which way they fly, seen from this object. Left/right, up/down, forward/back.")]
    public Vector3 flingDirection = Vector3.left;
    public float flingSpeed = 6f;
    public float flingUpSpeed = 8f;
    [Tooltip("How fast they tumble.")]
    public float flingSpin = 6f;
    [Tooltip("Seconds after selling before they fly. Matches the dumpster floor kicking up.")]
    public float flingDelay = 0.12f;
    [Tooltip("Seconds they fly before they're destroyed.")]
    public float destroyDelay = 2.5f;

    [Header("Sounds")]
    [Tooltip("Plays every time the button is pressed, even on cooldown or with nothing to sell.")]
    public AudioClip pressSound;
    [Tooltip("Plays when the piston kicks the items out.")]
    public AudioClip flingSound;
    [Range(0f, 1f)] public float pressVolume = 1f;
    [Range(0f, 1f)] public float flingVolume = 1f;
    [Tooltip("Optional. Left empty, it uses the AudioSource on this object, or adds one.")]
    public AudioSource audioSource;

    Animation dumpAnimation; // the Animation component on this object, with the Dump clip in it
    float nextSaleTime;

    void Start()
    {
        cooldownSlider.minValue = 0f;
        cooldownSlider.maxValue = 1f;
        cooldownSlider.interactable = false;
        cooldownSlider.gameObject.SetActive(false);

        if (TryGetComponent(out dumpAnimation)) dumpAnimation.Stop(); // don't dump when the game starts

        if (audioSource == null && !TryGetComponent(out audioSource))
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f; // 3D, so it comes from the dumpster
        }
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
            if (item != null && item.enabled && item.gameObject.activeSelf) items.Add(item);
        }
        return items;
    }

    public int Sell()
    {
        PlaySound(pressSound, pressVolume);

        if (Time.time < nextSaleTime) return 0;

        int total = 0;
        var sold = new List<Rigidbody>();
        foreach (var item in ItemsInZone())
        {
            total += item.price;
            sold.Add(item.GetComponent<Rigidbody>());

            // No longer sellable, so it can't be counted, sold or picked up while it's flying.
            item.enabled = false;
            Destroy(item);

            Destroy(item.gameObject, flingDelay + destroyDelay);
        }

        if (total > 0)
        {
            PlayAnim();
            StartCoroutine(Fling(sold));

            if (cooldown > 0f)
            {
                nextSaleTime = Time.time + cooldown;
                cooldownSlider.value = 1f;
                cooldownSlider.gameObject.SetActive(true);
            }
        }
        return total;
    }

    IEnumerator Fling(List<Rigidbody> bodies)
    {
        yield return new WaitForSeconds(flingDelay);

        PlaySound(flingSound, flingVolume);

        Vector3 direction = transform.TransformDirection(flingDirection).normalized;
        Collider[] dumpsterParts = GetComponentsInChildren<Collider>();

        foreach (var body in bodies)
        {
            if (body == null) continue; // something else destroyed it first

            // Pass through the dumpster, so nothing gets stuck on its walls.
            foreach (var col in body.GetComponentsInChildren<Collider>())
                foreach (var part in dumpsterParts)
                    Physics.IgnoreCollision(col, part);

            body.isKinematic = false;
            body.linearVelocity = (direction * flingSpeed + Vector3.up * flingUpSpeed) * Random.Range(0.8f, 1.2f);
            body.angularVelocity = Random.insideUnitSphere * flingSpin;
        }
    }

    void PlaySound(AudioClip clip, float volume)
    {
        if (clip != null) audioSource.PlayOneShot(clip, volume); // one-shots can overlap
    }

    void PlayAnim()
    {
        if (dumpAnimation != null && dumpAnimation.clip != null)
        {
            dumpAnimation.Stop(); // back to the first frame
            dumpAnimation.Play();
        }
        else if (animator != null) animator.SetTrigger(sellTrigger);
    }
}