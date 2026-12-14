using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// The three kinds of move. Brutus's mood makes him weak to one of them.
public enum LabKind { Loud, Firm, Gentle }

// Status effects in the lab. They count down at the end of each of Brutus's turns.
public enum LabStatus { Dizzy, Sleepy, Blinded, Charmed, Braced, Decoy }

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
            if (turns[i] > 0) s += (s == "" ? "" : "  ") + ((LabStatus)i).ToString().ToUpper() + " " + turns[i];
        return s;
    }
}

// Dev-only test bench for Shebu's power moves against Brutus.
// It also keeps the lab's battle numbers (Courage, Energy, Hostility, Stagger) and the statuses.
// LabMenu drives it through the public methods below.
// Hidden dev keys: F1-F4 and F6-F9 play a move directly, Shift+F9 knocks Brutus Off balance, F5 resets everything.
public class AbilityLab : MonoBehaviour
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

    // ---------------------------------------------------------------- battle state
    // Read and changed by the menu, MiloLab and BrutusLab

    [NonSerialized] public int shebuCourage, miloCourage, energy;
    [NonSerialized] public float hostility, stagger;   // stagger 0-100; Off balance at 100
    [NonSerialized] public bool offBalance;
    [NonSerialized] public bool rageForced;            // dev key: Rage Mode on whatever the Hostility
    [NonSerialized] public bool ironFurReflects;       // Iron Fur was timed well: block and reflect, not just halve
    [NonSerialized] public LabKind weakTo;
    [NonSerialized] public string mood = "";
    public readonly LabStatuses shebuStatus = new LabStatuses();
    public readonly LabStatuses miloStatus = new LabStatuses();
    public readonly LabStatuses brutusStatus = new LabStatuses();

    // Rage Mode: low Hostility (but not calmed down yet), or forced with the dev key
    public bool Rage => rageForced || (hostility > 0f && hostility <= rageAt);

    // Moods, in the same order as LabKind: proud is weak to Loud, angry to Firm, scared to Gentle
    static readonly string[] moods = { "PROUD", "ANGRY", "SCARED" };
    static readonly Color Gold = new Color(1f, 0.71f, 0.15f);

    Vector3 shebuHome, brutusHome;
    Quaternion shebuHomeRot, brutusHomeRot;
    Vector3 shebuScale;
    bool busy;
    readonly List<GameObject> spawned = new List<GameObject>();
    readonly List<GameObject> ghosts = new List<GameObject>();   // Afterimage copies of Shebu
    GameObject furShield, furGlow;                                // Iron Fur, kept while Shebu is Braced
    float sunIntensity, ambientIntensity;
    Color sunColor;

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
        ResetLab();
    }

    // The labels follow the dogs after the camera moves, so they don't lag a frame
    void OnEnable() { CinemachineCore.CameraUpdatedEvent.AddListener(PlaceLabels); }
    void OnDisable() { CinemachineCore.CameraUpdatedEvent.RemoveListener(PlaceLabels); }

    void Update()
    {
        UpdateLabels();
        UpdateLingering();

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        // Hidden dev shortcuts (not while Brutus attacks)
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
    }

    // ---------------------------------------------------------------- public API

    // 0 Sonic Bark, 1 Iron Fur, 2 Afterimage Zoomies, 3 Joy Burst,
    // 4 Contagious Yawn, 5 Dust Storm, 6 Scent Sight, 7 Moon Howl. Ignored while a move is playing.
    public void PlayAbility(int index)
    {
        if (busy) return;

        // Moon Howl is a finisher: only while Brutus is Off balance
        if (index == 7 && !offBalance)
        {
            resultText.text = "<color=#FF5050>MOON HOWL</color> needs Brutus Off balance";
            return;
        }

        switch (index)
        {
            case 0: StartCoroutine(PlayMove(SonicBark())); break;
            case 1: StartCoroutine(PlayMove(IronFur())); break;
            case 2: StartCoroutine(PlayMove(AfterimageZoomies())); break;
            case 3: StartCoroutine(PlayMove(JoyBurst())); break;
            case 4: StartCoroutine(PlayMove(ContagiousYawn())); break;
            case 5: StartCoroutine(PlayMove(DustStorm())); break;
            case 6: StartCoroutine(PlayMove(ScentSight())); break;
            case 7: StartCoroutine(PlayMove(MoonHowl())); break;
        }
    }

    // Plain attack: a quick bite, no timed press
    public void PlayAttack()
    {
        if (busy) return;
        StartCoroutine(PlayMove(QuickAttack()));
    }

    // Stops everything and puts the lab back to the start of a fight
    public void ResetLab()
    {
        StopAllCoroutines();
        Time.timeScale = 1f;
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
        int m = UnityEngine.Random.Range(0, moods.Length);
        mood = moods[m];
        weakTo = (LabKind)m;

        prompt.text = "";
        resultText.text = "";
        chargeMeter.SetActive(false);
        puppyGauge.SetActive(false);
        busy = false;
    }

    // ---------------------------------------------------------------- battle rules

    // A move lands on Brutus: Hostility drops and Stagger builds.
    // 'kind' null = no kind (plain attacks). Returns a short note for the result line.
    public string HitBrutus(LabKind? kind, float drop, float staggerGain)
    {
        string weak = "";
        if (kind.HasValue && kind.Value == weakTo)
        {
            drop *= weakBonus;
            staggerGain *= weakBonus;
            weak = "  WEAK SPOT!";
        }

        bool wasRage = Rage;
        float before = hostility;
        hostility = Mathf.Max(0f, hostility - drop);
        string note = "  -" + Mathf.RoundToInt(drop) + " HOSTILITY" + weak + StaggerBrutus(staggerGain);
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
        if (brutusLabel != null)
        {
            string tags = brutusStatus.Describe();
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
        if (milo != null) PlaceLabel(miloLabel, c, milo.milo.position + Vector3.up * dogLabelHeight);
        PlaceLabel(brutusLabel, c, brutus.position + Vector3.up * brutusLabelHeight);
    }

    static void PlaceLabel(TMP_Text label, Camera c, Vector3 world)
    {
        if (label == null) return;
        Vector3 p = c != null ? c.WorldToScreenPoint(world) : Vector3.back;
        bool visible = p.z > 0f;   // hidden when behind the camera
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

    // ---------------------------------------------------------------- ATTACK
    // Run in and bite, no timed press.
    IEnumerator QuickAttack()
    {
        Play(shebuAnim, "Run");
        yield return MoveTo(shebu, brutus.position + ToShebu * 1.2f, 0.35f);
        Play(shebuAnim, "Parry", 0.05f);
        yield return new WaitForSeconds(0.12f);

        Spawn(hitSparkPrefab, BrutusCentre + ToShebu * 0.6f, Quaternion.identity);
        Play(brutusAnim, "Hurt", 0.05f);
        Shake(0.4f);
        resultText.text = "BITE" + HitBrutus(null, 4f, 8f);
        yield return new WaitForSeconds(0.3f);
        Play(shebuAnim, "Idle");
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
        string read = "<color=#FFB627>MOOD:</color> " + mood + " (weak to " + weakTo.ToString().ToUpper() + ")";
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
        if (milo != null) milo.HowlAlong();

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
        if (milo != null)
            StartCoroutine(FloatUp(musicNotePrefab, milo.milo.position + Vector3.up * 1.2f, noteRise, noteTime));
        Shake(0.3f);
    }

    // ---------------------------------------------------------------- shared mini-games (Milo uses these too)

    // A ring that closes onto an inner ring: press E as they meet.
    // 'where' is read every frame, so the ring can follow a running dog.
    // Reports 2 = PERFECT, 1 = GOOD, 0 = MISS through 'done'.
    public IEnumerator TimedRing(Func<Vector3> where, float size, float lead, Action<int> done)
    {
        GameObject ring = Spawn(timingRingPrefab, where(), FaceCamera(where()));
        Transform shrink = ring.transform.Find("Shrink");
        LineRenderer line = shrink.GetComponent<LineRenderer>();

        int grade = 0;
        for (float t = 0f; t < lead + hitWindow * 0.5f; t += Time.deltaTime)
        {
            // Follow, face the camera, and close onto the inner ring exactly at 'lead'
            Vector3 p = where();
            ring.transform.SetPositionAndRotation(p, FaceCamera(p));
            ring.transform.localScale = Vector3.one * size;
            shrink.localScale = Vector3.one * Mathf.LerpUnclamped(2.5f, 1f, t / lead);

            // White = too early, green = GOOD, gold = PERFECT
            float off = Mathf.Abs(t - lead);
            SetLineColor(line, off <= perfectWindow * 0.5f ? Gold : off <= hitWindow * 0.5f ? Color.green : Color.white);

            // Only the first press counts, so mashing doesn't work
            if (PressedE)
            {
                grade = off <= perfectWindow * 0.5f ? 2 : off <= hitWindow * 0.5f ? 1 : 0;
                break;
            }
            yield return null;
        }
        Destroy(ring);
        done(grade);
    }

    // The needle gauge: press E once while the needle is in the gold. Reports true for a hit.
    public IEnumerator NeedleGauge(string hint, Action<bool> done)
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
            if (PressedE) { pressed = true; break; }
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
    IEnumerator Slide(Transform t, Vector3 target, float time)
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
