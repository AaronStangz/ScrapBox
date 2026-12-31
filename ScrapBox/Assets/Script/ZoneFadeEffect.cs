using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

// Put this on the Player, next to PlayerZoneLimit.
[RequireComponent(typeof(PlayerZoneLimit))]
public class ZoneFadeEffect : MonoBehaviour
{
    [Header("Fade")]
    [SerializeField, Range(0.05f, 1f)] private float startAt = 0.8f;    // effect begins when the bar is below this
    [SerializeField, Range(0f, 1f)] private float maxDarkness = 1f;     // 1 = fully black when empty
    [SerializeField, Min(0.1f)] private float darknessCurve = 1.5f;     // higher = stays bright longer
    [SerializeField, Min(0.1f)] private float recoverSpeed = 1.5f;      // how fast the screen clears

    [Header("Grain")]
    [SerializeField, Range(0f, 1f)] private float maxGrain = 0.5f;
    [SerializeField, Min(1f)] private float grainSize = 2f;             // screen pixels per grain
    [SerializeField, Min(1f)] private float grainFps = 24f;             // flicker speed

    [Header("Static Sound")]
    [SerializeField] private AudioClip staticSound;                     // drag StaticNoise here (empty = plain generated hiss)
    [SerializeField, Range(0f, 1f)] private float maxVolume = 0.4f;     // loudness when fully faded
    [SerializeField, Min(0.1f)] private float volumeCurve = 1.5f;       // higher = stays quiet longer
    [SerializeField] private AudioMixerGroup mixerGroup;                // optional

    [Header("Layering")]
    [SerializeField] private int sortingOrder = -1;                     // below 0 keeps the bar visible on top

    private const int NoiseSize = 256;
    private const int StaticSeconds = 3;

    private PlayerZoneLimit zoneLimit;
    private GameObject canvasObject;
    private Image blackImage;
    private RawImage grainImage;
    private Texture2D noiseTexture;
    private AudioSource staticSource;
    private AudioClip staticClip;
    private float amount;
    private float nextGrainTime;

    private void Awake()
    {
        zoneLimit = GetComponent<PlayerZoneLimit>();
        CreateNoise();
        CreateOverlay();
        CreateStaticSound();
    }

    private void LateUpdate()
    {
        float target = 1f - Mathf.Clamp01(zoneLimit.TimeLeftPercent / startAt);

        // Darken right away, but clear smoothly (also after a respawn).
        amount = target >= amount
            ? target
            : Mathf.MoveTowards(amount, target, recoverSpeed * Time.deltaTime);

        canvasObject.SetActive(amount > 0f);
        if (amount <= 0f)
            return;

        blackImage.color = new Color(0f, 0f, 0f, Mathf.Pow(amount, darknessCurve) * maxDarkness);
        grainImage.color = new Color(1f, 1f, 1f, amount * maxGrain);

        // More fade = louder static. It stops by itself when the overlay is turned off.
        staticSource.volume = Mathf.Pow(amount, volumeCurve) * maxVolume;
        if (!staticSource.isPlaying)
            staticSource.Play();

        // Jump to a random part of the noise so the grain flickers.
        if (Time.time >= nextGrainTime)
        {
            nextGrainTime = Time.time + 1f / grainFps;
            float tile = NoiseSize * grainSize;
            grainImage.uvRect = new Rect(Random.value, Random.value, Screen.width / tile, Screen.height / tile);
        }
    }

    private void OnDisable()
    {
        amount = 0f;
        if (canvasObject != null)
            canvasObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (canvasObject != null)
            Destroy(canvasObject);
        if (noiseTexture != null)
            Destroy(noiseTexture);
        if (staticClip != null)
            Destroy(staticClip);
    }

    private void CreateNoise()
    {
        noiseTexture = new Texture2D(NoiseSize, NoiseSize, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Point
        };

        var pixels = new Color32[NoiseSize * NoiseSize];
        for (int i = 0; i < pixels.Length; i++)
        {
            byte shade = (byte)Random.Range(0, 256);
            byte alpha = (byte)Random.Range(0, 256);
            pixels[i] = new Color32(shade, shade, shade, alpha);
        }

        noiseTexture.SetPixels32(pixels);
        noiseTexture.Apply();
    }

    private void CreateOverlay()
    {
        canvasObject = new GameObject("Zone Fade Overlay");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        blackImage = CreateLayer<Image>("Black");
        grainImage = CreateLayer<RawImage>("Grain");
        grainImage.texture = noiseTexture;

        canvasObject.SetActive(false);
    }

    private void CreateStaticSound()
    {
        if (staticSound == null)
            CreateStaticClip();

        staticSource = canvasObject.AddComponent<AudioSource>();
        staticSource.clip = staticSound != null ? staticSound : staticClip;
        staticSource.loop = true;
        staticSource.playOnAwake = false;
        staticSource.spatialBlend = 0f; // 2D: same volume everywhere
        staticSource.volume = 0f;
        staticSource.outputAudioMixerGroup = mixerGroup;
    }

    private void CreateStaticClip()
    {
        int sampleRate = AudioSettings.outputSampleRate;
        var samples = new float[sampleRate * StaticSeconds];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = Random.Range(-1f, 1f);

        staticClip = AudioClip.Create("Static Noise", samples.Length, 1, sampleRate, false);
        staticClip.SetData(samples, 0);
    }

    private T CreateLayer<T>(string layerName) where T : Graphic
    {
        var layer = new GameObject(layerName, typeof(RectTransform));
        layer.transform.SetParent(canvasObject.transform, false);

        // Stretch over the whole screen.
        var rect = (RectTransform)layer.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        T graphic = layer.AddComponent<T>();
        graphic.raycastTarget = false; // don't block button clicks
        return graphic;
    }
}