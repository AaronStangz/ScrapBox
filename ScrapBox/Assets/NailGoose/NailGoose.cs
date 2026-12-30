using System.Reflection;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

/// The weird building tool. Put it on the nail_goose model, as a child of the player's camera.
/// Hold left click on an unbuilt site to peck it together.
public class NailGoose : MonoBehaviour
{
    [Tooltip("How far away you can peck, in metres.")]
    public float reach = 7f;

    [Header("Pecking")]
    [Tooltip("How much each peck builds. 2 builds twice as fast.")]
    public float peckPower = 1f;
    public float peckTime = 0.42f;

    [Header("Feel")]
    public bool startsOut = true;
    public bool showHints = true;
    public AudioClip peckSound, honkSound;

    Transform cam, neck, beak, eyeBig, eyeSmall, wingR, wingL, feet, drum;
    Quaternion neck0, beak0, eyeBig0, eyeSmall0, wingR0, wingL0, feet0;
    Vector3 home;
    float peck = -1f, honkUntil = -9f, honkFrom, spin;
    bool landed, outNow;
    MonoBehaviour hands, chomper;
    bool chomperWasOut;

    void Awake()
    {
        cam = Camera.main ? Camera.main.transform : transform.parent;
        if (GetComponentInParent<Camera>()) cam = GetComponentInParent<Camera>().transform;
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "goose_neck") neck = t;
            else if (t.name == "goose_beak") beak = t;
            else if (t.name == "goose_eye_big") eyeBig = t;
            else if (t.name == "goose_eye_small") eyeSmall = t;
            else if (t.name == "goose_wing_r") wingR = t;
            else if (t.name == "goose_wing_l") wingL = t;
            else if (t.name == "goose_feet") feet = t;
            else if (t.name == "goose_drum") drum = t;
        }
        // The beak and eyes ride on the neck.
        if (neck)
        {
            if (beak) beak.SetParent(neck, true);
            if (eyeBig) eyeBig.SetParent(neck, true);
            if (eyeSmall) eyeSmall.SetParent(neck, true);
        }
        neck0 = Rest(neck); beak0 = Rest(beak); eyeBig0 = Rest(eyeBig); eyeSmall0 = Rest(eyeSmall);
        wingR0 = Rest(wingR); wingL0 = Rest(wingL); feet0 = Rest(feet);
        home = transform.localPosition;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
    }

    static Quaternion Rest(Transform t) { return t ? t.localRotation : Quaternion.identity; }

    void Start()
    {
        foreach (MonoBehaviour b in cam.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (!b) continue;
            if (b.GetType().Name == "RobotHands") hands = b;
            else if (b.GetType().Name == "ScrapChomper") chomper = b;
        }
        Show(false);
        if (startsOut) TakeOut();
    }

    void OnDisable() { if (outNow) PutAway(); }

    // ---- in and out of the player's hands ----

    public void TakeOut()
    {
        if (outNow) return;
        if (hands)
        {
            PropertyInfo held = hands.GetType().GetProperty("Held");
            Object thing = held == null ? null : held.GetValue(hands, null) as Object;
            if (thing) return; // hands are full
        }
        outNow = true;
        if (chomper) { chomperWasOut = chomper.gameObject.activeSelf; chomper.gameObject.SetActive(false); }
        HoldWith(transform);
        Show(true);
        Honk(honkSound, 0.6f);
    }

    public void PutAway()
    {
        if (!outNow) return;
        outNow = false;
        peck = -1f;
        HoldWith(null);
        if (chomper) chomper.gameObject.SetActive(chomperWasOut);
        Show(false);
    }

    // Newer RobotHands can grip any tool. Older ones just step out of the way.
    void HoldWith(Transform tool)
    {
        if (!hands) return;
        FieldInfo other = hands.GetType().GetField("otherTool");
        if (other != null) { other.SetValue(hands, tool); return; }
        hands.enabled = !tool;
        foreach (Renderer r in hands.GetComponentsInChildren<Renderer>(true)) r.enabled = !tool;
    }

    void Show(bool on) { foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = on; }

    // ---- every frame ----

    void Update()
    {
        bool busy = GameObject.Find("Upgrade Menu"); // the shop's menu is open
        if (!busy && PressToggle()) { if (outNow) PutAway(); else TakeOut(); }
        if (!outNow) return;

        if (!busy && peck < 0f && MouseHeld()) Peck();
        if (peck >= 0f)
        {
            peck += Time.deltaTime / Mathf.Max(0.05f, peckTime);
            if (!landed && peck >= 0.45f) { landed = true; Land(); }
            if (peck >= 1f) peck = -1f;
        }
        Animate();
    }

    /// Start a peck from your own input code.
    public void Peck()
    {
        if (peck >= 0f || !outNow) return;
        peck = 0f;
        landed = false;
    }

    // ---- pecking sites ----

    void Land()
    {
        RaycastHit hit;
        if (!Look(0.25f, out hit)) return;
        Play(peckSound);
        for (Transform t = hit.collider.transform; t; t = t.parent)
        {
            Component site = t.GetComponent("JunkBuildSite");
            if (!site) continue;
            site.SendMessage("GoosePeck", peckPower, SendMessageOptions.DontRequireReceiver);
            PropertyInfo built = site.GetType().GetProperty("IsBuilt");
            if (built != null && (bool)built.GetValue(site, null)) Honk(honkSound, 0.9f);
            return;
        }
    }

    // Nearest thing in view that isn't part of the player.
    bool Look(float radius, out RaycastHit best)
    {
        best = new RaycastHit();
        float nearest = float.MaxValue;
        foreach (RaycastHit h in Physics.SphereCastAll(cam.position, radius, cam.forward, reach, ~0, QueryTriggerInteraction.Ignore))
        {
            Transform t = h.collider.transform;
            if (h.distance <= 0f || h.distance >= nearest || cam.IsChildOf(t) || t.IsChildOf(cam)) continue;
            nearest = h.distance;
            best = h;
        }
        return nearest < float.MaxValue;
    }

    // ---- being a goose ----

    void Honk(AudioClip clip, float time) { Play(clip); honkFrom = Time.time; honkUntil = Time.time + time; }

    void Play(AudioClip clip) { if (clip) AudioSource.PlayClipAtPoint(clip, transform.position); }

    void Animate()
    {
        float now = Time.time, dt = Time.deltaTime, c = Mathf.Max(0f, peck);
        bool pecking = peck >= 0f, honking = now < honkUntil;
        // Winds up, slams forward, comes back.
        float k = c < .28f ? Mathf.Lerp(0f, -.5f, c / .28f) : c < .45f ? Mathf.Lerp(-.5f, 1f, (c - .28f) / .17f) : c < .6f ? Mathf.Lerp(1f, .75f, (c - .45f) / .15f) : Mathf.Lerp(.75f, 0f, (c - .6f) / .4f);
        float shake = honking ? Mathf.Sin((now - honkFrom) * 40f) : 0f;
        if (neck) neck.localRotation = neck0 * Quaternion.Euler(k * 41f + (pecking ? 0f : Mathf.Sin(now * 1.9f) * 3f) - (honking ? 14f : 0f), pecking ? 0f : Mathf.Sin(now * .8f) * 12f, shake * 7f);
        if (beak) beak.localRotation = beak0 * Quaternion.Euler(honking ? 28f + shake * 11f : pecking && c < .42f ? 32f : pecking ? 0f : 6f, 0f, 0f);
        float flap = pecking ? Mathf.Sin(now * 44f) * 32f - 20f : honking ? Mathf.Sin(now * 50f) * 34f - 23f : Mathf.Sin(now * 2f) * 3f;
        if (wingR) wingR.localRotation = wingR0 * Quaternion.Euler(0f, 0f, flap);
        if (wingL) wingL.localRotation = wingL0 * Quaternion.Euler(0f, 0f, -flap);
        if (feet) feet.localRotation = feet0 * Quaternion.Euler(Mathf.Sin(now * (pecking ? 22f : 2.4f)) * (pecking ? 28f : 8f) - k * 28f, 0f, 0f);
        if (drum) drum.Rotate((pecking ? 900f : 70f) * dt, 0f, 0f);
        float jolt = pecking ? Mathf.Sin(now * 37f) * 34f : 0f;
        if (eyeBig) eyeBig.localRotation = eyeBig0 * Quaternion.Euler(Mathf.Sin(now * 1.7f) * 28f + jolt, Mathf.Cos(now * 2.3f) * 34f, 0f);
        if (eyeSmall) eyeSmall.localRotation = eyeSmall0 * Quaternion.Euler(Mathf.Sin(now * 2.6f) * 28f - jolt, Mathf.Cos(now * 1.3f) * 34f, 0f);
        transform.localPosition = home + new Vector3(-0.08f * k, 0.06f * k, 0.16f * k);
    }

    void OnGUI()
    {
        if (!showHints || !outNow || GameObject.Find("Upgrade Menu")) return;
        string words = "Hold click: peck a building site together    B: put the goose away";
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.Max(12, Screen.height / 45) };
        var area = new Rect(0f, 0f, Screen.width, Screen.height - Screen.height * 0.03f);
        style.normal.textColor = new Color(0.08f, 0.05f, 0.04f);
        GUI.Label(new Rect(area.x + 2f, area.y + 2f, area.width, area.height), words, style);
        style.normal.textColor = new Color(0.98f, 0.84f, 0.45f);
        GUI.Label(area, words, style);
    }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
    static bool Key(Key k) { return Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame; }
    static bool PressToggle() { return Key(UnityEngine.InputSystem.Key.B); }
    static bool MouseHeld() { return Mouse.current != null && Mouse.current.leftButton.isPressed; }
#else
    static bool PressToggle() { return Input.GetKeyDown(KeyCode.B); }
    static bool MouseHeld() { return Input.GetMouseButton(0); }
#endif
}
