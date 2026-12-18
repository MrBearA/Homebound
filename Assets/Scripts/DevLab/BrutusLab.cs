using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only: Brutus's turn. He attacks a dog so the dodge / parry timing can be tested.
// LabMenu gives him a turn after the party (TakeTurn); the dev keys start an attack directly.
// Hidden dev keys: F10 Feint, F11 Double Snap, F12 Thunder Bark,
// Shift+F10 Lunge, Shift+F11 Ground Stomp, Shift+F12 Rage Mode on / off,
// Ctrl+5 Crushing Pounce, Ctrl+6 Scruff Shake, Ctrl+7 Brick Wall, Ctrl+8 Stampede (Rage only).
// Alt+1-8: the Body Set test attacks (Hukay Tira, Bakod Bagsak, Habol Ikot, Tahol Bomba,
// Higa Hulog, Hila Tali, Upo Bigat, Ugong Tapak), see BrutusLab.BodySet.
// Space dodges, F parries, A/D mashes free of Scruff Shake. F5 during an attack cancels it and resets the lab.
// Every attack starts with a red "!" over his head (the red star in Rage).
// He crouches (squash) to wind up and stretches into a lunge. His hits use the lab's shared hit feel on the dog:
// hit-stop, knockback with a dust puff, a red flash and a red damage number.
// A parry in the last part of the window is PERFECT (slow-mo, a bright spark). Parry every strike of an attack
// and the dog counters (Shebu bites, Milo headbutts).
// Statuses change his turn: Off balance or Charmed = he skips it, Sleepy = slower wind-ups,
// Blinded = half his attacks miss, a Shebu copy (Afterimage) takes the hit, Body Block = he must hit Milo.
public partial class BrutusLab : MonoBehaviour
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
    public GameObject windupFlashPrefab;  // red "!" over Brutus' head (a sprite or a TextMeshPro child)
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

    [Header("Damage (Courage) and stagger")]
    public int lungePower = 6;
    public int feintPower = 6;
    public int snapPower = 4;           // each bite
    public int thunderPower = 8;
    public int stompPower = 5;
    public int dizzyTurns = 2;          // Ground Stomp hit
    public float parryStagger = 15f;
    public float rageParryStagger = 50f; // parrying him in Rage = big stagger

    [Header("Hit feel")]
    public float squashAmount = 0.15f;     // wind-up crouch: this much lower, half as much wider
    public float stretchAmount = 0.18f;    // lunge: this much longer along his facing
    public float weightPerPower = 0.09f;   // hit feel on the dog: power 6 = 0.54 (0 light .. 1 finisher)
    public float hitDustSize = 0.7f;       // dust puff where the dog is knocked back

    [Header("Perfect parry and counter")]
    public float perfectParryWindow = 0.04f; // seconds before impact (the last part of the parry window)
    public float perfectSlowScale = 0.2f;
    public float perfectSlowTime = 0.35f;    // real seconds of slow-mo
    public float perfectSparkSize = 2.6f;
    public float perfectStaggerBonus = 1.5f; // stagger from a perfect parry, times this
    public float counterDashTime = 0.15f;
    public float counterDrop = 4f;
    public float counterStagger = 20f;
    public float counterWeight = 0.8f;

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

    [Header("Crushing Pounce")]
    public float pounceLead = 0.35f;       // a still, angry beat after the "!" before the jump clip starts
    public int pouncePower = 7;
    public float pounceRingDelay = 0.3f;   // landing to the ground ring
    public float pounceRingTime = 0.45f;   // the ring reaches the target this long after it starts
    public int pounceRingPower = 3;

    [Header("Scruff Shake")]
    public int scruffShakes = 3;
    public float scruffShakeTime = 0.45f;  // one shake, side to side
    public int scruffShakePower = 2;       // Courage lost per shake
    public int scruffEscapeMashes = 8;     // A/D presses to wriggle free
    public float scruffTossTime = 0.45f;

    [Header("Brick Wall")]
    public float wallStanceTime = 1f;

    [Header("Stampede (Rage only)")]
    public int stampedeCharges = 3;
    public float stampedeWindup = 0.5f;    // first charge; each next one is quicker
    public float stampedeChargeTime = 0.4f;
    public float stampedeSpeedUp = 0.75f;  // each charge's wind-up and run take this much of the last
    public float stampedeRunUp = 3f;       // he backs off this far between charges
    public int stampedePower = 5;
    public float stampedeShake = 0.6f;     // grows with each charge

    [Header("Attack clips (DEV_ clips, 24 fps)")]
    public float clipFps = 24f;
    public float clipContactGap = 1.45f;   // root to root when his nose meets the dog's
    public int pounceHitFrame = 19;        // the frame each hit lands on...
    public float pounceReach = 0.48f;      // ...and how far the clip carries him forward by then (m)
    public int scruffGrabFrame = 10;
    public float scruffReach = 0.22f;
    public float scruffHang = 0.35f;       // the caught dog hangs this far below his snout
    public int rearUpHitFrame = 17;        // Ground Stomp: the front paws come down
    public float rearUpReach = 0.12f;
    public float chargeReach = 0.12f;      // Stampede: the Charge loop runs this far ahead of his root
    public float clipFade = 0.05f;

    [HideInInspector] public int[] turnPool;   // ★ NEW when set (LabMenu's clip test), his turn only picks from these attacks

    enum Outcome { None, Dodge, Parry, TooEarly, Hit }

    static readonly string[] attackNames =
    {
        "LUNGE", "FEINT", "DOUBLE SNAP", "THUNDER BARK", "GROUND STOMP",
        "CRUSHING POUNCE", "SCRUFF SHAKE", "BRICK WALL", "STAMPEDE",
        "HUKAY TIRA", "BAKOD BAGSAK", "HABOL IKOT", "TAHOL BOMBA",          // 9-16: the Body Set test attacks
        "HIGA HULOG", "HILA TALI", "UPO BIGAT", "UGONG TAPAK",
        "CHEST PUFF",                                                     // 17: Dog Language, the Proud tell
    };
    const int BrickWall = 7, Stampede = 8;

    Vector3 brutusHome, brutusScale;
    Quaternion brutusHomeRot;
    bool attacking;
    bool clusterWasOn;
    int nextAttack;
    readonly List<GameObject> spawned = new List<GameObject>();
    GameObject rageGlow;
    Light rageLight;
    GameObject wallRing;     // shown at his feet while his Brick Wall is up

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
    Coroutine dodgeMove;     // the sidestep or hop a Space press started
    bool perfectPress;       // the parry came in the last part of the window

    // Counter check for the whole attack: parryable strikes, how many were parried, and any hit taken
    int parryable, parried;
    bool tookHit;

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
        UpdateWall();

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

        // Dev keys (Alt+1-8: the Body Set test attacks, Alt+9: Chest Puff)
        if (lab.loopOn) return;   // ★ NEW none in the Battle Loop (his turn there is the Guard Rush)
        if (DogLanguageKeys(kb)) return;
        if (BodyAttackKeys(kb)) return;
        if (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed)
        {
            if (kb.digit5Key.wasPressedThisFrame) Attack(5);
            else if (kb.digit6Key.wasPressedThisFrame) Attack(6);
            else if (kb.digit7Key.wasPressedThisFrame) Attack(7);
            else if (kb.digit8Key.wasPressedThisFrame)
            {
                if (lab.Rage) Attack(Stampede);
                else lab.resultText.text = "<color=#FF4A3D>STAMPEDE</color> needs Rage Mode (Shift+F12)";
            }
            return;
        }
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
        if (turnPool != null && turnPool.Length > 0 && System.Array.IndexOf(turnPool, nextAttack) < 0) RollNext();   // ★ NEW planned before the pool was set
        if (RageOnly(nextAttack) && !lab.Rage) RollNext(); // Rage ended since he planned it
        else if (nextAttack == ChestPuff && !lab.IsProud && !puffQueued) RollNext(); // no longer Proud
        return Attack(nextAttack);
    }

    // 0 Lunge, 1 Feint, 2 Double Snap, 3 Thunder Bark, 4 Ground Stomp,
    // 5 Crushing Pounce, 6 Scruff Shake, 7 Brick Wall, 8 Stampede. Ignored while anything else is playing.
    public bool Attack(int index)
    {
        if (attacking || lab.Busy || (milo != null && milo.Busy) || (lab.pip != null && lab.pip.Busy)) return false;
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
        else if (BodySetSkip()) yield return BodySetTurn();   // Drowsy, chasing Pip, or the party's dome
        else
        {
            // A Shebu copy takes the hit, or (Blinded) he may miss outright
            // (Brick Wall attacks no one, so it can't be fooled or miss)
            bool strikes = index != BrickWall;
            bool decoy = strikes && !tgtIsMilo && lab.shebuStatus.Has(LabStatus.Decoy);
            bool blindMiss = strikes && !decoy && lab.brutusStatus.Has(LabStatus.Blinded) && Random.value < blindMissChance;
            missReason = decoy ? "HIT A COPY!" : blindMiss ? "MISSED! (BLINDED)" : "";
            aim = decoy ? lab.DecoySpot : tgtStart;
            if (blindMiss) aim += Vector3.Cross(Vector3.up, Flat(tgtStart - brutus.position).normalized) * missOffset;

            lab.resultText.text = Title(index);
            parryable = parried = 0;
            tookHit = false;
            if (lab.brutusStatus.Has(LabStatus.Turned)) yield return TurnedAround();
            if (lab.brutusPause > 0f) yield return Hesitate();                       // Curve Walk vs Proud
            if (lab.brutusStatus.Has(LabStatus.WindupCancelled)) yield return BowBack(); // Play Bow
            else
            {
                yield return RunAttack(index);
                if (decoy) lab.UseDecoy();
                else if (missReason == "" && parryable > 0 && parried == parryable && !tookHit) yield return Counter();
            }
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
            case 5: yield return CrushingPounce(); break;
            case 6: yield return ScruffShake(); break;
            case 7: yield return BrickWallStance(); break;
            case 8: yield return StampedeCharges(); break;
            case ChestPuff: yield return ChestPuffAttack(); break;
            default: yield return BodyAttack(index); break;
        }
    }

    // "BRUTUS: FEINT  SLEEPY  RAGE" at the top while he attacks
    string Title(int index)
    {
        string s = "<color=#FF5050>BRUTUS:</color> " + attackNames[index];
        if (tgtIsMilo) s += "  at MILO";
        if (lab.Rage) s += "  <color=#FF4A3D>RAGE: faster</color>";
        if (lab.brutusStatus.Has(LabStatus.Sleepy)) s += "  SLEEPY: slow wind-up";
        if (lab.brutusStatus.Has(LabStatus.SlowedWindup)) s += "  TURNED AWAY FROM: slow wind-up";
        if (lab.brutusStatus.Has(LabStatus.Blinded)) s += "  BLINDED";
        return s;
    }

    // Stampede, Bakod Bagsak and Upo Bigat are only in the draw while he's in Rage
    // Chest Puff is the Proud tell: only drawn while he's Proud, and then often (chestPuffChance)
    void RollNext()
    {
        puffQueued = false;
        if (turnPool != null && turnPool.Length > 0)   // ★ NEW clip test: only the pool (Rage-only ones need Rage)
        {
            for (int tries = 0; tries < 20; tries++)
            {
                nextAttack = turnPool[Random.Range(0, turnPool.Length)];
                if (!RageOnly(nextAttack) || lab.Rage) return;
            }
            nextAttack = 5;   // Crushing Pounce
            return;
        }
        if (lab.IsProud && Random.value < chestPuffChance) { nextAttack = ChestPuff; return; }
        do nextAttack = Random.Range(0, attackNames.Length);
        while ((RageOnly(nextAttack) && !lab.Rage) || nextAttack == ChestPuff);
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
        brutusAnim.speed = 1f;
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
        if (lab.brutusStatus.Has(LabStatus.Turned)) time *= turnedWindup;
        if (lab.brutusStatus.Has(LabStatus.SlowedWindup)) time *= lab.windupSlow;   // Turn Away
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
        perfectPress = false;
    }

    // First press of a strike: react now, judge it against the impact time
    void OnPress(bool parry)
    {
        float rel = Time.time - impactAt; // negative = before impact
        if (parry)
        {
            pressed = rel >= -strikeParry && rel <= lateGrace ? Outcome.Parry : Outcome.TooEarly;
            perfectPress = pressed == Outcome.Parry && rel >= -perfectParryWindow;
            Play(tgtAnim, "Parry", 0.05f);
        }
        else
        {
            pressed = rel >= -strikeDodge && rel <= lateGrace ? Outcome.Dodge : Outcome.TooEarly;
            Play(tgtAnim, "Dodge", 0.05f);
            dodgeMove = StartCoroutine(hopDodge ? Hop() : backDodge ? BackStep() : Sidestep());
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
        Stretch(0.5f);
        yield return Move(brutus, brutus.position + Forward * fakeLunge, fakeLungeTime);
        ResetScale();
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
        Stretch(0.6f);   // the bark throws him forward

        // The bark: a ring bursts at his mouth and the camera kicks
        Play(brutusAnim, "Lunge", 0.03f);
        Shake(0.6f);
        StartCoroutine(SettleScale(0.2f));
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
        float wind = Windup(rearUpHitFrame / clipFps);
        Flash(WindupPrefab, flashSize, wind);

        // Rears up on his back legs and slams down (the RearUp clip)
        yield return ClipTo("RearUp", rearUpHitFrame, wind, brutus.position);
        Shake(1f);
        Vector3 centre = brutus.position + Forward * rearUpReach;   // where the front paws land
        Spawn(lab.dustRingPrefab, centre + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 1.6f;

        // The ring spreads; it reaches the target after 'travel' seconds (a blind stomp falls short)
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

    // ---------------------------------------------------------------- CRUSHING POUNCE
    // A big jump that lands on the target: dodge or parry the landing.
    // The landing then sends a ring out along the ground: jump it with Space, or the dog is hit and Dizzy.
    IEnumerator CrushingPounce()
    {
        yield return TurnTo(brutus, Quaternion.LookRotation(Forward), 0.15f);
        float lead = Windup(pounceLead), air = Strike(pounceHitFrame / clipFps);
        Listen(Time.time + lead + air, dodgeWindow, parryWindow);
        Flash(WindupPrefab, flashSize, flashTime);
        Play(brutusAnim, "Idle_Angry", 0.1f);
        yield return new WaitForSeconds(lead);

        // The jump (the Pounce clip), carried across the gap so he lands just in front of the target
        yield return ClipTo("Pounce", pounceHitFrame, air, ClipSpot(pounceReach));
        Shake(1.2f);
        Spawn(lab.dustRingPrefab, brutus.position + Forward * pounceReach + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 1.4f;

        Outcome landing = Outcome.None;
        yield return Judge(r => landing = r);
        Resolve(landing, true, parryShake, pouncePower);
        string first = lab.resultText.text;

        // The shock of the landing runs out along the ground
        yield return new WaitForSeconds(pounceRingDelay);
        Vector3 centre = brutus.position + Forward * pounceReach;
        float dist = Mathf.Max(0.3f, Flat(aim - centre).magnitude);
        float travel = Strike(pounceRingTime);
        bool fallsShort = missReason.StartsWith("MISSED");
        StartCoroutine(StompRing(centre, fallsShort ? dist * 0.6f : dist * 1.8f, travel / dist));
        Listen(Time.time + travel, stompDodgeWindow, 0f, false, true);
        lab.prompt.text = "SPACE!";
        yield return new WaitForSeconds(travel);

        Outcome ring = Outcome.None;
        yield return Judge(r => ring = r);
        bool hurt = Resolve(ring, false, 0f, pounceRingPower);
        if (hurt)
        {
            lab.StatusOf(tgtIsMilo).Add(LabStatus.Dizzy, dizzyTurns, true);
            lab.resultText.text += "  <color=#FFB627>DIZZY " + dizzyTurns + "</color>";
        }
        if (missReason == "") lab.resultText.text = "LANDING: " + first + "   RING: " + lab.resultText.text;
        Play(brutusAnim, "Idle", 0.2f);
    }

    // ---------------------------------------------------------------- SCRUFF SHAKE
    // A lunging bite (dodge or parry). If it lands he lifts the dog by the scruff and shakes it:
    // a small Courage hit per shake, then he tosses it back. Mash A/D to wriggle free early.
    IEnumerator ScruffShake()
    {
        yield return WalkIn();
        float wind = Windup(windupTime), strike = Strike(scruffGrabFrame / clipFps);
        Listen(Time.time + wind + strike, dodgeWindow, parryWindow);
        Flash(WindupPrefab, flashSize, flashTime);
        Play(brutusAnim, "Idle_Angry", 0.1f);
        yield return new WaitForSeconds(wind);
        yield return ClipTo("ScruffShake", scruffGrabFrame, strike, ClipSpot(scruffReach));

        Outcome result = Outcome.None;
        yield return Judge(r => result = r);
        if (missReason != "" || Avoided(result))
        {
            Resolve(result, true, parryShake, 0);
            yield break;
        }

        // Caught: up by the scruff (a too-early sidestep stops where it is)
        if (dodgeMove != null) StopCoroutine(dodgeMove);
        Keyboard kb = Keyboard.current;
        int before = tgtIsMilo ? lab.miloCourage : lab.shebuCourage;
        Transform snout = Snout();
        Vector3 Hold() => snout.position + Vector3.down * scruffHang;
        lab.prompt.text = "CAUGHT!";
        Play(tgtAnim, "Hurt", 0.05f);
        yield return Move(tgt, Hold(), 0.15f, false);

        int mashes = 0, shakes = 0;
        bool free = false;
        for (int k = 0; k < scruffShakes && !free; k++)
        {
            for (float t = 0f; t < scruffShakeTime; t += Time.deltaTime)
            {
                if (kb != null && (kb.aKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)) mashes++;
                if (mashes >= scruffEscapeMashes) { free = true; break; }
                // The clip does the shaking; it starts over from the grab while the shakes last
                AnimatorStateInfo st = brutusAnim.GetCurrentAnimatorStateInfo(0);
                if (!brutusAnim.IsInTransition(0) && st.IsName("ScruffShake") && st.normalizedTime >= 0.98f)
                    brutusAnim.Play("ScruffShake", 0, scruffGrabFrame / clipFps / st.length);
                float swing = Mathf.Sin(t / scruffShakeTime * Mathf.PI * 2f);
                tgt.SetPositionAndRotation(Hold(), tgtStartRot * Quaternion.Euler(0f, 0f, 35f * swing));
                lab.prompt.text = "MASH A / D!  " + mashes + "/" + scruffEscapeMashes;
                yield return null;
            }
            if (free) break;
            shakes++;
            Hurt(scruffShakePower, "SHAKE " + shakes, false); // held in his jaws: no knockback
            Shake(0.3f + 0.15f * k);
        }

        // Wriggled free: drops and scrambles home. Otherwise: tossed back home.
        lab.prompt.text = free ? "ESCAPED!" : "TOSSED!";
        Play(tgtAnim, free ? "Dodge" : "Hurt", 0.05f);
        if (!free) Play(brutusAnim, "Lunge", 0.03f);
        float time = free ? 0.3f : scruffTossTime;
        float height = free ? 0.3f : 1f;
        Vector3 from = tgt.position;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = t / time;
            tgt.position = Vector3.Lerp(from, tgtStart, u) + Vector3.up * (4f * height * u * (1f - u));
            yield return null;
        }
        tgt.SetPositionAndRotation(tgtStart, tgtStartRot);
        if (!free)
        {
            Spawn(lab.dustRingPrefab, tgtStart + Vector3.up * 0.05f, Quaternion.identity);
            Shake(0.6f);
        }

        int lost = before - (tgtIsMilo ? lab.miloCourage : lab.shebuCourage);
        lab.resultText.text = (tgtIsMilo ? "MILO" : "SHEBU") + " -" + lost + " COURAGE  " + shakes + "/" + scruffShakes + " SHAKES"
            + (free ? "  <color=#7CFC00>ESCAPED!</color>" : "  TOSSED");
        Play(brutusAnim, "Idle", 0.2f);
    }

    // ---------------------------------------------------------------- BRICK WALL
    // No attack: he plants his feet. Wall for 1 turn: the next Loud or Firm party move bounces back
    // and hurts its user. A Gentle move works as normal and ends the Wall.
    IEnumerator BrickWallStance()
    {
        yield return TurnTo(brutus, Quaternion.LookRotation(Forward), 0.15f);
        Flash(WindupPrefab, flashSize, flashTime);
        yield return new WaitForSeconds(flashTime);

        Play(brutusAnim, "BrickWall", 0.1f);   // not looping: it holds on its last frame
        Shake(0.8f);
        Spawn(lab.dustRingPrefab, brutus.position + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 1.4f;
        lab.brutusStatus.Add(LabStatus.Wall, 1, true); // lasts through the party's next turn
        lab.prompt.text = "BRICK WALL!";
        lab.resultText.text = "<color=#FF5050>BRUTUS</color> braces: Loud and Firm moves bounce back. Gentle moves get through.";
        yield return new WaitForSeconds(wallStanceTime);
    }

    // Brick-red ring at his feet while the Wall is up, and the BrickWall pose held on its last frame
    // (a hit reaction or a return to Idle goes back into it)
    void UpdateWall()
    {
        bool on = lab.brutusStatus.Has(LabStatus.Wall);
        if (!attacking && !brutusAnim.IsInTransition(0))
        {
            AnimatorStateInfo st = brutusAnim.GetCurrentAnimatorStateInfo(0);
            bool settled = st.IsName("Idle") || (st.normalizedTime >= 1f && !st.IsName("BrickWall")); // Idle, or a finished hit reaction
            if (on && settled) brutusAnim.CrossFade("BrickWall", 0.15f, 0, 1f);
            else if (!on && st.IsName("BrickWall")) Play(brutusAnim, "Idle", 0.2f);
        }
        if (on && wallRing == null && lab.shieldRingPrefab != null)
        {
            wallRing = Instantiate(lab.shieldRingPrefab);
            wallRing.name = "BrickWallRing";
            foreach (LineRenderer lr in wallRing.GetComponentsInChildren<LineRenderer>()) AbilityLab.SetLineColor(lr, lab.wallColor);
        }
        else if (!on && wallRing != null)
        {
            Destroy(wallRing);
            wallRing = null;
        }
        if (wallRing == null) return;
        wallRing.transform.position = brutus.position;
        wallRing.transform.localScale = Vector3.one * (1.6f + 0.05f * Mathf.Sin(Time.time * 4f));
    }

    // ---------------------------------------------------------------- STAMPEDE (Rage only)
    // Three charges in a row, each with its own "!" and each faster. Every charge is dodged or parried on its own.
    // The camera shakes harder with each one.
    IEnumerator StampedeCharges()
    {
        Vector3 runUp = Flat(brutusHome - aim).normalized;
        int before = tgtIsMilo ? lab.miloCourage : lab.shebuCourage;
        string tally = "";
        int avoided = 0;
        for (int k = 0; k < stampedeCharges; k++)
        {
            float quick = Mathf.Pow(stampedeSpeedUp, k);

            // Backs off for the next run-up, a little to one side, then the other
            if (k > 0)
            {
                Vector3 spot = aim + Quaternion.Euler(0f, (k % 2 == 0 ? 25f : -25f), 0f) * runUp * stampedeRunUp;
                Play(brutusAnim, "Walking", 0.1f);
                yield return Move(brutus, spot, 0.4f * quick, false);
            }
            yield return TurnTo(brutus, Quaternion.LookRotation(Forward), 0.1f);

            float wind = Windup(stampedeWindup * quick), run = Strike(stampedeChargeTime * quick);
            Listen(Time.time + wind + run, dodgeWindow, parryWindow);
            Flash(windupFlashPrefab, flashSize * (1f + 0.15f * k), Mathf.Max(flashTime, wind));
            Play(brutusAnim, "Idle_Angry", 0.05f);
            yield return WindUp(wind);
            Spawn(lab.dustRingPrefab, brutus.position + Vector3.up * 0.05f, Quaternion.identity);
            yield return LungeMove(run, "Charge", clipContactGap + chargeReach);
            Shake(stampedeShake * (k + 1));
            Spawn(lab.dustRingPrefab, brutus.position + Forward * 0.5f + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * (1f + 0.3f * k);

            Outcome result = Outcome.None;
            yield return Judge(r => result = r);
            Resolve(result, k == stampedeCharges - 1, parryShake * (1f + 0.5f * k), stampedePower);
            if (Avoided(result) && missReason == "") avoided++;
            tally += "  " + (k + 1) + ": " + (missReason != "" ? "MISS" : Label(result));

            // Parried into Off balance: the stampede stops there
            if (lab.offBalance)
            {
                Play(brutusAnim, "Stagger", 0.05f);
                tally += "  OFF BALANCE!";
                break;
            }
            yield return new WaitForSeconds(0.15f);
        }

        int lost = before - (tgtIsMilo ? lab.miloCourage : lab.shebuCourage);
        lab.resultText.text = "STAMPEDE" + tally + "   " + (tgtIsMilo ? "MILO" : "SHEBU") + " -" + lost + " COURAGE";
        if (missReason == "") lab.prompt.text = avoided + "/" + stampedeCharges + " AVOIDED";
        Play(brutusAnim, "Idle", 0.2f);
    }

    // ---------------------------------------------------------------- COUNTER
    // Every strike of his attack was parried: the defender hits straight back.
    // Shebu dashes in with a quick bite, Milo with a headbutt.
    IEnumerator Counter()
    {
        if (dodgeMove != null) StopCoroutine(dodgeMove);
        lab.prompt.text = "COUNTER!";
        Vector3 dir = Flat(brutus.position - tgt.position).normalized;
        Quaternion face = Quaternion.LookRotation(dir);
        Play(tgtAnim, "Run", 0.05f);
        float reach = tgtIsMilo ? milo.headbuttReach : lab.biteReach;
        yield return Move(tgt, lab.ContactSpot(tgt, reach), counterDashTime);
        tgt.rotation = face;
        if (tgtIsMilo) yield return lab.ToHitFrame(tgtAnim, "Headbutt", milo.headbuttHitFrame);
        else yield return lab.ToHitFrame(tgtAnim, "Bite", lab.biteHitFrame);

        string note = lab.HitBrutus(null, counterDrop, counterStagger);
        Play(brutusAnim, lab.offBalance ? "Stagger" : "Hurt", 0.05f);
        lab.HitFeel(brutus, brutus.position - dir * 0.5f + Vector3.up * lab.brutusMid, dir, counterWeight, lab.lastDrop, lab.BrutusNumberColor);
        lab.resultText.text += "  <color=#FFB627>COUNTER!</color>" + note;
        yield return AbilityLab.WaitForClip(tgtAnim);

        Play(tgtAnim, "Run", 0.1f);
        yield return Move(tgt, tgtStart, 0.25f, false);
        tgt.rotation = tgtStartRot;
        Play(tgtAnim, "Idle", 0.15f);
    }

    // Eases his scale back to normal
    IEnumerator SettleScale(float time)
    {
        Vector3 from = brutus.localScale;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            brutus.localScale = Vector3.Lerp(from, brutusScale, t / time);
            yield return null;
        }
        ResetScale();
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
        brutusAnim.speed = 1f;
        if (lab.brutusStatus.Has(LabStatus.Wall) && Vector3.Distance(brutus.position, brutusHome) < 0.05f)
        {
            yield return TurnTo(brutus, brutusHomeRot, 0.25f);   // stays braced
            yield break;
        }
        Play(brutusAnim, "Walking", 0.2f);
        yield return Move(brutus, brutusHome, Vector3.Distance(brutus.position, brutusHome) / walkSpeed);
        yield return TurnTo(brutus, brutusHomeRot, 0.25f);
        Play(brutusAnim, "Idle", 0.2f);
    }

    // Rears back and shifts away from the target, crouching (squashed), ready to spring.
    // He stays crouched until the lunge (or ResetScale) stretches him out again.
    IEnumerator WindUp(float time)
    {
        Quaternion face = Quaternion.LookRotation(Forward);
        Vector3 from = brutus.position;
        Vector3 back = from - Forward * leanBack;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = Mathf.Sin(t / time * Mathf.PI * 0.5f);
            brutus.SetPositionAndRotation(Vector3.Lerp(from, back, u), face * Quaternion.Euler(-leanAngle * u, 0f, 0f));
            Squash(u);
            yield return null;
        }
        brutus.SetPositionAndRotation(back, face);
        Squash(1f);
    }

    // The lunge: stretched long along his facing, back to normal on impact.
    // With a clip state (Charge) the clip carries the motion instead of the stretch, and he stops 'gap' from the target.
    IEnumerator LungeMove(float time, string state = "Lunge", float gap = -1f)
    {
        bool code = state == "Lunge";
        Play(brutusAnim, state, code ? 0.03f : clipFade);
        Vector3 from = brutus.position, to = gap < 0f ? StrikePoint() : aim - Forward * gap;
        Vector3 dir = gap < 0f ? Flat(to - from) : Forward;
        if (dir.sqrMagnitude > 0.001f) brutus.rotation = Quaternion.LookRotation(dir);
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            float u = e / time;
            brutus.position = Vector3.Lerp(from, to, 1f - (1f - u) * (1f - u));
            if (code) Stretch(Mathf.Sin(Mathf.Min(1f, u * 1.6f) * Mathf.PI * 0.5f) * (1f - u * u));
            yield return null;
        }
        brutus.position = to;
        ResetScale();
    }

    // Plays an attack clip so its hit frame lands 'time' seconds from now (the clip speeds up or slows to fit),
    // while his root slides to 'spot'. Ends on the hit frame.
    IEnumerator ClipTo(string state, int hitFrame, float time, Vector3 spot)
    {
        ResetScale();
        brutusAnim.speed = time > 0.01f ? hitFrame / clipFps / time : 1f;
        Play(brutusAnim, state, clipFade);
        Vector3 from = brutus.position;
        if (Forward.sqrMagnitude > 0.001f) brutus.rotation = Quaternion.LookRotation(Forward); // faces the target even when the spot is a step back
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            float u = e / time;
            brutus.position = Vector3.Lerp(from, spot, u * u * (3f - 2f * u));
            yield return null;
        }
        brutus.position = spot;
        brutusAnim.speed = 1f;
    }

    // Where he stands so a clip that carries him 'reach' metres forward ends with his nose on the target
    Vector3 ClipSpot(float reach)
    {
        return aim - Forward * (clipContactGap + reach);
    }

    // The bone furthest along his facing right now: the tip of his snout
    Transform Snout()
    {
        Transform best = brutus;
        float far = float.NegativeInfinity;
        foreach (Transform b in brutusAnim.GetComponentsInChildren<Transform>())
        {
            if (b.GetComponent<Renderer>() != null || b.name.StartsWith("IK")) continue;
            float d = Vector3.Dot(b.position - brutus.position, brutus.forward);
            if (d > far) { far = d; best = b; }
        }
        return best;
    }

    // 0 = normal, 1 = full crouch
    void Squash(float k)
    {
        float s = squashAmount * k;
        brutus.localScale = Vector3.Scale(brutusScale, new Vector3(1f + s * 0.5f, 1f - s, 1f + s * 0.5f));
    }

    // 0 = normal, 1 = fully stretched along his facing (local Z)
    void Stretch(float k)
    {
        float s = stretchAmount * k;
        brutus.localScale = Vector3.Scale(brutusScale, new Vector3(1f - s * 0.4f, 1f - s * 0.25f, 1f + s));
    }

    void ResetScale()
    {
        brutus.localScale = brutusScale;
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

        if (canParry) parryable++;
        switch (result)
        {
            case Outcome.Parry:
                parried++;
                bool big = lab.Rage;
                bool perfect = perfectPress;
                lab.prompt.text = perfect ? "PERFECT!" : big ? "BIG STAGGER!" : "PARRY!";
                if (stagger || big || perfect) Play(brutusAnim, "Stagger", 0.05f);
                Spark().transform.localScale = Vector3.one * (perfect ? perfectSparkSize : 1f);
                if (perfect) lab.Freeze(perfectSlowTime, perfectSlowScale);
                else if (big) StartCoroutine(HitStop());
                Shake((big ? shakeOnParry * 1.6f : shakeOnParry) * (perfect ? 1.3f : 1f));
                float amount = (big ? rageParryStagger : parryStagger) * (perfect ? perfectStaggerBonus : 1f);
                lab.resultText.text = (perfect ? "<color=#FFB627>PERFECT PARRY</color>" : "<color=#7CFC00>PARRY</color>") + lab.StaggerBrutus(amount);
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
    void Hurt(int power, string label, bool knock = true)
    {
        tookHit = true;
        LabStatuses status = lab.StatusOf(tgtIsMilo);
        string extra = "";
        if (!tgtIsMilo && status.Has(LabStatus.Bowing) && power > 0)   // caught mid play bow: worse, and the bow ends
        {
            status.Remove(LabStatus.Bowing);
            power = Mathf.CeilToInt(power * lab.bowHitMultiplier);
            extra += "  CAUGHT MID-BOW: x" + lab.bowHitMultiplier;
        }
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
        if (status.Has(LabStatus.Guard) && power > 0)
        {
            power = Mathf.CeilToInt(power * 0.5f);
            extra += "  GUARDED: HALVED";
        }
        if (status.Has(LabStatus.Dizzy) && power > 0) extra += "  (DIZZY: x" + lab.dizzyBonus + ")";

        int lost = power > 0 ? lab.HurtDog(tgtIsMilo, power) : 0;
        if (lost > 0)
        {
            // Hit-stop, squash, knockback with a dust puff, a red flash and a red number
            Play(tgtAnim, "Hurt", 0.05f);
            Vector3 push = Flat(tgt.position - brutus.position);
            Vector3 at = Vector3.Lerp(brutus.position, tgt.position, 0.6f) + Vector3.up * 0.6f;
            lab.HitFeel(tgt, at, push, power * weightPerPower, lost, lab.numberRed, knock);
            lab.FlashRed(tgt);
            if (knock) Spawn(lab.dustRingPrefab, tgt.position + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * hitDustSize;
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

    GameObject Spark()
    {
        Vector3 pos = Vector3.Lerp(brutus.position, tgt.position, 0.5f) + Vector3.up * lab.brutusMid;
        return Spawn(lab.hitSparkPrefab, pos, Quaternion.identity);
    }

    void Shake(float force)
    {
        lab.Shake(force);
    }

    IEnumerator HitStop()
    {
        lab.Freeze(lab.hitStopTime, lab.hitStopScale);
        yield return new WaitForSecondsRealtime(lab.hitStopTime);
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

    // Works with a SpriteRenderer (flare, red star) or a TextMeshPro (3D) child (the "!")
    IEnumerator FlashRoutine(GameObject go, float size, float time)
    {
        SpriteRenderer sprite = go.GetComponentInChildren<SpriteRenderer>();
        TMP_Text text = go.GetComponentInChildren<TMP_Text>();
        Color c = sprite != null ? sprite.color : text != null ? text.color : Color.white;
        for (float t = 0f; t < time && go != null; t += Time.deltaTime)
        {
            Vector3 pos = brutus.position + Vector3.up * flashHeight * brutus.localScale.y / brutusScale.y;
            Transform view = lab.view != null ? lab.view : Camera.main.transform;
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - view.position));
            float pop = Mathf.Clamp01(t / flashPopTime);
            float pulse = 1f + 0.08f * Mathf.Sin(t * 30f);
            go.transform.localScale = Vector3.one * size * pop * pulse;
            float fade = Mathf.Clamp01((time - t) / Mathf.Min(0.15f, time));
            Color faded = new Color(c.r, c.g, c.b, c.a * fade);
            if (sprite != null) sprite.color = faded;
            if (text != null) text.color = faded;   // the outline fades with it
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
