using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only: Brutus's turn. He attacks a dog so the dodge / parry timing can be tested.
// LabMenu gives him a turn after the party (TakeTurn); the dev keys start an attack directly.
// Hidden dev keys: F10 Feint, F11 Double Snap, F12 Thunder Bark,
// Shift+F10 Lunge, Shift+F11 Ground Stomp, Shift+F12 Rage Mode on / off.
// Space dodges, F parries. F5 during an attack cancels it and resets the lab.
// Statuses change his turn: Off balance or Charmed = he skips it, Sleepy = slower wind-ups,
// Blinded = half his attacks miss, a Shebu copy (Afterimage) takes the hit, Body Block = he must hit Milo.
public class BrutusLab : MonoBehaviour
{
    [Header("Dogs")]
    public Transform brutus;
    public Transform shebu;
    public Animator brutusAnim;
    public Animator shebuAnim;

    [Header("Lab")]
    public AbilityLab lab;   // camera shake, prompt text, battle numbers, statuses, shared VFX
    public LabMenu menu;     // switched off while an attack plays
    public MiloLab milo;     // optional: no attack while Milo is mid-move; he's the target while body-blocking

    [Header("VFX (Assets/Prefabs/DevLab)")]
    public GameObject windupFlashPrefab;  // white flare over Brutus' head
    public GameObject rushFlashPrefab;    // red star: the Rage Mode glow and his wind-up flash in Rage

    [Header("Shared")]
    public float walkSpeed = 2.5f;      // Brutus walking in and back
    public float approachGap = 1.5f;    // Brutus stops this far from his target before winding up
    public float strikeGap = 0.6f;      // a lunge ends this far from the target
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
    public float dodgeStep = 0.7f;      // the dog's sidestep on Space
    public float hopHeight = 0.7f;      // the dog's jump on Space (ground waves)
    public float hopTime = 0.4f;
    public float parryShake = 1f;
    public float hitShake = 0.5f;

    [Header("Damage (Courage) and stagger")]
    public int lungePower = 6;
    public int feintPower = 6;
    public int snapPower = 4;           // each bite
    public int thunderPower = 8;
    public int stompPower = 5;
    public int dizzyTurns = 2;          // Ground Stomp hit
    public float parryStagger = 15f;
    public float rageParryStagger = 50f; // parrying him in Rage = big stagger

    [Header("Flash")]
    public float flashHeight = 1.4f;  // above Brutus' feet, scaled with him
    public float flashSize = 0.8f;
    public float flashPopTime = 0.08f;
    public float flashTime = 0.35f;     // pop + fade for a normal flash

    [Header("Feint")]
    public float fakeLunge = 0.3f;      // the fake lunge only goes this far
    public float fakeLungeTime = 0.12f;
    public float feintPause = 0.6f;     // stands still in Idle after the fake
    public float realWindupTime = 0.3f; // second flash before the real lunge

    [Header("Double Snap")]
    public float biteLead = 0.5f;          // flash to first lunge
    public float snapGap = 0.35f;          // first impact to second lunge
    public float secondBiteSpeed = 0.6f;   // second lunge time = lungeTime x this
    public float doubleParryShake = 1.8f;

    [Header("Thunder Bark")]
    public float thunderWindup = 0.8f;
    public float thunderSpeed = 9f;        // shockwave speed along the ground (m/s)
    public float thunderDodgeWindow = 0.25f;
    public float puffEvery = 0.05f;        // a dust puff behind the wave this often

    [Header("Ground Stomp")]
    public float stompWindup = 0.7f;
    public float stompRear = 25f;          // degrees he rears up before the stomp
    public float stompSpeed = 5f;          // the dust ring grows this fast (m/s)
    public float stompDodgeWindow = 0.3f;

    [Header("Rage Mode")]
    public float rageWindup = 0.6f;        // wind-ups take this much of the normal time
    public float rageStrike = 0.75f;       // strikes and waves too
    public float rageWalk = 1.4f;          // walks in faster
    public float rageGlowSize = 2.4f;
    [Range(0f, 1f)]
    public float rageGlowAlpha = 0.45f;
    public float rageLightIntensity = 3f;

    [Header("Sleepy and Blinded")]
    public float sleepyWindup = 1.6f;      // Sleepy wind-ups take this much longer
    [Range(0f, 1f)]
    public float blindMissChance = 0.5f;
    public float missOffset = 1.3f;        // a blind strike lands this far to the side

    enum Outcome { None, Dodge, Parry, TooEarly, Hit }

    static readonly string[] attackNames = { "LUNGE", "FEINT", "DOUBLE SNAP", "THUNDER BARK", "GROUND STOMP" };

    Vector3 brutusHome, brutusScale;
    Quaternion brutusHomeRot;
    bool attacking;
    bool clusterWasOn;
    int nextAttack;
    readonly List<GameObject> spawned = new List<GameObject>();
    GameObject rageGlow;
    Light rageLight;

    // This attack's target, and where Brutus actually aims (a copy, or off to the side when Blinded)
    Transform tgt;
    Animator tgtAnim;
    bool tgtIsMilo;
    Vector3 tgtStart, aim;
    Quaternion tgtStartRot;
    string missReason = "";  // "" = the attack can land

    // Press tracking for the current strike: only the first press counts
    bool listening;
    bool canParry, hopDodge;
    Outcome pressed;
    float impactAt;          // when the current strike lands (infinity during a fake)
    float strikeDodge, strikeParry;

    public bool Busy => attacking;

    // What Scent Sight shows
    public string NextAttackName => attackNames[nextAttack];

    // When the strike he's on lands (infinity when none is coming, or a press was already made),
    // and whether it can be parried. Handy for a timing hint or a test.
    public float StrikeLandsAt => listening && pressed == Outcome.None ? impactAt : float.PositiveInfinity;
    public bool StrikeCanBeParried => canParry;

    void Start()
    {
        brutusHome = brutus.position;
        brutusHomeRot = brutus.rotation;
        brutusScale = brutus.localScale;
        RollNext();
    }

    void Update()
    {
        UpdateRageGlow();

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        // During an attack: F5 cancels, Space / F are the dodge and parry
        if (attacking)
        {
            if (kb.f5Key.wasPressedThisFrame) { Cancel(); return; }
            if (listening && pressed == Outcome.None)
            {
                if (kb.spaceKey.wasPressedThisFrame) OnPress(false);
                else if (canParry && kb.fKey.wasPressedThisFrame) OnPress(true);
            }
            return;
        }

        // Dev keys
        if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)
        {
            if (kb.f10Key.wasPressedThisFrame) Attack(0);
            else if (kb.f11Key.wasPressedThisFrame) Attack(4);
            else if (kb.f12Key.wasPressedThisFrame)
            {
                lab.rageForced = !lab.rageForced;
                lab.resultText.text = "<color=#FF4A3D>DEV:</color> RAGE MODE " + (lab.rageForced ? "ON" : "OFF (back to Hostility)");
            }
            return;
        }
        if (kb.f10Key.wasPressedThisFrame) Attack(1);
        else if (kb.f11Key.wasPressedThisFrame) Attack(2);
        else if (kb.f12Key.wasPressedThisFrame) Attack(3);
    }

    // Brutus's turn from the menu: plays the attack Scent Sight would have shown. False if it can't start.
    public bool TakeTurn()
    {
        return Attack(nextAttack);
    }

    // 0 Lunge, 1 Feint, 2 Double Snap, 3 Thunder Bark, 4 Ground Stomp. Ignored while anything else is playing.
    public bool Attack(int index)
    {
        if (attacking || lab.Busy || (milo != null && milo.Busy)) return false;
        StartCoroutine(PlayTurn(index));
        return true;
    }

    // ---------------------------------------------------------------- flow

    IEnumerator PlayTurn(int index)
    {
        // Menu off while he acts
        attacking = true;
        menu.enabled = false;
        clusterWasOn = menu.commandCluster.activeSelf;
        menu.commandCluster.SetActive(false);
        lab.prompt.text = "";
        lab.resultText.text = "";

        // Who he goes for: Milo when Milo body-blocks, otherwise Shebu
        tgtIsMilo = milo != null && milo.BodyBlocking;
        tgt = tgtIsMilo ? milo.milo : shebu;
        tgtAnim = tgtIsMilo ? milo.miloAnim : shebuAnim;
        tgtStart = tgt.position;
        tgtStartRot = tgt.rotation;

        if (lab.offBalance) yield return Stumble();
        else if (lab.brutusStatus.Has(LabStatus.Charmed)) yield return CharmedSkip();
        else
        {
            // A Shebu copy takes the hit, or (Blinded) he may miss outright
            bool decoy = !tgtIsMilo && lab.shebuStatus.Has(LabStatus.Decoy);
            bool blindMiss = !decoy && lab.brutusStatus.Has(LabStatus.Blinded) && Random.value < blindMissChance;
            missReason = decoy ? "HIT A COPY!" : blindMiss ? "MISSED! (BLINDED)" : "";
            aim = decoy ? lab.DecoySpot : tgtStart;
            if (blindMiss) aim += Vector3.Cross(Vector3.up, Flat(tgtStart - brutus.position).normalized) * missOffset;

            lab.resultText.text = Title(index);
            yield return RunAttack(index);
            if (decoy) lab.UseDecoy();
        }

        // Result stays up, then everyone goes back to their spot
        yield return new WaitForSeconds(resultHold);
        lab.prompt.text = "";
        Play(tgtAnim, "Idle", 0.2f);
        tgt.SetPositionAndRotation(tgtStart, tgtStartRot);
        yield return WalkBack();

        // His turn is over: statuses count down, and he plans his next attack
        lab.EndBrutusTurn();
        RollNext();
        Finish();
    }

    IEnumerator RunAttack(int index)
    {
        switch (index)
        {
            case 0: yield return Lunge(); break;
            case 1: yield return Feint(); break;
            case 2: yield return DoubleSnap(); break;
            case 3: yield return ThunderBark(); break;
            case 4: yield return GroundStomp(); break;
        }
    }

    // "BRUTUS: FEINT  SLEEPY  RAGE" at the top while he attacks
    string Title(int index)
    {
        string s = "<color=#FF5050>BRUTUS:</color> " + attackNames[index];
        if (tgtIsMilo) s += "  at MILO";
        if (lab.Rage) s += "  <color=#FF4A3D>RAGE: faster</color>";
        if (lab.brutusStatus.Has(LabStatus.Sleepy)) s += "  SLEEPY: slow wind-up";
        if (lab.brutusStatus.Has(LabStatus.Blinded)) s += "  BLINDED";
        return s;
    }

    void RollNext()
    {
        nextAttack = Random.Range(0, attackNames.Length);
    }

    void Finish()
    {
        listening = false;
        attacking = false;
        Time.timeScale = 1f;
        foreach (GameObject go in spawned) if (go != null) Destroy(go);
        spawned.Clear();
        menu.commandCluster.SetActive(clusterWasOn);
        menu.enabled = true;
    }

    void Cancel()
    {
        StopAllCoroutines();
        brutus.localScale = brutusScale;
        Finish();
        lab.ResetLab();
    }

    // Off balance: he stumbles, loses the turn, and finds his feet
    IEnumerator Stumble()
    {
        Play(brutusAnim, "Stagger", 0.05f);
        lab.prompt.text = "OFF BALANCE!";
        lab.resultText.text = "<color=#FF5050>BRUTUS</color> stumbles and loses his turn";
        Spawn(lab.dustRingPrefab, brutus.position + Vector3.up * 0.05f, Quaternion.identity);
        yield return new WaitForSeconds(1.2f);
        lab.RecoverBalance();
    }

    // Charmed: hearts, a little bow, and no attack
    IEnumerator CharmedSkip()
    {
        lab.brutusStatus.Remove(LabStatus.Charmed);
        Play(brutusAnim, "Respect", 0.2f);
        lab.prompt.text = "CHARMED!";
        lab.resultText.text = "<color=#FF5050>BRUTUS</color> is charmed and skips his turn";
        StartCoroutine(lab.FloatUp(lab.heartPrefab, brutus.position + Vector3.up * 2f, 0.6f, 1f, 1.5f));
        yield return new WaitForSeconds(1.4f);
    }

    // Wind-ups: Sleepy makes them slower, Rage faster. Strikes: Rage makes them faster.
    float Windup(float time)
    {
        if (lab.brutusStatus.Has(LabStatus.Sleepy)) time *= sleepyWindup;
        if (lab.Rage) time *= rageWindup;
        return time;
    }

    float Strike(float time)
    {
        return lab.Rage ? time * rageStrike : time;
    }

    // Starts listening for the strike that lands at 'impact' (use infinity for a fake).
    // Ground waves can't be parried, and Space jumps over them instead of stepping aside.
    void Listen(float impact, float dodge, float parry, bool parryOk = true, bool hop = false)
    {
        listening = true;
        pressed = Outcome.None;
        impactAt = impact;
        strikeDodge = dodge;
        strikeParry = parry;
        canParry = parryOk;
        hopDodge = hop;
    }

    // First press of a strike: react now, judge it against the impact time
    void OnPress(bool parry)
    {
        float rel = Time.time - impactAt; // negative = before impact
        if (parry)
        {
            pressed = rel >= -strikeParry && rel <= lateGrace ? Outcome.Parry : Outcome.TooEarly;
            Play(tgtAnim, "Parry", 0.05f);
        }
        else
        {
            pressed = rel >= -strikeDodge && rel <= lateGrace ? Outcome.Dodge : Outcome.TooEarly;
            Play(tgtAnim, "Dodge", 0.05f);
            StartCoroutine(hopDodge ? Hop() : Sidestep());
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

    // ---------------------------------------------------------------- LUNGE
    // Walk in, one flash, one lunge.
    IEnumerator Lunge()
    {
        yield return WalkIn();
        float wind = Windup(windupTime), strike = Strike(lungeTime);
        Listen(Time.time + wind + strike, dodgeWindow, parryWindow);
        Flash(WindupPrefab, flashSize, flashTime);
        yield return WindUp(wind);
        yield return LungeMove(strike);

        Outcome result = Outcome.None;
        yield return Judge(r => result = r);
        Resolve(result, true, parryShake, lungePower);
    }

    // ---------------------------------------------------------------- FEINT
    // Wind-up, a short fake lunge, a still pause, then the real flash and lunge.
    IEnumerator Feint()
    {
        yield return WalkIn();

        Listen(float.PositiveInfinity, dodgeWindow, parryWindow); // any press before the real strike is too early
        Flash(WindupPrefab, flashSize, flashTime);
        yield return WindUp(Windup(windupTime));

        Play(brutusAnim, "Lunge", 0.05f);
        yield return Move(brutus, brutus.position + Forward * fakeLunge, fakeLungeTime);
        Play(brutusAnim, "Idle", 0.1f);
        yield return new WaitForSeconds(Windup(feintPause));

        // Real strike: timing is fixed from here
        bool early = pressed == Outcome.TooEarly;
        float wind = Windup(realWindupTime), strike = Strike(lungeTime);
        impactAt = Time.time + wind + strike;
        Flash(WindupPrefab, flashSize, flashTime);
        yield return WindUp(wind);
        yield return LungeMove(strike);

        Outcome result = Outcome.None;
        if (early) { listening = false; result = Outcome.TooEarly; }
        else yield return Judge(r => result = r);
        Resolve(result, true, parryShake, feintPower);
    }

    // ---------------------------------------------------------------- DOUBLE SNAP
    // Two bites: the first after a flash, the second fast with no flash.
    IEnumerator DoubleSnap()
    {
        yield return WalkIn();
        Vector3 start = brutus.position;

        // Bite 1
        float lead = Windup(biteLead), strike = Strike(lungeTime);
        Listen(Time.time + lead + strike, dodgeWindow, parryWindow);
        Flash(WindupPrefab, flashSize, flashTime);
        yield return WindUp(lead);
        yield return LungeMove(strike);
        Outcome first = Outcome.None;
        yield return Judge(r => first = r);
        Resolve(first, false, parryShake, snapPower); // no stagger anim yet, the second bite is coming

        // Bite 2: pull back during the gap, then a faster lunge
        float second = strike * secondBiteSpeed;
        Listen(Time.time + snapGap + second, dodgeWindow, parryWindow);
        Play(brutusAnim, "Idle", 0.08f);
        yield return Move(brutus, start, snapGap, false);
        yield return LungeMove(second);
        Outcome secondResult = Outcome.None;
        yield return Judge(r => secondResult = r);

        bool bothParried = first == Outcome.Parry && secondResult == Outcome.Parry;
        Resolve(secondResult, true, bothParried ? doubleParryShake : parryShake, snapPower);
        if (missReason == "")
        {
            int avoided = (Avoided(first) ? 1 : 0) + (Avoided(secondResult) ? 1 : 0);
            lab.prompt.text = Label(secondResult) + "  " + avoided + "/2";
        }
    }

    // ---------------------------------------------------------------- THUNDER BARK
    // From his spot: a big bark, and a shockwave runs along the ground at the target.
    // Jump it with Space as it arrives. It can't be parried.
    IEnumerator ThunderBark()
    {
        yield return TurnTo(brutus, Quaternion.LookRotation(Forward), 0.15f);
        float wind = Windup(thunderWindup);
        Play(brutusAnim, "Idle_Angry", 0.1f);
        Flash(WindupPrefab, flashSize * 1.3f, wind);
        yield return WindUp(wind);

        // The bark: a ring bursts at his mouth and the camera kicks
        Play(brutusAnim, "Lunge", 0.03f);
        Shake(0.6f);
        Vector3 mouth = brutus.position + Forward * 0.9f + Vector3.up * 0.9f;
        GameObject burst = Spawn(lab.barkRingPrefab, mouth, Quaternion.LookRotation(Forward));
        burst.transform.localScale = Vector3.one * 1.6f;
        AbilityLab.SetLineColor(burst.GetComponent<LineRenderer>(), new Color(1f, 0.85f, 0.4f));
        Destroy(burst, 0.25f);

        // The shockwave: a standing ring that rolls along the ground, kicking up dust
        Vector3 start = Flat(brutus.position + Forward * 0.9f) + Vector3.up * brutus.position.y;
        Vector3 end = Flat(aim) + Vector3.up * brutus.position.y;
        float travel = Strike(Vector3.Distance(start, end) / thunderSpeed);
        Listen(Time.time + travel, thunderDodgeWindow, 0f, false, true);
        lab.prompt.text = "SPACE!";
        GameObject wave = Spawn(lab.barkRingPrefab, start + Vector3.up * 0.45f, Quaternion.LookRotation(end - start));
        AbilityLab.SetLineColor(wave.GetComponent<LineRenderer>(), new Color(1f, 0.85f, 0.4f));
        float nextPuff = 0f;
        for (float t = 0f; t < travel; t += Time.deltaTime)
        {
            Vector3 ground = Vector3.Lerp(start, end, t / travel);
            wave.transform.position = ground + Vector3.up * 0.45f;
            wave.transform.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(t * 40f));
            if (t >= nextPuff)
            {
                Spawn(lab.dustRingPrefab, ground + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 0.5f;
                nextPuff += puffEvery;
            }
            yield return null;
        }
        Destroy(wave);
        Spawn(lab.dustRingPrefab, end + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 1.3f;

        Outcome result = Outcome.None;
        yield return Judge(r => result = r);
        Resolve(result, false, 0f, thunderPower);
        Play(brutusAnim, "Idle", 0.2f);
    }

    // ---------------------------------------------------------------- GROUND STOMP
    // He rears up and stomps: a ring of dust spreads across the ground.
    // Jump it with Space as it arrives, or the dog is hit and Dizzy. It can't be parried.
    IEnumerator GroundStomp()
    {
        yield return TurnTo(brutus, Quaternion.LookRotation(Forward), 0.15f);
        float wind = Windup(stompWindup);
        Flash(WindupPrefab, flashSize, wind);

        // Rears up on his back legs...
        Quaternion face = brutus.rotation;
        for (float t = 0f; t < wind; t += Time.deltaTime)
        {
            brutus.rotation = face * Quaternion.Euler(-stompRear * Mathf.Sin(t / wind * Mathf.PI * 0.5f), 0f, 0f);
            yield return null;
        }
        // ...and slams down
        Quaternion top = brutus.rotation;
        for (float t = 0f; t < 0.08f; t += Time.deltaTime)
        {
            brutus.rotation = Quaternion.Slerp(top, face, t / 0.08f);
            yield return null;
        }
        brutus.rotation = face;
        Play(brutusAnim, "Lunge", 0.03f);
        Shake(1f);
        Spawn(lab.dustRingPrefab, brutus.position + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 1.6f;

        // The ring spreads; it reaches the target after 'travel' seconds (a blind stomp falls short)
        Vector3 centre = brutus.position;
        float dist = Flat(aim - centre).magnitude;
        float travel = Strike(dist / stompSpeed);
        bool fallsShort = missReason.StartsWith("MISSED"); // blind: the ring dies out before it reaches anyone
        StartCoroutine(StompRing(centre, fallsShort ? dist * 0.6f : dist * 1.4f, travel / dist));
        Listen(Time.time + travel, stompDodgeWindow, 0f, false, true);
        lab.prompt.text = "SPACE!";
        yield return new WaitForSeconds(travel);

        Outcome result = Outcome.None;
        yield return Judge(r => result = r);
        bool hurt = Resolve(result, false, 0f, stompPower);
        if (hurt)
        {
            lab.StatusOf(tgtIsMilo).Add(LabStatus.Dizzy, dizzyTurns, true);
            lab.resultText.text += "  <color=#FFB627>DIZZY " + dizzyTurns + "</color>";
        }
        Play(brutusAnim, "Idle", 0.2f);
    }

    // A flat bark ring on the ground that grows out to 'maxRadius', with dust puffs on its edge
    IEnumerator StompRing(Vector3 centre, float maxRadius, float secondsPerMetre)
    {
        GameObject ring = Spawn(lab.barkRingPrefab, centre + Vector3.up * 0.08f, Quaternion.Euler(90f, 0f, 0f));
        LineRenderer line = ring.GetComponent<LineRenderer>();
        Color dust = new Color(0.85f, 0.75f, 0.6f);
        float time = maxRadius * secondsPerMetre;
        float nextPuff = 0f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float radius = t / secondsPerMetre;
            ring.transform.localScale = Vector3.one * (radius / 0.5f); // the prefab's circle is 0.5 m across its radius
            dust.a = 1f - Mathf.Clamp01((t / time - 0.7f) / 0.3f);
            AbilityLab.SetLineColor(line, dust);
            if (t >= nextPuff)
            {
                float a = Random.value * Mathf.PI * 2f;
                Spawn(lab.dustRingPrefab, centre + new Vector3(Mathf.Cos(a), 0.05f, Mathf.Sin(a)) * radius, Quaternion.identity).transform.localScale = Vector3.one * 0.6f;
                nextPuff += 0.07f;
            }
            yield return null;
        }
        Destroy(ring);
    }

    // ---------------------------------------------------------------- RAGE MODE
    // At low Hostility (or Shift+F12) he glows red: a red star behind him and a red light on him.
    void UpdateRageGlow()
    {
        bool on = lab.Rage;
        if (on && rageGlow == null)
        {
            rageGlow = Instantiate(rushFlashPrefab);
            rageGlow.name = "RageGlow";
            GameObject lightObj = new GameObject("RageLight");
            lightObj.transform.SetParent(rageGlow.transform, false);
            rageLight = lightObj.AddComponent<Light>();
            rageLight.type = LightType.Point;
            rageLight.color = new Color(1f, 0.2f, 0.1f);
            rageLight.range = 4f;
        }
        else if (!on && rageGlow != null)
        {
            Destroy(rageGlow);
            rageGlow = null;
        }
        if (rageGlow == null) return;

        // Sits just behind him (as seen from the camera) and throbs
        Transform view = lab.view != null ? lab.view : Camera.main.transform;
        Vector3 centre = brutus.position + Vector3.up * lab.brutusMid;
        Vector3 back = (centre - view.position).normalized;
        float throb = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
        rageGlow.transform.SetPositionAndRotation(centre + back * 0.8f, Quaternion.LookRotation(back));
        rageGlow.transform.localScale = Vector3.one * rageGlowSize * (0.9f + 0.2f * throb);
        SpriteRenderer sprite = rageGlow.GetComponentInChildren<SpriteRenderer>();
        Color c = sprite.color;
        sprite.color = new Color(c.r, c.g, c.b, rageGlowAlpha * (0.7f + 0.3f * throb));
        rageLight.transform.position = centre - back * 0.8f; // in front of him, so it lights him red
        rageLight.intensity = rageLightIntensity * (0.7f + 0.3f * throb);
    }

    // ---------------------------------------------------------------- pieces

    // In Rage his wind-up flash is the red star
    GameObject WindupPrefab => lab.Rage ? rushFlashPrefab : windupFlashPrefab;

    Vector3 Forward => Flat(aim - brutus.position).normalized;

    Vector3 StrikePoint()
    {
        return aim - Flat(aim - brutus.position).normalized * strikeGap;
    }

    IEnumerator WalkIn()
    {
        Vector3 target = aim - Forward * approachGap;
        float speed = lab.Rage ? walkSpeed * rageWalk : walkSpeed;
        Play(brutusAnim, "Walking", 0.15f);
        yield return Move(brutus, target, Vector3.Distance(brutus.position, target) / speed);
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

    // Rears back and shifts away from the target, ready to spring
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

    IEnumerator LungeMove(float time)
    {
        Play(brutusAnim, "Lunge", 0.03f);
        yield return Move(brutus, StrikePoint(), time);
    }

    // Shows a strike's result and deals the damage. Returns true if the target was hurt.
    // Parry: stagger on Brutus (big in Rage), plus the Stagger animation when 'stagger' is set.
    bool Resolve(Outcome result, bool stagger, float shakeOnParry, int power)
    {
        // The strike went into a copy, or wide because he's Blinded
        if (missReason != "")
        {
            lab.prompt.text = missReason;
            Spawn(lab.dustRingPrefab, aim + Vector3.up * 0.2f, Quaternion.identity);
            return false;
        }

        switch (result)
        {
            case Outcome.Parry:
                bool big = lab.Rage;
                lab.prompt.text = big ? "BIG STAGGER!" : "PARRY!";
                if (stagger || big) Play(brutusAnim, "Stagger", 0.05f);
                Spark();
                if (big) StartCoroutine(HitStop());
                Shake(big ? shakeOnParry * 1.6f : shakeOnParry);
                lab.resultText.text = "<color=#7CFC00>PARRY</color>" + lab.StaggerBrutus(big ? rageParryStagger : parryStagger);
                return false;
            case Outcome.Dodge:
                lab.prompt.text = "DODGE!";
                return false;
            default:
                Hurt(power, Label(result));
                return true;
        }
    }

    // The hit lands. Iron Fur blocks (and maybe reflects), a Braced Milo halves it, Dizzy makes it worse.
    void Hurt(int power, string label)
    {
        LabStatuses status = lab.StatusOf(tgtIsMilo);
        string extra = "";
        if (status.Has(LabStatus.Braced))
        {
            status.Remove(LabStatus.Braced);
            if (!tgtIsMilo && lab.ironFurReflects)
            {
                extra = "  IRON FUR BLOCKS AND REFLECTS" + lab.HitBrutus(null, power * 0.5f, power * 2f);
                power = 0;
                Spark();
            }
            else
            {
                power = Mathf.CeilToInt(power * 0.5f);
                extra = tgtIsMilo ? "  BRACED: HALVED" : "  IRON FUR: HALVED";
            }
        }
        if (status.Has(LabStatus.Dizzy) && power > 0) extra += "  (DIZZY: x" + lab.dizzyBonus + ")";

        int lost = power > 0 ? lab.HurtDog(tgtIsMilo, power) : 0;
        if (lost > 0)
        {
            Play(tgtAnim, "Hurt", 0.05f);
            Shake(hitShake);
        }
        lab.prompt.text = lost > 0 ? label : "BLOCKED!";
        string who = tgtIsMilo ? "MILO" : "SHEBU";
        lab.resultText.text = (lost > 0 ? who + " -" + lost + " COURAGE" : who + " takes no damage") + extra;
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

    // Space on a strike: a quick step to the side and back
    IEnumerator Sidestep()
    {
        Vector3 home = tgtStart;
        Vector3 side = home + tgt.right * dodgeStep;
        yield return Move(tgt, side, 0.12f, false);
        yield return new WaitForSeconds(0.3f);
        yield return Move(tgt, home, 0.2f, false);
    }

    // Space on a ground wave: a jump straight up
    IEnumerator Hop()
    {
        Vector3 home = tgtStart;
        for (float t = 0f; t < hopTime; t += Time.deltaTime)
        {
            float u = t / hopTime;
            tgt.position = home + Vector3.up * (4f * hopHeight * u * (1f - u));
            yield return null;
        }
        tgt.position = home;
    }

    void Spark()
    {
        Vector3 pos = Vector3.Lerp(brutus.position, tgt.position, 0.5f) + Vector3.up * lab.brutusMid;
        Spawn(lab.hitSparkPrefab, pos, Quaternion.identity);
    }

    void Shake(float force)
    {
        lab.Shake(force);
    }

    IEnumerator HitStop()
    {
        Time.timeScale = lab.hitStopScale;
        yield return new WaitForSecondsRealtime(lab.hitStopTime);
        Time.timeScale = 1f;
    }

    GameObject Spawn(GameObject prefab, Vector3 pos, Quaternion rot)
    {
        GameObject go = Instantiate(prefab, pos, rot);
        spawned.Add(go);
        return go;
    }

    // Pops a sprite over Brutus' head, keeps it facing the camera, then fades it
    void Flash(GameObject prefab, float size, float time)
    {
        GameObject go = Spawn(prefab, brutus.position, Quaternion.identity);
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
