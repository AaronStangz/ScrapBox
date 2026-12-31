using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Put this on the Main Camera.
// Your hand holds one object. Tagged objects stay in the world and break when clicked.
// Runs before the menus, so whether a click counts never depends on random script order.
[DefaultExecutionOrder(-10)]
public class HeldClickObject : MonoBehaviour
{
    [Header("In your hand")]
    [Tooltip("A different object from the breakable one. Leave empty for a test stick.")]
    [SerializeField] private GameObject handObject;
    [SerializeField] private Vector3 holdPosition = new Vector3(0.4f, -0.3f, 1f);

    [Header("Breaking")]
    [SerializeField] private string breakableTag = "Breakable";
    [SerializeField] private int clicksToBreak = 4;
    [SerializeField] private float reach = 4f;

    [Header("Hit reaction")]
    [SerializeField] private float pushForce = 3f;
    [SerializeField] private float shakeAmount = 0.05f;
    [SerializeField] private float shakeTime = 0.2f;

    [Header("Cooldown and swing")]
    public float cooldown = 0.6f;   // seconds between hits, lowered by UpgradeMachine
    [SerializeField] private float swingTime = 0.3f;
    [SerializeField] private float swingAngle = 70f;
    [SerializeField] private float swingReach = 0.25f;
    [Tooltip("Used only if the hand object or this camera has an Animator.")]
    [SerializeField] private string animationTrigger = "Hit";

    [Header("Sway")]
    [Tooltip("How far the gun lags behind when you look around. 0 turns it off.")]
    [SerializeField] private float swayAmount = 2f;
    [Tooltip("The most it can turn, in degrees.")]
    [SerializeField] private float maxSway = 6f;
    [Tooltip("Higher is snappier, lower is heavier.")]
    [SerializeField] private float swaySmoothing = 10f;
    [Tooltip("How far the gun moves while walking. 0 turns it off.")]
    [SerializeField] private float bobAmount = 0.012f;
    [SerializeField] private float bobSpeed = 1.4f;

    [Header("Sounds")]
    [Tooltip("One is picked at random each time. Leave a list empty for a simple test sound.")]
    [SerializeField] private AudioClip[] swingSounds;
    [SerializeField] private AudioClip[] hitSounds;
    [SerializeField] private AudioClip[] breakSounds;
    [Range(0f, 1f)][SerializeField] private float swingVolume = 0.4f;
    [Range(0f, 1f)][SerializeField] private float hitVolume = 0.8f;
    [Range(0f, 1f)][SerializeField] private float breakVolume = 1f;
    [Tooltip("Random pitch change, so repeated hits don't sound identical. 0 turns it off.")]
    [Range(0f, 0.5f)][SerializeField] private float pitchVariation = 0.1f;

    [Header("Testing")]
    [Tooltip("Writes what each click hit to the Console. Untick when it all works.")]
    [SerializeField] private bool logClicks = true;

    private readonly Dictionary<Transform, int> clicks = new Dictionary<Transform, int>();
    private Camera cam;
    private Transform handTransform;
    private Animator hitAnimator;
    private Animation hitAnimation;
    private AnimationState hitState;
    private float nextHitTime;

    // Separate sources, because changing a source's pitch also bends what it's already playing.
    private AudioSource swingSource, impactSource;

    private PlayerMovement movement;
    private Vector3 basePosition;       // where the hand is without sway
    private Quaternion baseRotation;
    private Quaternion lastLook;
    private Vector2 sway;               // degrees: x is up/down, y is left/right
    private float bobPhase, bobStrength;

    private void Start()
    {
        cam = GetComponent<Camera>();
        SetUpHand();
        SetUpSounds();

        movement = GetComponentInParent<PlayerMovement>();
        lastLook = transform.rotation;
        basePosition = handTransform.localPosition;
        baseRotation = handTransform.localRotation;
    }

    private void SetUpHand()
    {
        GameObject hand;

        if (handObject == null)
        {
            hand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hand.transform.localScale = new Vector3(0.08f, 0.08f, 0.5f);
        }
        else
        {
            // Use it directly if it's in the scene, or make one if it's a prefab.
            hand = handObject.scene.IsValid() ? handObject : Instantiate(handObject);
            hand.name = handObject.name;   // clips find objects by name, so drop "(Clone)"
        }

        // So the hand object never blocks your click or falls.
        foreach (Collider c in hand.GetComponentsInChildren<Collider>())
            c.enabled = false;
        foreach (Rigidbody body in hand.GetComponentsInChildren<Rigidbody>())
            body.isKinematic = true;

        hand.transform.SetParent(transform, true);
        hand.transform.localPosition = holdPosition;
        hand.transform.localRotation = Quaternion.identity;

        handTransform = hand.transform;

        // Use the hand's Animator, or this camera's if the animation was made there.
        hitAnimator = hand.GetComponentInChildren<Animator>();
        if (hitAnimator == null && TryGetComponent(out hitAnimator))
            hitAnimator.Rebind();   // so it notices the hand that was just attached

        SetUpHitClip();
    }

    // Uses the clip in this camera's Animation component. It was recorded from the camera,
    // so it has to be played from here, not from the hand object.
    private void SetUpHitClip()
    {
        if (handObject == null || !TryGetComponent(out hitAnimation)) return;

        hitAnimation.Stop();   // don't play it when the game starts
        if (hitAnimation.clip == null) return;

        AnimationClip clip = Instantiate(hitAnimation.clip);   // a copy, so your clip file never changes
        clip.name = hitAnimation.clip.name;
        clip.legacy = true;                                    // the Animation component needs this

        hitAnimation.AddClip(clip, "HitOnClick");
        hitState = hitAnimation["HitOnClick"];
        hitState.wrapMode = WrapMode.Once;
    }

    private void SetUpSounds()
    {
        swingSource = AddSource();
        impactSource = AddSource();

        // Test sounds for any list left empty: length, tone in Hz, how much is noise, fade speed.
        if (!HasClip(swingSounds)) swingSounds = new[] { MakeTestSound("Test swing", 0.2f, 0f, 1f, 0f) };
        if (!HasClip(hitSounds)) hitSounds = new[] { MakeTestSound("Test hit", 0.15f, 140f, 0.4f, 30f) };
        if (!HasClip(breakSounds)) breakSounds = new[] { MakeTestSound("Test break", 0.5f, 70f, 0.7f, 9f) };
    }

    private AudioSource AddSource()
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;   // 2D: everything you hit is within arm's reach
        return source;
    }

    private static bool HasClip(AudioClip[] clips)
    {
        if (clips == null) return false;
        foreach (AudioClip clip in clips)
            if (clip != null) return true;
        return false;
    }

    private static AudioClip MakeTestSound(string clipName, float length, float tone, float noise, float fade)
    {
        const int rate = 44100;
        float[] samples = new float[Mathf.CeilToInt(length * rate)];
        float smooth = 0f;

        for (int i = 0; i < samples.Length; i++)
        {
            float time = (float)i / rate;
            smooth = Mathf.Lerp(smooth, Random.Range(-1f, 1f), 0.15f);   // softens the hiss

            // With no fade speed it swells and dies away, like a whoosh.
            float volume = fade > 0f
                ? Mathf.Exp(-fade * time) * (1f - time / length)
                : Mathf.Sin(time / length * Mathf.PI);
            float wave = Mathf.Sin(2f * Mathf.PI * tone * time) * (1f - noise) + smooth * 2f * noise;
            samples[i] = Mathf.Clamp(wave * volume, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void PlaySound(AudioSource source, AudioClip[] clips, float volume)
    {
        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip == null) return;   // an empty slot in the list

        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.PlayOneShot(clip, volume);
    }

    private void Update()
    {
        // Take last frame's sway off, so the hit animation always starts from the real pose.
        handTransform.localPosition = basePosition;
        handTransform.localRotation = baseRotation;

        if (MenuState.IsOpen) return;   // no hitting while a menu is open
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
        if (Time.time < nextHitTime) return;   // still cooling down

        // The clip can restart mid-way. The built-in swing can't, so wait for it to finish.
        nextHitTime = Time.time + (hitState != null ? cooldown : Mathf.Max(cooldown, swingTime));

        PlayHitAnimation();
        PlaySound(swingSource, swingSounds, swingVolume);
        Click();
    }

    // Runs after the hit animation has moved the hand, and adds the sway on top of it.
    private void LateUpdate()
    {
        basePosition = handTransform.localPosition;
        baseRotation = handTransform.localRotation;

        if (Time.deltaTime > 0f) UpdateSway(Time.deltaTime);

        // About 3 mm of movement for each degree of turn.
        Vector3 offset = new Vector3(sway.y, -sway.x, 0f) * 0.003f;
        offset += new Vector3(Mathf.Sin(bobPhase), Mathf.Sin(bobPhase * 2f) * 0.5f, 0f) * (bobAmount * bobStrength);

        handTransform.localPosition = basePosition + offset;
        handTransform.localRotation = Quaternion.Euler(sway.x, sway.y, sway.y * 0.5f) * baseRotation;
    }

    private void UpdateSway(float dt)
    {
        float blend = 1f - Mathf.Exp(-swaySmoothing * dt);   // the same feel at any frame rate

        // How fast the view is turning, in degrees per second. The gun trails the other way.
        Vector3 turned = (Quaternion.Inverse(lastLook) * transform.rotation).eulerAngles;
        lastLook = transform.rotation;
        Vector2 turnSpeed = new Vector2(Mathf.DeltaAngle(0f, turned.x), Mathf.DeltaAngle(0f, turned.y)) / dt;
        Vector2 target = Vector2.ClampMagnitude(turnSpeed * (-swayAmount * 0.01f), maxSway);
        sway = Vector2.Lerp(sway, target, blend);

        // Bob only while walking or running on the ground.
        float speed = 0f;
        if (movement != null && movement.IsGrounded && !movement.IsSliding)
            speed = new Vector2(movement.Velocity.x, movement.Velocity.z).magnitude;

        bobPhase = Mathf.Repeat(bobPhase + speed * bobSpeed * dt, Mathf.PI * 2f);
        bobStrength = Mathf.Lerp(bobStrength, Mathf.Clamp01(speed / 6f), blend);
    }

    private void PlayHitAnimation()
    {
        if (hitState != null)
        {
            if (logClicks) Debug.Log($"Hit animation: clip '{hitState.clip.name}' on '{name}'", this);
            hitAnimation.Stop();   // back to the first frame
            hitAnimation.Play("HitOnClick");
            return;
        }

        if (TryPlayAnimator()) return;

        if (logClicks) Debug.Log("Hit animation: built-in swing");
        StartCoroutine(Swing());
    }

    // False if there's no working animation, so the built-in swing plays instead.
    private bool TryPlayAnimator()
    {
        if (hitAnimator == null || !hitAnimator.isActiveAndEnabled) return false;
        if (hitAnimator.runtimeAnimatorController == null) return false;

        foreach (AnimatorControllerParameter parameter in hitAnimator.parameters)
        {
            if (parameter.type != AnimatorControllerParameterType.Trigger) continue;
            if (parameter.name != animationTrigger) continue;

            if (logClicks) Debug.Log($"Hit animation: trigger '{animationTrigger}' on '{hitAnimator.name}'", hitAnimator);
            hitAnimator.SetTrigger(animationTrigger);
            return true;
        }

        // No trigger set up, so replay the current clip from its start, unless it's empty.
        AnimatorClipInfo[] playing = hitAnimator.GetCurrentAnimatorClipInfo(0);
        if (playing.Length == 0 || playing[0].clip == null || playing[0].clip.empty) return false;

        if (logClicks) Debug.Log($"Hit animation: clip '{playing[0].clip.name}' on '{hitAnimator.name}'", hitAnimator);
        hitAnimator.Play(hitAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, 0f);
        return true;
    }

    // A forward chop and return, done in code so no animation clip is needed.
    private IEnumerator Swing()
    {
        for (float time = 0f; time < swingTime; time += Time.deltaTime)
        {
            float amount = Mathf.Sin(time / swingTime * Mathf.PI);   // 0, then 1, then 0
            handTransform.localPosition = holdPosition + Vector3.forward * (swingReach * amount);
            handTransform.localRotation = Quaternion.Euler(swingAngle * amount, 0f, 0f);
            yield return null;
        }

        handTransform.localPosition = holdPosition;
        handTransform.localRotation = Quaternion.identity;
    }

    private void Click()
    {
        // Screen center if the cursor is locked, otherwise wherever the mouse is.
        Ray ray = Cursor.lockState == CursorLockMode.Locked
            ? cam.ViewportPointToRay(new Vector3(0.5f, 0.5f))
            : cam.ScreenPointToRay(Mouse.current.position.ReadValue());

        if (!Physics.Raycast(ray, out RaycastHit hit, reach))
        {
            if (logClicks) Debug.Log("Clicked, but nothing was within reach.");
            return;
        }

        // The tag or script may be on a parent of the collider that was hit.
        // The closest one wins, so an explosive parent can't take over its breakable children.
        Transform target = hit.collider.transform;
        ExplodeOnHit explosive = null;
        while (target != null)
        {
            if (target.TryGetComponent(out explosive) && explosive.enabled) break;
            explosive = null;
            if (target.CompareTag(breakableTag)) break;
            target = target.parent;
        }

        if (logClicks)
        {
            string result = explosive != null ? "explosive" : target != null ? "breakable" : "neither";
            Debug.Log($"Clicked '{hit.collider.name}': {result}", hit.collider);
        }

        if (target == null) return;

        // Explosive objects start their countdown instead of breaking.
        if (explosive != null)
        {
            PlaySound(impactSource, hitSounds, hitVolume);
            explosive.Hit();
            return;
        }

        clicks.TryGetValue(target, out int count);
        clicks[target] = ++count;

        if (count >= clicksToBreak)
        {
            Break(target);
            return;
        }

        PlaySound(impactSource, hitSounds, hitVolume);
        Push(target, ray.direction, hit.point);
        StartCoroutine(Shake(target));
    }

    private void Break(Transform target)
    {
        // Played from the camera, so it isn't cut off when the object is deleted.
        PlaySound(impactSource, breakSounds, breakVolume);

        // So the items don't bounce off the object that's being deleted.
        foreach (Collider c in target.GetComponentsInChildren<Collider>())
            c.enabled = false;

        if (target.TryGetComponent(out SpawnItemsOnBreak spawner))
            spawner.SpawnItems();

        clicks.Remove(target);
        Destroy(target.gameObject);
    }

    private void Push(Transform target, Vector3 direction, Vector3 point)
    {
        if (!target.TryGetComponent(out Rigidbody body))
            body = target.gameObject.AddComponent<Rigidbody>();

        body.isKinematic = false;
        body.AddForceAtPosition(direction * pushForce, point, ForceMode.Impulse);
    }

    // Adds a jitter on top of the physics movement, so the push isn't undone.
    private IEnumerator Shake(Transform target)
    {
        Vector3 offset = Vector3.zero;

        for (float time = 0f; time < shakeTime; time += Time.deltaTime)
        {
            Vector2 random = Random.insideUnitCircle * shakeAmount;
            Vector3 next = new Vector3(random.x, 0f, random.y);
            target.position += next - offset;
            offset = next;

            yield return null;

            if (target == null) yield break;   // it broke mid-shake
        }

        target.position -= offset;
    }
}