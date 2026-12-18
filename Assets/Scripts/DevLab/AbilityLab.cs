using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// The kinds of move. Brutus's mood makes him weak to Loud, Firm or Gentle.
// Ultimate moves are never a weak spot, and they go through his Brick Wall.
// Special: Body Set moves that are none of the three (never a weak spot, not stopped by the Brick Wall).
public enum LabKind { Loud, Firm, Gentle, Ultimate, Special }

// Status effects in the lab. They count down at the end of each of Brutus's turns.
// Wall: Brutus's Brick Wall stance. The next Loud or Firm move bounces back; a Gentle one ends it.
// Body Set statuses: Drowsy (Brutus skips his next turn), Guard (a dog takes half damage), Dome (the party's shield
// blocks Brutus's next attack), Marked (the next Shebu or Milo hit counts x2), Turned (Brutus faces the wrong way:
// longer wind-ups), Chasing (Brutus spends his next turn chasing Pip).
// Dog Language statuses: SlowedWindup (Brutus winds up slower, Turn Away), WindupCancelled (his next attack stops and
// he bows back, Play Bow), FavoriteRevealed (his favorite thing is known), Bowing (Shebu mid-bow: the next hit is x1.5).
public enum LabStatus { Dizzy, Sleepy, Blinded, Charmed, Braced, Decoy, Wall, Drowsy, Guard, Dome, Marked, Turned, Chasing,
    SlowedWindup, WindupCancelled, FavoriteRevealed, Bowing }

// The statuses on one dog, with the turns left on each
public class LabStatuses
{
    static readonly int Count = Enum.GetValues(typeof(LabStatus)).Length;
    readonly int[] turns = new int[Count];
    readonly bool[] skipTick = new bool[Count];  // added during Brutus's turn: that turn doesn't count

    public bool Has(LabStatus s) => turns[(int)s] > 0;
    public int TurnsLeft(LabStatus s) => turns[(int)s];

    // Adds a status, or tops it up if it's already on
    public void Add(LabStatus s, int count, bool skipNextTick = false)
    {
        turns[(int)s] = Mathf.Max(turns[(int)s], count);
        skipTick[(int)s] = skipNextTick;
    }

    public void Remove(LabStatus s)
    {
        turns[(int)s] = 0;
    }

    // One turn passes: every status loses a turn
    public void Tick()
    {
        for (int i = 0; i < Count; i++)
        {
            if (skipTick[i]) skipTick[i] = false;
            else if (turns[i] > 0) turns[i]--;
        }
    }

    public void Clear()
    {
        Array.Clear(turns, 0, Count);
        Array.Clear(skipTick, 0, Count);
    }

    // Text for the label over the dog, e.g. "SLEEPY 2  BLINDED 1"
    public string Describe()
    {
        string s = "";
        for (int i = 0; i < Count; i++)
            if (turns[i] > 0) s += (s == "" ? "" : "  ") + ((LabStatus)i).ToString().ToUpper() + (turns[i] >= 50 ? "" : " " + turns[i]); // 50+: lasts the fight
        return s;
    }
}

// Dev-only test bench for Shebu's power moves against Brutus.
// It also keeps the lab's battle numbers (Courage, Energy, Hostility, Stagger) and the statuses,
// and the shared hit feel every attack uses (HitFeel: hit-stop, shake, spark, squash, knockback, damage number).
// LabMenu drives it through the public methods below.
// Hidden dev keys: F1-F4 and F6-F9 play a move directly, Ctrl+1-4 play moves 8-11
// (Pusang Gala Trip, Puddle Portal, Tile Drift, Welcome Home Rush),
// Shift+F9 knocks Brutus Off balance, F5 resets everything.
public partial class AbilityLab : MonoBehaviour
{
    [Header("Dogs")]
    public Transform shebu;
    public Transform brutus;
    public Animator shebuAnim;
    public Animator brutusAnim;

    [Header("Others in the lab")]
    public MiloLab milo;           // Milo: his label, and he howls along in Moon Howl
    public BrutusLab brutusLab;    // Brutus's attacks: Scent Sight reads his next one
    public Light sun;              // dimmed by Scent Sight and Moon Howl

    [Header("Camera")]
    public CinemachineImpulseSource cam;   // camera shake
    public Transform view;                 // the camera we look through (rings turn to face it)

    [Header("VFX prefabs (Assets/Prefabs/DevLab)")]
    public GameObject timingRingPrefab;
    public GameObject dustRingPrefab;
    public GameObject hitSparkPrefab;
    public GameObject barkRingPrefab;
    public GameObject speedLinesPrefab;
    public GameObject dirtClodPrefab;
    public GameObject heartPrefab;
    public GameObject musicNotePrefab;
    public GameObject shieldRingPrefab;
    public GameObject windupFlashPrefab;
    public GameObject strayCatPrefab;     // Pusang Gala Trip
    public GameObject puddlePrefab;       // Puddle Portal
    public GameObject damageNumberPrefab; // TextMeshPro number that pops off whoever is hit

    [Header("UI")]
    public TMP_Text resultText;       // GOOD! / MISS after a move
    public TMP_Text prompt;           // big centre prompt ("E!", "MASH E!")
    public GameObject chargeMeter;    // charge meter, hidden when not charging
    public RectTransform chargeFill;  // scaled on X from 0 to 1
    public GameObject puppyGauge;     // needle gauge, hidden when not in use
    public RectTransform puppyNeedle; // moved along the gauge by its anchors
    public RectTransform puppyGold;   // gold zone, sized from needleGoldWidth

    [Header("Status labels (TMP text over each dog)")]
    public TMP_Text shebuLabel;
    public TMP_Text miloLabel;
    public TMP_Text brutusLabel;
    public float dogLabelHeight = 1.3f;
    public float brutusLabelHeight = 2.3f;

    [Header("Battle numbers")]
    public int maxCourage = 30;
    public int maxEnergy = 5;
    public float rageAt = 35f;        // Brutus goes into Rage Mode at or below this Hostility
    public float weakBonus = 1.5f;    // a move Brutus is weak to counts this much more
    public float dizzyBonus = 1.5f;   // hits on a Dizzy dog count this much more (stagger for Brutus, Courage for the dogs)

    [Header("Shared")]
    public float brutusMid = 0.9f;    // height of Brutus' body centre
    public float runSpeed = 9f;       // Shebu's speed running back home
    [Tooltip("Full width in seconds: a press up to half of this before or after the moment is GOOD")]
    public float hitWindow = 0.25f;
    [Tooltip("Full width in seconds: a press up to half of this before or after the moment is PERFECT")]
    public float perfectWindow = 0.12f;
    public float cueRingSize = 1.4f;  // size of a timing ring around a dog
    public float needleSweepTime = 0.6f; // needle crosses the gauge once in this time
    [Range(0.05f, 1f)]
    public float needleGoldWidth = 0.2f; // gold zone width, as a part of the gauge
    public float needleTimeout = 3f;  // no press by then = MISS
    public float hitStopScale = 0.05f;
    public float hitStopTime = 0.06f;
    public float mouthHeight = 0.8f;
    public float mouthForward = 0.7f;
    [Tooltip("Ground speed (m/s) that Shebu's Run clip matches at normal playback speed")]
    public float runClipSpeed = 3.5f;

    [Header("Hit feel (every hit: light 0 .. finisher 1)")]
    public float hitStopLight = 0.05f;    // real seconds of hit-stop on a light hit
    public float hitStopHeavy = 0.16f;    // ...and on a finisher
    public float shakeLight = 0.35f;
    public float shakeHeavy = 1.6f;
    public float sparkLight = 0.8f;       // hit spark size
    public float sparkHeavy = 1.8f;
    public float punchLight = 0.08f;      // squash on the target (part of its height)
    public float punchHeavy = 0.22f;
    public float punchTime = 0.2f;
    public float knockLight = 0.15f;      // knockback distance (m); the target slides back, then returns
    public float knockHeavy = 0.6f;
    public float knockOutTime = 0.08f;
    public float knockHoldTime = 0.1f;
    public float knockReturnTime = 0.25f;
    public float numberSize = 6f;         // damage number font size (when no prefab is set)
    public float numberRise = 0.8f;
    public float numberTime = 0.8f;
    public float numberHeightDog = 1f;    // where it starts, above the feet
    public float numberHeightBrutus = 1.9f;
    public Color numberWhite = Color.white;                  // a normal hit on Brutus
    public Color numberGold = new Color(1f, 0.71f, 0.15f);   // a hit on his weak spot
    public Color numberRed = new Color(1f, 0.25f, 0.2f);     // Brutus hits Shebu or Milo
    public Color hurtFlashColor = new Color(1f, 0.15f, 0.1f);
    public float hurtFlashTime = 0.18f;   // real seconds

    [Header("Run-in to attack")]
    public float attackRunSpeed = 7f;      // m/s on the way in (runSpeed home is 9)
    public float attackRunAccel = 0.15f;   // seconds to reach full speed
    public float runAnimSpeed = 1.4f;      // Run clip speed while running in, so paws match the ground
    public float attackBlendEarly = 0.1f;  // start the attack clip this long before arriving

    [Header("ATTACK: Shebu's 3-hit combo")]
    public float comboDashTime = 0.2f;    // Hit 1 Bite: the dash in
    public float comboLean = 18f;         // forward lean during the dash (degrees)
    public float comboLead = 0.45f;       // the ring for the next hit closes this long after a hit
    public float comboWindow = 0.16f;     // full width (s) of the gold window for hits 2 and 3
    public float comboStepTime = 0.12f;   // shuffle to the next clip's spot as it starts
    public float[] comboDrop = { 3f, 4f, 6f };        // Hostility drop per hit
    public float[] comboStagger = { 6f, 9f, 14f };    // stagger per hit
    public float[] comboWeight = { 0.2f, 0.45f, 1f }; // hit feel per hit (the pounce is the finisher)

    [Header("Attack clips (DEV_ clips, 24 fps)")]
    public float clipFps = 24f;
    public float contactGap = 1.45f;      // root to root when a dog's nose meets Brutus's chest
    public int biteHitFrame = 11;         // the frame the hit lands on
    public float biteReach = 0.17f;       // how far the clip carries the dog forward by that frame (m)
    public int tailBiteHitFrame = 11;
    public float tailBiteReach = 0.14f;
    public int pounceHitFrame = 15;
    public int pounceBounceFrame = 24;   // ★ NEW the bounce lands on this frame
    public float pounceReach = 0.31f;

    [Header("F1 Sonic Bark")]
    public float sonicChargeTime = 0.9f;  // time to fill the meter; it drains again if held too long
    [Range(0f, 1f)]
    public float sonicFullAt = 0.9f;      // let go at or above this = FULL charge
    public float sonicHoldMax = 4f;       // fires by itself after this long
    public float sonicFlyTime = 0.35f;

    [Header("F2 Iron Fur")]
    public int furTurns = 2;              // the shield waits this many Brutus turns for a hit

    [Header("F3 Afterimage Zoomies")]
    public float zoomRadius = 2f;
    public float lapTime = 0.9f;
    public int zoomLaps = 3;              // one ring (and one possible copy) per lap
    public float cueLeadTime = 0.5f;      // the ring starts closing this long before the lap ends
    public int decoyTurns = 2;
    public float ghostFlicker = 12f;      // flickers per second, so the copies look like afterimages

    [Header("F4 Joy Burst")]
    public float joyLeadIn = 0.7f;        // the ring closes this long after the bow
    public int heartCount = 5;
    public float heartFlyTime = 0.6f;

    [Header("F6 Contagious Yawn")]
    public float yawnTime = 1.6f;
    public int sleepyTurns = 2;

    [Header("F7 Dust Storm")]
    public float stormTime = 2f;          // mash window
    public int stormGoodMashes = 10;
    public int blindTurns = 2;
    public float clodFlightTime = 0.35f;
    public float clodArc = 1.2f;

    [Header("F8 Scent Sight")]
    public float sniffTime = 1f;          // hold E this long for the full read
    [Range(0f, 1f)]
    public float darkLight = 0.25f;       // light left when the world darkens

    [Header("F9 Moon Howl")]
    public int howlBeats = 3;
    public float beatInterval = 0.5f;
    public float howlPulse = 0.3f;        // how much the ring swells on each beat
    public float noteRise = 1f;
    public float noteTime = 0.8f;
    public float moonHowlDrop = 25f;      // Hostility drop, plus moonHowlPerBeat per good beat
    public float moonHowlPerBeat = 10f;
    public Color moonLight = new Color(0.55f, 0.65f, 1f);

    [Header("Ctrl+1 Pusang Gala Trip")]
    public float catRunTime = 0.9f;       // the cat reaches Brutus this long after it sets off: press E then
    public float catHeight = 0.25f;       // the cat's centre above the ground
    public float tripDrop = 8f;           // Hostility drop on a GOOD (PERFECT adds a third more)
    public float tripStagger = 35f;       // a big stagger: the trip plus the tackle

    [Header("Ctrl+2 Puddle Portal")]
    public float puddleSize = 1.4f;
    public float sinkTime = 0.35f;
    public float puddlePickTime = 3f;     // no E by then = the wrong puddle
    public float portalPop = 1.2f;        // how high Brutus is popped up
    public float portalDrop = 8f;
    public float portalStagger = 30f;
    public int portalDizzyTurns = 2;

    [Header("Ctrl+3 Tile Drift")]
    public float driftHoldTime = 0.3f;    // hold A or D this long before the gauge starts
    public float driftTime = 0.55f;       // the slide into Brutus's legs
    public float driftSwing = 2f;         // how far out to the side the slide curves
    public float driftDrop = 6f;
    public float driftStagger = 25f;
    public int driftSleepyTurns = 1;

    [Header("Ctrl+4 Welcome Home Rush")]
    public int rushPasses = 5;
    public float rushRadius = 2.5f;       // each pass runs from this far on one side of Brutus to the other
    public float rushFirstPass = 0.9f;    // seconds for the first pass; the hit is halfway
    public float rushSpeedUp = 0.85f;     // each pass takes this much of the time of the one before
    public float rushPassStagger = 12f;
    public float rushPassDrop = 3f;
    public float rushFinisherDrop = 25f;  // extra Hostility drop for all passes hit: RESPECT

    [Header("Brick Wall bounce")]
    public int wallBouncePower = 4;       // Courage the user loses when a move bounces off the Wall
    public Color wallColor = new Color(0.75f, 0.3f, 0.2f);

    // ---------------------------------------------------------------- battle state
    // Read and changed by the menu, MiloLab and BrutusLab

    [NonSerialized] public int shebuCourage, miloCourage, energy;
    [NonSerialized] public float hostility, stagger;   // stagger 0-100; Off balance at 100
    [NonSerialized] public bool offBalance;
    [NonSerialized] public bool rageForced;            // dev key: Rage Mode on whatever the Hostility
    [NonSerialized] public bool ironFurReflects;       // Iron Fur was timed well: block and reflect, not just halve
    [NonSerialized] public LabKind weakTo;
    [NonSerialized] public string mood = "";
    [NonSerialized] public float lastDrop;             // the last HitBrutus: Hostility it took off...
    [NonSerialized] public bool lastWeak;              // ...and whether it hit his weak spot
    public readonly LabStatuses shebuStatus = new LabStatuses();
    public readonly LabStatuses miloStatus = new LabStatuses();
    public readonly LabStatuses brutusStatus = new LabStatuses();

    // Rage Mode: low Hostility (but not calmed down yet), or forced with the dev key
    public bool Rage => rageForced || (hostility > 0f && hostility <= rageAt);

    // Moods, in the same order as LabKind: proud is weak to Loud, angry to Firm, scared to Gentle
    static readonly string[] moods = { "PROUD", "ANGRY", "SCARED" };
    static readonly Color Gold = new Color(1f, 0.71f, 0.15f);

    // Each move's name and kind, by index (the menu shows the kind on its tooltip)
    static readonly string[] moveNames =
    {
        "SONIC BARK", "IRON FUR", "AFTERIMAGE ZOOMIES", "JOY BURST", "CONTAGIOUS YAWN", "DUST STORM",
        "SCENT SIGHT", "MOON HOWL", "PUSANG GALA TRIP", "PUDDLE PORTAL", "TILE DRIFT", "WELCOME HOME RUSH",
    };
    static readonly LabKind[] moveKinds =
    {
        LabKind.Loud, LabKind.Firm, LabKind.Loud, LabKind.Gentle, LabKind.Gentle, LabKind.Firm,
        LabKind.Gentle, LabKind.Ultimate, LabKind.Loud, LabKind.Firm, LabKind.Gentle, LabKind.Ultimate,
    };

    public static LabKind KindOf(int index) => moveKinds[index];

    // Iron Fur and Scent Sight never touch Brutus, so his Brick Wall doesn't stop them
    static bool TouchesBrutus(int index) => index != 1 && index != 6;

    Vector3 shebuHome, brutusHome;
    Quaternion shebuHomeRot, brutusHomeRot;
    Vector3 shebuScale;
    bool busy;
    readonly List<GameObject> spawned = new List<GameObject>();
    readonly List<GameObject> ghosts = new List<GameObject>();   // Afterimage copies of Shebu
    GameObject furShield, furGlow;                                // Iron Fur, kept while Shebu is Braced
    float sunIntensity, ambientIntensity;
    Color sunColor;

    // Hit feel: hit-stop / slow-mo, and the squash and knockback running on each target
    float freezeUntil = -1f, freezeScale = 1f;
    readonly Dictionary<Transform, Vector3> restScale = new Dictionary<Transform, Vector3>();
    readonly Dictionary<Transform, Coroutine> punching = new Dictionary<Transform, Coroutine>();
    readonly Dictionary<Transform, Coroutine> knocking = new Dictionary<Transform, Coroutine>();
    readonly Dictionary<Transform, Vector3> knockRest = new Dictionary<Transform, Vector3>();

    // True while a move is playing
    public bool Busy => busy;

    static bool PressedE => Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
    static bool HoldingE => Keyboard.current != null && Keyboard.current.eKey.isPressed;

    // Flat direction from Brutus toward Shebu's start spot
    Vector3 ToShebu
    {
        get { Vector3 d = shebuHome - brutusHome; d.y = 0f; return d.normalized; }
    }

    Vector3 BrutusCentre => brutus.position + Vector3.up * brutusMid;
    Vector3 Mouth => shebu.position + shebu.forward * mouthForward + Vector3.up * mouthHeight;

    // Where Brutus aims when a copy takes the hit
    public Vector3 DecoySpot => ghosts.Count > 0 && ghosts[0] != null ? ghosts[0].transform.position : shebu.position;

    void Start()
    {
        // Remember where everything starts, and the normal light
        shebuHome = shebu.position;
        shebuHomeRot = shebu.rotation;
        shebuScale = shebu.localScale;
        brutusHome = brutus.position;
        brutusHomeRot = brutus.rotation;
        if (view == null && Camera.main != null) view = Camera.main.transform;
        if (sun == null) sun = RenderSettings.sun;
        if (sun != null) { sunIntensity = sun.intensity; sunColor = sun.color; }
        ambientIntensity = RenderSettings.ambientIntensity;
        restScale[shebu] = shebuScale;
        restScale[brutus] = brutus.localScale;
        if (milo != null) restScale[milo.milo] = milo.milo.localScale;
        if (pip != null) restScale[pip.pip] = pip.pip.localScale;
        if (battleLoopOnly) StartInLoop();   // ★ NEW the lab opens straight into the Battle Loop
        ResetLab();
    }

    // The labels follow the dogs after the camera moves, so they don't lag a frame
    void OnEnable() { CinemachineCore.CameraUpdatedEvent.AddListener(PlaceLabels); }
    void OnDisable() { CinemachineCore.CameraUpdatedEvent.RemoveListener(PlaceLabels); }

    void Update()
    {
        // A hit-stop or slow-mo has run its time
        if (freezeUntil > 0f && Time.unscaledTime >= freezeUntil)
        {
            freezeUntil = -1f;
            Time.timeScale = 1f;
        }

        UpdateLabels();
        UpdateLingering();
        UpdateBodySet();
        UpdateLoop();   // ★ NEW

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        // Hidden dev shortcuts (not while Brutus attacks)
        if (loopOn) return;   // ★ NEW the Battle Loop is the lab's fight: no F5 restart, no old dev moves
        if (kb.f5Key.wasPressedThisFrame) { ResetLab(); return; }
        if (brutusLab != null && brutusLab.Busy) return;
        if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)
        {
            // Shift+F9: knock Brutus Off balance, to test Moon Howl
            if (kb.f9Key.wasPressedThisFrame && !busy)
            {
                KnockOffBalance();
                resultText.text = "<color=#FFB627>DEV:</color> BRUTUS IS OFF BALANCE";
            }
            return; // Shift+F1-F3 belong to Milo
        }
        if (kb.f1Key.wasPressedThisFrame) PlayAbility(0);
        else if (kb.f2Key.wasPressedThisFrame) PlayAbility(1);
        else if (kb.f3Key.wasPressedThisFrame) PlayAbility(2);
        else if (kb.f4Key.wasPressedThisFrame) PlayAbility(3);
        else if (kb.f6Key.wasPressedThisFrame) PlayAbility(4);
        else if (kb.f7Key.wasPressedThisFrame) PlayAbility(5);
        else if (kb.f8Key.wasPressedThisFrame) PlayAbility(6);
        else if (kb.f9Key.wasPressedThisFrame) PlayAbility(7);
        else if (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed)
        {
            if (kb.digit1Key.wasPressedThisFrame) PlayAbility(8);
            else if (kb.digit2Key.wasPressedThisFrame) PlayAbility(9);
            else if (kb.digit3Key.wasPressedThisFrame) PlayAbility(10);
            else if (kb.digit4Key.wasPressedThisFrame) PlayAbility(11);
        }
    }

    // ---------------------------------------------------------------- public API

    // 0 Sonic Bark, 1 Iron Fur, 2 Afterimage Zoomies, 3 Joy Burst,
    // 4 Contagious Yawn, 5 Dust Storm, 6 Scent Sight, 7 Moon Howl,
    // 8 Pusang Gala Trip, 9 Puddle Portal, 10 Tile Drift, 11 Welcome Home Rush. Ignored while a move is playing.
    public void PlayAbility(int index)
    {
        if (busy || index < 0 || index >= moveKinds.Length) return;

        // Moon Howl is a finisher: only while Brutus is Off balance
        if (index == 7 && !offBalance)
        {
            resultText.text = "<color=#FF5050>MOON HOWL</color> needs Brutus Off balance";
            return;
        }

        switch (index)
        {
            case 0: Begin(0, SonicBark()); break;
            case 1: Begin(1, IronFur()); break;
            case 2: Begin(2, AfterimageZoomies()); break;
            case 3: Begin(3, JoyBurst()); break;
            case 4: Begin(4, ContagiousYawn()); break;
            case 5: Begin(5, DustStorm()); break;
            case 6: Begin(6, ScentSight()); break;
            case 7: Begin(7, MoonHowl()); break;
            case 8: Begin(8, PusangGalaTrip()); break;
            case 9: Begin(9, PuddlePortal()); break;
            case 10: Begin(10, TileDrift()); break;
            case 11: Begin(11, WelcomeHomeRush()); break;
        }
    }

    // Starts a move, unless Brutus's Brick Wall bounces it back
    void Begin(int index, IEnumerator move)
    {
        LabKind kind = moveKinds[index];
        if (index != 6) lastShebuKind = kind;   // Scent Sight is only a look
        bool bounces = brutusStatus.Has(LabStatus.Wall) && (kind == LabKind.Loud || kind == LabKind.Firm) && TouchesBrutus(index);
        StartCoroutine(PlayMove(bounces ? Bounced(index) : move));
    }

    // ATTACK: the 3-hit combo (timed E for hits 2 and 3)
    public void PlayAttack()
    {
        if (busy) return;
        lastShebuKind = null;
        StartCoroutine(PlayMove(ComboAttack()));
    }

    // ★ NEW One clip attack on its own, picked from the menu list: 0 Bite, 1 Tail Bite, 2 Pounce (with its bounce press)
    public void PlaySingleAttack(int hit)
    {
        if (busy) return;
        lastShebuKind = null;
        StartCoroutine(PlayMove(SingleAttack(hit)));
    }

    // ★ NEW Dash in to that clip's contact spot, land its hit; the Pounce keeps its bounce press
    IEnumerator SingleAttack(int hit)
    {
        string[] states = { "Bite", "TailBite", "Pounce" };
        string[] names = { "BITE", "TAIL BITE", "POUNCE" };
        int[] frames = { biteHitFrame, tailBiteHitFrame, pounceHitFrame };
        float[] reach = { biteReach, tailBiteReach, pounceReach };
        int hits = 0;
        float totalDrop = 0f, staggerBefore = stagger;

        yield return RunIn(shebu, shebuAnim, ContactSpot(shebu, reach[hit]), states[hit], frames[hit]);
        string specials = ComboHit(hit, ref totalDrop);
        hits++;
        prompt.text = names[hit] + "!";

        if (hit == 2)   // the Pounce bounces: one more press on the bounce
        {
            float bounceLead = (pounceBounceFrame - pounceHitFrame) / clipFps;
            int bounce = 0;
            yield return TimedRing(() => BrutusCentre, cueRingSize, bounceLead, g => bounce = g, comboWindow, comboWindow);
            if (bounce > 0) { specials += ComboHit(3, ref totalDrop); hits++; prompt.text = "BOUNCE!"; }
            else prompt.text = "NO BOUNCE";
        }

        float staggerGained = offBalance ? 100f - staggerBefore : stagger - staggerBefore;
        ShowResult(true, "  <color=#FFB627>" + names[hit] + (hits > 1 ? " x" + hits : "") + "</color>  -" + Mathf.RoundToInt(totalDrop)
            + " HOSTILITY  +" + Mathf.RoundToInt(staggerGained) + " STAGGER" + specials);
        yield return WaitForClip(shebuAnim);
        Play(shebuAnim, "Idle");
    }

    // Stops everything and puts the lab back to the start of a fight
    public void ResetLab()
    {
        StopAllCoroutines();
        Time.timeScale = 1f;
        freezeUntil = -1f;
        foreach (KeyValuePair<Transform, Vector3> r in restScale) if (r.Key != null) r.Key.localScale = r.Value;
        punching.Clear();
        knocking.Clear();
        knockRest.Clear();
        ClearFlash(shebu);
        ClearFlash(brutus);
        if (milo != null) ClearFlash(milo.milo);
        foreach (GameObject go in spawned) if (go != null) Destroy(go);
        spawned.Clear();
        ghosts.Clear();
        furShield = furGlow = null;
        SetDark(0f, sunColor);

        // Dogs back home
        shebu.SetPositionAndRotation(shebuHome, shebuHomeRot);
        shebu.localScale = shebuScale;
        brutus.SetPositionAndRotation(brutusHome, brutusHomeRot);
        shebuAnim.speed = 1f;
        Play(shebuAnim, "Idle", 0f);
        Play(brutusAnim, "Idle", 0f);

        // Fresh numbers, no statuses, and a new mood for Brutus
        shebuCourage = miloCourage = maxCourage;
        energy = maxEnergy;
        hostility = 100f;
        stagger = 0f;
        offBalance = rageForced = ironFurReflects = false;
        shebuStatus.Clear();
        miloStatus.Clear();
        brutusStatus.Clear();
        ResetBodySet();
        ResetDogLanguage();
        int m = UnityEngine.Random.Range(0, moods.Length);
        mood = moods[m];
        weakTo = (LabKind)m;

        prompt.text = "";
        resultText.text = "";
        chargeMeter.SetActive(false);
        puppyGauge.SetActive(false);
        busy = false;
        ResetLoop();   // ★ NEW
    }

    // ---------------------------------------------------------------- battle rules

    // A move lands on Brutus: Hostility drops and Stagger builds.
    // 'kind' null = no kind (plain attacks). Returns a short note for the result line.
    public string HitBrutus(LabKind? kind, float drop, float staggerGain)
    {
        // Brick Wall: a Loud or Firm hit bounces back onto whoever made it (Milo's moves end up here);
        // a Gentle one gets through and ends the Wall
        string wallNote = "";
        if (kind.HasValue && brutusStatus.Has(LabStatus.Wall))
        {
            if (kind.Value == LabKind.Loud || kind.Value == LabKind.Firm)
                return pip != null && pip.Busy ? PipWallBounce() : WallBounce(milo != null && milo.Busy);
            if (kind.Value == LabKind.Gentle)
            {
                brutusStatus.Remove(LabStatus.Wall);
                wallNote = "  BRICK WALL DROPS";
            }
        }

        string weak = "";
        if (kind.HasValue && kind.Value == weakTo)
        {
            drop *= weakBonus;
            staggerGain *= weakBonus;
            weak = "  WEAK SPOT!";
        }

        string mark = MarkedHit(ref drop, ref staggerGain);

        lastWeak = weak != "";
        bool wasRage = Rage;
        float before = hostility;
        hostility = Mathf.Max(0f, hostility - drop);
        lastDrop = before - hostility;
        string note = "  -" + Mathf.RoundToInt(drop) + " HOSTILITY" + weak + StaggerBrutus(staggerGain) + wallNote + mark;
        if (!wasRage && Rage) note += "  <color=#FF4A3D>RAGE MODE!</color>";
        if (before > 0f && hostility <= 0f) note += "  <color=#7CFC00>BRUTUS CALMS DOWN!</color>"; // only the hit that gets him there
        return note;
    }

    // Stagger only (a parry). Dizzy makes it build faster. Full stagger = Off balance.
    public string StaggerBrutus(float amount)
    {
        if (amount <= 0f || offBalance) return "";
        if (brutusStatus.Has(LabStatus.Dizzy)) amount *= dizzyBonus;
        stagger = Mathf.Min(100f, stagger + amount);
        if (stagger < 100f) return "  +" + Mathf.RoundToInt(amount) + " STAGGER";
        offBalance = true;
        return "  <color=#FFB627>OFF BALANCE!</color>";
    }

    // A move hits the Brick Wall: the Wall is used up and the user is hurt instead of Brutus
    string WallBounce(bool isMilo)
    {
        lastDrop = 0f;
        lastWeak = false;
        brutusStatus.Remove(LabStatus.Wall);
        int lost = HurtDog(isMilo, wallBouncePower);
        Shake(0.6f);
        prompt.text = "BOUNCED!";
        return "  <color=#FF5050>BOUNCED!</color> " + (isMilo ? "MILO" : "SHEBU") + " -" + lost + " COURAGE";
    }

    public void KnockOffBalance()
    {
        stagger = 100f;
        offBalance = true;
    }

    // Brutus finds his feet again (after his skipped turn, or after Moon Howl)
    public void RecoverBalance()
    {
        offBalance = false;
        stagger = 0f;
    }

    // Brutus hits a dog. Dizzy makes it count more. Returns the Courage actually lost.
    public int HurtDog(bool isMilo, int damage)
    {
        if (StatusOf(isMilo).Has(LabStatus.Dizzy)) damage = Mathf.CeilToInt(damage * dizzyBonus);
        if (isMilo) miloCourage = Mathf.Max(0, miloCourage - damage);
        else shebuCourage = Mathf.Max(0, shebuCourage - damage);
        return damage;
    }

    public LabStatuses StatusOf(bool isMilo) => isMilo ? miloStatus : shebuStatus;

    // Called by BrutusLab when his turn is over: every status loses a turn
    public void EndBrutusTurn()
    {
        brutusStatus.Tick();
        shebuStatus.Tick();
        miloStatus.Tick();
        pipStatus.Tick();
        EndDogLanguageRound();
    }

    // Brutus's attack went into a copy: all the copies vanish in a puff
    public void UseDecoy()
    {
        shebuStatus.Remove(LabStatus.Decoy);
        PopGhosts();
    }

    // ---------------------------------------------------------------- labels and lingering effects

    // Text over each dog: Courage / Hostility, then the statuses with turns left.
    // Dark ink like the dev-key line, statuses in a darker orange so they read on the light ground.
    void UpdateLabels()
    {
        if (shebuLabel != null) shebuLabel.text = DogLabel(shebuCourage, shebuStatus);
        if (miloLabel != null) miloLabel.text = milo != null ? DogLabel(miloCourage, miloStatus) : "";
        if (pipLabel != null) pipLabel.text = pip != null ? DogLabel(pipCourage, pipStatus) : "";
        if (brutusLabel != null)
        {
            string tags = brutusStatus.Describe().Replace("FAVORITEREVEALED", "LIKES " + favorite);
            if (offBalance) tags = "OFF BALANCE" + (tags == "" ? "" : "  " + tags);
            if (Rage) tags = "<color=#E0281B>RAGE</color>" + (tags == "" ? "" : "  " + tags);
            brutusLabel.text = "<color=#14110F>HOSTILITY " + Mathf.CeilToInt(hostility) + "   STAGGER " + Mathf.RoundToInt(stagger) + "%</color>"
                + (tags == "" ? "" : "\n<color=#B4461A>" + tags + "</color>");
        }
    }

    string DogLabel(int courage, LabStatuses status)
    {
        string tags = status.Describe();
        return "<color=#14110F>COURAGE " + courage + "/" + maxCourage + "</color>"
            + (tags == "" ? "" : "\n<color=#B4461A>" + tags + "</color>");
    }

    void PlaceLabels(CinemachineBrain brain)
    {
        Camera c = brain.OutputCamera;
        PlaceLabel(shebuLabel, c, shebu.position + Vector3.up * dogLabelHeight);
        if (milo != null) PlaceLabel(miloLabel, c, milo.milo.position + Vector3.up * dogLabelHeight, miloIn);
        if (pip != null) PlaceLabel(pipLabel, c, pip.pip.position + Vector3.up * pipLabelHeight, pipIn);
        PlaceLabel(brutusLabel, c, brutus.position + Vector3.up * brutusLabelHeight);
    }

    static void PlaceLabel(TMP_Text label, Camera c, Vector3 world, bool show = true)
    {
        if (label == null) return;
        Vector3 p = c != null ? c.WorldToScreenPoint(world) : Vector3.back;
        bool visible = show && p.z > 0f;   // hidden when behind the camera (or out of the party)
        if (label.gameObject.activeSelf != visible) label.gameObject.SetActive(visible);
        if (visible) label.transform.position = new Vector3(p.x, p.y, 0f);
    }

    // Iron Fur's shield and the Afterimage copies stay while their status lasts
    void UpdateLingering()
    {
        // Shield: follows Shebu and spins; the glow pulses. Gone when Braced ends.
        if (furShield != null && !shebuStatus.Has(LabStatus.Braced)) ClearFur();
        if (furShield != null)
        {
            furShield.transform.position = shebu.position;
            furShield.transform.Rotate(0f, 40f * Time.deltaTime, 0f);
            Vector3 glowPos = shebu.position + Vector3.up * 0.5f;
            furGlow.transform.SetPositionAndRotation(glowPos, FaceCamera(glowPos));
            furGlow.transform.localScale = Vector3.one * (1.4f + 0.1f * Mathf.Sin(Time.time * 6f));
        }

        // Copies: flicker like afterimages; gone when the Decoy ends
        if (!busy && ghosts.Count > 0 && !shebuStatus.Has(LabStatus.Decoy)) PopGhosts();
        for (int i = 0; i < ghosts.Count; i++)
        {
            if (ghosts[i] == null) continue;
            bool on = Mathf.Repeat(Time.time * ghostFlicker + i * 0.33f, 1f) > 0.3f;
            foreach (Renderer r in ghosts[i].GetComponentsInChildren<Renderer>()) r.enabled = on;
        }
    }

    void ClearFur()
    {
        if (furShield != null) Destroy(furShield);
        if (furGlow != null) Destroy(furGlow);
        furShield = furGlow = null;
    }

    // A copy of Shebu frozen mid-run (the Shebu model, nothing new drawn)
    GameObject MakeGhost(Vector3 pos, Quaternion rot)
    {
        GameObject g = Spawn(shebu.gameObject, pos, rot);
        g.name = "ShebuCopy";
        g.transform.localScale = shebuScale;
        foreach (TrailRenderer tr in g.GetComponentsInChildren<TrailRenderer>()) Destroy(tr.gameObject); // the speed lines came along
        foreach (Collider col in g.GetComponentsInChildren<Collider>()) Destroy(col);
        Animator a = g.GetComponentInChildren<Animator>();
        if (a != null)
        {
            a.Play("Run", 0, UnityEngine.Random.value);
            a.speed = 0f;   // frozen in the pose
        }
        ghosts.Add(g);
        return g;
    }

    void PopGhosts()
    {
        foreach (GameObject g in ghosts)
        {
            if (g == null) continue;
            Spawn(dustRingPrefab, g.transform.position + Vector3.up * 0.3f, Quaternion.identity);
            Destroy(g);
        }
        ghosts.Clear();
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

    // ---------------------------------------------------------------- ATTACK: 3-HIT COMBO
    // Hit 1 Bite: a fast dash in, leaning forward, then the Bite clip.
    // Then a ring closes on Brutus: E in its gold window for Hit 2 Tail Bite,
    // and again for Hit 3 Pounce (the finisher). A missed window ends the combo there.
    // Each hit staggers more than the last. Every hit lands on its clip's hit frame, and the dog stands
    // short of Brutus by that clip's reach, so the bite ends on him rather than inside him.
    IEnumerator ComboAttack()
    {
        int hits = 0;
        float totalDrop = 0f, staggerBefore = stagger;
        string specials = "";
        string[] states = { "Bite", "TailBite", "Pounce" };
        int[] frames = { biteHitFrame, tailBiteHitFrame, pounceHitFrame };
        float[] reach = { biteReach, tailBiteReach, pounceReach };

        // Hit 1: Bite
        yield return RunIn(shebu, shebuAnim, ContactSpot(shebu, reach[0]), states[0], frames[0]);
        specials += ComboHit(hits++, ref totalDrop);

        for (int next = 1; next < 3; next++)
        {
            // The gold window for the next hit (the last clip plays on meanwhile)
            int grade = 0;
            yield return TimedRing(() => BrutusCentre, cueRingSize, comboLead, g => grade = g, comboWindow, comboWindow);
            if (grade == 0)
            {
                prompt.text = "MISS";
                break;
            }

            // Hit 2 Tail Bite / Hit 3 Pounce: a quick shuffle to that clip's spot as it starts
            StartCoroutine(Slide(shebu, ContactSpot(shebu, reach[next]), comboStepTime));
            yield return ToHitFrame(shebuAnim, states[next], frames[next]);
            specials += ComboHit(hits++, ref totalDrop);
            if (next == 2)   // ★ NEW Hit 3 Pounce bounces: one more press on the bounce
            {
                float bounceLead = (pounceBounceFrame - pounceHitFrame) / clipFps;   // ★ NEW seconds from hit to bounce
                int bounce = 0;   // ★ NEW
                yield return TimedRing(() => BrutusCentre, cueRingSize, bounceLead, g => bounce = g, comboWindow, comboWindow);   // ★ NEW
                if (bounce > 0) specials += ComboHit(hits++, ref totalDrop);   // ★ NEW
            }
        }

        float staggerGained = offBalance ? 100f - staggerBefore : stagger - staggerBefore;
        ShowResult(hits > 1, "  <color=#FFB627>COMBO x" + hits + "</color>  -" + Mathf.RoundToInt(totalDrop) + " HOSTILITY  +"
            + Mathf.RoundToInt(staggerGained) + " STAGGER" + specials);
        yield return WaitForClip(shebuAnim);
        Play(shebuAnim, "Idle");
    }

    // Where a dog stands to hit Brutus with a clip that carries it 'reach' metres forward
    public Vector3 ContactSpot(Transform dog, float reach)
    {
        return brutus.position + FlatTo(dog.position, brutus.position) * (contactGap + reach);
    }

    // Plays an attack clip and waits for its hit frame
    public IEnumerator ToHitFrame(Animator anim, string state, int frame, float fade = 0.05f)
    {
        anim.CrossFadeInFixedTime(state, fade);
        yield return new WaitForSeconds(frame / clipFps);
    }

    // Runs a dog to 'to' with its Run clip at a natural speed, blends into the attack just before arriving,
    // and returns on the attack's hit frame. 'speedScale' makes a dog slower (<1) or faster (>1).
    public IEnumerator RunIn(Transform dog, Animator anim, Vector3 to, string state, int frame, float speedScale = 1f)
    {
        Vector3 dir = FlatTo(to, dog.position);
        if (dir.sqrMagnitude > 0.001f) dog.rotation = Quaternion.LookRotation(dir);
        float speed = attackRunSpeed * speedScale;
        float dist = Vector3.Distance(dog.position, to);
        anim.speed = runAnimSpeed * speedScale;
        anim.CrossFadeInFixedTime("Run", 0.1f);
        float t = 0f, attackStart = -1f;
        while (dist > 0.001f)
        {
            t += Time.deltaTime;
            float v = Mathf.Max(0.5f, speed * Mathf.Clamp01(t / attackRunAccel));
            float step = Mathf.Min(dist, v * Time.deltaTime);
            dog.position = Vector3.MoveTowards(dog.position, to, step);
            dist -= step;
            if (attackStart < 0f && dist <= speed * attackBlendEarly)
            {
                anim.speed = 1f;
                anim.CrossFadeInFixedTime(state, attackBlendEarly);
                attackStart = Time.time;
            }
            yield return null;
        }
        dog.position = to;
        if (attackStart < 0f) { anim.speed = 1f; anim.CrossFadeInFixedTime(state, 0.05f); attackStart = Time.time; }
        while (Time.time < attackStart + frame / clipFps) yield return null;
    }

    // Waits for the clip playing now to reach its last frame (gives up after 'maxTime')
    public static IEnumerator WaitForClip(Animator anim, float maxTime = 2f)
    {
        yield return null;
        for (float t = 0f; t < maxTime; t += Time.deltaTime)
        {
            if (!anim.IsInTransition(0) && anim.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f) yield break;
            yield return null;
        }
    }

    // One hit of the combo lands. Returns the special part of the note (Off balance, Rage, calmed down).
    string ComboHit(int i, ref float totalDrop)
    {
        string note = HitBrutus(null, Pick(comboDrop, i), Pick(comboStagger, i));
        totalDrop += lastDrop;
        brutusAnim.Play(i == 2 ? "Stagger" : "Hurt", 0, 0f);
        HitFeel(brutus, BrutusCentre + ToShebu * 0.5f, -ToShebu, Pick(comboWeight, i), lastDrop, BrutusNumberColor);
        prompt.text = i == 0 ? "BITE" : "x" + (i + 1);

        string specials = "";
        if (note.Contains("OFF BALANCE")) specials += "  <color=#FFB627>OFF BALANCE!</color>";
        if (note.Contains("RAGE MODE")) specials += "  <color=#FF4A3D>RAGE MODE!</color>";
        if (note.Contains("CALMS DOWN")) specials += "  <color=#7CFC00>BRUTUS CALMS DOWN!</color>";
        if (note.Contains("SIGNAL x2")) specials += "  <color=#FFE14D>SIGNAL x2!</color>";
        return specials;
    }

    static float Pick(float[] values, int i)
    {
        return values == null || values.Length == 0 ? 0f : values[Mathf.Clamp(i, 0, values.Length - 1)];
    }

    // A fast run in a straight line, leaning forward and stretched a little; upright again at the end
    IEnumerator Dash(Transform t, Vector3 target, float time, float lean)
    {
        Vector3 from = t.position;
        Quaternion face = Quaternion.LookRotation(FlatTo(target, from));
        Vector3 rest = t.localScale;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            float u = e / time;
            t.position = Vector3.Lerp(from, target, u * u * (3f - 2f * u));
            float k = Mathf.Sin(u * Mathf.PI);
            t.rotation = face * Quaternion.Euler(lean * k, 0f, 0f);
            t.localScale = Vector3.Scale(rest, new Vector3(1f - 0.05f * k, 1f - 0.05f * k, 1f + 0.12f * k));
            yield return null;
        }
        t.SetPositionAndRotation(target, face);
        t.localScale = rest;
    }

    // ---------------------------------------------------------------- F1 SONIC BARK (Loud)
    // Hold E: a sound ring grows at Shebu's mouth. Let go at the top of the meter for a FULL charge.
    // Full = Brutus is knocked Off balance. Half = Brutus is Dizzy.
    IEnumerator SonicBark()
    {
        Play(shebuAnim, "HoldGround", 0.1f); // braced while charging
        chargeMeter.SetActive(true);
        chargeFill.localScale = new Vector3(0f, 1f, 1f);
        prompt.text = "HOLD E\n<size=50%>let go at the top</size>";

        // The ring that charges at the mouth
        GameObject ring = Spawn(barkRingPrefab, Mouth, Quaternion.LookRotation(BrutusCentre - Mouth));
        LineRenderer line = ring.GetComponent<LineRenderer>();
        float width = line.widthMultiplier;

        // Charge while E is held; the meter fills, then drains if held too long
        bool holding = false;
        float held = 0f, charge = 0f, waited = 0f;
        while (true)
        {
            waited += Time.deltaTime;
            if (!holding && PressedE) holding = true;
            if (holding)
            {
                held += Time.deltaTime;
                charge = Mathf.PingPong(held / sonicChargeTime, 1f);
                if (!HoldingE || held > sonicHoldMax) break;
            }
            else if (waited > 3f) break; // never pressed: a weak bark

            chargeFill.localScale = new Vector3(charge, 1f, 1f);
            float wobble = 1f + 0.06f * Mathf.Sin(waited * 40f) * charge;
            ring.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.2f, charge) * wobble;
            line.widthMultiplier = width * (1f + charge);
            SetLineColor(line, charge >= sonicFullAt ? Gold : Color.Lerp(Color.white, Color.cyan, charge));
            yield return null;
        }
        chargeMeter.SetActive(false);
        prompt.text = "";
        bool full = holding && charge >= sonicFullAt;
        bool half = holding && charge >= 0.5f;

        // Bark: the ring flies at Brutus and grows on the way
        Play(shebuAnim, "Bark", 0.05f);
        Vector3 from = ring.transform.position;
        float size = ring.transform.localScale.x;
        for (float t = 0f; t < sonicFlyTime; t += Time.deltaTime)
        {
            float u = t / sonicFlyTime;
            ring.transform.position = Vector3.Lerp(from, BrutusCentre, u);
            ring.transform.localScale = Vector3.one * size * Mathf.Lerp(1f, 1.8f, u);
            yield return null;
        }
        Destroy(ring);

        // Impact: spark and dust, bigger for a better charge
        GameObject spark = Spawn(hitSparkPrefab, BrutusCentre + ToShebu * 0.5f, Quaternion.identity);
        GameObject dust = Spawn(dustRingPrefab, brutus.position + Vector3.up * 0.05f, Quaternion.identity);
        string note;
        if (full)
        {
            spark.transform.localScale = dust.transform.localScale = Vector3.one * 1.8f;
            note = HitBrutus(LabKind.Loud, 10f, 0f);
            KnockOffBalance();
            note += "  <color=#FFB627>OFF BALANCE!</color>";
            Play(brutusAnim, "Stagger", 0.05f);
            yield return HitStop();
            Shake(1.6f);
            yield return Slide(brutus, brutusHome - ToShebu * 0.8f, 0.2f);
        }
        else if (half)
        {
            note = HitBrutus(LabKind.Loud, 7f, 15f);
            brutusStatus.Add(LabStatus.Dizzy, 2);
            note += "  DIZZY";
            Play(brutusAnim, "Hurt", 0.05f);
            Shake(0.7f);
        }
        else
        {
            note = HitBrutus(LabKind.Loud, 3f, 5f);
            Play(brutusAnim, "Hurt", 0.05f);
            Shake(0.3f);
        }
        ShowResult(full || half, (full ? "  FULL CHARGE" : "  " + Mathf.RoundToInt(charge * 100f) + "% CHARGE") + note);

        yield return new WaitForSeconds(0.6f);
        Play(shebuAnim, "Idle");
        yield return Slide(brutus, brutusHome, 0.4f);
    }

    // ---------------------------------------------------------------- F2 IRON FUR (Firm)
    // A glowing shield. Stop the needle in the gold: the next hit is blocked and half of it goes back to Brutus.
    // Missed: the shield still halves the next hit.
    IEnumerator IronFur()
    {
        Play(shebuAnim, "HoldGround", 0.1f);

        // Shield ring at the feet plus a soft glow, both gold
        ClearFur();
        furShield = Spawn(shieldRingPrefab, shebu.position, Quaternion.identity);
        foreach (LineRenderer lr in furShield.GetComponentsInChildren<LineRenderer>()) SetLineColor(lr, Gold);
        Vector3 glowPos = shebu.position + Vector3.up * 0.5f;
        furGlow = Spawn(windupFlashPrefab, glowPos, FaceCamera(glowPos));
        SpriteRenderer glow = furGlow.GetComponentInChildren<SpriteRenderer>();
        glow.color = new Color(Gold.r, Gold.g, Gold.b, 0.35f);

        bool good = false;
        yield return NeedleGauge("E!\n<size=50%>stop in the gold to harden</size>", g => good = g);

        shebuStatus.Add(LabStatus.Braced, furTurns);
        ironFurReflects = good;
        Shake(0.3f);
        ShowResult(good, good ? "  BRACED: blocks the next hit and reflects half" : "  BRACED: the next hit is halved");
        yield return new WaitForSeconds(0.4f);
    }

    // ---------------------------------------------------------------- F3 AFTERIMAGE ZOOMIES (Loud)
    // Laps around Brutus. Each lap a ring closes around Shebu: tap E as it closes to leave a copy behind.
    // With at least one copy, Brutus's next attack hits a copy and misses.
    IEnumerator AfterimageZoomies()
    {
        PopGhosts();
        GameObject lines = Spawn(speedLinesPrefab, shebu.position, shebu.rotation, shebu);
        Play(shebuAnim, "Run");

        // Dash onto the circle on Shebu's side of Brutus
        Vector3 centre = brutus.position;
        float startAngle = Mathf.Atan2(ToShebu.z, ToShebu.x);
        yield return MoveTo(shebu, CirclePoint(centre, startAngle), 0.25f);

        // Play the Run cycle at the speed that matches the circle, so the paws don't slide
        float total = lapTime * zoomLaps;
        shebuAnim.speed = 2f * Mathf.PI * zoomRadius / lapTime / runClipSpeed;

        int copies = 0, perfects = 0, cued = 0, ringsDone = 0;
        string feedback = "";
        float feedbackUntil = 0f;
        float end = total + hitWindow * 0.5f; // keep running until the last ring's window shuts
        for (float t = 0f; t < end || ringsDone < cued; t += Time.deltaTime)
        {
            // Run counter-clockwise, facing along the path
            float angle = startAngle + 2f * Mathf.PI * (t / lapTime);
            Vector3 tangent = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            shebu.SetPositionAndRotation(CirclePoint(centre, angle), Quaternion.LookRotation(tangent));

            // Each lap's ring starts so that it closes as the lap ends
            if (cued < zoomLaps && t >= (cued + 1) * lapTime - cueLeadTime)
            {
                cued++;
                StartCoroutine(TimedRing(() => shebu.position + Vector3.up * 0.45f, cueRingSize, cueLeadTime, grade =>
                {
                    ringsDone++;
                    feedback = GradeText(grade);
                    feedbackUntil = Time.time + 0.35f;
                    if (grade == 0) return;
                    copies++;
                    if (grade == 2) perfects++;
                    MakeGhost(shebu.position, shebu.rotation);
                    Shake(0.3f);
                }));
            }

            // Show the last grade briefly, otherwise the cue
            if (Time.time < feedbackUntil) prompt.text = feedback;
            else prompt.text = ringsDone < cued ? "E!" : "";
            yield return null;
        }
        prompt.text = "";
        shebuAnim.speed = 1f;

        // Stop emitting; the trails left behind fade on their own
        foreach (TrailRenderer tr in lines.GetComponentsInChildren<TrailRenderer>()) tr.emitting = false;
        Destroy(lines, 0.5f);
        Play(shebuAnim, "Idle", 0.1f);

        // The copies glide to stand around Shebu's spot, where Brutus will see them
        Vector3 side = Vector3.Cross(Vector3.up, ToShebu);
        Vector3[] spots = { shebuHome + side * 1.1f, shebuHome - side * 1.1f, shebuHome - ToShebu * 0.9f + side * 0.5f };
        for (int i = 0; i < ghosts.Count; i++)
        {
            ghosts[i].transform.rotation = shebuHomeRot;
            StartCoroutine(Slide(ghosts[i].transform, spots[i % spots.Length], 0.35f));
        }

        string note = "";
        if (copies > 0)
        {
            shebuStatus.Add(LabStatus.Decoy, decoyTurns);
            note = HitBrutus(LabKind.Loud, 3f * copies, 6f * copies);
        }
        ShowResult(copies > 0, "  " + copies + "/" + zoomLaps + " COPIES (" + perfects + " PERFECT)" + (copies > 0 ? "  next attack hits a copy" : "") + note);
    }

    Vector3 CirclePoint(Vector3 centre, float angle)
    {
        return centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * zoomRadius;
    }

    // ---------------------------------------------------------------- F4 JOY BURST (Gentle)
    // Play bow; a ring closes around Shebu: press E as it closes to send a wave of hearts.
    // Good = Brutus is Charmed and skips his next turn.
    IEnumerator JoyBurst()
    {
        Play(shebuAnim, "PlayBow", 0.1f);
        prompt.text = "E!\n<size=50%>as the ring closes</size>";
        int grade = 0;
        yield return TimedRing(() => shebu.position + Vector3.up * 0.5f, cueRingSize * 1.2f, joyLeadIn, g => grade = g);
        prompt.text = GradeText(grade);

        // The heart wave: a fan of hearts (fewer, and falling short, on a miss)
        int count = grade == 2 ? heartCount + 2 : grade == 1 ? heartCount : 2;
        for (int i = 0; i < count; i++)
        {
            StartCoroutine(HeartFly(i, count, grade > 0));
            yield return new WaitForSeconds(0.05f);
        }
        yield return new WaitForSeconds(heartFlyTime);

        string note;
        if (grade > 0)
        {
            brutusStatus.Add(LabStatus.Charmed, 1);
            note = HitBrutus(LabKind.Gentle, grade == 2 ? 14f : 10f, 10f);
            Play(brutusAnim, "Respect", 0.2f);
            StartCoroutine(FloatUp(heartPrefab, brutus.position + Vector3.up * 2f, 0.6f, 1f, 1.5f));
        }
        else note = HitBrutus(LabKind.Gentle, 3f, 2f);
        ShowResult(grade > 0, (grade > 0 ? "  CHARMED: Brutus skips his next turn" : "") + note);

        yield return new WaitForSeconds(1f);
        Play(shebuAnim, "Idle", 0.2f);
    }

    // One heart of the wave: arcs out to the side and up, then onto Brutus
    IEnumerator HeartFly(int i, int count, bool reach)
    {
        Vector3 from = shebu.position + shebu.forward * 0.5f + Vector3.up * 0.9f;
        Vector3 side = Vector3.Cross(Vector3.up, ToShebu);
        float spread = (i - (count - 1) * 0.5f) * 0.35f;
        Vector3 to = reach ? BrutusCentre + side * spread * 0.4f + Vector3.up * 0.3f : Vector3.Lerp(from, BrutusCentre, 0.4f) + side * spread;
        GameObject h = Spawn(heartPrefab, from, FaceCamera(from));
        Vector3 scale = h.transform.localScale;
        for (float t = 0f; t < heartFlyTime; t += Time.deltaTime)
        {
            float u = t / heartFlyTime;
            Vector3 pos = Vector3.Lerp(from, to, u) + side * spread * Mathf.Sin(u * Mathf.PI) + Vector3.up * 0.5f * Mathf.Sin(u * Mathf.PI);
            h.transform.SetPositionAndRotation(pos, FaceCamera(pos));
            h.transform.localScale = scale * Mathf.Min(1f, u * 6f);
            yield return null;
        }
        yield return FadeOut(h, 0.15f);
    }

    // ---------------------------------------------------------------- F6 CONTAGIOUS YAWN (Gentle)
    // Automatic: a big slow yawn, sleepy Z's drift over, and Brutus is Sleepy (slower wind-ups).
    IEnumerator ContagiousYawn()
    {
        Play(shebuAnim, "Howl", 0.2f);
        shebuAnim.speed = 0.5f; // the howl clip, slowed down, as a yawn

        // Four Z's drift from Shebu to Brutus
        for (int i = 0; i < 4; i++)
        {
            StartCoroutine(Zzz(i));
            yield return new WaitForSeconds(yawnTime / 5f);
        }
        yield return new WaitForSeconds(yawnTime / 5f + 0.4f);
        shebuAnim.speed = 1f;

        // A soft puff as it reaches him
        Spawn(dustRingPrefab, BrutusCentre + Vector3.up * 0.5f, Quaternion.identity).transform.localScale = Vector3.one * 0.6f;
        brutusStatus.Add(LabStatus.Sleepy, sleepyTurns);
        string note = HitBrutus(LabKind.Gentle, 5f, 5f);
        ShowResult(true, "  SLEEPY " + sleepyTurns + " TURNS: slower wind-ups" + note);
        Play(shebuAnim, "Idle", 0.2f);
    }

    // A "Z" (plain TMP text) that floats from Shebu's mouth to Brutus's head, swaying and growing
    IEnumerator Zzz(int i)
    {
        GameObject go = new GameObject("Zzz");
        spawned.Add(go);
        TextMeshPro z = go.AddComponent<TextMeshPro>();
        z.font = shebuLabel != null ? shebuLabel.font : prompt.font;
        z.text = i % 2 == 0 ? "Z" : "z";
        z.fontSize = 5f;
        z.alignment = TextAlignmentOptions.Center;
        z.color = new Color(0.85f, 0.9f, 1f);

        Vector3 from = Mouth + Vector3.up * 0.2f;
        Vector3 to = BrutusCentre + Vector3.up * 0.9f;
        const float time = 1.1f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = t / time;
            Vector3 pos = Vector3.Lerp(from, to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.6f + Vector3.right * Mathf.Sin(u * 12f) * 0.08f;
            go.transform.SetPositionAndRotation(pos, FaceCamera(pos));
            go.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.4f, u);
            z.alpha = u < 0.8f ? 1f : (1f - u) * 5f;
            yield return null;
        }
        Destroy(go);
    }

    // ---------------------------------------------------------------- F7 DUST STORM (Firm)
    // Back to Brutus and dig: mash E to kick up dirt. Enough kicks = a dust cloud, Brutus is Blinded.
    IEnumerator DustStorm()
    {
        yield return TurnTo(shebu, Quaternion.LookRotation(ToShebu), 0.15f);
        Play(shebuAnim, "HoldGround", 0.1f); // stand-in for digging

        // Every press kicks a clod; every third press adds a puff to the cloud on Brutus
        int mashes = 0;
        for (float t = 0f; t < stormTime; t += Time.deltaTime)
        {
            if (PressedE)
            {
                mashes++;
                StartCoroutine(Clod(true));
                if (mashes % 3 == 0)
                {
                    Vector3 puff = BrutusCentre + UnityEngine.Random.insideUnitSphere * 0.6f;
                    Spawn(dustRingPrefab, puff, Quaternion.identity).transform.localScale = Vector3.one * (1f + mashes * 0.06f);
                }
            }
            prompt.text = "MASH E!  " + mashes + "/" + stormGoodMashes;
            yield return null;
        }
        prompt.text = "";
        yield return new WaitForSeconds(clodFlightTime); // let the last clod land

        // The cloud: dust puffs all around Brutus
        bool good = mashes >= stormGoodMashes;
        int puffs = good ? 8 : 3;
        for (int i = 0; i < puffs; i++)
        {
            float a = i * Mathf.PI * 2f / puffs;
            Vector3 pos = brutus.position + new Vector3(Mathf.Cos(a), 0.5f, Mathf.Sin(a)) * 0.8f;
            Spawn(dustRingPrefab, pos, Quaternion.identity).transform.localScale = Vector3.one * (good ? 1.8f : 1f);
        }
        if (good)
        {
            brutusStatus.Add(LabStatus.Blinded, blindTurns);
            Play(brutusAnim, "Hurt", 0.05f);
            Shake(0.5f);
        }
        string note = HitBrutus(LabKind.Firm, good ? 8f : 3f, good ? 15f : 5f);
        ShowResult(good, "  " + mashes + "/" + stormGoodMashes + " KICKS" + (good ? "  BLINDED " + blindTurns + " TURNS: half his attacks miss" : "") + note);

        Play(shebuAnim, "Idle", 0.1f);
        yield return TurnTo(shebu, shebuHomeRot, 0.15f);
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
        Destroy(clod);
        if (hit) brutusAnim.Play("Hurt", 0, 0f); // restart the flinch every clod
    }

    // ---------------------------------------------------------------- F8 SCENT SIGHT (free)
    // Hold E to sniff: the world darkens and Shebu's nose glows.
    // Shows Brutus's mood; a full sniff also shows his next attack.
    IEnumerator ScentSight()
    {
        Play(shebuAnim, "Idle", 0.1f);
        chargeMeter.SetActive(true);
        chargeFill.localScale = new Vector3(0f, 1f, 1f);
        prompt.text = "HOLD E\n<size=50%>sniff until the meter is full</size>";

        // The glowing nose: a gold flare at the tip of the snout
        GameObject nose = Spawn(windupFlashPrefab, Mouth, FaceCamera(Mouth));
        SpriteRenderer noseSprite = nose.GetComponentInChildren<SpriteRenderer>();
        noseSprite.color = Gold;

        // Sniff while E is held; letting go early ends it
        float sniff = 0f, waited = 0f;
        bool started = false;
        while (sniff < 1f)
        {
            waited += Time.deltaTime;
            if (HoldingE) { started = true; sniff += Time.deltaTime / sniffTime; }
            else if (started || waited > 3f) break;

            SetDark(Mathf.Clamp01(sniff), sunColor);
            chargeFill.localScale = new Vector3(Mathf.Clamp01(sniff), 1f, 1f);
            Vector3 tip = Mouth + Vector3.up * 0.1f;
            nose.transform.SetPositionAndRotation(tip, FaceCamera(tip));
            nose.transform.localScale = Vector3.one * (0.2f + 0.4f * sniff) * (1f + 0.15f * Mathf.Sin(waited * 25f));
            yield return null;
        }
        chargeMeter.SetActive(false);
        prompt.text = "";

        // The read
        bool full = sniff >= 1f;
        string read = "<color=#FFB627>MOOD:</color> " + mood + " (weak to " + weakTo.ToString().ToUpper() + ")"
            + "   <color=#FFB627>LIKES:</color> " + favorite;
        brutusStatus.Add(LabStatus.FavoriteRevealed, LastingTurns);
        if (full && brutusLab != null) read += "   <color=#FFB627>NEXT:</color> " + brutusLab.NextAttackName;
        else if (!full) read += "   <size=70%>(sniff longer to see his next attack)</size>";
        resultText.text = read;
        yield return new WaitForSeconds(1.2f);

        // The light comes back
        float dark = Mathf.Clamp01(sniff);
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            SetDark(dark * (1f - t / 0.4f), sunColor);
            yield return null;
        }
        SetDark(0f, sunColor);
        Destroy(nose);
    }

    // ---------------------------------------------------------------- F9 MOON HOWL (finisher)
    // Only while Brutus is Off balance. The sky dims, the party howls: press E on every beat.
    // A big Hostility drop, and the party's Energy is refilled.
    IEnumerator MoonHowl()
    {
        // Moonlight
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            SetDark(t / 0.5f, moonLight);
            yield return null;
        }
        SetDark(1f, moonLight);
        Play(shebuAnim, "Howl", 0.05f);
        if (milo != null && miloIn) milo.HowlAlong();

        // A ring around Shebu beats every beatInterval: press E on each beat
        Vector3 ringPos = shebu.position + Vector3.up * 0.45f;
        GameObject ring = Spawn(timingRingPrefab, ringPos, FaceCamera(ringPos));
        Transform shrink = ring.transform.Find("Shrink");
        LineRenderer shrinkLine = shrink.GetComponent<LineRenderer>();

        // Beat i lands at (i + 1) * beatInterval, so the first cue gets a full interval
        float end = howlBeats * beatInterval + hitWindow * 0.5f;
        int next = 0, hits = 0;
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
                SetLineColor(shrinkLine, off <= perfectWindow * 0.5f ? Gold : off <= hitWindow * 0.5f ? Color.green : Color.white);

                // First press per beat counts; an early press is a MISS
                if (PressedE)
                {
                    bool good = off <= hitWindow * 0.5f;
                    feedback = off <= perfectWindow * 0.5f ? "PERFECT!" : good ? "GOOD" : "MISS";
                    if (good) { hits++; HowlNotes(); }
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

        // The finisher lands: big drop, Brutus back on his feet, full Energy
        string note = HitBrutus(null, moonHowlDrop + hits * moonHowlPerBeat, 0f);
        RecoverBalance();
        energy = maxEnergy;
        Spawn(hitSparkPrefab, BrutusCentre, Quaternion.identity).transform.localScale = Vector3.one * 2f;
        Spawn(dustRingPrefab, brutus.position + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 2f;
        Play(brutusAnim, "Stagger", 0.05f);
        yield return HitStop();
        Shake(2f);
        ShowResult(hits >= 2, "  " + hits + "/" + howlBeats + " BEATS  PARTY ENERGY FULL" + note);

        // Daylight again
        yield return new WaitForSeconds(1f);
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            SetDark(1f - t / 0.5f, moonLight);
            yield return null;
        }
        SetDark(0f, sunColor);
        Play(shebuAnim, "Idle", 0.2f);
    }

    // Music notes rise from Shebu, and from Milo when he's there
    void HowlNotes()
    {
        Vector3 side = Vector3.Cross(Vector3.up, FlatTo(view.position, shebu.position));
        StartCoroutine(FloatUp(musicNotePrefab, shebu.position + Vector3.up * 1.2f + side * UnityEngine.Random.Range(-0.4f, 0.4f), noteRise, noteTime));
        if (milo != null && miloIn)
            StartCoroutine(FloatUp(musicNotePrefab, milo.milo.position + Vector3.up * 1.2f, noteRise, noteTime));
        Shake(0.3f);
    }

    // ---------------------------------------------------------------- BRICK WALL BOUNCE
    // Brutus is in his Brick Wall stance and the move is Loud or Firm: it bounces back and hurts Shebu.
    // A Loud move's bark ring flies back at him; anything else, Shebu runs in and rebounds.
    IEnumerator Bounced(int index)
    {
        if (moveKinds[index] == LabKind.Loud)
        {
            Play(shebuAnim, "Bark", 0.05f);
            GameObject ring = Spawn(barkRingPrefab, Mouth, Quaternion.LookRotation(BrutusCentre - Mouth));
            SetLineColor(ring.GetComponent<LineRenderer>(), wallColor);
            Vector3 from = ring.transform.position;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                // Out to Brutus, then straight back
                float u = t < 0.25f ? t / 0.25f : 1f - (t - 0.25f) / 0.25f;
                ring.transform.position = Vector3.Lerp(from, BrutusCentre, u);
                yield return null;
            }
            Destroy(ring);
        }
        else
        {
            Play(shebuAnim, "Run");
            yield return MoveTo(shebu, brutus.position + ToShebu * 1.1f, 0.3f);
        }

        Play(brutusAnim, "Idle_Angry", 0.1f);
        Spawn(hitSparkPrefab, Vector3.Lerp(shebu.position, brutus.position, 0.5f) + Vector3.up * 0.6f, Quaternion.identity);
        Play(shebuAnim, "Hurt", 0.05f);
        string note = WallBounce(false);
        yield return HitStop();
        yield return Slide(shebu, shebu.position + ToShebu * 1.2f, 0.3f);
        resultText.text = "<color=#FF5050>" + moveNames[index] + "</color> hits the Brick Wall" + note;
        yield return new WaitForSeconds(0.6f);
    }

    // ---------------------------------------------------------------- Ctrl+1 PUSANG GALA TRIP (Loud)
    // A bark sends a glowing stray cat running at Brutus. Press E as it reaches him:
    // Brutus trips over it (big stagger) and Shebu tackles him. Missed: the cat runs past.
    IEnumerator PusangGalaTrip()
    {
        Play(shebuAnim, "Bark", 0.05f);
        Shake(0.3f);
        prompt.text = "E!\n<size=50%>as the cat reaches Brutus</size>";

        Vector3 from = shebu.position + shebu.forward * 0.6f + Vector3.up * catHeight;
        Vector3 at = brutus.position + ToShebu * 0.3f + Vector3.up * catHeight;
        Vector3 past = brutus.position - ToShebu * 4f + Vector3.up * catHeight;
        GameObject cat = Spawn(strayCatPrefab, from, FaceCamera(from));
        Vector3 catScale = cat.transform.localScale;
        foreach (SpriteRenderer sr in cat.GetComponentsInChildren<SpriteRenderer>())
            sr.flipX = Vector3.Dot(at - from, view.right) < 0f; // the sprite faces right

        // The ring on Brutus closes as the cat gets there
        int grade = 0;
        bool judged = false;
        StartCoroutine(TimedRing(() => brutus.position + Vector3.up * 0.4f, cueRingSize, catRunTime, g => { grade = g; judged = true; }));
        yield return CatRun(cat, from, at, catRunTime);
        while (!judged) yield return null;
        prompt.text = GradeText(grade);

        if (grade == 0)
        {
            // Brutus doesn't even look down; the cat keeps going
            Play(brutusAnim, "Idle_Angry", 0.1f);
            yield return CatRun(cat, at, past, catRunTime * 0.8f);
            StartCoroutine(FadeOut(cat, 0.2f));
            ShowResult(false, "  the cat runs past Brutus");
            yield return new WaitForSeconds(0.4f);
            Play(shebuAnim, "Idle");
            yield break;
        }

        // Trip: the cat darts between his legs and he stumbles over it
        StartCoroutine(CatRun(cat, at, past, catRunTime * 0.6f, true));
        Play(brutusAnim, "Stagger", 0.05f);
        Spawn(dustRingPrefab, brutus.position + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 1.4f;
        Shake(0.8f);
        yield return new WaitForSeconds(0.15f);

        // Shebu dashes in with a tackle
        Play(shebuAnim, "Run");
        yield return MoveTo(shebu, brutus.position + ToShebu * 1.1f, 0.25f);
        Play(shebuAnim, "Parry", 0.05f);
        Play(brutusAnim, "Stagger", 0.05f);
        string note = HitBrutus(LabKind.Loud, grade == 2 ? tripDrop * 1.33f : tripDrop, grade == 2 ? tripStagger * 1.33f : tripStagger);
        HitFeel(brutus, BrutusCentre + ToShebu * 0.5f, -ToShebu, 0.9f, lastDrop, BrutusNumberColor);
        ShowResult(true, "  TRIPPED + TACKLE" + note);
        yield return new WaitForSeconds(0.7f);
        Play(shebuAnim, "Idle");
    }

    // The cat scampers in little hops, facing the camera; 'fade' fades it out at the end
    IEnumerator CatRun(GameObject cat, Vector3 from, Vector3 to, float time, bool fade = false)
    {
        for (float t = 0f; t < time && cat != null; t += Time.deltaTime)
        {
            float u = t / time;
            Vector3 pos = Vector3.Lerp(from, to, u) + Vector3.up * Mathf.Abs(Mathf.Sin(t * 22f)) * 0.08f;
            cat.transform.SetPositionAndRotation(pos, FaceCamera(pos));
            yield return null;
        }
        if (cat == null) yield break;
        cat.transform.position = to;
        if (fade) yield return FadeOut(cat, 0.2f);
    }

    // ---------------------------------------------------------------- Ctrl+2 PUDDLE PORTAL (Firm)
    // Two puddles: one at Shebu's feet, one under Brutus. Shebu sinks into his.
    // Left / Right picks a puddle, E jumps out of it. Brutus's puddle = an uppercut headbutt from below:
    // Brutus pops up, stagger and Dizzy. The other one = Shebu pops out beside him for a small hit.
    IEnumerator PuddlePortal()
    {
        Vector3 ground = Vector3.up * 0.03f;
        GameObject[] puddles =
        {
            Spawn(puddlePrefab, shebu.position + ground, Quaternion.identity),
            Spawn(puddlePrefab, brutus.position + ground, Quaternion.identity),
        };
        for (float t = 0f; t < 0.2f; t += Time.deltaTime)
        {
            foreach (GameObject p in puddles) p.transform.localScale = Vector3.one * puddleSize * (t / 0.2f);
            yield return null;
        }

        // Shebu sinks into his puddle (under the floor, out of sight)
        Play(shebuAnim, "HoldGround", 0.1f);
        Spawn(dustRingPrefab, shebu.position + Vector3.up * 0.1f, Quaternion.identity).transform.localScale = Vector3.one * 0.6f;
        yield return Slide(shebu, shebu.position - Vector3.up * 1.5f, sinkTime);

        // Pick: Left / Right moves between the puddles as they sit on screen, E jumps out
        int left = Vector3.Dot(puddles[1].transform.position - puddles[0].transform.position, view.right) < 0f ? 1 : 0;
        int pick = 0;   // starts on his own puddle
        bool chosen = false;
        Keyboard kb = Keyboard.current;
        for (float t = 0f; t < puddlePickTime; t += Time.deltaTime)
        {
            if (kb != null && kb.leftArrowKey.wasPressedThisFrame) pick = left;
            if (kb != null && kb.rightArrowKey.wasPressedThisFrame) pick = 1 - left;
            if (PressedE) { chosen = true; break; }
            for (int i = 0; i < 2; i++)
            {
                bool on = i == pick;
                puddles[i].transform.localScale = Vector3.one * puddleSize * (on ? 1.15f + 0.05f * Mathf.Sin(t * 14f) : 1f);
                foreach (SpriteRenderer sr in puddles[i].GetComponentsInChildren<SpriteRenderer>())
                    sr.color = on ? new Color(1f, 0.9f, 0.55f) : new Color(0.65f, 0.75f, 0.85f, 0.85f);
            }
            prompt.text = "LEFT / RIGHT, then E\n<size=50%>" + (pick == 1 ? "Brutus's puddle" : "your puddle") + "  " + Mathf.CeilToInt(puddlePickTime - t) + "</size>";
            yield return null;
        }
        bool good = chosen && pick == 1;
        prompt.text = good ? "GOOD" : "MISS";

        if (good)
        {
            // Bursts out right under him: uppercut headbutt, Brutus pops up
            Vector3 under = brutus.position + ToShebu * 0.3f;
            shebu.SetPositionAndRotation(under - Vector3.up * 1.2f, Quaternion.LookRotation(-ToShebu));
            Play(shebuAnim, "Parry", 0.05f);
            Spawn(dustRingPrefab, brutus.position + Vector3.up * 0.1f, Quaternion.identity).transform.localScale = Vector3.one * 1.3f;
            yield return Slide(shebu, under + Vector3.up * 0.3f, 0.12f);
            Play(brutusAnim, "Stagger", 0.05f);
            brutusStatus.Add(LabStatus.Dizzy, portalDizzyTurns);
            string note = HitBrutus(LabKind.Firm, portalDrop, portalStagger);
            HitFeel(brutus, BrutusCentre - Vector3.up * 0.3f, Vector3.zero, 0.8f, lastDrop, BrutusNumberColor, false); // he pops up instead
            yield return new WaitForSecondsRealtime(hitStopHeavy);
            StartCoroutine(PopUp(brutus, portalPop, 0.5f));
            yield return Slide(shebu, under + ToShebu * 0.9f, 0.25f);
            ShowResult(true, "  UPPERCUT HEADBUTT  DIZZY " + portalDizzyTurns + note);
            yield return new WaitForSeconds(0.5f);
        }
        else
        {
            // Out of the wrong puddle: he pops up beside Brutus for a small bite
            Vector3 side = Vector3.Cross(Vector3.up, ToShebu);
            Vector3 beside = brutus.position + side * 1.3f;
            shebu.SetPositionAndRotation(beside - Vector3.up * 1.2f, Quaternion.LookRotation(-side));
            yield return Slide(shebu, beside, 0.15f);
            Play(shebuAnim, "Parry", 0.05f);
            Spawn(hitSparkPrefab, BrutusCentre + side * 0.6f, Quaternion.identity);
            Play(brutusAnim, "Hurt", 0.05f);
            Shake(0.4f);
            ShowResult(false, "  wrong puddle: a small bite" + HitBrutus(LabKind.Firm, 3f, 5f));
            yield return new WaitForSeconds(0.4f);
        }

        foreach (GameObject p in puddles) StartCoroutine(FadeOut(p, 0.3f));
        Play(shebuAnim, "Idle");
    }

    // Up and back down on an arc, where it started
    IEnumerator PopUp(Transform t, float height, float time)
    {
        Vector3 start = t.position;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            float u = e / time;
            t.position = start + Vector3.up * (4f * height * u * (1f - u));
            yield return null;
        }
        t.position = start;
        Spawn(dustRingPrefab, start + Vector3.up * 0.05f, Quaternion.identity);
        Shake(0.6f);
    }

    // ---------------------------------------------------------------- Ctrl+3 TILE DRIFT (Gentle)
    // Hold A or D (claws scrabbling on the tiles), then tap the other key while the needle is in the gold:
    // Shebu drift-slides sideways into Brutus's legs. Good = Brutus flops over (stagger) and is Sleepy for 1 turn.
    IEnumerator TileDrift()
    {
        Keyboard kb = Keyboard.current;
        prompt.text = "HOLD A or D";
        Play(shebuAnim, "Run");
        shebuAnim.speed = 1.8f;   // paws spinning in place

        // Wait for a direction to be held long enough
        KeyControl hold = null;
        float held = 0f;
        for (float t = 0f; t < 3f && held < driftHoldTime; t += Time.deltaTime)
        {
            KeyControl now = kb == null ? null : kb.aKey.isPressed ? kb.aKey : kb.dKey.isPressed ? kb.dKey : null;
            if (now != null && now == hold) held += Time.deltaTime;
            else { hold = now; held = 0f; }
            yield return null;
        }

        bool good = false;
        if (hold != null && held >= driftHoldTime)
        {
            KeyControl tap = hold == kb.aKey ? kb.dKey : kb.aKey;
            string tapName = tap == kb.aKey ? "A" : "D";
            yield return NeedleGauge("TAP " + tapName + "!\n<size=50%>in the gold to drift</size>", g => good = g, () => tap.wasPressedThisFrame);
        }
        else prompt.text = "MISS";
        shebuAnim.speed = 1f;

        // The drift: curve out to the held side, then slide sideways into his legs
        float sideSign = hold != null && kb != null && hold == kb.aKey ? -1f : 1f;
        Vector3 side = view.right;
        side.y = 0f;
        side = side.normalized * sideSign;   // screen right for D, left for A
        Vector3 a = shebu.position;
        Vector3 c = good ? brutus.position + ToShebu * 0.6f : brutus.position + ToShebu * 0.8f - side * 1.6f;
        Vector3 b = Vector3.Lerp(a, c, 0.5f) + side * driftSwing;
        GameObject lines = Spawn(speedLinesPrefab, shebu.position, shebu.rotation, shebu);
        Play(shebuAnim, "Dodge", 0.05f);
        float nextPuff = 0f;
        for (float t = 0f; t < driftTime; t += Time.deltaTime)
        {
            float u = t / driftTime;
            Vector3 pos = (1 - u) * (1 - u) * a + 2f * (1 - u) * u * b + u * u * c;
            Vector3 tangent = 2f * (1 - u) * (b - a) + 2f * u * (c - b);
            tangent.y = 0f;
            shebu.position = pos;
            if (tangent.sqrMagnitude > 0.001f) shebu.rotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, 70f * sideSign, 0f); // body turned sideways
            if (t >= nextPuff)
            {
                Spawn(dustRingPrefab, pos + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 0.4f;
                nextPuff += 0.06f;
            }
            yield return null;
        }
        foreach (TrailRenderer tr in lines.GetComponentsInChildren<TrailRenderer>()) tr.emitting = false;
        Destroy(lines, 0.5f);

        if (good)
        {
            Spawn(hitSparkPrefab, brutus.position + ToShebu * 0.4f + Vector3.up * 0.3f, Quaternion.identity);
            Play(brutusAnim, "Stagger", 0.05f);
            brutusStatus.Add(LabStatus.Sleepy, driftSleepyTurns);
            string note = HitBrutus(LabKind.Gentle, driftDrop, driftStagger);
            yield return HitStop();
            Shake(1f);
            ShowResult(true, "  LEGS SWEPT: FLOPPED  SLEEPY " + driftSleepyTurns + ": slower next wind-up" + note);
            Vector3 push = c - b;
            push.y = 0f;
            yield return FlopOver(brutus, push.normalized);
        }
        else
        {
            Play(shebuAnim, "Hurt", 0.05f);   // spins out on the tiles
            ShowResult(false, "  spun out past his legs");
            yield return new WaitForSeconds(0.5f);
        }
        Play(shebuAnim, "Idle");
    }

    // Tips over sideways (away from 'push'), lies there a moment, gets back up
    IEnumerator FlopOver(Transform t, Vector3 push)
    {
        Quaternion up = t.rotation;
        Vector3 axis = Vector3.Cross(Vector3.up, push).normalized;
        if (axis.sqrMagnitude < 0.01f) axis = t.forward;
        Quaternion down = Quaternion.AngleAxis(70f, axis) * up;
        yield return TurnTo(t, down, 0.2f);
        Spawn(dustRingPrefab, t.position + push * 0.8f + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 1.4f;
        Shake(0.6f);
        yield return new WaitForSeconds(0.5f);
        yield return TurnTo(t, up, 0.35f);
    }

    // ---------------------------------------------------------------- Ctrl+4 WELCOME HOME RUSH (Ultimate)
    // A gold trail: Shebu rushes through Brutus 5 times, each pass faster. Press E as he goes through.
    // Every hit adds stagger; all 5 = the RESPECT finisher.
    IEnumerator WelcomeHomeRush()
    {
        GameObject lines = Spawn(speedLinesPrefab, shebu.position, shebu.rotation, shebu);
        foreach (TrailRenderer tr in lines.GetComponentsInChildren<TrailRenderer>())
        {
            tr.startColor = Gold;
            tr.endColor = new Color(Gold.r, Gold.g, Gold.b, 0f);
        }
        Play(shebuAnim, "Run");

        // First pass starts on Shebu's side of Brutus
        Vector3 centre = brutus.position;
        float angle = Mathf.Atan2(ToShebu.z, ToShebu.x);
        Vector3 Point(float a) => centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rushRadius;
        yield return MoveTo(shebu, Point(angle), 0.25f);

        int hits = 0, perfects = 0;
        float stagger = 0f;
        float pass = rushFirstPass;
        for (int i = 0; i < rushPasses; i++)
        {
            // Straight through Brutus to the far side; the ring on him closes as Shebu reaches him
            Vector3 from = Point(angle), to = Point(angle + Mathf.PI);
            shebu.rotation = Quaternion.LookRotation(to - from);
            shebuAnim.speed = 2f * rushRadius / pass / runClipSpeed;
            int grade = -1;
            StartCoroutine(TimedRing(() => BrutusCentre, cueRingSize * 1.3f, pass * 0.5f, g => grade = g));
            bool struck = false;
            for (float t = 0f; t < pass || grade < 0; t += Time.deltaTime)
            {
                shebu.position = Vector3.Lerp(from, to, Mathf.Clamp01(t / pass));
                if (grade >= 0 && !struck)
                {
                    struck = true;
                    prompt.text = GradeText(grade) + "  " + (i + 1) + "/" + rushPasses;
                    if (grade > 0)
                    {
                        hits++;
                        if (grade == 2) perfects++;
                        Spawn(hitSparkPrefab, BrutusCentre, Quaternion.identity);
                        brutusAnim.Play("Hurt", 0, 0f);   // restart the flinch every pass
                        stagger += rushPassStagger;
                        StaggerBrutus(rushPassStagger);
                        Shake(0.4f + 0.15f * i);
                    }
                }
                yield return null;
            }

            // Skid round the edge to the next pass's start, a little further round each time
            float next = angle + Mathf.PI + Mathf.PI / 5f;
            float turn = pass * 0.25f;
            for (float t = 0f; t < turn; t += Time.deltaTime)
            {
                float a = Mathf.Lerp(angle + Mathf.PI, next, t / turn);
                shebu.position = Point(a);
                yield return null;
            }
            angle = next;
            pass *= rushSpeedUp;
        }
        shebuAnim.speed = 1f;
        foreach (TrailRenderer tr in lines.GetComponentsInChildren<TrailRenderer>()) tr.emitting = false;
        Destroy(lines, 0.5f);
        Play(shebuAnim, "Idle", 0.1f);
        shebu.rotation = Quaternion.LookRotation(FlatTo(brutus.position, shebu.position));

        string note = hits > 0 ? HitBrutus(LabKind.Ultimate, rushPassDrop * hits, 0f) : "";
        string tally = "  " + hits + "/" + rushPasses + " PASSES (" + perfects + " PERFECT)  +" + Mathf.RoundToInt(stagger) + " STAGGER";
        if (hits == rushPasses)
        {
            // The finisher
            note += HitBrutus(LabKind.Ultimate, rushFinisherDrop, 0f);
            Spawn(hitSparkPrefab, BrutusCentre, Quaternion.identity).transform.localScale = Vector3.one * 2.2f;
            Spawn(dustRingPrefab, brutus.position + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 2f;
            Play(brutusAnim, "Respect", 0.1f);
            yield return HitStop();
            Shake(2f);
            prompt.text = "<size=180%><color=#FFB627>RESPECT</color></size>";
            ShowResult(true, tally + note);
            yield return new WaitForSeconds(1.4f);
        }
        else
        {
            prompt.text = "";
            ShowResult(hits >= 3, tally + note);
            yield return new WaitForSeconds(0.5f);
        }
    }

    // ---------------------------------------------------------------- hit feel (every attack uses this)

    // One hit landing on 'target': spark at 'at', hit-stop, camera shake, a squash pop on the target,
    // a knockback along 'push' (slides back, then returns) and a damage number.
    // 'weight' runs from 0 (a light jab) to 1 (a finisher). 'number' <= 0 shows no number.
    public void HitFeel(Transform target, Vector3 at, Vector3 push, float weight, float number, Color numberColor, bool knock = true)
    {
        weight = Mathf.Clamp01(weight);
        Spawn(hitSparkPrefab, at, Quaternion.identity).transform.localScale = Vector3.one * Mathf.Lerp(sparkLight, sparkHeavy, weight);
        Shake(Mathf.Lerp(shakeLight, shakeHeavy, weight));
        Freeze(Mathf.Lerp(hitStopLight, hitStopHeavy, weight), hitStopScale);
        Punch(target, Mathf.Lerp(punchLight, punchHeavy, weight));
        if (knock) Knockback(target, push, Mathf.Lerp(knockLight, knockHeavy, weight));
        if (number > 0.5f)
            DamageNumber(target.position + Vector3.up * (target == brutus ? numberHeightBrutus : numberHeightDog), number, numberColor);
    }

    // Gold when the last hit found his weak spot, white otherwise
    public Color BrutusNumberColor => lastWeak ? numberGold : numberWhite;

    // Hit-stop or slow-mo for 'realSeconds'. Overlapping ones merge: the longest time, the slowest scale.
    public void Freeze(float realSeconds, float scale)
    {
        if (Time.unscaledTime >= freezeUntil) freezeScale = scale;
        else freezeScale = Mathf.Min(freezeScale, scale);
        freezeUntil = Mathf.Max(freezeUntil, Time.unscaledTime + realSeconds);
        Time.timeScale = freezeScale;
    }

    // Squash, then a little stretch, then back to its normal scale
    public void Punch(Transform t, float amount)
    {
        if (punching.TryGetValue(t, out Coroutine running) && running != null) StopCoroutine(running);
        punching[t] = StartCoroutine(PunchRoutine(t, amount));
    }

    IEnumerator PunchRoutine(Transform t, float amount)
    {
        if (!restScale.TryGetValue(t, out Vector3 rest)) restScale[t] = rest = t.localScale;
        for (float e = 0f; e < punchTime; e += Time.deltaTime)
        {
            float u = e / punchTime;
            float k = amount * Mathf.Sin(u * Mathf.PI * 2f) * (1f - u);   // + squash, - stretch
            t.localScale = Vector3.Scale(rest, new Vector3(1f + k * 0.5f, 1f - k, 1f + k * 0.5f));
            yield return null;
        }
        t.localScale = rest;
        punching.Remove(t);
    }

    // Slides 'dist' along 'push', holds, and slides back to where it was before the first of any overlapping hits
    public void Knockback(Transform t, Vector3 push, float dist)
    {
        push.y = 0f;
        if (push.sqrMagnitude < 0.0001f || dist <= 0f) return;
        Vector3 rest = t.position;
        if (knocking.TryGetValue(t, out Coroutine running) && running != null)
        {
            StopCoroutine(running);
            rest = knockRest[t];
        }
        knockRest[t] = rest;
        knocking[t] = StartCoroutine(KnockRoutine(t, rest, push.normalized * dist));
    }

    IEnumerator KnockRoutine(Transform t, Vector3 rest, Vector3 offset)
    {
        Vector3 from = t.position, back = rest + offset;
        for (float e = 0f; e < knockOutTime; e += Time.deltaTime)
        {
            float u = e / knockOutTime;
            t.position = Vector3.Lerp(from, back, 1f - (1f - u) * (1f - u));
            yield return null;
        }
        t.position = back;
        yield return new WaitForSeconds(knockHoldTime);
        for (float e = 0f; e < knockReturnTime; e += Time.deltaTime)
        {
            float u = e / knockReturnTime;
            t.position = Vector3.Lerp(back, rest, u * u * (3f - 2f * u));
            yield return null;
        }
        t.position = rest;
        knocking.Remove(t);
        knockRest.Remove(t);
    }

    // A number that pops up, rises and fades (it keeps moving through hit-stop)
    public void DamageNumber(Vector3 at, float amount, Color color)
    {
        StartCoroutine(NumberRoutine(at, Mathf.RoundToInt(amount).ToString(), color));
    }

    IEnumerator NumberRoutine(Vector3 at, string text, Color color)
    {
        GameObject go;
        TMP_Text label;
        if (damageNumberPrefab != null)
        {
            go = Spawn(damageNumberPrefab, at, FaceCamera(at));
            label = go.GetComponentInChildren<TMP_Text>();
        }
        else
        {
            go = new GameObject("DamageNumber");
            spawned.Add(go);
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.font = shebuLabel != null ? shebuLabel.font : prompt.font;
            tmp.fontSize = numberSize;
            tmp.alignment = TextAlignmentOptions.Center;
            label = tmp;
        }
        label.text = text;
        label.color = color;

        Vector3 drift = view.right * UnityEngine.Random.Range(-0.25f, 0.25f);
        Vector3 scale = go.transform.localScale;
        for (float t = 0f; t < numberTime; t += Time.unscaledDeltaTime)
        {
            float u = t / numberTime;
            Vector3 pos = at + Vector3.up * numberRise * (1f - (1f - u) * (1f - u)) + drift * u;
            go.transform.SetPositionAndRotation(pos, FaceCamera(pos));
            float pop = u < 0.12f ? Mathf.Lerp(0.3f, 1.35f, u / 0.12f) : Mathf.Lerp(1.35f, 1f, Mathf.Clamp01((u - 0.12f) / 0.15f));
            go.transform.localScale = scale * pop;
            label.alpha = u < 0.7f ? 1f : 1f - (u - 0.7f) / 0.3f;
            yield return null;
        }
        Destroy(go);
    }

    // The dog flashes red for a moment (every material on it tinted, then put back)
    public void FlashRed(Transform dog)
    {
        StartCoroutine(FlashRoutine(dog));
    }

    IEnumerator FlashRoutine(Transform dog)
    {
        Renderer[] rends = dog.GetComponentsInChildren<Renderer>();
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        for (float t = 0f; t < hurtFlashTime; t += Time.unscaledDeltaTime)
        {
            float k = 1f - t / hurtFlashTime;
            foreach (Renderer r in rends)
            {
                if (!(r is SkinnedMeshRenderer || r is MeshRenderer)) continue;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    block.Clear();
                    if (mats[i].HasProperty("_BaseColor")) block.SetColor("_BaseColor", Color.Lerp(mats[i].GetColor("_BaseColor"), hurtFlashColor, k));
                    if (mats[i].HasProperty("_Color")) block.SetColor("_Color", Color.Lerp(mats[i].GetColor("_Color"), hurtFlashColor, k));
                    r.SetPropertyBlock(block, i);
                }
            }
            yield return null;
        }
        ClearFlash(dog);
    }

    void ClearFlash(Transform dog)
    {
        if (dog == null) return;
        MaterialPropertyBlock empty = new MaterialPropertyBlock();
        foreach (Renderer r in dog.GetComponentsInChildren<Renderer>())
        {
            if (!(r is SkinnedMeshRenderer || r is MeshRenderer)) continue;
            for (int i = 0; i < r.sharedMaterials.Length; i++) r.SetPropertyBlock(empty, i);
        }
    }

    // ---------------------------------------------------------------- shared mini-games (Milo uses these too)

    // A ring that closes onto an inner ring: press E as they meet.
    // 'where' is read every frame, so the ring can follow a running dog.
    // Reports 2 = PERFECT, 1 = GOOD, 0 = MISS through 'done'.
    // 'good' and 'perfect' (full widths in seconds) replace hitWindow / perfectWindow when set.
    public IEnumerator TimedRing(Func<Vector3> where, float size, float lead, Action<int> done, float good = -1f, float perfect = -1f)
    {
        float goodHalf = (good > 0f ? good : hitWindow) * 0.5f;
        float perfectHalf = (perfect > 0f ? perfect : perfectWindow) * 0.5f;
        GameObject ring = Spawn(timingRingPrefab, where(), FaceCamera(where()));
        Transform shrink = ring.transform.Find("Shrink");
        LineRenderer line = shrink.GetComponent<LineRenderer>();

        int grade = 0;
        for (float t = 0f; t < lead + goodHalf; t += Time.deltaTime)
        {
            // Follow, face the camera, and close onto the inner ring exactly at 'lead'
            Vector3 p = where();
            ring.transform.SetPositionAndRotation(p, FaceCamera(p));
            ring.transform.localScale = Vector3.one * size;
            shrink.localScale = Vector3.one * Mathf.LerpUnclamped(2.5f, 1f, t / lead);

            // White = too early, green = GOOD, gold = PERFECT
            float off = Mathf.Abs(t - lead);
            SetLineColor(line, off <= perfectHalf ? Gold : off <= goodHalf ? Color.green : Color.white);

            // Only the first press counts, so mashing doesn't work
            if (PressedE)
            {
                grade = off <= perfectHalf ? 2 : off <= goodHalf ? 1 : 0;
                break;
            }
            yield return null;
        }
        Destroy(ring);
        done(grade);
    }

    // The needle gauge: press E once while the needle is in the gold. Reports true for a hit.
    // 'press' swaps E for another key (Tile Drift taps A or D).
    public IEnumerator NeedleGauge(string hint, Action<bool> done, Func<bool> press = null)
    {
        float half = needleGoldWidth * 0.5f;
        puppyGold.anchorMin = new Vector2(0.5f - half, 0f);
        puppyGold.anchorMax = new Vector2(0.5f + half, 1f);
        puppyGauge.SetActive(true);
        prompt.text = hint;

        // The needle sweeps back and forth until E is pressed (or time runs out)
        float pos = 0f;
        bool pressed = false;
        for (float t = 0f; t < needleTimeout; t += Time.deltaTime)
        {
            pos = Mathf.PingPong(t / needleSweepTime, 1f);
            puppyNeedle.anchorMin = puppyNeedle.anchorMax = new Vector2(pos, 0.5f);
            if (press != null ? press() : PressedE) { pressed = true; break; }
            yield return null;
        }
        prompt.text = "";

        bool good = pressed && Mathf.Abs(pos - 0.5f) <= half;
        prompt.text = good ? "GOOD" : "MISS";
        yield return new WaitForSeconds(0.3f); // needle stays where it stopped
        puppyGauge.SetActive(false);
        prompt.text = "";
        done(good);
    }

    public static string GradeText(int grade)
    {
        return grade == 2 ? "PERFECT!" : grade == 1 ? "GOOD" : "MISS";
    }

    // ---------------------------------------------------------------- helpers

    static void Play(Animator anim, string state, float fade = 0.1f)
    {
        anim.CrossFadeInFixedTime(state, fade);
    }

    public void Shake(float force)
    {
        if (cam != null) cam.GenerateImpulseWithForce(force);
    }

    public void ShowResult(bool good, string extra = "")
    {
        string result = good ? "<color=#7CFC00>GOOD!</color>" : "<color=#FF5050>MISS</color>";
        resultText.text = result + extra;
    }

    // Darkens the world: 0 = normal light, 1 = darkest. 'tint' colours the sunlight on the way.
    void SetDark(float k, Color tint)
    {
        if (sun != null)
        {
            sun.intensity = Mathf.Lerp(sunIntensity, sunIntensity * darkLight, k);
            sun.color = Color.Lerp(sunColor, tint, k);
        }
        RenderSettings.ambientIntensity = Mathf.Lerp(ambientIntensity, ambientIntensity * darkLight, k);
    }

    // Spawns an effect and remembers it, so F5 can clean it up
    public GameObject Spawn(GameObject prefab, Vector3 pos, Quaternion rot, Transform parent = null)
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
    public IEnumerator FloatUp(GameObject prefab, Vector3 from, float rise, float time, float size = 1f)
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
    public static IEnumerator Slide(Transform t, Vector3 target, float time)
    {
        Vector3 from = t.position;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            if (t == null) yield break; // a copy may vanish mid-slide
            float u = e / time;
            t.position = Vector3.Lerp(from, target, 1f - (1f - u) * (1f - u));
            yield return null;
        }
        if (t != null) t.position = target;
    }

    IEnumerator HitStop()
    {
        Freeze(hitStopTime, hitStopScale);
        yield return new WaitForSecondsRealtime(hitStopTime);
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

    public static void SetLineColor(LineRenderer line, Color c)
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

    public Quaternion FaceCamera(Vector3 pos)
    {
        return Quaternion.LookRotation(pos - view.position);
    }
}
