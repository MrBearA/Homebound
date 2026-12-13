using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only: Brutus attacks Shebu so the dodge / parry timing can be tested.
// Hidden dev keys: F10 Feint, F11 Double Snap, F12 Guard Rush. Space dodges, F parries.
// F5 during an attack cancels it and resets the lab.
// While an attack plays the menu and the F1-F9 moves are switched off.
public class BrutusLab : MonoBehaviour
{
    [Header("Dogs")]
    public Transform brutus;
    public Transform shebu;
    public Animator brutusAnim;
    public Animator shebuAnim;

    [Header("Lab")]
    public AbilityLab lab;   // camera shake, prompt text, hit spark, hit-stop values
    public LabMenu menu;     // switched off while an attack plays
    public MiloLab milo;     // optional: no attack while Milo is mid-move; paused during an attack

    [Header("VFX (Assets/Prefabs/DevLab)")]
    public GameObject windupFlashPrefab;  // white flare over Brutus' head
    public GameObject rushFlashPrefab;    // big red star for the Guard Rush

    [Header("Shared")]
    public float walkSpeed = 2.5f;      // Brutus walking in and back
    public float approachGap = 1.5f;    // Brutus stops this far from Shebu before winding up
    public float strikeGap = 0.6f;      // a lunge ends this far from Shebu
    public float windupTime = 0.45f;    // lean back + flash before a normal strike
    public float leanAngle = 12f;       // degrees Brutus rears back while winding up
    public float leanBack = 0.15f;      // metres he shifts back while winding up
    public float lungeTime = 0.3f;      // strike travel time; impact lands at the end
    [Tooltip("Full width in seconds, ending at the impact frame")]
    public float dodgeWindow = 0.25f;
    [Tooltip("Full width in seconds, ending at the impact frame (the end of the dodge window)")]
    public float parryWindow = 0.1f;
    public float lateGrace = 0.03f;     // a press this long after impact still counts
    public float resultHold = 0.8f;     // result stays up this long before Brutus walks back
    public float dodgeStep = 0.7f;      // Shebu's sidestep on Space
    public float parryShake = 1f;
    public float hitShake = 0.5f;

    [Header("Flash")]
    public float flashHeight = 1.4f;  // above Brutus' feet, scaled with him
    public float flashSize = 0.8f;
    public float flashPopTime = 0.08f;
    public float flashTime = 0.35f;     // pop + fade for a normal flash

    [Header("F10 Feint")]
    public float fakeLunge = 0.3f;      // the fake lunge only goes this far
    public float fakeLungeTime = 0.12f;
    public float feintPause = 0.6f;     // stands still in Idle after the fake
    public float realWindupTime = 0.3f; // second flash before the real lunge

    [Header("F11 Double Snap")]
    public float biteLead = 0.5f;          // flash to first lunge
    public float snapGap = 0.35f;          // first impact to second lunge
    public float secondBiteSpeed = 0.6f;   // second lunge time = lungeTime x this
    public float doubleParryShake = 1.8f;

    [Header("F12 Guard Rush")]
    public float rushWindup = 1f;
    public float rushScale = 1.1f;
    public float rushFlashSize = 1.6f;
    public float rushRumble = 0.15f;       // small shake while charging
    public float rushRumbleEvery = 0.25f;
    public float rushTime = 0.35f;         // charge from his spot to Shebu
    public float rushParryWindow = 0.12f;
    public float rushDodgeWindow = 0.25f;
    public float rushSlideBack = 1f;
    public float rushSlideTime = 0.3f;
    public float rushParryShake = 1.5f;
    public float halfShake = 0.3f;
    public float rushHitShake = 1.2f;

    enum Outcome { None, Dodge, Parry, TooEarly, Hit }

    Vector3 brutusHome, brutusScale;
    Quaternion brutusHomeRot;
    Vector3 shebuStart;
    Quaternion shebuStartRot;
    bool attacking;
    bool clusterWasOn;
    readonly List<GameObject> spawned = new List<GameObject>();

    // Press tracking for the current strike: only the first press counts
    bool listening;
    Outcome pressed;
    float impactAt;          // when the current strike lands (infinity during a fake)
    float strikeDodge, strikeParry;

    public bool Busy => attacking;

    void Start()
    {
        brutusHome = brutus.position;
        brutusHomeRot = brutus.rotation;
        brutusScale = brutus.localScale;
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (attacking)
        {
            if (kb.f5Key.wasPressedThisFrame) { Cancel(); return; }
            if (listening && pressed == Outcome.None)
            {
                if (kb.spaceKey.wasPressedThisFrame) OnPress(false);
                else if (kb.fKey.wasPressedThisFrame) OnPress(true);
            }
            return;
        }

        if (kb.f10Key.wasPressedThisFrame) Attack(0);
        else if (kb.f11Key.wasPressedThisFrame) Attack(1);
        else if (kb.f12Key.wasPressedThisFrame) Attack(2);
    }

    // 0 Feint, 1 Double Snap, 2 Guard Rush. Ignored while anything else is playing.
    public void Attack(int index)
    {
        if (attacking || lab.Busy || (milo != null && milo.Busy)) return;
        switch (index)
        {
            case 0: StartCoroutine(PlayAttack(Feint())); break;
            case 1: StartCoroutine(PlayAttack(DoubleSnap())); break;
            case 2: StartCoroutine(PlayAttack(GuardRush())); break;
        }
    }

    // ---------------------------------------------------------------- flow

    IEnumerator PlayAttack(IEnumerator attack)
    {
        attacking = true;
        lab.enabled = false;   // ignores F1-F9 while Brutus attacks
        menu.enabled = false;
        if (milo != null) milo.enabled = false; // stops the heckle turn from steering Brutus
        clusterWasOn = menu.commandCluster.activeSelf;
        menu.commandCluster.SetActive(false);
        lab.prompt.text = "";
        lab.resultText.text = "";
        shebuStart = shebu.position;
        shebuStartRot = shebu.rotation;

        yield return attack;

        yield return new WaitForSeconds(resultHold);
        lab.prompt.text = "";
        Play(shebuAnim, "Idle", 0.2f);
        shebu.SetPositionAndRotation(shebuStart, shebuStartRot);
        yield return WalkBack();
        Finish();
    }

    void Finish()
    {
        listening = false;
        attacking = false;
        Time.timeScale = 1f;
        foreach (GameObject go in spawned) if (go != null) Destroy(go);
        spawned.Clear();
        menu.commandCluster.SetActive(clusterWasOn);
        lab.enabled = true;
        menu.enabled = true;
        if (milo != null) milo.enabled = true;
    }

    void Cancel()
    {
        StopAllCoroutines();
        brutus.localScale = brutusScale;
        Finish();
        lab.ResetLab();
    }

    // Starts listening for the strike that lands at 'impact' (use infinity for a fake)
    void Listen(float impact, float dodge, float parry)
    {
        listening = true;
        pressed = Outcome.None;
        impactAt = impact;
        strikeDodge = dodge;
        strikeParry = parry;
    }

    // First press of a strike: react now, judge it against the impact time
    void OnPress(bool parry)
    {
        float rel = Time.time - impactAt; // negative = before impact
        if (parry)
        {
            pressed = rel >= -strikeParry && rel <= lateGrace ? Outcome.Parry : Outcome.TooEarly;
            Play(shebuAnim, "Parry", 0.05f);
        }
        else
        {
            pressed = rel >= -strikeDodge && rel <= lateGrace ? Outcome.Dodge : Outcome.TooEarly;
            Play(shebuAnim, "Dodge", 0.05f);
            StartCoroutine(Sidestep());
        }
    }

    // Waits out the grace after impact, then returns the strike's result
    IEnumerator Judge(System.Action<Outcome> done)
    {
        float end = impactAt + lateGrace;
        while (Time.time < end && pressed == Outcome.None) yield return null;
        listening = false;
        done(pressed == Outcome.None ? Outcome.Hit : pressed);
    }

    // ---------------------------------------------------------------- F10
    // Wind-up, a short fake lunge, a still pause, then the real flash and lunge.
    IEnumerator Feint()
    {
        yield return WalkIn();

        Listen(float.PositiveInfinity, dodgeWindow, parryWindow); // any press before the real strike is too early
        Flash(windupFlashPrefab, flashSize, flashTime);
        yield return WindUp(windupTime);

        Play(brutusAnim, "Lunge", 0.05f);
        yield return Move(brutus, brutus.position + Forward * fakeLunge, fakeLungeTime);
        Play(brutusAnim, "Idle", 0.1f);
        yield return new WaitForSeconds(feintPause);

        // Real strike: timing is fixed from here
        bool early = pressed == Outcome.TooEarly;
        impactAt = Time.time + realWindupTime + lungeTime;
        Flash(windupFlashPrefab, flashSize, flashTime);
        yield return WindUp(realWindupTime);
        yield return Lunge(lungeTime);

        Outcome result = Outcome.None;
        if (early) { listening = false; result = Outcome.TooEarly; }
        else yield return Judge(r => result = r);
        Resolve(result, true, parryShake);
    }

    // ---------------------------------------------------------------- F11
    // Two bites: the first after a flash, the second fast with no flash.
    IEnumerator DoubleSnap()
    {
        yield return WalkIn();
        Vector3 start = brutus.position;

        // Bite 1
        Listen(Time.time + biteLead + lungeTime, dodgeWindow, parryWindow);
        Flash(windupFlashPrefab, flashSize, flashTime);
        yield return WindUp(biteLead);
        yield return Lunge(lungeTime);
        Outcome first = Outcome.None;
        yield return Judge(r => first = r);
        Resolve(first, false, parryShake); // no stagger yet, the second bite is coming
        lab.prompt.text = Label(first);

        // Bite 2: pull back during the gap, then a faster lunge
        float second = lungeTime * secondBiteSpeed;
        Listen(Time.time + snapGap + second, dodgeWindow, parryWindow);
        Play(brutusAnim, "Idle", 0.08f);
        yield return Move(brutus, start, snapGap, false);
        yield return Lunge(second);
        Outcome secondResult = Outcome.None;
        yield return Judge(r => secondResult = r);

        bool bothParried = first == Outcome.Parry && secondResult == Outcome.Parry;
        Resolve(secondResult, true, bothParried ? doubleParryShake : parryShake);

        int avoided = (Avoided(first) ? 1 : 0) + (Avoided(secondResult) ? 1 : 0);
        lab.prompt.text = Label(secondResult) + "  " + avoided + "/2";
    }

    // ---------------------------------------------------------------- F12
    // Long red wind-up while he swells, then a charge from his spot straight at Shebu.
    IEnumerator GuardRush()
    {
        yield return TurnTo(brutus, Quaternion.LookRotation(Flat(shebu.position - brutus.position)), 0.15f);

        Listen(Time.time + rushWindup + rushTime, rushDodgeWindow, rushParryWindow);
        Flash(rushFlashPrefab, rushFlashSize, rushWindup);
        StartCoroutine(Rumble());
        Vector3 from = brutus.localScale;
        Quaternion face = brutus.rotation;
        for (float t = 0f; t < rushWindup; t += Time.deltaTime)
        {
            float u = t / rushWindup;
            brutus.localScale = Vector3.Lerp(from, brutusScale * rushScale, u);
            brutus.rotation = face * Quaternion.Euler(-leanAngle * Mathf.Sin(u * Mathf.PI * 0.5f), 0f, 0f);
            yield return null;
        }

        brutus.rotation = face;
        Play(brutusAnim, "Lunge", 0.03f);
        yield return Move(brutus, StrikePoint(), rushTime);
        brutus.localScale = brutusScale;

        Outcome result = Outcome.None;
        yield return Judge(r => result = r);

        switch (result)
        {
            case Outcome.Parry:
                lab.prompt.text = "PARRY!";
                Play(brutusAnim, "Stagger", 0.05f);
                Spark();
                StartCoroutine(HitStop());
                Shake(rushParryShake);
                yield return Move(brutus, brutus.position - Forward * rushSlideBack, rushSlideTime, false);
                break;
            case Outcome.Dodge:
                lab.prompt.text = "HALF";
                yield return new WaitForSeconds(0.15f);
                Play(shebuAnim, "Hurt", 0.05f);
                Shake(halfShake);
                break;
            default:
                lab.prompt.text = result == Outcome.TooEarly ? "TOO EARLY" : "HIT";
                Play(shebuAnim, "Hurt", 0.05f);
                Shake(rushHitShake);
                break;
        }
    }

    IEnumerator Rumble()
    {
        for (float t = 0f; t < rushWindup; t += rushRumbleEvery)
        {
            Shake(rushRumble);
            yield return new WaitForSeconds(rushRumbleEvery);
        }
    }

    // ---------------------------------------------------------------- pieces

    Vector3 Forward => Flat(shebu.position - brutus.position).normalized;

    Vector3 StrikePoint()
    {
        return shebuStart - Flat(shebuStart - brutus.position).normalized * strikeGap;
    }

    IEnumerator WalkIn()
    {
        Vector3 target = shebu.position - Forward * approachGap;
        Play(brutusAnim, "Walking", 0.15f);
        yield return Move(brutus, target, Vector3.Distance(brutus.position, target) / walkSpeed);
        Play(brutusAnim, "Idle", 0.15f);
    }

    IEnumerator WalkBack()
    {
        brutus.localScale = brutusScale;
        Play(brutusAnim, "Walking", 0.2f);
        yield return Move(brutus, brutusHome, Vector3.Distance(brutus.position, brutusHome) / walkSpeed);
        yield return TurnTo(brutus, brutusHomeRot, 0.25f);
        Play(brutusAnim, "Idle", 0.2f);
    }

    // Rears back and shifts away from Shebu, ready to spring
    IEnumerator WindUp(float time)
    {
        Quaternion face = Quaternion.LookRotation(Forward);
        Vector3 from = brutus.position;
        Vector3 back = from - Forward * leanBack;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = Mathf.Sin(t / time * Mathf.PI * 0.5f);
            brutus.SetPositionAndRotation(Vector3.Lerp(from, back, u), face * Quaternion.Euler(-leanAngle * u, 0f, 0f));
            yield return null;
        }
        brutus.SetPositionAndRotation(back, face);
    }

    IEnumerator Lunge(float time)
    {
        Play(brutusAnim, "Lunge", 0.03f);
        yield return Move(brutus, StrikePoint(), time);
    }

    // Shows a strike's result. Parry staggers Brutus only when 'stagger' is set.
    void Resolve(Outcome result, bool stagger, float shakeOnParry)
    {
        lab.prompt.text = Label(result);
        switch (result)
        {
            case Outcome.Parry:
                if (stagger) Play(brutusAnim, "Stagger", 0.05f);
                Spark();
                Shake(shakeOnParry);
                break;
            case Outcome.Dodge:
                break;
            default:
                Play(shebuAnim, "Hurt", 0.05f);
                Shake(hitShake);
                break;
        }
    }

    static string Label(Outcome o)
    {
        switch (o)
        {
            case Outcome.Dodge: return "DODGE!";
            case Outcome.Parry: return "PARRY!";
            case Outcome.TooEarly: return "TOO EARLY";
            default: return "HIT";
        }
    }

    static bool Avoided(Outcome o) => o == Outcome.Dodge || o == Outcome.Parry;

    IEnumerator Sidestep()
    {
        Vector3 home = shebuStart;
        Vector3 side = home + shebu.right * dodgeStep;
        yield return Move(shebu, side, 0.12f, false);
        yield return new WaitForSeconds(0.3f);
        yield return Move(shebu, home, 0.2f, false);
    }

    void Spark()
    {
        Vector3 pos = Vector3.Lerp(brutus.position, shebu.position, 0.5f) + Vector3.up * lab.brutusMid;
        spawned.Add(Instantiate(lab.hitSparkPrefab, pos, Quaternion.identity));
    }

    void Shake(float force)
    {
        if (lab.cam != null) lab.cam.GenerateImpulseWithForce(force);
    }

    IEnumerator HitStop()
    {
        Time.timeScale = lab.hitStopScale;
        yield return new WaitForSecondsRealtime(lab.hitStopTime);
        Time.timeScale = 1f;
    }

    // Pops a sprite over Brutus' head, keeps it facing the camera, then fades it
    void Flash(GameObject prefab, float size, float time)
    {
        GameObject go = Instantiate(prefab);
        spawned.Add(go);
        StartCoroutine(FlashRoutine(go, size, time));
    }

    IEnumerator FlashRoutine(GameObject go, float size, float time)
    {
        SpriteRenderer sprite = go.GetComponentInChildren<SpriteRenderer>();
        Color c = sprite.color;
        for (float t = 0f; t < time && go != null; t += Time.deltaTime)
        {
            Vector3 pos = brutus.position + Vector3.up * flashHeight * brutus.localScale.y / brutusScale.y;
            Transform view = lab.view != null ? lab.view : Camera.main.transform;
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - view.position));
            float pop = Mathf.Clamp01(t / flashPopTime);
            float pulse = 1f + 0.08f * Mathf.Sin(t * 30f);
            go.transform.localScale = Vector3.one * size * pop * pulse;
            float fade = Mathf.Clamp01((time - t) / Mathf.Min(0.15f, time));
            sprite.color = new Color(c.r, c.g, c.b, c.a * fade);
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    // Straight-line move, easing out; faces the way it moves unless 'face' is off
    IEnumerator Move(Transform t, Vector3 target, float time, bool face = true)
    {
        Vector3 from = t.position;
        Vector3 dir = Flat(target - from);
        if (face && dir.sqrMagnitude > 0.001f) t.rotation = Quaternion.LookRotation(dir);
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            float u = e / time;
            t.position = Vector3.Lerp(from, target, 1f - (1f - u) * (1f - u));
            yield return null;
        }
        t.position = target;
    }

    IEnumerator TurnTo(Transform t, Quaternion target, float time)
    {
        Quaternion from = t.rotation;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            t.rotation = Quaternion.Slerp(from, target, e / time);
            yield return null;
        }
        t.rotation = target;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    static void Play(Animator anim, string state, float fade = 0.1f)
    {
        anim.CrossFadeInFixedTime(state, fade);
    }
}
