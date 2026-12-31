using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class HitSound : MonoBehaviour
{
    [System.Serializable]
    public class LayerSound
    {
        public LayerMask layers;
        [Tooltip("One of these is picked at random on each hit")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
    }

    [Header("Sounds per layer")]
    [SerializeField]
    private LayerSound[] layerSounds =
    {
        new LayerSound(),
        new LayerSound(),
        new LayerSound(),
        new LayerSound()
    };

    [Header("Plays if no layer above matches (optional)")]
    [SerializeField] private AudioClip[] defaultClips;

    [Header("Settings")]
    [SerializeField] private float cooldown = 0.1f;
    [SerializeField] private float minImpact = 0.5f;

    [Header("Hearing range")]
    [Tooltip("Full volume within this distance of the listener")]
    [SerializeField, Min(0.01f)] private float minDistance = 1f;
    [Tooltip("Silent beyond this distance")]
    [SerializeField, Min(0.02f)] private float maxDistance = 20f;

    private AudioSource source;
    private AudioClip lastClip;
    private float nextTime;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        ApplyRange();
    }

    private void OnValidate()
    {
        maxDistance = Mathf.Max(maxDistance, minDistance + 0.01f);

        // Lets you tune the range live in Play Mode.
        if (source != null) ApplyRange();
    }

    private void ApplyRange()
    {
        source.spatialBlend = 1f; // fully 3D, so distance matters
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (Time.time < nextTime) return;
        if (collision.relativeVelocity.magnitude < minImpact) return;

        AudioClip[] clips = defaultClips;
        float volume = 1f;
        int hitLayer = collision.collider.gameObject.layer;

        foreach (LayerSound entry in layerSounds)
        {
            if ((entry.layers.value & (1 << hitLayer)) != 0)
            {
                clips = entry.clips;
                volume = entry.volume;
                break;
            }
        }

        AudioClip clip = PickRandom(clips);
        if (clip == null) return;

        lastClip = clip;
        nextTime = Time.time + cooldown;
        source.PlayOneShot(clip, volume);
    }

    // Picks a random clip, avoiding the one that played last when there is a choice.
    private AudioClip PickRandom(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;

        int index = Random.Range(0, clips.Length);

        if (clips.Length > 1 && clips[index] == lastClip)
            index = (index + Random.Range(1, clips.Length)) % clips.Length;

        return clips[index];
    }
}