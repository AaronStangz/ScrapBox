using UnityEngine;
using UnityEngine.Audio;

// Put this on the Player root, next to PlayerMovement.
// Every sound is generated in code. Assign a clip in the Inspector to replace one.
[RequireComponent(typeof(PlayerMovement))]
public class PlayerAudio : MonoBehaviour
{
    [Header("Volume")]
    [SerializeField, Range(0f, 1f)] private float masterVolume = 0.8f;
    [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.45f;
    [SerializeField, Range(0f, 1f)] private float jumpVolume = 0.5f;
    [SerializeField, Range(0f, 1f)] private float landVolume = 0.9f;
    [SerializeField, Range(0f, 1f)] private float slideVolume = 0.5f;
    [SerializeField, Range(0f, 1f)] private float dashVolume = 0.7f;
    [SerializeField, Range(0f, 1f)] private float unlockVolume = 0.6f;

    [Header("Footsteps (meters between steps)")]
    [SerializeField, Min(0.1f)] private float crouchStride = 1.3f;
    [SerializeField, Min(0.1f)] private float walkStride = 1.9f;
    [SerializeField, Min(0.1f)] private float runStride = 2.6f;

    [Header("Landing (fall speed)")]
    [Tooltip("Landings slower than this are silent")]
    [SerializeField] private float minLandSpeed = 2f;
    [Tooltip("Landings this fast play at full volume")]
    [SerializeField] private float maxLandSpeed = 18f;

    [Header("Optional: your own clips")]
    [SerializeField] private AudioClip[] footstepClips;
    [SerializeField] private AudioClip jumpClip;
    [SerializeField] private AudioClip landClip;
    [Tooltip("Should loop cleanly")]
    [SerializeField] private AudioClip slideLoopClip;
    [SerializeField] private AudioClip dashClip;
    [SerializeField] private AudioClip unlockClip;
    [SerializeField] private AudioMixerGroup mixerGroup;

    private const float SlideFadeSpeed = 10f;
    private const float FullSlideSpeed = 16f;

    private readonly System.Collections.Generic.List<AudioClip> generated =
        new System.Collections.Generic.List<AudioClip>();

    private PlayerMovement movement;
    private AudioSource stepSource, actionSource, slideSource;
    private Vector3 lastPosition;
    private float stepDistance;
    private int lastStep = -1;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();

        if (footstepClips == null || footstepClips.Length == 0)
        {
            footstepClips = new AudioClip[4];
            for (int i = 0; i < footstepClips.Length; i++)
                footstepClips[i] = Generate("Footstep " + (i + 1), PlayerSoundSynth.Footstep(i));
        }
        if (jumpClip == null) jumpClip = Generate("Jump", PlayerSoundSynth.Jump());
        if (landClip == null) landClip = Generate("Land", PlayerSoundSynth.Land());
        if (slideLoopClip == null) slideLoopClip = Generate("Slide", PlayerSoundSynth.SlideLoop());
        if (dashClip == null) dashClip = Generate("Dash", PlayerSoundSynth.Dash());
        if (unlockClip == null) unlockClip = Generate("Unlock", PlayerSoundSynth.Unlock());

        stepSource = CreateSource();
        actionSource = CreateSource();
        slideSource = CreateSource();
        slideSource.clip = slideLoopClip;
        slideSource.loop = true;
        slideSource.volume = 0f;
    }

    private void OnEnable()
    {
        lastPosition = transform.position;
        movement.Jumped += OnJumped;
        movement.Landed += OnLanded;
        movement.Dashed += OnDashed;
        movement.DashUnlocked += OnDashUnlocked;
    }

    private void OnDisable()
    {
        movement.Jumped -= OnJumped;
        movement.Landed -= OnLanded;
        movement.Dashed -= OnDashed;
        movement.DashUnlocked -= OnDashUnlocked;
        slideSource.Stop();
        slideSource.volume = 0f;
    }

    private void OnDestroy()
    {
        foreach (AudioClip clip in generated) Destroy(clip);
    }

    // Runs after PlayerMovement has moved the player this frame.
    private void LateUpdate()
    {
        UpdateFootsteps();
        UpdateSlide();
    }

    private void UpdateFootsteps()
    {
        // Measure real movement, so pushing against a wall makes no steps.
        Vector3 moved = transform.position - lastPosition;
        lastPosition = transform.position;
        moved.y = 0f;
        if (Time.deltaTime <= 0f) return;

        float stride = movement.IsCrouching ? crouchStride : movement.IsRunning ? runStride : walkStride;
        bool walking = movement.IsGrounded && !movement.IsSliding && !movement.IsDashing
            && moved.magnitude / Time.deltaTime > 0.5f;

        if (!walking)
        {
            // Half a stride banked, so the first step comes soon after setting off.
            stepDistance = stride * 0.5f;
            return;
        }

        stepDistance += moved.magnitude;
        if (stepDistance < stride) return;
        stepDistance = 0f;

        float loudness = movement.IsCrouching ? 0.4f : movement.IsRunning ? 1f : 0.7f;
        PlayFootstep(loudness);
    }

    private void PlayFootstep(float loudness)
    {
        // Never play the same clip twice in a row.
        int count = footstepClips.Length;
        int index = Random.Range(0, count);
        if (index == lastStep) index = (index + 1) % count;
        lastStep = index;

        Play(stepSource, footstepClips[index], footstepVolume * loudness * Random.Range(0.85f, 1f), 0.08f);
    }

    private void UpdateSlide()
    {
        bool sliding = movement.IsSliding && Time.timeScale > 0f;
        float speed = Mathf.Clamp01(movement.Velocity.magnitude / FullSlideSpeed);
        float target = sliding ? slideVolume * masterVolume * Mathf.Lerp(0.3f, 1f, speed) : 0f;

        // Unscaled time lets the sound fade out while the game is paused.
        slideSource.volume = Mathf.MoveTowards(slideSource.volume, target, SlideFadeSpeed * Time.unscaledDeltaTime);

        if (sliding)
        {
            slideSource.pitch = Mathf.Lerp(0.75f, 1.25f, speed);
            if (!slideSource.isPlaying) slideSource.Play();
        }
        else if (slideSource.isPlaying && slideSource.volume <= 0f)
        {
            slideSource.Stop();
        }
    }

    private void OnJumped() => Play(actionSource, jumpClip, jumpVolume, 0.05f);
    private void OnDashed() => Play(actionSource, dashClip, dashVolume, 0.05f);
    private void OnDashUnlocked() => Play(actionSource, unlockClip, unlockVolume, 0f);

    private void OnLanded(float impactSpeed)
    {
        if (impactSpeed < minLandSpeed) return;
        float strength = Mathf.InverseLerp(minLandSpeed, maxLandSpeed, impactSpeed);
        Play(stepSource, landClip, landVolume * Mathf.Lerp(0.3f, 1f, strength), 0.05f);
    }

    private void Play(AudioSource source, AudioClip clip, float volume, float pitchVariation)
    {
        if (clip == null) return;
        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.PlayOneShot(clip, volume * masterVolume);
    }

    private AudioSource CreateSource()
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f; // First person: the player's own sounds are 2D.
        source.outputAudioMixerGroup = mixerGroup;
        return source;
    }

    private AudioClip Generate(string clipName, float[] samples)
    {
        AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, PlayerSoundSynth.SampleRate, false);
        clip.SetData(samples, 0);
        generated.Add(clip);
        return clip;
    }
}

// Builds the sounds from filtered noise and sine waves.
public static class PlayerSoundSynth
{
    public const int SampleRate = 44100;
    private const float Tau = Mathf.PI * 2f;

    public static float[] Footstep(int variation)
    {
        var random = new System.Random(100 + variation);
        float tone = 0.85f + 0.1f * variation;
        var heel = new Filter();
        var toe = new Filter();
        float phase = 0f;
        float[] s = new float[Samples(0.2f)];

        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)SampleRate;
            phase += Tau * Mathf.Lerp(105f, 60f, t / 0.06f) * tone / SampleRate;
            s[i] = Mathf.Sin(phase) * Hit(t, 0.002f, 0.025f) * 0.22f;
            s[i] += heel.Low(Noise(random), 1100f * tone, 0.9f) * Hit(t, 0.001f, 0.025f) * 1.4f;
            // The toe lands just after the heel, softer and brighter.
            s[i] += toe.Band(Noise(random), 1900f * tone, 0.9f) * Hit(t - 0.05f, 0.004f, 0.025f) * 0.7f;
        }
        return Finish(s, 0.8f);
    }

    public static float[] Jump()
    {
        var random = new System.Random(200);
        var air = new Filter();
        float phase = 0f;
        float[] s = new float[Samples(0.28f)];

        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)SampleRate;
            float progress = i / (float)s.Length;
            phase += Tau * Mathf.Lerp(90f, 170f, t / 0.1f) / SampleRate;
            s[i] = Mathf.Sin(phase) * Hit(t, 0.004f, 0.03f) * 0.25f;
            s[i] += air.Band(Noise(random), Mathf.Lerp(500f, 1500f, progress), 0.8f) * Hit(t, 0.03f, 0.06f);
        }
        return Finish(s, 0.8f);
    }

    public static float[] Land()
    {
        var random = new System.Random(300);
        var body = new Filter();
        var grit = new Filter();
        float phase = 0f;
        float[] s = new float[Samples(0.4f)];

        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)SampleRate;
            phase += Tau * Mathf.Lerp(120f, 48f, t / 0.12f) / SampleRate;
            s[i] = Mathf.Sin(phase) * Hit(t, 0.002f, 0.07f) * 0.6f;
            s[i] += body.Low(Noise(random), 700f, 0.9f) * Hit(t, 0.001f, 0.045f) * 1.8f;
            s[i] += grit.Band(Noise(random), 2200f, 1f) * Hit(t - 0.015f, 0.005f, 0.04f) * 0.7f;
        }
        return Finish(s, 0.9f);
    }

    public static float[] SlideLoop()
    {
        var random = new System.Random(400);
        var rumble = new Filter();
        var scrape = new Filter();
        var flutter = new Filter();
        int length = Samples(2f);
        int fade = Samples(0.25f);
        float[] raw = new float[length + fade];

        for (int i = 0; i < raw.Length; i++)
        {
            // Slow random flutter keeps it from sounding like plain static.
            float wobble = Mathf.Clamp(1f + flutter.Low(Noise(random), 9f, 1f) * 25f, 0.5f, 1.5f);
            raw[i] = rumble.Low(Noise(random), 260f, 1f) * 1.6f;
            raw[i] += scrape.Band(Noise(random), 1300f, 0.8f) * 0.6f * wobble;
        }

        // Blend the tail into the start so the loop has no click.
        float[] s = new float[length];
        for (int i = 0; i < length; i++)
        {
            float blend = Mathf.Clamp01(i / (float)fade);
            s[i] = raw[i];
            if (i < fade) s[i] = raw[i] * Mathf.Sqrt(blend) + raw[length + i] * Mathf.Sqrt(1f - blend);
        }
        return Normalize(s, 0.7f);
    }

    public static float[] Dash()
    {
        var random = new System.Random(500);
        var air = new Filter();
        var low = new Filter();
        float[] s = new float[Samples(0.45f)];

        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)SampleRate;
            // Sweeps up fast, then falls away.
            float sweep = t < 0.09f ? Mathf.Lerp(500f, 2800f, t / 0.09f)
                                    : Mathf.Lerp(2800f, 500f, (t - 0.09f) / 0.3f);
            s[i] = air.Band(Noise(random), sweep, 0.5f) * Hit(t, 0.05f, 0.09f);
            s[i] += low.Low(Noise(random), 220f, 0.8f) * Hit(t, 0.01f, 0.08f) * 2f;
        }
        return Finish(s, 0.85f);
    }

    public static float[] Unlock()
    {
        float[] notes = { 523.25f, 659.25f, 783.99f }; // C5, E5, G5
        float[] s = new float[Samples(0.9f)];

        for (int n = 0; n < notes.Length; n++)
        {
            float decay = n == notes.Length - 1 ? 0.18f : 0.09f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)SampleRate - n * 0.09f;
                if (t < 0f) continue;
                float wave = Mathf.Sin(Tau * notes[n] * t) + 0.3f * Mathf.Sin(Tau * notes[n] * 2f * t);
                s[i] += wave * Hit(t, 0.005f, decay);
            }
        }
        return Finish(s, 0.7f);
    }

    private static int Samples(float seconds) => Mathf.RoundToInt(seconds * SampleRate);

    private static float Noise(System.Random random) => (float)(random.NextDouble() * 2.0 - 1.0);

    // Quick rise, then an exponential fall.
    private static float Hit(float t, float attack, float decay)
    {
        if (t <= 0f) return 0f;
        return t < attack ? t / attack : Mathf.Exp(-(t - attack) / decay);
    }

    // Fades the last 10 ms to silence to prevent a click, then sets the level.
    private static float[] Finish(float[] s, float peak)
    {
        int fade = Samples(0.01f);
        for (int i = 0; i < fade; i++) s[s.Length - 1 - i] *= i / (float)fade;
        return Normalize(s, peak);
    }

    private static float[] Normalize(float[] s, float peak)
    {
        float max = 0.0001f;
        foreach (float value in s) max = Mathf.Max(max, Mathf.Abs(value));
        for (int i = 0; i < s.Length; i++) s[i] *= peak / max;
        return s;
    }

    // State variable filter. Lower damping gives a sharper, more whistling tone.
    private class Filter
    {
        private float low, band;

        public float Low(float input, float cutoff, float damping)
        {
            Step(input, cutoff, damping);
            return low;
        }

        public float Band(float input, float cutoff, float damping)
        {
            Step(input, cutoff, damping);
            return band;
        }

        private void Step(float input, float cutoff, float damping)
        {
            float f = 2f * Mathf.Sin(Mathf.PI * cutoff / SampleRate);
            low += f * band;
            band += f * (input - low - damping * band);
        }
    }
}