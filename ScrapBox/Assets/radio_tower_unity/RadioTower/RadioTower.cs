using UnityEngine;

/// Blinks the red light on top, slowly swings the dish, and can play a radio sound from the tower.
[DisallowMultipleComponent]
public class RadioTower : MonoBehaviour
{
    [Header("Red light")]
    public float blinkTime = 1.6f;
    public float lightRange = 14f;
    public float lightPower = 3f;

    [Header("Dish")]
    public float dishSwing = 50f;
    public float dishSpeed = 0.35f;

    [Header("Radio (optional)")]
    [Tooltip("Loops from the deck, louder the closer the player gets.")]
    public AudioClip radioSound;
    [Range(0f, 1f)] public float volume = 0.6f;
    public float heardFrom = 35f;

    Transform dish;
    Quaternion dishRest;
    Light lamp;
    Material bulb;

    void Awake()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "radio_dish") { dish = t; dishRest = t.localRotation; }
            else if (t.name == "radio_beacon")
            {
                var go = new GameObject("beacon light");
                go.transform.SetParent(t, false);
                go.transform.localPosition = new Vector3(0f, 0.6f, 0f);
                lamp = go.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.color = new Color(1f, 0.2f, 0.12f);
                lamp.range = lightRange;
                var r = t.GetComponent<Renderer>();
                if (r) { bulb = r.material; bulb.EnableKeyword("_EMISSION"); }
            }
        }
    }

    void Start()
    {
        if (!radioSound) return;
        var go = new GameObject("radio");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(-1.1f, 13.2f, -0.1f);
        var speaker = go.AddComponent<AudioSource>();
        speaker.clip = radioSound;
        speaker.loop = true;
        speaker.volume = volume;
        speaker.spatialBlend = 1f;
        speaker.minDistance = 3f;
        speaker.maxDistance = heardFrom;
        speaker.rolloffMode = AudioRolloffMode.Linear;
        speaker.Play();
    }

    void Update()
    {
        bool on = blinkTime <= 0f || Time.time % blinkTime < blinkTime * 0.5f;
        if (lamp) lamp.intensity = on ? lightPower : 0f;
        if (bulb && bulb.HasProperty("_EmissionColor")) bulb.SetColor("_EmissionColor", on ? new Color(1.6f, 0.25f, 0.12f) : new Color(0.06f, 0f, 0f));
        if (dish) dish.localRotation = Quaternion.Euler(0f, dishSwing * Mathf.Sin(Time.time * dishSpeed), 0f) * dishRest;
    }
}
