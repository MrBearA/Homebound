using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only test bench for trying new battle moves on Brutus.
// LabMenu drives it through the public methods below.
// Hidden dev keys: F1-F4 and F6-F9 play a move directly, F5 resets both dogs. E is the timed press.
public class AbilityLab : MonoBehaviour
{
    [Header("Dogs")]
    public Transform shebu;
    public Transform brutus;
    public Animator shebuAnim;
    public Animator brutusAnim;

    [Header("Camera")]
    public CinemachineImpulseSource cam;   // camera shake
    public Transform view;                 // the camera we look through (rings turn to face it)

    [Header("VFX prefabs (Assets/Prefabs/DevLab)")]
    public GameObject jawsPrefab;
    public GameObject timingRingPrefab;
    public GameObject dustRingPrefab;
    public GameObject hitSparkPrefab;
    public GameObject barkRingPrefab;
    public GameObject speedLinesPrefab;
    public GameObject dirtClodPrefab;
    public GameObject heartPrefab;
    public GameObject musicNotePrefab;
    public GameObject dropletRingPrefab;

    [Header("UI")]
    public TMP_Text resultText;       // GOOD! / MISS after a move
    public TMP_Text prompt;           // big centre prompt ("E!", "MASH E!")
    public GameObject chargeMeter;    // pounce meter, hidden when not charging
    public RectTransform chargeFill;  // scaled on X from 0 to 1
    public GameObject puppyGauge;     // puppy eyes gauge, hidden when not in use
    public RectTransform puppyNeedle; // moved along the gauge by its anchors
    public RectTransform puppyGold;   // gold zone, sized from puppyGoldWidth

    [Header("Shared")]
    public float goodWindow = 0.12f;  // full width of a GOOD press window, in seconds
    public float brutusMid = 0.9f;    // height of Brutus' body centre
    public float runSpeed = 9f;       // Shebu's speed running back home

    [Header("F1 Chomp")]
    public float chompGap = 1.2f;       // Shebu stops this far in front of Brutus
    public float chompRunTime = 0.35f;
    public float chompLeadIn = 0.45f;   // ring shrinks this long before the jaws start closing
    public float chompSnapTime = 0.15f;
    public float jawsOpen = 1.2f;       // jaw offset from centre when open
    public float jawsShut = 0.3f;       // jaw offset from centre when closed

    [Header("F2 Pounce")]
    public float crouchTime = 0.4f;
    public float chargeTime = 0.8f;     // time to fill the meter; it drains again if held too long
    public float pounceTime = 0.6f;
    public float pounceHeight = 2f;
    public float goodPounceHeight = 2.8f;
    public float pounceGap = 1.2f;      // lands this far in front of Brutus
    public float hitStopScale = 0.05f;
    public float hitStopTime = 0.06f;

    [Header("F3 Zoomies")]
    public float zoomRadius = 2f;
    public float zoomiesDuration = 2.8f;   // time for all the laps
    public int zoomiesLaps = 2;
    public int zoomHits = 4;
    [Tooltip("Full width in seconds: a press up to half of this before or after a hit moment is GOOD")]
    public float hitWindow = 0.25f;
    [Tooltip("Full width in seconds: a press up to half of this before or after a hit moment is PERFECT")]
    public float perfectWindow = 0.12f;
    public float cueLeadTime = 0.5f;       // the cue ring starts closing this long before each hit
    public float cueRingSize = 1.4f;       // size of the cue ring around Shebu
    [Tooltip("Ground speed (m/s) that Shebu's Run clip matches at normal playback speed")]
    public float runClipSpeed = 3.5f;

    [Header("F4 Big Bark")]
    public float mashTime = 1f;
    public int staggerMashes = 6;
    public int maxMashes = 12;
    public Vector2 barkPush = new Vector2(0.5f, 1.5f); // push distance at 0 and at maxMashes
    public float barkRingTime = 0.5f;   // how long each ring takes to reach Brutus
    public float mouthHeight = 0.8f;
    public float mouthForward = 0.7f;

    [Header("F6 Dig Kick")]
    public int digPrompts = 3;
    public float digWindow = 0.6f;      // time to hit each arrow
    public float digGap = 0.2f;         // pause between arrows
    public float digTurnTime = 0.15f;   // turning the back to Brutus and back again
    public float clodFlightTime = 0.35f;
    public float clodArc = 1.2f;        // peak height of a clod's flight

    [Header("F7 Puppy Eyes")]
    public float puppySweepTime = 0.6f; // needle crosses the gauge once in this time
    [Range(0.05f, 1f)]
    public float puppyGoldWidth = 0.2f; // gold zone width, as a part of the gauge
    public float puppyTimeout = 3f;     // no press by then = MISS
    public float heartRise = 1.2f;
    public float heartTime = 1f;

    [Header("F8 Howl Rally")]
    public int howlBeats = 3;
    public float beatInterval = 0.5f;   // uses the Zoomies GOOD / PERFECT windows
    public int howlGoodHits = 2;
    public float howlPulse = 0.3f;      // how much the ring swells on each beat
    public float noteRise = 1f;
    public float noteTime = 0.8f;

    [Header("F9 Shake Off")]
    public float shakeLeadIn = 0.3f;    // Dodge plays this long before the spin
    public float shakeTime = 1.2f;      // mash window
    public int shakeGoodPresses = 8;    // alternating A / D presses needed for GOOD
    public float spinBase = 360f;       // degrees per second with no presses
    public float spinPerPress = 150f;
    public float spinMax = 2160f;

    Vector3 shebuHome, brutusHome;
    Quaternion shebuHomeRot, brutusHomeRot;
    Vector3 shebuScale;
    bool busy;
    readonly List<GameObject> spawned = new List<GameObject>();

    // True while a move is playing
    public bool Busy => busy;

    static bool PressedE => Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
    static bool HoldingE => Keyboard.current != null && Keyboard.current.eKey.isPressed;
    static bool Pressed(Key key) => Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;

    // Flat direction from Brutus toward Shebu's start spot
    Vector3 ToShebu
    {
        get { Vector3 d = shebuHome - brutusHome; d.y = 0f; return d.normalized; }
    }

    Vector3 BrutusCentre => brutus.position + Vector3.up * brutusMid;

    void Start()
    {
        shebuHome = shebu.position;
        shebuHomeRot = shebu.rotation;
        shebuScale = shebu.localScale;
        brutusHome = brutus.position;
        brutusHomeRot = brutus.rotation;
        if (view == null && Camera.main != null) view = Camera.main.transform;
        ResetLab();
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        // Hidden dev shortcuts
        if (kb.f5Key.wasPressedThisFrame) { ResetLab(); return; }
        if (kb.f1Key.wasPressedThisFrame) PlayAbility(0);
        else if (kb.f2Key.wasPressedThisFrame) PlayAbility(1);
        else if (kb.f3Key.wasPressedThisFrame) PlayAbility(2);
        else if (kb.f4Key.wasPressedThisFrame) PlayAbility(3);
        else if (kb.f6Key.wasPressedThisFrame) PlayAbility(4);
        else if (kb.f7Key.wasPressedThisFrame) PlayAbility(5);
        else if (kb.f8Key.wasPressedThisFrame) PlayAbility(6);
        else if (kb.f9Key.wasPressedThisFrame) PlayAbility(7);
    }

    // ---------------------------------------------------------------- public API

    // 0 Chomp, 1 Pounce, 2 Zoomies, 3 Big Bark,
    // 4 Dig Kick, 5 Puppy Eyes, 6 Howl Rally, 7 Shake Off. Ignored while a move is playing.
    public void PlayAbility(int index)
    {
        if (busy) return;
        switch (index)
        {
            case 0: StartCoroutine(PlayMove(Chomp())); break;
            case 1: StartCoroutine(PlayMove(Pounce())); break;
            case 2: StartCoroutine(PlayMove(Zoomies())); break;
            case 3: StartCoroutine(PlayMove(BigBark())); break;
            case 4: StartCoroutine(PlayMove(DigKick())); break;
            case 5: StartCoroutine(PlayMove(PuppyEyes())); break;
            case 6: StartCoroutine(PlayMove(HowlRally())); break;
            case 7: StartCoroutine(PlayMove(ShakeOff())); break;
        }
    }

    // Plain attack: a quick bite, no timed press
    public void PlayAttack()
    {
        if (busy) return;
        StartCoroutine(PlayMove(QuickAttack()));
    }

    // Stops everything and puts both dogs back where they started
    public void ResetLab()
    {
        StopAllCoroutines();
        Time.timeScale = 1f;
        foreach (GameObject go in spawned) if (go != null) Destroy(go);
        spawned.Clear();

        shebu.SetPositionAndRotation(shebuHome, shebuHomeRot);
        shebu.localScale = shebuScale;
        brutus.SetPositionAndRotation(brutusHome, brutusHomeRot);
        shebuAnim.speed = 1f;
        Play(shebuAnim, "Idle", 0f);
        Play(brutusAnim, "Idle", 0f);

        prompt.text = "";
        resultText.text = "";
        chargeMeter.SetActive(false);
        puppyGauge.SetActive(false);
        busy = false;
    }

    // ---------------------------------------------------------------- move flow

    IEnumerator PlayMove(IEnumerator move)
    {
        busy = true;
        resultText.text = "";
        yield return move;
        yield return ReturnHome();
        busy = false;
    }

    IEnumerator ReturnHome()
    {
        prompt.text = "";
        yield return new WaitForSeconds(0.4f);

        float dist = Vector3.Distance(shebu.position, shebuHome);
        if (dist > 0.05f)
        {
            Play(shebuAnim, "Run");
            yield return MoveTo(shebu, shebuHome, dist / runSpeed);
        }
        shebu.rotation = shebuHomeRot;
        shebu.localScale = shebuScale;
        Play(shebuAnim, "Idle", 0.15f);
        Play(brutusAnim, "Idle", 0.25f);
    }

    // ---------------------------------------------------------------- ATTACK
    // Chomp without the jaws or the timed press.
    IEnumerator QuickAttack()
    {
        Play(shebuAnim, "Run");
        yield return MoveTo(shebu, brutus.position + ToShebu * chompGap, chompRunTime);
        Play(shebuAnim, "Parry", 0.05f);
        yield return new WaitForSeconds(0.12f);

        Spawn(hitSparkPrefab, BrutusCentre + ToShebu * 0.6f, Quaternion.identity);
        Play(brutusAnim, "Hurt", 0.05f);
        Shake(0.4f);
        yield return new WaitForSeconds(0.3f);
        Play(shebuAnim, "Idle");
    }

    // ---------------------------------------------------------------- F1
    // Run in and bite. Giant jaws snap over Brutus: press E as they shut.
    IEnumerator Chomp()
    {
        Play(shebuAnim, "Run");
        yield return MoveTo(shebu, brutus.position + ToShebu * chompGap, chompRunTime);
        Play(shebuAnim, "Parry", 0.05f);

        // Jaws sit on Brutus, pulled a little toward the camera so he doesn't hide them
        Vector3 jawPos = BrutusCentre + FlatTo(view.position, BrutusCentre) * 0.5f;
        GameObject jaws = Spawn(jawsPrefab, jawPos, FaceCameraFlat(jawPos));
        Transform upper = jaws.transform.Find("Upper");
        Transform lower = jaws.transform.Find("Lower");

        Vector3 ringPos = jawPos + FlatTo(view.position, jawPos) * 0.3f;
        GameObject ring = Spawn(timingRingPrefab, ringPos, FaceCamera(ringPos));
        ring.transform.localScale = Vector3.one * 1.5f;
        Transform shrink = ring.transform.Find("Shrink");
        LineRenderer shrinkLine = shrink.GetComponent<LineRenderer>();
        prompt.text = "E!";

        float shut = chompLeadIn + chompSnapTime; // the moment the jaws close
        float pressedAt = -1f;
        for (float t = 0f; t < shut + goodWindow * 0.5f; t += Time.deltaTime)
        {
            // Jaws hold open, then snap shut (ease-in so it feels like a snap)
            float k = Mathf.Clamp01((t - chompLeadIn) / chompSnapTime);
            SetJaws(upper, lower, Mathf.Lerp(jawsOpen, jawsShut, k * k));

            // Outer ring shrinks onto the inner ring exactly as the jaws close
            shrink.localScale = Vector3.one * Mathf.LerpUnclamped(3f, 1f, t / shut);
            SetLineColor(shrinkLine, InWindow(t, shut) ? Color.green : Color.yellow);

            if (pressedAt < 0f && PressedE) pressedAt = t; // only the first press counts
            yield return null;
        }
        SetJaws(upper, lower, jawsShut);
        Destroy(ring);
        prompt.text = "";
        Shake(0.5f);

        bool good = pressedAt >= 0f && InWindow(pressedAt, shut);
        if (good)
        {
            yield return SnapAgain(upper, lower);
            Shake(1.5f);
            Spawn(hitSparkPrefab, jawPos, Quaternion.identity);
            Play(brutusAnim, "Stagger", 0.05f);
        }
        else
        {
            Play(brutusAnim, "Hurt", 0.05f);
        }
        ShowResult(good);

        yield return new WaitForSeconds(0.25f);
        yield return FadeOut(jaws, 0.3f);
        Play(shebuAnim, "Idle");
    }

    void SetJaws(Transform upper, Transform lower, float gap)
    {
        upper.localPosition = Vector3.up * gap;
        lower.localPosition = Vector3.down * gap;
    }

    // Jaws pop half open and bite again
    IEnumerator SnapAgain(Transform upper, Transform lower)
    {
        const float time = 0.16f;
        float wide = Mathf.Lerp(jawsShut, jawsOpen, 0.45f);
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            SetJaws(upper, lower, Mathf.Lerp(jawsShut, wide, Mathf.Sin(t / time * Mathf.PI)));
            yield return null;
        }
        SetJaws(upper, lower, jawsShut);
    }

    // ---------------------------------------------------------------- F2
    // Crouch and charge with E held, release in the top third, then leap onto Brutus.
    IEnumerator Pounce()
    {
        Play(shebuAnim, "Idle");
        chargeMeter.SetActive(true);
        chargeFill.localScale = new Vector3(0f, 1f, 1f);
        prompt.text = "HOLD E\n<size=50%>release in the green</size>";

        bool holding = false;
        float held = 0f, charge = 0f, crouched = 0f;
        while (true)
        {
            // Squash down (stand-in for a butt wiggle)
            float squash = Mathf.Lerp(1f, 0.85f, Mathf.Clamp01(crouched / 0.1f));
            shebu.localScale = new Vector3(shebuScale.x, shebuScale.y * squash, shebuScale.z);
            crouched += Time.deltaTime;

            if (!holding && PressedE) holding = true;
            if (holding)
            {
                held += Time.deltaTime;
                charge = Mathf.PingPong(held / chargeTime, 1f); // fills, then drains if held too long
                chargeFill.localScale = new Vector3(charge, 1f, 1f);
                if (!HoldingE || held > chargeTime * 6f) break;
            }
            else if (crouched > 3f) break; // never pressed: jump anyway as a MISS

            yield return null;
        }

        // Always crouch for at least crouchTime
        while (crouched < crouchTime) { crouched += Time.deltaTime; yield return null; }
        chargeMeter.SetActive(false);
        prompt.text = "";
        shebu.localScale = shebuScale;

        bool good = holding && charge >= 2f / 3f;

        // Code-driven parabola onto Brutus
        Vector3 from = shebu.position;
        Vector3 to = brutus.position + ToShebu * pounceGap;
        float peak = good ? goodPounceHeight : pounceHeight;
        Play(shebuAnim, "Dodge", 0.05f);
        for (float t = 0f; t < pounceTime; t += Time.deltaTime)
        {
            float u = t / pounceTime;
            shebu.position = Vector3.Lerp(from, to, u) + Vector3.up * (4f * peak * u * (1f - u));
            yield return null;
        }
        shebu.position = to;

        // Landing: dust ring, Brutus reacts, hit-stop, then shake
        GameObject dust = Spawn(dustRingPrefab, to + Vector3.up * 0.05f, Quaternion.identity);
        if (good) dust.transform.localScale = Vector3.one * 1.6f;
        Play(brutusAnim, good ? "Stagger" : "Hurt", 0.05f);
        Play(shebuAnim, "Idle", 0.1f);
        yield return HitStop();
        Shake(good ? 1.6f : 0.5f);
        ShowResult(good);
    }

    // ---------------------------------------------------------------- F3
    // Fast laps around Brutus. A ring around Shebu closes on each hit moment: press E as it closes.
    IEnumerator Zoomies()
    {
        GameObject lines = Spawn(speedLinesPrefab, shebu.position, shebu.rotation, shebu);
        Play(shebuAnim, "Run");

        // Dash onto the circle on Shebu's side of Brutus
        Vector3 centre = brutus.position;
        float startAngle = Mathf.Atan2(ToShebu.z, ToShebu.x);
        yield return MoveTo(shebu, CirclePoint(centre, startAngle), 0.25f);

        // Play the Run cycle at the speed that matches the circle, so the paws don't slide
        float circleSpeed = 2f * Mathf.PI * zoomRadius * zoomiesLaps / zoomiesDuration;
        shebuAnim.speed = circleSpeed / runClipSpeed;

        // Hit moments spread evenly, after the first cue has had time to play
        float[] hitTimes = new float[zoomHits];
        float span = (zoomiesDuration - cueLeadTime) / zoomHits;
        for (int i = 0; i < zoomHits; i++) hitTimes[i] = cueLeadTime + (i + 0.5f) * span;

        int next = 0, hits = 0, perfects = 0;
        string feedback = "";
        float feedbackUntil = 0f;
        GameObject ring = null;
        for (float t = 0f; t < zoomiesDuration; t += Time.deltaTime)
        {
            // Run counter-clockwise, facing along the path
            float angle = startAngle + zoomiesLaps * 2f * Mathf.PI * (t / zoomiesDuration);
            Vector3 tangent = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            shebu.SetPositionAndRotation(CirclePoint(centre, angle), Quaternion.LookRotation(tangent));

            // The window closed with no press: MISS
            if (next < zoomHits && t > hitTimes[next] + hitWindow * 0.5f)
            {
                feedback = "MISS";
                feedbackUntil = t + 0.35f;
                next++;
                if (ring != null) { Destroy(ring); ring = null; }
            }

            bool cueing = next < zoomHits && t >= hitTimes[next] - cueLeadTime;
            if (cueing)
            {
                float hit = hitTimes[next];

                // Ring around Shebu that closes exactly on the hit moment
                Vector3 ringPos = shebu.position + Vector3.up * 0.45f;
                if (ring == null) ring = Spawn(timingRingPrefab, ringPos, FaceCamera(ringPos));
                ring.transform.SetPositionAndRotation(ringPos, FaceCamera(ringPos));
                ring.transform.localScale = Vector3.one * cueRingSize;
                Transform shrink = ring.transform.Find("Shrink");
                float u = 1f - (hit - t) / cueLeadTime;
                shrink.localScale = Vector3.one * Mathf.LerpUnclamped(2.5f, 1f, u);

                float off = Mathf.Abs(t - hit);
                Color c = off <= perfectWindow * 0.5f ? new Color(1f, 0.71f, 0.15f)   // gold: PERFECT
                        : off <= hitWindow * 0.5f ? Color.green                       // GOOD
                        : Color.white;
                SetLineColor(shrink.GetComponent<LineRenderer>(), c);

                // First press per hit counts; an early press is a MISS, so mashing doesn't work
                if (PressedE)
                {
                    if (off <= perfectWindow * 0.5f) { feedback = "PERFECT!"; hits++; perfects++; ZoomHit(true); }
                    else if (off <= hitWindow * 0.5f) { feedback = "GOOD"; hits++; ZoomHit(false); }
                    else feedback = "MISS";
                    feedbackUntil = t + 0.35f;
                    next++;
                    Destroy(ring);
                    ring = null;
                }
            }

            // Show the last grade briefly, otherwise the cue
            if (t < feedbackUntil) prompt.text = feedback;
            else prompt.text = cueing ? "E!" : "";
            yield return null;
        }
        if (ring != null) Destroy(ring);
        prompt.text = "";
        shebuAnim.speed = 1f;

        // Stop emitting; the trails left behind fade on their own
        foreach (TrailRenderer tr in lines.GetComponentsInChildren<TrailRenderer>()) tr.emitting = false;
        Destroy(lines, 0.5f);

        Play(shebuAnim, "Idle", 0.1f);
        ShowResult(hits >= zoomHits - 1, "  " + hits + "/" + zoomHits + " HITS  (" + perfects + " PERFECT)");
    }

    void ZoomHit(bool perfect)
    {
        Vector3 side = FlatTo(shebu.position, brutus.position);
        GameObject spark = Spawn(hitSparkPrefab, BrutusCentre + side * 0.6f, Quaternion.identity);
        if (perfect) spark.transform.localScale = Vector3.one * 1.8f;
        brutusAnim.Play("Hurt", 0, 0f); // restart the flinch every hit
        Shake(perfect ? 0.9f : 0.35f);
    }

    Vector3 CirclePoint(Vector3 centre, float angle)
    {
        return centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * zoomRadius;
    }

    // ---------------------------------------------------------------- F4
    // Bark three rings at Brutus. Mash E to make them bigger and push harder.
    IEnumerator BigBark()
    {
        Play(shebuAnim, "Bark", 0.05f);
        int mashes = 0, fired = 0;
        for (float t = 0f; t < mashTime; t += Time.deltaTime)
        {
            if (PressedE) mashes++;
            prompt.text = "MASH E!  " + mashes;

            // Three rings spread across the mash window
            if (fired < 3 && t >= fired * mashTime / 3f)
            {
                StartCoroutine(BarkRing(() => mashes));
                fired++;
            }
            yield return null;
        }
        prompt.text = "";
        yield return new WaitForSeconds(barkRingTime); // let the last ring land

        // Push scales with mashes
        bool good = mashes >= staggerMashes;
        float push = Mathf.Lerp(barkPush.x, barkPush.y, mashes / (float)maxMashes);
        Play(brutusAnim, good ? "Stagger" : "Hurt", 0.05f);
        Shake(Mathf.Min(0.4f + mashes * 0.1f, 1.8f));
        yield return Slide(brutus, brutusHome - ToShebu * push, 0.2f);
        ShowResult(good, "  " + mashes + " barks, pushed " + push.ToString("0.0") + " m");

        yield return new WaitForSeconds(0.6f);
        Play(shebuAnim, "Idle");
        Play(brutusAnim, "Idle", 0.2f);
        yield return Slide(brutus, brutusHome, 0.5f);
    }

    IEnumerator BarkRing(Func<int> mashes)
    {
        Vector3 from = shebu.position + shebu.forward * mouthForward + Vector3.up * mouthHeight;
        Vector3 to = BrutusCentre;
        GameObject ring = Spawn(barkRingPrefab, from, Quaternion.LookRotation(to - from));
        LineRenderer line = ring.GetComponent<LineRenderer>();
        float width = line.widthMultiplier;
        Color colour = line.startColor;

        for (float t = 0f; t < barkRingTime; t += Time.deltaTime)
        {
            float u = t / barkRingTime;
            float power = 1f + mashes() * 0.1f; // read live, so mashing grows rings already in flight
            ring.transform.position = Vector3.Lerp(from, to, u);
            ring.transform.localScale = Vector3.one * Mathf.Lerp(0.4f, 2f, u) * power;
            line.widthMultiplier = width * power;
            colour.a = 1f - u * u;
            SetLineColor(line, colour);
            yield return null;
        }
        Destroy(ring);
    }

    // ---------------------------------------------------------------- F6
    // Back to Brutus, dig and kick dirt. Hit each arrow (A / W / D) in time to throw a clod.
    IEnumerator DigKick()
    {
        yield return TurnTo(shebu, Quaternion.LookRotation(ToShebu), digTurnTime);
        Play(shebuAnim, "HoldGround", 0.1f); // stand-in for digging
        yield return new WaitForSeconds(0.2f);

        Key[] keys = { Key.A, Key.W, Key.D };
        string[] arrows = { "<noparse><-</noparse>  A", "^  W", "D  ->" };
        int hits = 0;
        for (int i = 0; i < digPrompts; i++)
        {
            int want = UnityEngine.Random.Range(0, keys.Length);
            prompt.text = arrows[want] + "\n<size=40%>" + (i + 1) + "/" + digPrompts + "</size>";

            // First A / W / D press counts; no press in time is a MISS
            int got = -1;
            for (float t = 0f; t < digWindow && got < 0; t += Time.deltaTime)
            {
                for (int k = 0; k < keys.Length; k++) if (Pressed(keys[k])) got = k;
                if (got < 0) yield return null;
            }

            bool hit = got == want;
            if (hit) hits++;
            StartCoroutine(Clod(hit));
            prompt.text = hit ? "GOOD" : "MISS";
            yield return new WaitForSeconds(digGap);
        }
        prompt.text = "";
        yield return new WaitForSeconds(clodFlightTime); // let the last clod land

        Play(shebuAnim, "Idle", 0.1f);
        yield return TurnTo(shebu, shebuHomeRot, digTurnTime);
        ShowResult(hits == digPrompts, "  " + hits + "/" + digPrompts + " CLODS");
    }

    // A hit arcs onto Brutus; a miss plops down short and shrinks away
    IEnumerator Clod(bool hit)
    {
        Vector3 from = shebu.position - shebu.forward * 0.5f + Vector3.up * 0.3f; // behind Shebu = toward Brutus
        Vector3 to = hit ? BrutusCentre + ToShebu * 0.4f : Vector3.Lerp(from, brutus.position, 0.3f);
        float time = hit ? clodFlightTime : clodFlightTime * 0.6f;
        float arc = hit ? clodArc : clodArc * 0.4f;

        GameObject clod = Spawn(dirtClodPrefab, from, UnityEngine.Random.rotation);
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = t / time;
            clod.transform.position = Vector3.Lerp(from, to, u) + Vector3.up * (4f * arc * u * (1f - u));
            clod.transform.Rotate(720f * Time.deltaTime, 0f, 0f);
            yield return null;
        }

        if (hit)
        {
            Destroy(clod);
            Spawn(dustRingPrefab, to, Quaternion.identity).transform.localScale = Vector3.one * 0.3f;
            brutusAnim.Play("Hurt", 0, 0f); // restart the flinch every clod
            Shake(0.3f);
        }
        else
        {
            Vector3 scale = clod.transform.localScale;
            for (float t = 0f; t < 0.2f; t += Time.deltaTime)
            {
                clod.transform.localScale = scale * (1f - t / 0.2f);
                yield return null;
            }
            Destroy(clod);
        }
    }

    // ---------------------------------------------------------------- F7
    // Play bow. A needle sweeps the gauge: press E once while it's in the gold.
    IEnumerator PuppyEyes()
    {
        Play(shebuAnim, "PlayBow", 0.1f);

        float half = puppyGoldWidth * 0.5f;
        puppyGold.anchorMin = new Vector2(0.5f - half, 0f);
        puppyGold.anchorMax = new Vector2(0.5f + half, 1f);
        puppyGauge.SetActive(true);
        prompt.text = "E!\n<size=50%>stop in the gold</size>";

        float pos = 0f;
        bool pressed = false;
        for (float t = 0f; t < puppyTimeout; t += Time.deltaTime)
        {
            pos = Mathf.PingPong(t / puppySweepTime, 1f);
            puppyNeedle.anchorMin = puppyNeedle.anchorMax = new Vector2(pos, 0.5f);
            if (PressedE) { pressed = true; break; }
            yield return null;
        }
        prompt.text = "";

        bool good = pressed && Mathf.Abs(pos - 0.5f) <= half;
        yield return new WaitForSeconds(0.3f); // needle stays where it stopped
        puppyGauge.SetActive(false);

        if (good)
        {
            Play(brutusAnim, "Idle_Scared", 0.2f);
            Vector3 head = shebu.position + shebu.forward * 0.5f + Vector3.up * 1.1f;
            StartCoroutine(FloatUp(heartPrefab, head, heartRise, heartTime));
        }
        ShowResult(good, good ? "  ATK DOWN" : "");

        yield return new WaitForSeconds(1f);
        Play(shebuAnim, "Idle", 0.2f);
    }

    // ---------------------------------------------------------------- F8
    // Howl. A ring around Shebu beats every beatInterval: press E on each beat.
    IEnumerator HowlRally()
    {
        Play(shebuAnim, "Howl", 0.05f);

        Vector3 ringPos = shebu.position + Vector3.up * 0.45f;
        GameObject ring = Spawn(timingRingPrefab, ringPos, FaceCamera(ringPos));
        Transform shrink = ring.transform.Find("Shrink");
        LineRenderer shrinkLine = shrink.GetComponent<LineRenderer>();

        // Beat i lands at (i + 1) * beatInterval, so the first cue gets a full interval
        float end = howlBeats * beatInterval + hitWindow * 0.5f;
        int next = 0, hits = 0, perfects = 0;
        string feedback = "";
        float feedbackUntil = 0f;
        for (float t = 0f; t < end; t += Time.deltaTime)
        {
            float beat = (next + 1) * beatInterval;

            // The window closed with no press: MISS
            if (next < howlBeats && t > beat + hitWindow * 0.5f)
            {
                feedback = "MISS";
                feedbackUntil = t + 0.3f;
                next++;
                beat += beatInterval;
            }

            // Ring swells on every beat, then settles
            float sinceBeat = t < beatInterval ? 1f : Mathf.Repeat(t, beatInterval);
            float pulse = 1f - Mathf.Clamp01(sinceBeat / 0.2f);
            ring.transform.localScale = Vector3.one * cueRingSize * (1f + howlPulse * pulse);

            // Outer ring closes onto the next beat
            bool cueing = next < howlBeats;
            shrink.gameObject.SetActive(cueing);
            if (cueing)
            {
                float u = 1f - (beat - t) / beatInterval;
                shrink.localScale = Vector3.one * Mathf.LerpUnclamped(2.5f, 1f, u);

                float off = Mathf.Abs(t - beat);
                Color c = off <= perfectWindow * 0.5f ? new Color(1f, 0.71f, 0.15f)   // gold: PERFECT
                        : off <= hitWindow * 0.5f ? Color.green                       // GOOD
                        : Color.white;
                SetLineColor(shrinkLine, c);

                // First press per beat counts; an early press is a MISS
                if (PressedE)
                {
                    if (off <= perfectWindow * 0.5f) { feedback = "PERFECT!"; hits++; perfects++; HowlNote(true); }
                    else if (off <= hitWindow * 0.5f) { feedback = "GOOD"; hits++; HowlNote(false); }
                    else feedback = "MISS";
                    feedbackUntil = t + 0.3f;
                    next++;
                }
            }

            if (t < feedbackUntil) prompt.text = feedback;
            else prompt.text = cueing ? "E!" : "";
            yield return null;
        }
        Destroy(ring);
        prompt.text = "";

        Play(shebuAnim, "Idle", 0.2f);
        ShowResult(hits >= howlGoodHits, "  +" + hits + " ENERGY");
    }

    void HowlNote(bool perfect)
    {
        Vector3 side = Vector3.Cross(Vector3.up, FlatTo(view.position, shebu.position));
        Vector3 pos = shebu.position + Vector3.up * 1.2f + side * UnityEngine.Random.Range(-0.4f, 0.4f);
        StartCoroutine(FloatUp(musicNotePrefab, pos, noteRise, noteTime, perfect ? 1.5f : 1f));
    }

    // ---------------------------------------------------------------- F9
    // Dodge, then spin in place. Mash A and D in turn: faster spin, more spray.
    IEnumerator ShakeOff()
    {
        Play(shebuAnim, "Dodge", 0.05f);
        yield return new WaitForSeconds(shakeLeadIn);

        int presses = 0;
        Key last = Key.None;
        for (float t = 0f; t < shakeTime; t += Time.deltaTime)
        {
            // Only a key different from the last one counts
            Key key = Pressed(Key.A) ? Key.A : Pressed(Key.D) ? Key.D : Key.None;
            if (key != Key.None && key != last)
            {
                presses++;
                last = key;
                Spawn(dropletRingPrefab, shebu.position + Vector3.up * 0.5f, Quaternion.identity);
            }

            float speed = Mathf.Min(spinBase + presses * spinPerPress, spinMax);
            shebu.Rotate(0f, speed * Time.deltaTime, 0f, Space.World);
            prompt.text = "MASH A D!  " + presses;
            yield return null;
        }
        prompt.text = "";
        yield return TurnTo(shebu, shebuHomeRot, 0.15f);

        bool good = presses >= shakeGoodPresses;
        if (good)
        {
            Play(brutusAnim, "Stagger", 0.05f);
            Shake(0.8f);
        }
        Play(shebuAnim, "Idle", 0.1f);
        ShowResult(good, good ? "  BLINDED" : "  " + presses + "/" + shakeGoodPresses + " SHAKES");
    }

    // ---------------------------------------------------------------- helpers

    static void Play(Animator anim, string state, float fade = 0.1f)
    {
        anim.CrossFadeInFixedTime(state, fade);
    }

    void Shake(float force)
    {
        if (cam != null) cam.GenerateImpulseWithForce(force);
    }

    bool InWindow(float t, float target)
    {
        return Mathf.Abs(t - target) <= goodWindow * 0.5f;
    }

    void ShowResult(bool good, string extra = "")
    {
        string result = good ? "<color=#7CFC00>GOOD!</color>" : "<color=#FF5050>MISS</color>";
        resultText.text = result + extra;
    }

    GameObject Spawn(GameObject prefab, Vector3 pos, Quaternion rot, Transform parent = null)
    {
        GameObject go = Instantiate(prefab, pos, rot, parent);
        spawned.Add(go);
        return go;
    }

    // Walks/runs in a straight line, facing the way it moves
    IEnumerator MoveTo(Transform t, Vector3 target, float time)
    {
        Vector3 from = t.position;
        Vector3 dir = target - from;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f) t.rotation = Quaternion.LookRotation(dir);
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            t.position = Vector3.Lerp(from, target, e / time);
            yield return null;
        }
        t.position = target;
    }

    // Turns in place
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

    // Pops in, drifts up with a little sway facing the camera, then fades
    IEnumerator FloatUp(GameObject prefab, Vector3 from, float rise, float time, float size = 1f)
    {
        GameObject go = Spawn(prefab, from, FaceCamera(from));
        Vector3 scale = go.transform.localScale * size;
        Vector3 side = go.transform.right;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = t / time;
            Vector3 pos = from + Vector3.up * rise * u + side * Mathf.Sin(u * Mathf.PI * 2f) * 0.1f;
            go.transform.SetPositionAndRotation(pos, FaceCamera(pos));
            go.transform.localScale = scale * Mathf.Min(1f, u * 6f);
            yield return null;
        }
        yield return FadeOut(go, 0.2f);
    }

    // Slides without turning, easing out
    IEnumerator Slide(Transform t, Vector3 target, float time)
    {
        Vector3 from = t.position;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            float u = e / time;
            t.position = Vector3.Lerp(from, target, 1f - (1f - u) * (1f - u));
            yield return null;
        }
        t.position = target;
    }

    IEnumerator HitStop()
    {
        Time.timeScale = hitStopScale;
        yield return new WaitForSecondsRealtime(hitStopTime);
        Time.timeScale = 1f;
    }

    // Fades every renderer under go, then destroys it
    IEnumerator FadeOut(GameObject go, float time)
    {
        Renderer[] rends = go.GetComponentsInChildren<Renderer>();
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        Vector3 scale = go.transform.localScale;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = t / time;
            foreach (Renderer r in rends)
            {
                Color c = r.sharedMaterial.color;
                c.a *= 1f - u;
                block.SetColor("_Color", c);
                r.SetPropertyBlock(block);
            }
            go.transform.localScale = scale * (1f + 0.15f * u); // slight swell as it fades
            yield return null;
        }
        Destroy(go);
    }

    static void SetLineColor(LineRenderer line, Color c)
    {
        line.startColor = c;
        line.endColor = c;
    }

    // Flat direction from 'from' toward 'to'
    static Vector3 FlatTo(Vector3 to, Vector3 from)
    {
        Vector3 d = to - from;
        d.y = 0f;
        return d.normalized;
    }

    Quaternion FaceCamera(Vector3 pos)
    {
        return Quaternion.LookRotation(pos - view.position);
    }

    Quaternion FaceCameraFlat(Vector3 pos)
    {
        Vector3 d = pos - view.position;
        d.y = 0f;
        return Quaternion.LookRotation(d);
    }
}
