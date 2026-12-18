using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Dev-only: BATTLE LOOP, the lab's fight (on from Play; battleLoopOnly). One full fight against Brutus with the planned loop rules:
// LOCKS:  Brutus announces a GUARD RUSH with padlocks over his head (Loud red, Firm blue, sometimes Gentle green)
//         and a countdown ("lands in N turns"). A party move of a lock's kind, landed GOOD or PERFECT on its timed
//         press, breaks one lock of that kind. All locks broken = the rush is cancelled and he goes Off balance.
//         Countdown at 0 = the rush hits every dog in the party: E on each dog's ring to block (GOOD halves it,
//         PERFECT stops it and that dog counters). Then new locks and a new countdown.
// ENERGY (the lab's Energy, max 6 while the loop is on): every normal attack is free and gives +1 (+perfectEnergyBonus
//         on a PERFECT), every lock broken +1, a block +2 PERFECT / +1 GOOD, and +1 at the start of each round.
//         Team moves and finishers cost Energy; sniffing is free.   // ★ CHANGED (was combo points)
// SPIRIT LAYER (K, spiritLayer): during a finisher the scene dims, a gold glow and wisps rise, and a giant see-through
//         spirit Shebu howls beside the party, then fades.   // ★ NEW
// HOLD-UP: Brutus Off balance = the FINISHER for this party (ends the fight: BEATEN BACK) or TALK
//         (offer what he likes: right = Hostility 0 and RESPECT, wrong = a small drop and the hold-up stays).
//         Pip's sniff reads his mood and his favorite; Shebu's reads the mood only.
// LabMenu drives it (its MOVES list, R sniff, the hold-up pages, and Brutus's loop turn).
// Travel is code (RunIn / MoveTo); the attack clips play in place. The locks and the HUD are built at runtime.
public partial class AbilityLab
{
    [Header("Battle Loop: the lab's fight (on from Play, no restart)")]   // ★ CHANGED
    public bool battleLoopOnly = true;        // ★ NEW the Battle Loop replaces the old lab battle: on at Start, no F5 restart, no dev keys

    [Header("Battle Loop: Guard Rush and locks")]   // ★ CHANGED
    public int rushCountdown = 2;             // Brutus turns from the announcement to the rush
    [Range(0f, 1f)]
    public float threeLockChance = 0.35f;     // how often the rush has a third (Gentle) lock
    public int rushPower = 9;                 // Courage each dog loses with every lock still on (fewer locks = less)
    public float rushRunSpeed = 8f;
    public float rushStopGap = 1.6f;          // he stops this far in front of the dogs
    public float blockSpacing = 0.45f;        // seconds between the dogs' block rings
    public float counterDrop = 4f;
    public float counterStagger = 25f;
    public float lockHeight = 3.2f;           // the padlocks, above Brutus's feet
    public float lockSpacing = 0.5f;
    public Color loudLockColor = new Color(1f, 0.35f, 0.31f);
    public Color firmLockColor = new Color(0.43f, 0.76f, 1f);
    public Color gentleLockColor = new Color(0.37f, 0.83f, 0.55f);

    [Header("Battle Loop: Energy (replaces combo points)")]   // ★ CHANGED
    public int loopMaxEnergy = 6;             // ★ NEW the lab's maxEnergy while the loop is on (the GDD value)
    public int loopStartEnergy = 3;           // ★ NEW Energy at the start of a loop fight
    public int loopRoundRefill = 1;           // ★ NEW Energy back at the start of each round (Shebu's turn)
    public int attackEnergy = 1;              // ★ NEW every normal attack gives this
    public int perfectEnergyBonus = 0;        // ★ NEW extra on a PERFECT press of a normal attack
    public int lockEnergy = 1;                // ★ NEW each lock broken
    public int sandwichCost = 3;
    public int bodyBlockCost = 1;
    public int legDashCost = 2;
    public int pandesalCost = 1;

    [Header("Battle Loop: hold-up")]
    public int[] finisherCost = { 2, 3, 3, 4 };            // Kaya Ko 'To, Sabay Tahol, Silip-Sunggab, Tropa Pile-On
    public float[] finisherDrop = { 50f, 60f, 60f, 75f };
    public float talkWrongDrop = 5f;

    [Header("Battle Loop: spirit layer (K) during the finishers")]   // ★ NEW
    public bool spiritLayer = true;                                    // ★ NEW off = the finishers play without it
    public Material spiritMaterial;                                    // ★ NEW DEV_SpiritDog.mat (see-through, glowing); made in code if empty
    public Color spiritColor = new Color(1f, 0.8f, 0.42f, 0.55f);      // ★ NEW
    public Color spiritWispColor = new Color(1f, 0.86f, 0.5f, 0.9f);   // ★ NEW
    public Color spiritLight = new Color(1f, 0.7f, 0.38f);             // ★ NEW the dimmed sun's tint
    [Range(0f, 1f)] public float spiritDim = 0.7f;                     // ★ NEW how dark the scene gets
    public Vector3 spiritOffset = new Vector3(-2.6f, 0f, 0.6f);        // ★ NEW from the party centre: right, up, toward Brutus
    public float spiritScale = 2.6f;                                   // ★ NEW the spirit dog's size (Shebu = 1)
    public float spiritRiseTime = 0.6f;                                // ★ NEW
    public float spiritLead = 0.5f;                                    // ★ NEW the spirit rises this long before the dogs move
    public float spiritFadeTime = 0.9f;                                // ★ NEW

    // The finisher for each party: Shebu alone, + Milo, + Pip, all three
    public static readonly string[] finisherNames = { "KAYA KO 'TO", "SABAY TAHOL", "SILIP-SUNGGAB", "TROPA PILE-ON" };

    [NonSerialized] public bool loopOn;       // Battle Loop mode (LabMenu's P)
    [NonSerialized] public bool loopOver;     // the fight has ended (BEATEN BACK or RESPECT)
    int normalMaxEnergy = -1;                 // ★ NEW the lab's own maxEnergy, put back when the loop is off

    public int FinisherIndex => InParty(1) && InParty(2) ? 3 : InParty(1) ? 1 : InParty(2) ? 2 : 0;
    public string FinisherName => finisherNames[FinisherIndex];
    public int FinisherCost => finisherCost[Mathf.Min(FinisherIndex, finisherCost.Length - 1)];
    public bool LikesKnown => likesKnown;

    // The rush: its locks, and the turns left
    readonly List<LabKind> lockKinds = new List<LabKind>();
    readonly List<bool> lockOn = new List<bool>();
    readonly List<GameObject> lockIcons = new List<GameObject>();
    bool rushActive;
    int rushTurns;
    bool blocking;              // Milo's Body Block is up
    bool moodKnown, likesKnown; // what the sniffs have read
    bool holdUpShown;
    GameObject lockRoot;
    TextMeshPro lockTitle, lockMood;
    readonly Vector3[] loopHome = new Vector3[3];
    readonly Quaternion[] loopHomeRot = new Quaternion[3];

    // Screen HUD: the big banner (Energy shows on the menu's header pips)   // ★ CHANGED the CP pips are gone
    GameObject hud;
    TextMeshProUGUI banner;
    float bannerStart = -10f;

    static readonly Color PerfectColor = new Color(1f, 0.89f, 0.48f);
    static readonly Color GoodColor = new Color(0.43f, 0.76f, 1f);
    static readonly Color MissColor = new Color(0.73f, 0.68f, 0.77f);

    // ---------------------------------------------------------------- mode

    // ★ NEW AbilityLab.Start calls this before its first ResetLab: the lab opens straight into the Battle Loop.
    // (Milo and Pip still stand where the scene put them, so those spots are their homes.)
    void StartInLoop()
    {
        normalMaxEnergy = maxEnergy;
        loopOn = true;
        maxEnergy = loopMaxEnergy;
        loopHome[0] = shebuHome; loopHomeRot[0] = shebuHomeRot;
        if (milo != null) { loopHome[1] = milo.milo.position; loopHomeRot[1] = milo.milo.rotation; }
        if (pip != null) { loopHome[2] = pip.pip.position; loopHomeRot[2] = pip.pip.rotation; }
    }

    // Turns the Battle Loop on or off: a fresh fight either way
    public void SetLoop(bool on)
    {
        if (normalMaxEnergy < 0) normalMaxEnergy = maxEnergy;   // ★ NEW
        loopOn = on;
        maxEnergy = on ? loopMaxEnergy : normalMaxEnergy;          // ★ NEW 6 in the loop, the lab's own value outside it
        if (milo != null) milo.ResetMilo();
        if (pip != null) pip.ResetPip();
        ResetLab();
        loopHome[0] = shebuHome; loopHomeRot[0] = shebuHomeRot;
        if (milo != null) { loopHome[1] = milo.milo.position; loopHomeRot[1] = milo.milo.rotation; }
        if (pip != null) { loopHome[2] = pip.pip.position; loopHomeRot[2] = pip.pip.rotation; }
    }

    // ResetLab calls this: a new fight, or the HUD goes away when the mode is off
    void ResetLoop()
    {
        rushActive = blocking = moodKnown = likesKnown = holdUpShown = loopOver = false;
        StopSpirit();   // ★ NEW
        lockKinds.Clear();
        lockOn.Clear();
        lockIcons.Clear();
        lockRoot = null;   // LabFx.Clear (ResetBodySet) already destroyed it
        if (!loopOn)
        {
            if (hud != null) Destroy(hud);
            hud = null;
            return;
        }
        energy = Mathf.Min(loopStartEnergy, maxEnergy);   // ★ NEW
        BuildHud();
        ShowBanner("BATTLE LOOP", "Break his locks before the GUARD RUSH lands. Sniff him first to read him.");
        NewRush();
    }

    void UpdateLoop()
    {
        if (!loopOn) return;
        UpdateLocks();
        UpdateHud();
    }

    // ---------------------------------------------------------------- locks

    void NewRush()
    {
        foreach (GameObject g in lockIcons) if (g != null) Destroy(g);
        if (lockRoot != null) Destroy(lockRoot);
        lockKinds.Clear();
        lockOn.Clear();
        lockIcons.Clear();
        lockKinds.Add(LabKind.Loud);
        lockKinds.Add(LabKind.Firm);
        if (UnityEngine.Random.value < threeLockChance) lockKinds.Add(LabKind.Gentle);
        for (int i = 0; i < lockKinds.Count; i++) lockOn.Add(true);
        rushTurns = rushCountdown;
        rushActive = true;

        lockRoot = LabFx.Track(new GameObject("Fx_Locks"));
        lockTitle = LabFx.Word("", Vector3.zero, Color.white, 2.2f);
        lockTitle.transform.SetParent(lockRoot.transform, false);
        lockTitle.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        lockMood = LabFx.Word("", Vector3.zero, Color.white, 1.7f);
        lockMood.transform.SetParent(lockRoot.transform, false);
        lockMood.transform.localPosition = new Vector3(0f, -0.55f, 0f);
        for (int i = 0; i < lockKinds.Count; i++) lockIcons.Add(MakeLock(lockKinds[i], i));
        lockRoot.transform.localScale = Vector3.one * 0.2f;
        StartCoroutine(LabFx.ScaleTo(lockRoot.transform, Vector3.one, 0.25f));
    }

    // A padlock from primitives: a coloured body, a ring for the shackle, the kind under it
    GameObject MakeLock(LabKind kind, int i)
    {
        Color c = LockColor(kind);
        GameObject root = new GameObject("Lock_" + kind);
        root.transform.SetParent(lockRoot.transform, false);
        root.transform.localPosition = new Vector3((i - (lockKinds.Count - 1) * 0.5f) * lockSpacing, 0f, 0f);

        GameObject body = LabFx.Shape(PrimitiveType.Cube, Vector3.zero, Vector3.one, c);
        body.name = "Body";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = Vector3.zero;
        body.transform.localScale = new Vector3(0.3f, 0.24f, 0.06f);

        LineRenderer shackle = LabFx.Ring(Vector3.zero, 0.1f, c, Vector3.forward, 0.035f);
        shackle.name = "Shackle";
        shackle.transform.SetParent(root.transform, false);
        shackle.transform.localPosition = new Vector3(0f, 0.13f, 0.02f);   // just behind the body
        shackle.transform.localRotation = Quaternion.identity;
        shackle.transform.localScale = Vector3.one * 0.1f;

        TextMeshPro label = LabFx.Word(kind.ToString().ToUpper(), Vector3.zero, c, 1.2f);
        label.transform.SetParent(root.transform, false);
        label.transform.localPosition = new Vector3(0f, -0.24f, 0f);
        return root;
    }

    Color LockColor(LabKind kind) => kind == LabKind.Loud ? loudLockColor : kind == LabKind.Firm ? firmLockColor : gentleLockColor;

    int LocksLeft
    {
        get { int n = 0; foreach (bool on in lockOn) if (on) n++; return n; }
    }

    // A landed move of this kind breaks one matching lock. Returns true if it did.
    bool BreakLock(LabKind kind)
    {
        if (!rushActive) return false;
        for (int i = 0; i < lockKinds.Count; i++)
        {
            if (!lockOn[i] || lockKinds[i] != kind) continue;
            lockOn[i] = false;
            AddEnergy(lockEnergy);   // ★ CHANGED was +1 CP
            GameObject icon = lockIcons[i];
            Color c = LockColor(kind);
            Vector3 at = icon.transform.position;
            StartCoroutine(LabFx.Burst(at, c, 18, 2.4f, 0.07f, 0.5f, PrimitiveType.Cube));
            StartCoroutine(LabFx.RingFly(at, at, 0.1f, 0.6f, 0.35f, c, at - view.position, 0.05f));
            Word("LOCK BROKEN", at + Vector3.up * 0.45f, c, 2.6f);
            StartCoroutine(BreakLockIcon(icon));
            Shake(0.3f);
            return true;
        }
        return false;
    }

    // The shackle pops open and the lock goes grey
    IEnumerator BreakLockIcon(GameObject icon)
    {
        Transform shackle = icon.transform.Find("Shackle");
        Color grey = new Color(0.42f, 0.38f, 0.44f);
        LabFx.Tint(icon, grey);
        if (shackle == null) yield break;
        Vector3 from = shackle.localPosition;
        Vector3 to = from + new Vector3(0.08f, 0.1f, 0f);
        for (float t = 0f; t < 0.2f && shackle != null; t += Time.deltaTime)
        {
            float u = t / 0.2f;
            shackle.localPosition = Vector3.Lerp(from, to, u);
            shackle.localRotation = Quaternion.Euler(0f, 0f, -35f * u);
            yield return null;
        }
    }

    // Over his head, facing the camera: the title, the padlocks, and what the sniffs have read
    void UpdateLocks()
    {
        if (lockRoot == null) return;
        bool show = rushActive && !offBalance && !loopOver;
        if (lockRoot.activeSelf != show) lockRoot.SetActive(show);
        if (!show) return;
        Vector3 at = brutus.position + Vector3.up * lockHeight;
        lockRoot.transform.SetPositionAndRotation(at, Quaternion.LookRotation(at - view.position));
        lockTitle.text = rushTurns <= 0 ? "GUARD RUSH  incoming!" : "GUARD RUSH  lands in " + rushTurns + (rushTurns == 1 ? " turn" : " turns");
        lockMood.text = moodKnown ? mood + "  ·  LIKES " + (likesKnown ? favorite : "???") : "MOOD ???  ·  LIKES ???";
    }

    // ---------------------------------------------------------------- Energy and the HUD

    public void AddEnergy(int n)   // ★ CHANGED was AddCP
    {
        energy = Mathf.Clamp(energy + n, 0, maxEnergy);   // ★ CHANGED
    }

    void BuildHud()
    {
        if (hud != null) return;
        Transform canvas = prompt.canvas.transform;
        hud = new GameObject("LoopHud", typeof(RectTransform));
        RectTransform root = hud.GetComponent<RectTransform>();
        root.SetParent(canvas, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;

        // ★ CHANGED the combo point label and pips are gone (Energy is on the menu's header pips)

        // Banner: upper middle, over a dark plate
        GameObject plate = new GameObject("BannerPlate", typeof(RectTransform), typeof(Image));
        RectTransform pr = plate.GetComponent<RectTransform>();
        pr.SetParent(root, false);
        pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f);
        pr.anchoredPosition = new Vector2(0f, 230f);
        pr.sizeDelta = new Vector2(1100f, 170f);
        plate.GetComponent<Image>().color = new Color(0.08f, 0.04f, 0.12f, 0.8f);
        banner = HudText("", 84f, new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(1100f, 170f));
        banner.transform.SetParent(plate.transform, true);
        plate.SetActive(false);
    }

    TextMeshProUGUI HudText(string text, float size, Vector2 anchor, Vector2 pos, Vector2 box)
    {
        GameObject g = new GameObject("HudText", typeof(RectTransform));
        RectTransform r = g.GetComponent<RectTransform>();
        r.SetParent(hud.transform, false);
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = new Vector2(anchor.x, anchor.y);
        r.anchoredPosition = pos;
        r.sizeDelta = box;
        TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>();
        t.font = prompt.font;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.text = text;
        t.raycastTarget = false;
        return t;
    }

    void UpdateHud()
    {
        if (hud == null) return;   // ★ CHANGED no CP pips to colour

        // The banner pops in, then stays (a fight's end) or fades after a few seconds
        GameObject plate = banner.transform.parent.gameObject;
        float age = Time.unscaledTime - bannerStart;
        bool on = loopOver || age < 3.2f;
        if (plate.activeSelf != on) plate.SetActive(on);
        if (!on) return;
        float u = Mathf.Clamp01(age * 5f);
        plate.transform.localScale = Vector3.one * (0.6f + 0.4f * Mathf.Sin(u * Mathf.PI * 0.5f));
    }

    void ShowBanner(string title, string sub, Color? c = null)
    {
        if (banner == null) return;
        string hex = ColorUtility.ToHtmlStringRGB(c ?? Gold);
        banner.text = "<color=#" + hex + ">" + title + "</color>" + (sub != "" ? "\n<size=34%><color=#F6EFE2>" + sub + "</color></size>" : "");
        bannerStart = Time.unscaledTime;
    }

    // ---------------------------------------------------------------- moves (LabMenu's MOVES list and R sniff)

    // Who a move needs in the party, so the list can hide it
    public bool LoopMoveShown(string id)
    {
        switch (id)
        {
            case "headbutt": case "check": case "block": return InParty(1);
            case "sandwich": return InParty(1);
            case "nip": case "offer": case "dash": case "sniff_pip": return InParty(2);
            default: return true;
        }
    }

    public int LoopMoveCost(string id)
    {
        switch (id)
        {
            case "sandwich": return sandwichCost;
            case "block": return bodyBlockCost;
            case "dash": return legDashCost;
            case "offer": return pandesalCost;
            default: return 0;
        }
    }

    // Plays a Battle Loop move (and pays its Energy). Ignored while anything plays.
    public void PlayLoopMove(string id)
    {
        if (busy || !LoopMoveShown(id) || LoopMoveCost(id) > energy) return;   // ★ CHANGED Energy
        energy -= LoopMoveCost(id);   // ★ CHANGED
        resultText.text = "";
        switch (id)
        {
            case "bite": StartCoroutine(LoopRun(LoopBite(), 0)); break;
            case "pounce": StartCoroutine(LoopRun(LoopPounce(), 0)); break;
            case "bow": StartCoroutine(LoopRun(LoopPlayBow(), 0)); break;
            case "sniff_shebu": StartCoroutine(LoopRun(LoopSniff(0), 0)); break;
            case "headbutt": StartCoroutine(LoopRun(LoopMilo(true), 1)); break;
            case "check": StartCoroutine(LoopRun(LoopMilo(false), 1)); break;
            case "block": StartCoroutine(LoopRun(LoopBodyBlock())); break;
            case "sandwich": StartCoroutine(LoopRun(LoopSandwich(), 0, 1)); break;
            case "nip": StartCoroutine(LoopRun(LoopNip(), 2)); break;
            case "offer": StartCoroutine(LoopRun(LoopOffer(), 2)); break;
            case "dash": StartCoroutine(LoopRun(LoopLegDash(), 2)); break;
            case "sniff_pip": StartCoroutine(LoopRun(LoopSniff(2), 2)); break;
        }
    }

    // Plays a move, then sends the dogs that took part home. A rush with every lock broken is cancelled here.
    IEnumerator LoopRun(IEnumerator move, params int[] dogs)
    {
        busy = true;
        yield return move;
        prompt.text = "";
        yield return new WaitForSeconds(0.35f);
        List<Coroutine> runs = new List<Coroutine>();
        foreach (int who in dogs) runs.Add(StartCoroutine(GoHome(who)));
        foreach (Coroutine c in runs) yield return c;
        if (rushActive && LocksLeft == 0) yield return CancelRush();
        else if (!offBalance && !loopOver) Play(brutusAnim, "Idle", 0.25f);
        busy = false;
    }

    IEnumerator GoHome(int who)
    {
        if (who == 1 && blocking) blocking = false;   // Milo leaves his block when he moves again
        Transform d = DogOf(who);
        Animator a = AnimOf(who);
        Vector3 home = LoopHomeOf(who);
        float dist = Vector3.Distance(d.position, home);
        if (dist > 0.05f)
        {
            a.speed = 1f;
            Play(a, "Run");
            yield return MoveTo(d, home, dist / runSpeed);
        }
        d.rotation = who == 0 ? shebuHomeRot : loopHomeRot[who];
        if (restScale.TryGetValue(d, out Vector3 s)) d.localScale = s;
        Play(a, "Idle", 0.15f);
    }

    Vector3 LoopHomeOf(int who) => who == 0 ? shebuHome : loopHome[who];

    // Where a dog of 'size' (Shebu = 1) stands so its clip carries its nose onto Brutus
    Vector3 StrikeSpot(Transform dog, float reach, float size = 1f, float turn = 0f)
    {
        Vector3 dir = Quaternion.Euler(0f, turn, 0f) * FlatTo(dog.position, brutus.position);
        return brutus.position + dir * (contactGap - (1f - size) * 0.67f + reach * size);
    }

    // How long RunIn will take to reach the clip's hit frame (same motion as RunIn), so a ring can close on it
    float RunInTime(Transform dog, Vector3 to, int frame, float speedScale)
    {
        float speed = attackRunSpeed * speedScale;
        float dist = Vector3.Distance(dog.position, to);
        float accelDist = speed * attackRunAccel * 0.5f;
        float travel = dist <= accelDist ? Mathf.Sqrt(2f * dist * attackRunAccel / Mathf.Max(0.01f, speed))
            : attackRunAccel + (dist - accelDist) / speed;
        return Mathf.Max(0f, travel - attackBlendEarly) + frame / clipFps;
    }

    // Runs a dog in with its attack clip while a ring closes on the hit frame. Reports the grade.
    IEnumerator LoopStrike(Transform dog, Animator anim, string state, int frame, Vector3 to, float speedScale, Action<int> done)
    {
        float lead = RunInTime(dog, to, frame, speedScale);
        int grade = 0;
        bool judged = false;
        prompt.text = "E!";
        StartCoroutine(TimedRing(() => BrutusCentre, cueRingSize, lead, g => { grade = g; judged = true; }));
        yield return RunIn(dog, anim, to, state, frame, speedScale);
        while (!judged) yield return null;
        prompt.text = "";
        done(grade);
    }

    // A loop hit on Brutus: PERFECT x1.5 and GOOD x1.25, the hit feel, and the grade over him
    string LoopHit(Transform from, LabKind? kind, int grade, float drop, float stag, float weight, bool staggerClip = false)
    {
        float m = grade == 2 ? 1.5f : grade == 1 ? 1.25f : 1f;
        string note = HitBrutus(kind, drop * m, stag * m);
        BodyHit(from, Mathf.Min(1f, weight * (grade == 2 ? 1.25f : 1f)), staggerClip || grade == 2);
        return note;
    }

    void GradeWord(int grade, Vector3 at)
    {
        Word(GradeText(grade), at, grade == 2 ? PerfectColor : grade == 1 ? GoodColor : MissColor, grade == 2 ? 4.5f : 3.6f);
        if (grade == 2) Freeze(0.35f, 0.25f);
    }

    // Energy for a normal attack (any grade, plus the PERFECT bonus), and its lock (if it landed GOOD or PERFECT)
    string Landed(int grade, bool attack, params LabKind[] kinds)   // ★ CHANGED 'attack': only normal attacks give Energy
    {
        if (attack) AddEnergy(attackEnergy + (grade == 2 ? perfectEnergyBonus : 0));   // ★ CHANGED was AddCP(grade)
        if (grade == 0) return "";
        string broke = "";
        foreach (LabKind k in kinds)
            if (BreakLock(k)) broke += "  <color=#" + ColorUtility.ToHtmlStringRGB(LockColor(k)) + ">" + k.ToString().ToUpper() + " LOCK BROKEN</color>";
        return broke;
    }

    void LoopResult(int who, string move, int grade, string note)
    {
        string hex = ColorUtility.ToHtmlStringRGB(ColorOf(who));
        string g = grade == 2 ? "<color=#FFE27A>PERFECT!</color>" : grade == 1 ? "<color=#6EC1FF>GOOD</color>" : "<color=#FF5050>MISS</color>";
        resultText.text = "<color=#" + hex + ">" + NameOf(who) + "</color>  " + move + "  " + g + note + "   <color=#FFB627>ENERGY " + energy + "</color>";   // ★ CHANGED Energy, not CP
    }

    // ---- Shebu

    // BITE (Firm): run in and bite on the ring, then E again to hold on and shake
    IEnumerator LoopBite()
    {
        int grade = 0;
        yield return LoopStrike(shebu, shebuAnim, "Bite", biteHitFrame, StrikeSpot(shebu, biteReach), 1f, g => grade = g);
        GradeWord(grade, BrutusCentre + Vector3.up * 1.1f);
        string note = LoopHit(shebu, LabKind.Firm, grade, 3f, 10f, 0.4f);

        int shake = 0;
        prompt.text = "AGAIN!";
        yield return TimedRing(() => BrutusCentre, cueRingSize, 0.45f, g => shake = g);
        prompt.text = "";
        if (shake > 0)
        {
            StartCoroutine(LabFx.Jitter(shebu, 0.06f, 0.35f));
            note += LoopHit(shebu, LabKind.Firm, shake, 2f, 6f, 0.3f);
            Word("SHAKE!", BrutusCentre + Vector3.up * 0.9f, GoodColor, 3f);
        }
        note += Landed(Mathf.Max(grade, shake), true, LabKind.Firm);   // ★ CHANGED normal attack: +Energy
        LoopResult(0, "BITE", Mathf.Max(grade, shake), note);
        yield return WaitForClip(shebuAnim);
    }

    // POUNCE (Loud): leap on him on the ring, then E again on the bounce
    IEnumerator LoopPounce()
    {
        int grade = 0;
        yield return LoopStrike(shebu, shebuAnim, "Pounce", pounceHitFrame, StrikeSpot(shebu, pounceReach), 1f, g => grade = g);
        GradeWord(grade, BrutusCentre + Vector3.up * 1.1f);
        string note = LoopHit(shebu, LabKind.Loud, grade, 4f, 9f, 0.6f);

        int bounce = 0;
        prompt.text = "BOUNCE!";
        yield return TimedRing(() => BrutusCentre, cueRingSize, (pounceBounceFrame - pounceHitFrame) / clipFps, g => bounce = g, comboWindow, comboWindow);
        prompt.text = "";
        if (bounce > 0) note += LoopHit(shebu, LabKind.Loud, bounce, 2f, 6f, 0.4f);
        note += Landed(Mathf.Max(grade, bounce), true, LabKind.Loud);   // ★ CHANGED normal attack: +Energy
        LoopResult(0, "POUNCE", Mathf.Max(grade, bounce), note);
        yield return WaitForClip(shebuAnim);
    }

    // PLAY BOW (Gentle): a bow and a wag; E as the ring closes on Shebu calms him
    IEnumerator LoopPlayBow()
    {
        Vector3 spot = shebuHome + FlatTo(brutus.position, shebuHome) * 1.3f;
        Play(shebuAnim, "Walk");
        yield return MoveTo(shebu, spot, 0.45f);
        Play(shebuAnim, "PlayBow", 0.1f);
        int grade = 0;
        prompt.text = "WAG!";
        yield return TimedRing(() => shebu.position + Vector3.up * 0.5f, cueRingSize, 0.7f, g => grade = g);
        prompt.text = "";
        GradeWord(grade, shebu.position + Vector3.up * 1.2f);
        string note;
        if (grade > 0)
        {
            for (int i = 0; i < 3; i++)
                StartCoroutine(FloatUp(heartPrefab, Vector3.Lerp(shebu.position, brutus.position, 0.3f + i * 0.2f) + Vector3.up * 1.1f, 0.8f, 0.9f));
            note = CalmBrutus(grade == 2 ? 12f : 8f) + StaggerBrutus(grade == 2 ? 10f : 7f);
        }
        else note = CalmBrutus(3f);
        note += Landed(grade, true, LabKind.Gentle);   // ★ CHANGED normal attack: +Energy
        LoopResult(0, "PLAY BOW", grade, note);
        yield return new WaitForSeconds(0.5f);
    }

    // SNIFF (free): Shebu reads the mood; Pip reads the mood and what he likes
    IEnumerator LoopSniff(int who)
    {
        Transform d = DogOf(who);
        Animator a = AnimOf(who);
        Vector3 spot = d.position + FlatTo(brutus.position, d.position) * 1.2f;
        Play(a, "Walk");
        yield return MoveTo(d, spot, 0.5f);
        Play(a, "Idle", 0.1f);
        Vector3 nose = d.position + d.forward * 0.4f + Vector3.up * (who == 2 ? 0.25f : 0.4f);
        for (int i = 0; i < 3; i++)
        {
            StartCoroutine(LabFx.Burst(nose, new Color(1f, 0.95f, 0.8f, 0.8f), 5, 0.8f, 0.05f, 0.5f));
            yield return new WaitForSeconds(0.25f);
        }
        moodKnown = true;
        if (who == 2)
        {
            likesKnown = true;
            brutusStatus.Add(LabStatus.FavoriteRevealed, LastingTurns);
        }
        Vector3 head = brutus.position + Vector3.up * 2.4f;
        Word(mood, head, Gold, 3.6f);
        Word(likesKnown ? "LIKES " + favorite : "LIKES ???", head - Vector3.up * 0.45f, Color.white, 2.6f);
        resultText.text = "<color=#" + ColorUtility.ToHtmlStringRGB(ColorOf(who)) + ">" + NameOf(who) + "</color>  SNIFF  MOOD: " + mood
            + " (weak to " + weakTo.ToString().ToUpper() + ")  LIKES: " + (likesKnown ? favorite : "???" + (who == 0 ? "  (Pip's nose can tell)" : ""));
        yield return new WaitForSeconds(0.6f);
    }

    // ---- Milo

    // HEADBUTT (Loud) or SHOULDER CHECK (Firm): Milo is heavier, so slower in and more stagger
    IEnumerator LoopMilo(bool headbutt)
    {
        Transform m = milo.milo;
        string state = headbutt ? "Headbutt" : "ShoulderCheck";
        int frame = headbutt ? milo.headbuttHitFrame : milo.checkHitFrame;
        float reach = headbutt ? milo.headbuttReach : milo.checkReach;
        LabKind kind = headbutt ? LabKind.Loud : LabKind.Firm;
        int grade = 0;
        yield return LoopStrike(m, milo.miloAnim, state, frame, StrikeSpot(m, reach), 0.85f, g => grade = g);
        GradeWord(grade, BrutusCentre + Vector3.up * 1.1f);
        string note = LoopHit(m, kind, grade, headbutt ? 3f : 2.5f, headbutt ? 16f : 13f, headbutt ? 0.75f : 0.6f, headbutt);
        note += Landed(grade, true, kind);   // ★ CHANGED normal attack: +Energy
        LoopResult(1, headbutt ? "HEADBUTT" : "SHOULDER CHECK", grade, note);
        yield return WaitForClip(milo.miloAnim);
    }

    // BODY BLOCK (Milo): he plants himself in front of the party and takes the next Guard Rush alone
    IEnumerator LoopBodyBlock()
    {
        Transform m = milo.milo;
        Vector3 spot = PartyCentre + FlatTo(brutus.position, PartyCentre) * milo.blockGap;
        Play(milo.miloAnim, "Run");
        yield return MoveTo(m, spot, Vector3.Distance(m.position, spot) / runSpeed);
        m.rotation = Quaternion.LookRotation(FlatTo(brutus.position, m.position));
        Play(milo.miloAnim, "HoldGround", 0.1f);
        Spawn(shieldRingPrefab, m.position, Quaternion.identity).transform.localScale *= 0.8f;
        miloStatus.Add(LabStatus.Guard, LastingTurns);
        blocking = true;
        Word("GUARDING", m.position + Vector3.up * 1.4f, GoodColor, 3f);
        resultText.text = "<color=#" + ColorUtility.ToHtmlStringRGB(milo.teal) + ">MILO</color>  BODY BLOCK  he takes the next GUARD RUSH alone (halved). PERFECT block = counter.   <color=#FFB627>ENERGY " + energy + "</color>";   // ★ CHANGED Energy, not CP
        yield return new WaitForSeconds(0.4f);
    }

    // SANDWICH (Shebu + Milo): Milo circles behind him, then one press and both hit at once
    IEnumerator LoopSandwich()
    {
        Transform m = milo.milo;
        Vector3 toParty = FlatTo(shebuHome, brutus.position);
        Vector3 side = brutus.position + Vector3.Cross(Vector3.up, toParty) * (Vector3.Dot(m.position - brutus.position, Vector3.Cross(Vector3.up, toParty)) >= 0f ? 2.2f : -2.2f);
        Vector3 behind = brutus.position - toParty * (contactGap + milo.headbuttReach);

        // Milo runs round; Shebu crouches, ready
        Play(milo.miloAnim, "Run");
        Play(shebuAnim, "HoldGround", 0.1f);
        yield return MoveTo(m, side, Vector3.Distance(m.position, side) / runSpeed);
        yield return MoveTo(m, behind, Vector3.Distance(m.position, behind) / runSpeed);
        m.rotation = Quaternion.LookRotation(FlatTo(brutus.position, m.position));
        Play(milo.miloAnim, "HoldGround", 0.1f);
        yield return new WaitForSeconds(0.15f);

        // One ring: Shebu bites from the front as Milo headbutts from behind
        Vector3 to = StrikeSpot(shebu, biteReach);
        float lead = RunInTime(shebu, to, biteHitFrame, 1f);
        StartCoroutine(ClipAt(milo.miloAnim, "Headbutt", lead - milo.headbuttHitFrame / clipFps));
        int grade = 0;
        yield return LoopStrike(shebu, shebuAnim, "Bite", biteHitFrame, to, 1f, g => grade = g);
        GradeWord(grade, BrutusCentre + Vector3.up * 1.1f);
        string note = LoopHit(shebu, LabKind.Firm, grade, 4f, 14f, 0.7f, true);
        note += LoopHit(m, LabKind.Loud, grade, 4f, 14f, 0.8f, true);
        note += Landed(grade, false, LabKind.Firm, LabKind.Loud);   // ★ CHANGED team move: locks only
        LoopResult(0, "SANDWICH", grade, note);
        yield return WaitForClip(shebuAnim);

        // Milo goes back round the side (LoopRun's GoHome takes him the last stretch)
        Play(milo.miloAnim, "Run");
        yield return MoveTo(m, side, Vector3.Distance(m.position, side) / runSpeed);
    }

    static IEnumerator ClipAt(Animator anim, string state, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        anim.speed = 1f;
        anim.CrossFadeInFixedTime(state, 0.05f);
    }

    // ---- Pip

    // NIP (Firm): a small bite on the ring
    IEnumerator LoopNip()
    {
        Transform p = pip.pip;
        int grade = 0;
        yield return LoopStrike(p, pip.pipAnim, "Bite", pip.nipHitFrame, StrikeSpot(p, pip.nipReach, pip.size), 1.1f, g => grade = g);
        GradeWord(grade, BrutusCentre + Vector3.up * 1.1f);
        string note = LoopHit(p, LabKind.Firm, grade, pip.nipDrop, pip.nipStagger, 0.25f);
        note += Landed(grade, true, LabKind.Firm);   // ★ CHANGED normal attack: +Energy
        LoopResult(2, "NIP", grade, note);
        yield return WaitForClip(pip.pipAnim);
    }

    // OFFER PANDESAL (Gentle): the Dog Language move as it is (tap Q). Delivered = a Gentle lock; his favorite counts as PERFECT.
    IEnumerator LoopOffer()
    {
        lastDrop = -1f;   // CalmBrutus sets it when the pandesal reaches him
        yield return OfferPandesal();
        bool delivered = lastDrop >= 0f;
        int grade = !delivered ? 0 : favorite == "PANDESAL" ? 2 : 1;
        if (favorite == "PANDESAL" && delivered) likesKnown = moodKnown = true;
        string note = Landed(grade, false, LabKind.Gentle);   // ★ CHANGED team move: locks only
        resultText.text += note + "   <color=#FFB627>ENERGY " + energy + "</color>";   // ★ CHANGED Energy, not CP
    }

    // LEG DASH (Pip): he zips under Brutus; E on each of three rings, a small stagger each
    IEnumerator LoopLegDash()
    {
        Transform p = pip.pip;
        Animator a = pip.pipAnim;
        Vector3 fwd = FlatTo(shebuHome, brutus.position);   // Brutus's front, toward the party
        Vector3 start = brutus.position + fwd * 1.4f, end = brutus.position - fwd * 1.4f;
        a.speed = runAnimSpeed;
        Play(a, "Run");
        yield return MoveTo(p, start, Vector3.Distance(p.position, start) / (attackRunSpeed * 1.2f));

        int best = 0, hits = 0;
        string note = "";
        for (int i = 1; i <= 3; i++)
        {
            Vector3 to = Vector3.Lerp(start, end, i / 3f);
            int grade = 0;
            bool judged = false;
            prompt.text = "TAP!";
            StartCoroutine(TimedRing(() => p.position + Vector3.up * 0.35f, cueRingSize * 0.7f, 0.4f, g => { grade = g; judged = true; }));
            yield return MoveTo(p, to, 0.4f);
            while (!judged) yield return null;
            GradeWord(grade, p.position + Vector3.up * 0.9f);
            if (grade > 0)
            {
                hits++;
                note = StaggerBrutus(4f * (grade == 2 ? 1.5f : 1.25f));
                HitFeel(brutus, p.position + Vector3.up * 0.4f, Vector3.up, 0.2f, 0f, BrutusNumberColor, false);
                brutusAnim.CrossFadeInFixedTime("Hurt", 0.05f);
            }
            best = Mathf.Max(best, grade);
        }
        prompt.text = "";
        a.speed = 1f;
        Play(a, "Idle", 0.1f);
        note = "  " + hits + "/3 TAPS" + note + Landed(best, false);   // ★ CHANGED team move: no lock, no gain
        LoopResult(2, "LEG DASH", best, note);
        yield return new WaitForSeconds(0.3f);
    }

    // ---------------------------------------------------------------- Brutus's turn

    // LabMenu calls this for Brutus's turn in the loop: the countdown, or the rush itself
    public bool LoopBrutusTurn()
    {
        if (busy || loopOver) return false;
        StartCoroutine(BrutusLoopTurn());
        return true;
    }

    IEnumerator BrutusLoopTurn()
    {
        busy = true;
        resultText.text = "";

        // Off balance: he spends the turn getting up (the hold-up is over), then a new rush is announced
        if (offBalance)
        {
            Play(brutusAnim, "Idle_Angry", 0.2f);
            StartCoroutine(LabFx.Jitter(brutus, 0.03f, 0.4f));
            Word("BACK UP", brutus.position + Vector3.up * 2.4f, Red, 3.2f);
            RecoverBalance();
            holdUpShown = false;
            yield return new WaitForSeconds(0.8f);
            NewRush();
            resultText.text = "<color=#FF5050>BRUTUS</color>  gets back on his feet: a new GUARD RUSH lands in " + rushTurns + " turns";
            Play(brutusAnim, "Idle", 0.25f);
            EndBrutusTurn();
            busy = false;
            yield break;
        }

        if (!rushActive) NewRush();
        rushTurns--;
        if (rushTurns > 0)
        {
            // Not yet: he growls and gets ready
            Play(brutusAnim, "Idle_Angry", 0.15f);
            Word("GRRR", brutus.position + Vector3.up * 2.2f, Red, 3.2f);
            StartCoroutine(LabFx.Jitter(brutus, 0.03f, 0.5f));
            Shake(0.25f);
            resultText.text = "<color=#FF5050>BRUTUS</color>  gets ready: GUARD RUSH lands in " + rushTurns + (rushTurns == 1 ? " turn" : " turns")
                + "  (" + LocksLeft + " lock" + (LocksLeft == 1 ? "" : "s") + " left)";
            yield return new WaitForSeconds(1f);
            Play(brutusAnim, "Idle", 0.25f);
        }
        else
        {
            yield return GuardRush();
            if (!offBalance) NewRush();
            else rushActive = false;
        }
        EndBrutusTurn();
        busy = false;
    }

    // The rush: he charges the party (or Milo, if he's blocking). E on each dog's ring to block.
    IEnumerator GuardRush()
    {
        int locksAll = lockKinds.Count, left = LocksLeft;
        int power = Mathf.Max(1, Mathf.CeilToInt(rushPower * left / (float)Mathf.Max(1, locksAll)));
        bool block = blocking && InParty(1) && Vector3.Distance(milo.milo.position, loopHome[1]) > 0.3f;
        List<int> targets = new List<int>();
        if (block) targets.Add(1);
        else for (int who = 0; who < 3; who++) if (InParty(who)) targets.Add(who);

        // Wind-up
        Play(brutusAnim, "Idle_Angry", 0.1f);
        Word("!", brutus.position + Vector3.up * 2.3f, Red, 7f);
        Shake(0.4f);
        resultText.text = "<color=#FF5050>GUARD RUSH!</color>  " + left + " lock" + (left == 1 ? "" : "s") + " left: E on each ring to block";
        yield return new WaitForSeconds(0.6f);

        // The charge: he stops just in front of whoever he's hitting
        Vector3 centre = Vector3.zero;
        foreach (int who in targets) centre += DogOf(who).position;
        centre /= targets.Count;
        Vector3 stop = centre + FlatTo(brutus.position, centre) * rushStopGap;
        float run = Vector3.Distance(brutus.position, stop) / rushRunSpeed;

        int[] grades = new int[targets.Count];
        bool[] judged = new bool[targets.Count];
        prompt.text = "BLOCK!";
        StartCoroutine(BlockRings(targets, Time.time + run, grades, judged));
        Play(brutusAnim, "Charge", 0.1f);
        yield return MoveTo(brutus, stop, run);
        Play(brutusAnim, "Lunge", 0.05f);
        Shake(0.8f);

        // Each dog's ring, in turn
        int best = 0;
        for (int i = 0; i < targets.Count; i++)
        {
            while (!judged[i]) yield return null;
            int who = targets[i];
            Transform dog = DogOf(who);
            Animator a = AnimOf(who);
            int g = grades[i];
            best = Mathf.Max(best, g);
            Vector3 away = FlatTo(dog.position, brutus.position);
            if (g == 2)
            {
                Word("PERFECT BLOCK!", dog.position + Vector3.up * 1.4f, PerfectColor, 3.4f);
                Play(a, "Parry", 0.05f);
                HitFeel(dog, dog.position + Vector3.up * 0.5f - away * 0.3f, away, 0.3f, 0f, numberRed, false);
                StartCoroutine(Counter(who));
            }
            else
            {
                int dmg = g == 1 ? Mathf.CeilToInt(power * 0.5f) : power;
                if (StatusOfMember(who).Has(LabStatus.Guard)) dmg = Mathf.CeilToInt(dmg * 0.5f);
                int lost = HurtMember(who, dmg);
                Play(a, g == 1 ? "HoldGround" : "Hurt", 0.05f);
                HitFeel(dog, dog.position + Vector3.up * 0.5f, away, g == 1 ? 0.35f : 0.6f, lost, numberRed);
                Word(g == 1 ? "BLOCKED" : "OUCH", dog.position + Vector3.up * 1.3f, g == 1 ? GoodColor : Red, 3f);
            }
        }
        prompt.text = "";
        AddEnergy(best);   // ★ CHANGED the block keeps its gain, now Energy (+2 PERFECT, +1 GOOD)
        yield return new WaitForSeconds(0.9f);

        // Back to his spot; the dogs stand up again
        Play(brutusAnim, "Walking", 0.15f);
        yield return MoveTo(brutus, brutusHome, Vector3.Distance(brutus.position, brutusHome) / walkBackSpeed);
        brutus.rotation = brutusHomeRot;
        Play(brutusAnim, offBalance ? "Stagger" : "Idle", 0.2f);
        foreach (int who in targets) Play(AnimOf(who), "Idle", 0.2f);
        if (block)
        {
            miloStatus.Remove(LabStatus.Guard);
            yield return GoHome(1);
        }
        resultText.text = "<color=#FF5050>GUARD RUSH</color>  " + (best == 2 ? "<color=#FFE27A>a PERFECT block, and a counter!</color>" : "landed")
            + "   SHEBU " + shebuCourage + (InParty(1) ? "  MILO " + miloCourage : "") + (InParty(2) ? "  PIP " + pipCourage : "") + " COURAGE   <color=#FFB627>ENERGY " + energy + "</color>";   // ★ CHANGED Energy, not CP
    }

    const float walkBackSpeed = 3.5f;

    // One block ring per dog, one after another (a ring only starts once the one before is judged,
    // so a single E press can't answer two rings). Ring i closes at firstAt + i * blockSpacing.
    IEnumerator BlockRings(List<int> targets, float firstAt, int[] grades, bool[] judged)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            int k = i;
            Transform dog = DogOf(targets[i]);
            float lead = Mathf.Max(0.15f, firstAt + i * blockSpacing - Time.time);
            bool done = false;
            yield return TimedRing(() => dog.position + Vector3.up * 0.5f, cueRingSize, lead, g => { grades[k] = g; judged[k] = true; done = true; });
            while (!done) yield return null;
        }
    }

    // A perfect block: the dog snaps straight back at him
    IEnumerator Counter(int who)
    {
        yield return new WaitForSeconds(0.15f);
        Transform dog = DogOf(who);
        Animator a = AnimOf(who);
        dog.rotation = Quaternion.LookRotation(FlatTo(brutus.position, dog.position));
        a.CrossFadeInFixedTime(who == 1 ? "Headbutt" : "Bite", 0.05f);
        yield return new WaitForSeconds((who == 1 ? milo.headbuttHitFrame : biteHitFrame) / clipFps);
        HitBrutus(null, counterDrop, counterStagger);
        BodyHit(dog, 0.7f, true);
        Word("COUNTER!", BrutusCentre + Vector3.up * 1.2f, gentleLockColor, 3.4f);
    }

    // Every lock broken: the rush is cancelled and he trips over his own feet (Off balance)
    IEnumerator CancelRush()
    {
        rushActive = false;
        Word("CANCELLED!", brutus.position + Vector3.up * 2.6f, PerfectColor, 4.5f);
        Play(brutusAnim, "Stagger", 0.05f);
        StartCoroutine(LabFx.Jitter(brutus, 0.05f, 0.6f));
        Spawn(dustRingPrefab, brutus.position + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 1.3f;
        Shake(0.8f);
        KnockOffBalance();
        resultText.text = "<color=#FFE27A>ALL LOCKS BROKEN!</color>  the GUARD RUSH is cancelled: BRUTUS IS OFF BALANCE   <color=#FFB627>ENERGY " + energy + "</color>";   // ★ CHANGED Energy, not CP
        yield return new WaitForSeconds(0.8f);
    }

    // ---------------------------------------------------------------- hold-up

    // LabMenu opens the hold-up when he's Off balance; the banner shows once per hold-up
    public void ShowHoldUp()
    {
        if (holdUpShown) return;
        holdUpShown = true;
        ShowBanner("OFF BALANCE!", "Hold-up: finish it fast, or talk it out.");
        Play(brutusAnim, "Stagger", 0.1f);
        Shake(0.6f);
    }

    // The finisher for this party (pays its Energy). Ends the fight: BEATEN BACK.   // ★ CHANGED
    public void PlayFinisher()
    {
        if (busy || loopOver || energy < FinisherCost) return;   // ★ CHANGED Energy
        energy -= FinisherCost;   // ★ CHANGED
        resultText.text = "";
        int f = FinisherIndex;
        IEnumerator move = f == 0 ? KayaKoTo() : f == 1 ? SabayTahol() : f == 2 ? SilipSunggab() : TropaPileOn();
        int[] dogs = f == 0 ? new[] { 0 } : f == 1 ? new[] { 0, 1 } : f == 2 ? new[] { 0, 2 } : new[] { 0, 1, 2 };
        StartCoroutine(LoopRun(Finish(move, finisherNames[f], finisherDrop[Mathf.Min(f, finisherDrop.Length - 1)]), dogs));
    }

    IEnumerator Finish(IEnumerator move, string name, float drop)
    {
        bool spirit = spiritLayer;   // ★ NEW
        ShowBanner(name + "!", "", new Color(1f, 0.54f, 0.35f));
        if (spirit)   // ★ NEW the spirit rises and howls first
        {
            StartCoroutine(SpiritRise());
            yield return new WaitForSeconds(spiritLead);
        }
        yield return move;
        string note = HitBrutus(LabKind.Ultimate, drop, 0f);
        Shake(1.2f);
        loopOver = true;
        rushActive = false;
        yield return new WaitForSeconds(0.9f);
        if (spirit) StartCoroutine(SpiritFade());   // ★ NEW
        ShowBanner("BEATEN BACK", "Fight over, but no RESPECT. Talking it out earns more.", new Color(1f, 0.54f, 0.35f));
        resultText.text = "<color=#FF8A5A>" + name + "</color>" + note + "   <color=#FFB627>BEATEN BACK</color>  (stop and press Play for a new fight)";   // ★ CHANGED no F5 restart
        Play(brutusAnim, "Idle_Scared", 0.3f);
    }

    // ---------------------------------------------------------------- spirit layer   // ★ NEW (this whole section)

    GameObject spiritDog, spiritGlow;
    SpriteRenderer spiritGlowSprite;
    Material spiritInst;
    Vector3 spiritAt;
    bool spiritUp;
    static Sprite glowSprite;

    // The see-through glowing material for the spirit dog (URP Unlit, transparent, additive). Also used to make DEV_SpiritDog.mat.
    public static Material NewSpiritMaterial(Color c)
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "DEV_SpiritDog" };
        m.SetFloat("_Surface", 1f);   // transparent
        m.SetFloat("_Blend", 2f);     // additive
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 2f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        m.SetColor("_BaseColor", c);
        return m;
    }

    // F5 / a new fight: ResetLab has already destroyed the objects and put the light back
    void StopSpirit()
    {
        spiritUp = false;
        spiritDog = spiritGlow = null;
        spiritGlowSprite = null;
        if (spiritInst != null) Destroy(spiritInst);
        spiritInst = null;
    }

    // Dims the scene; the glow, the wisps and the giant spirit Shebu rise beside the party, and it howls
    IEnumerator SpiritRise()
    {
        StopSpirit();
        spiritUp = true;
        Vector3 centre = PartyCentre;
        Vector3 toB = FlatTo(brutus.position, centre);
        Vector3 right = Vector3.Cross(Vector3.up, toB);
        spiritAt = centre + right * spiritOffset.x + Vector3.up * spiritOffset.y + toB * spiritOffset.z;
        spiritInst = spiritMaterial != null ? new Material(spiritMaterial) : NewSpiritMaterial(spiritColor);
        spiritGlow = MakeSpiritGlow();
        spiritDog = MakeSpiritDog(spiritAt, Quaternion.LookRotation(toB));
        StartCoroutine(SpiritWisps());

        for (float t = 0f; t < spiritRiseTime; t += Time.deltaTime)
        {
            SetSpirit(t / spiritRiseTime);
            yield return null;
        }
        SetSpirit(1f);

        // Head up: the howl
        Animator a = spiritDog != null ? spiritDog.GetComponentInChildren<Animator>() : null;
        if (a != null) a.CrossFadeInFixedTime("Howl", 0.15f);
        Word("AWOOOO!", spiritAt + Vector3.up * (spiritScale * 1.15f), PerfectColor, 4.5f);
        Shake(0.45f);
    }

    // After the finisher: everything fades and the light comes back
    IEnumerator SpiritFade()
    {
        spiritUp = false;   // no more wisps
        for (float t = 0f; t < spiritFadeTime; t += Time.deltaTime)
        {
            SetSpirit(1f - t / spiritFadeTime);
            yield return null;
        }
        SetSpirit(0f);
        if (spiritDog != null) Destroy(spiritDog);
        if (spiritGlow != null) Destroy(spiritGlow);
        StopSpirit();
    }

    // 0 = gone, 1 = full: the dim, the glow, and the see-through dog (it rises out of the ground as it appears)
    void SetSpirit(float k)
    {
        SetDark(k * spiritDim, spiritLight);
        if (spiritInst != null)
        {
            Color c = spiritColor;
            c.a *= k;
            spiritInst.SetColor("_BaseColor", c);
        }
        if (spiritDog != null) spiritDog.transform.position = spiritAt + Vector3.up * ((k - 1f) * 0.8f);
        if (spiritGlowSprite != null)
        {
            Vector3 glowAt = spiritAt + Vector3.up * (spiritScale * 0.45f) + FlatTo(spiritAt, view.position) * 0.6f;   // just behind the spirit
            spiritGlow.transform.SetPositionAndRotation(glowAt, FaceCamera(glowAt));
            spiritGlow.transform.localScale = Vector3.one * (spiritScale * 2.6f * (0.6f + 0.4f * k));
            Color g = spiritLight;
            g.a = 0.75f * k;
            spiritGlowSprite.color = g;
        }
    }

    // A copy of Shebu's model, giant, in the spirit material, without shadows
    GameObject MakeSpiritDog(Vector3 at, Quaternion rot)
    {
        GameObject g = Spawn(shebu.gameObject, at, rot);
        g.name = "SpiritShebu";
        g.transform.localScale = shebuScale * spiritScale;
        foreach (TrailRenderer tr in g.GetComponentsInChildren<TrailRenderer>(true)) Destroy(tr.gameObject);
        foreach (Collider col in g.GetComponentsInChildren<Collider>(true)) Destroy(col);
        foreach (Canvas cv in g.GetComponentsInChildren<Canvas>(true)) cv.enabled = false;
        MaterialPropertyBlock empty = new MaterialPropertyBlock();
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
        {
            if ((r is SkinnedMeshRenderer || r is MeshRenderer) && r.GetComponent<TMP_Text>() == null)
            {
                Material[] mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = spiritInst;
                r.sharedMaterials = mats;
                r.SetPropertyBlock(empty);   // no hit flash carried over
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            else r.enabled = false;
        }
        Animator a = g.GetComponentInChildren<Animator>();
        if (a != null)
        {
            a.speed = 1f;
            a.applyRootMotion = false;
            a.Play("Idle", 0, 0f);
        }
        return g;
    }

    // A soft round gold glow (a radial sprite made once in code)
    GameObject MakeSpiritGlow()
    {
        if (glowSprite == null)
        {
            const int n = 128;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SpiritGlow" };
            Color[] px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(n * 0.5f - 0.5f, n * 0.5f - 0.5f)) / (n * 0.5f);
                    float a = Mathf.Clamp01(1f - d);
                    px[y * n + x] = new Color(1f, 1f, 1f, a * a);
                }
            tex.SetPixels(px);
            tex.Apply();
            glowSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }
        GameObject g = LabFx.Track(new GameObject("Fx_SpiritGlow"));
        spiritGlowSprite = g.AddComponent<SpriteRenderer>();
        spiritGlowSprite.sprite = glowSprite;
        spiritGlowSprite.color = Color.clear;
        return g;
    }

    // Golden wisps drifting up from the spirit and the party while it's up
    IEnumerator SpiritWisps()
    {
        while (spiritUp)
        {
            bool atSpirit = UnityEngine.Random.value < 0.6f;
            Vector3 from = (atSpirit ? spiritAt : PartyCentre) + new Vector3(
                UnityEngine.Random.Range(-1f, 1f) * (atSpirit ? spiritScale * 0.6f : 1.8f),
                UnityEngine.Random.Range(0f, 0.6f),
                UnityEngine.Random.Range(-1f, 1f) * (atSpirit ? spiritScale * 0.4f : 0.8f));
            StartCoroutine(Wisp(from));
            yield return new WaitForSeconds(0.05f);
        }
    }

    IEnumerator Wisp(Vector3 from)
    {
        float size = UnityEngine.Random.Range(0.05f, 0.12f);
        float life = UnityEngine.Random.Range(1f, 1.6f);
        float phase = UnityEngine.Random.value * 6.28f;
        GameObject w = LabFx.Shape(PrimitiveType.Sphere, from, Vector3.one * size, spiritWispColor, life + 0.1f);
        for (float t = 0f; t < life && w != null; t += Time.deltaTime)
        {
            float u = t / life;
            w.transform.position = from + Vector3.up * (u * 2.6f) + Vector3.right * (Mathf.Sin(phase + t * 3f) * 0.2f);
            w.transform.localScale = Vector3.one * (size * (1f - 0.7f * u));
            Color c = spiritWispColor;
            c.a *= 1f - u;
            LabFx.Tint(w, c);
            yield return null;
        }
    }

    // Shebu alone: one huge pounce that flattens him
    IEnumerator KayaKoTo()
    {
        yield return RunIn(shebu, shebuAnim, StrikeSpot(shebu, pounceReach), "Pounce", pounceHitFrame, 1.15f);
        HitFeel(brutus, BrutusCentre + ToShebu * 0.5f, -ToShebu, 1f, 0f, BrutusNumberColor);
        Word("FLAT!", BrutusCentre + Vector3.up * 1.3f, PerfectColor, 5f);
        yield return LieDown(80f, 0.8f);
    }

    // Shebu + Milo: they bark together, ring after ring
    IEnumerator SabayTahol()
    {
        Transform m = milo.milo;
        Vector3 sTo = shebu.position + FlatTo(brutus.position, shebu.position) * 1.2f;
        Vector3 mTo = m.position + FlatTo(brutus.position, m.position) * 1.2f;
        Play(shebuAnim, "Walk");
        Play(milo.miloAnim, "Walk");
        StartCoroutine(MoveTo(m, mTo, 0.45f));
        yield return MoveTo(shebu, sTo, 0.45f);
        m.rotation = Quaternion.LookRotation(FlatTo(brutus.position, m.position));
        for (int i = 0; i < 3; i++)
        {
            Play(shebuAnim, "Bark", 0.05f);
            Play(milo.miloAnim, "Bark", 0.05f);
            foreach (Transform d in new[] { shebu, m })
            {
                Vector3 mouth = d.position + d.forward * 0.5f + Vector3.up * 0.55f;
                StartCoroutine(LabFx.RingFly(mouth, BrutusCentre, 0.15f, 1f + i * 0.3f, 0.35f, Gold, BrutusCentre - mouth, 0.06f));
            }
            Shake(0.4f + i * 0.2f);
            yield return new WaitForSeconds(0.3f);
        }
        HitFeel(brutus, BrutusCentre + ToShebu * 0.5f, -ToShebu, 1f, 0f, BrutusNumberColor);
        brutusAnim.CrossFadeInFixedTime("Stagger", 0.05f);
        yield return new WaitForSeconds(0.4f);
    }

    // Shebu + Pip: Pip peeks out from under him, Brutus looks down, Shebu grabs
    IEnumerator SilipSunggab()
    {
        Transform p = pip.pip;
        Vector3 under = brutus.position - FlatTo(shebuHome, brutus.position) * 0.3f;
        Play(pip.pipAnim, "Run");
        yield return MoveTo(p, under, Vector3.Distance(p.position, under) / pip.runSpeed);
        Play(pip.pipAnim, "Bark", 0.05f);
        Word("SILIP!", p.position + Vector3.up * 0.9f, pip.color, 3f);
        Quaternion look = brutus.rotation;
        yield return LabFx.Rotate(brutus, look * Quaternion.Euler(25f, 30f, 0f), 0.25f);
        Word("?", brutus.position + Vector3.up * 2.2f, Color.white, 5f);
        yield return RunIn(shebu, shebuAnim, StrikeSpot(shebu, biteReach), "Bite", biteHitFrame, 1.2f);
        StartCoroutine(LabFx.Rotate(brutus, look, 0.2f));
        HitFeel(brutus, BrutusCentre + ToShebu * 0.5f, -ToShebu, 1f, 0f, BrutusNumberColor);
        Word("SUNGGAB!", BrutusCentre + Vector3.up * 1.3f, PerfectColor, 4.5f);
        brutusAnim.CrossFadeInFixedTime("Stagger", 0.05f);
        yield return new WaitForSeconds(0.5f);
    }

    // All three: they pile on from three sides
    IEnumerator TropaPileOn()
    {
        Transform m = milo.milo, p = pip.pip;
        StartCoroutine(RunIn(m, milo.miloAnim, StrikeSpot(m, milo.headbuttReach, 1f, -25f), "Headbutt", milo.headbuttHitFrame, 0.95f));
        StartCoroutine(RunIn(p, pip.pipAnim, StrikeSpot(p, pip.nipReach, pip.size, 25f), "Bite", pip.nipHitFrame, 1.1f));
        yield return RunIn(shebu, shebuAnim, StrikeSpot(shebu, pounceReach), "Pounce", pounceHitFrame);
        for (int i = 0; i < 6; i++)
        {
            Vector3 at = BrutusCentre + UnityEngine.Random.insideUnitSphere * 0.5f;
            HitFeel(brutus, at, -ToShebu, 0.5f, 0f, BrutusNumberColor, i == 5);
            Word("!", at + Vector3.up * 0.6f, PerfectColor, 4f);
            yield return new WaitForSeconds(0.16f);
        }
        Word("TROPA!", BrutusCentre + Vector3.up * 1.4f, PerfectColor, 5f);
        yield return LieDown(80f, 0.8f);
    }

    // TALK: Shebu offers one of the favorite things. Right = Hostility 0 and RESPECT. Wrong = a small drop.
    public void PlayTalk(int item)
    {
        if (busy || loopOver || item < 0 || item >= favoriteThings.Length) return;
        resultText.text = "";
        StartCoroutine(LoopRun(Talk(item), 0));
    }

    IEnumerator Talk(int item)
    {
        string thing = favoriteThings[item];
        Vector3 toBrutus = FlatTo(brutus.position, shebuHome);
        Vector3 spot = brutus.position - toBrutus * 1.9f;
        Play(shebuAnim, "Walk");
        yield return MoveTo(shebu, spot, 0.7f);
        Play(shebuAnim, "Idle", 0.1f);

        if (item == 0)
        {
            // Pandesal: nosed over to his paws
            GameObject pan = LabFx.Shape(PrimitiveType.Capsule, shebu.position + toBrutus * 0.5f + Vector3.up * 0.08f, new Vector3(0.18f, 0.12f, 0.18f), pandesalColor);
            pan.transform.rotation = Quaternion.LookRotation(toBrutus) * Quaternion.Euler(0f, 0f, 90f);
            yield return Slide(pan.transform, brutus.position - toBrutus * 1.1f + Vector3.up * 0.08f, 0.45f);
            Destroy(pan, 1.2f);
        }
        else if (item == 1)
        {
            // Belly rub: a soft bow and hearts
            Play(shebuAnim, "PlayBow", 0.1f);
            for (int i = 0; i < 3; i++)
            {
                StartCoroutine(FloatUp(heartPrefab, Vector3.Lerp(shebu.position, brutus.position, 0.4f + i * 0.15f) + Vector3.up * 1f, 0.7f, 0.8f));
                yield return new WaitForSeconds(0.15f);
            }
        }
        else
        {
            // Fetch: a ball tossed off to the side
            GameObject ball = LabFx.Shape(PrimitiveType.Sphere, shebu.position + toBrutus * 0.4f + Vector3.up * 0.4f, Vector3.one * 0.16f, new Color(1f, 0.85f, 0.2f));
            Vector3 land = brutus.position + Vector3.Cross(Vector3.up, toBrutus) * 2f + Vector3.up * 0.08f;
            yield return LabFx.Arc(ball.transform, land, 1.2f, 0.6f);
            Destroy(ball, 1.2f);
        }

        // He sniffs at it
        Quaternion up = brutus.rotation;
        yield return LabFx.Rotate(brutus, up * Quaternion.Euler(15f, 0f, 0f), 0.3f);
        yield return new WaitForSeconds(0.3f);
        yield return LabFx.Rotate(brutus, up, 0.2f);

        if (thing == favorite)
        {
            string note = CalmBrutus(hostility);
            brutusStatus.Add(LabStatus.FavoriteRevealed, LastingTurns);
            likesKnown = moodKnown = true;
            RecoverBalance();
            Play(brutusAnim, "Respect", 0.2f);
            for (int i = 0; i < 4; i++)
                StartCoroutine(FloatUp(heartPrefab, brutus.position + Vector3.up * (1.8f + i * 0.1f) + UnityEngine.Random.insideUnitSphere * 0.4f, 0.9f, 1f));
            StartCoroutine(LabFx.RingFly(BrutusCentre, BrutusCentre, 0.2f, 1.8f, 0.6f, new Color(1f, 0.48f, 0.66f), BrutusCentre - view.position, 0.06f));
            loopOver = true;
            rushActive = false;
            ShowBanner("RESPECT!", "Brutus sits and lets Shebu pass. The best ending.", gentleLockColor);
            resultText.text = "<color=#5FD38D>TALK: " + thing + "</color>  HIS FAVORITE!" + note + "   <color=#5FD38D>RESPECT</color>  (stop and press Play for a new fight)";   // ★ CHANGED no F5 restart
            yield return new WaitForSeconds(1f);
        }
        else
        {
            Word("not his favorite...", brutus.position + Vector3.up * 2.2f, Color.white, 2.8f);
            string note = CalmBrutus(talkWrongDrop);
            resultText.text = "TALK: " + thing + "  not his favorite" + note + "  (the hold-up stays open; Pip's sniff can tell)";
            yield return new WaitForSeconds(0.6f);
        }
    }
}
