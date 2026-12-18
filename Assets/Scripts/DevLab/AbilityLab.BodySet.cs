using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only: the Body Set (8 test moves per dog), and the party pieces they need.
// Shebu's 8 Body Set moves live here; Milo's are in MiloLab.BodySet, Pip's in PipLab, Brutus's 8 new attacks in BrutusLab.BodySet.
// Also here: Pip's Courage and statuses, party members by index (0 Shebu, 1 Milo, 2 Pip), who is in the party,
// Brutus's mood change, the party dome, Yip Signal's x2 mark, and the hold-meter / mash / strike helpers the moves share.
// The motion is placeholder: code tweens (position, rotation, squash) over the existing clips, plus code-made VFX (LabFx).
public partial class AbilityLab
{
    [Header("Body Set: Pip and the party")]
    public PipLab pip;
    public TMP_Text pipLabel;
    public float pipLabelHeight = 1f;
    public Color shebuColor = new Color(1f, 0.71f, 0.15f);

    [NonSerialized] public int pipCourage;
    [NonSerialized] public bool miloIn = true, pipIn = true;   // the party keys (LabMenu, Shift+1-4) set these
    [NonSerialized] public bool domeNeedsHold;                 // Kuya Kalasag's dome: hold F through his attack
    public readonly LabStatuses pipStatus = new LabStatuses();

    public static readonly string[] shebuBodyNames =
    {
        "TENGA RADAR", "BUNTOT PROPELLER", "PUWET BOMBA", "DIBDIB BUNGGO",
        "TAPAK LINDOL", "HAGIS LARUAN", "TALON LAMPAS", "SANDAL GRAVITY",
    };

    static readonly Color Red = new Color(1f, 0.2f, 0.15f);

    GameObject dome, beacon;
    Color domeColor;
    float domeRadius;

    // ---------------------------------------------------------------- party members

    public bool InParty(int who) => who == 0 || (who == 1 ? milo != null && miloIn : pip != null && pipIn);
    public Transform DogOf(int who) => who == 0 ? shebu : who == 1 ? milo.milo : pip.pip;
    public Animator AnimOf(int who) => who == 0 ? shebuAnim : who == 1 ? milo.miloAnim : pip.pipAnim;
    public static string NameOf(int who) => who == 0 ? "SHEBU" : who == 1 ? "MILO" : "PIP";
    public LabStatuses StatusOfMember(int who) => who == 0 ? shebuStatus : who == 1 ? miloStatus : pipStatus;
    public Color ColorOf(int who) => who == 0 ? shebuColor : who == 1 ? milo.teal : pip.color;

    public int HurtMember(int who, int damage)
    {
        if (who < 2) return HurtDog(who == 1, damage);
        if (pipStatus.Has(LabStatus.Dizzy)) damage = Mathf.CeilToInt(damage * dizzyBonus);
        pipCourage = Mathf.Max(0, pipCourage - damage);
        return damage;
    }

    // Courage back, up to the max. Returns what was gained.
    public int HealMember(int who, int amount)
    {
        int before = who == 0 ? shebuCourage : who == 1 ? miloCourage : pipCourage;
        int after = Mathf.Min(maxCourage, before + amount);
        if (who == 0) shebuCourage = after;
        else if (who == 1) miloCourage = after;
        else pipCourage = after;
        return after - before;
    }

    // The middle of the dogs in the party
    public Vector3 PartyCentre
    {
        get
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            for (int who = 0; who < 3; who++)
                if (InParty(who)) { sum += DogOf(who).position; n++; }
            return sum / Mathf.Max(1, n);
        }
    }

    // Brutus's mood changes (0 PROUD, 1 ANGRY, 2 SCARED), and his weak spot with it
    public string SetMood(int m)
    {
        string was = mood;
        mood = moods[m];
        weakTo = (LabKind)m;
        string anim = m == 2 ? "Idle_Scared" : m == 1 ? "Idle_Angry" : "Idle_Proud";
        brutusAnim.CrossFadeInFixedTime(anim, 0.15f);
        return was == mood ? "  STILL " + mood : "  MOOD: " + was + " -> " + mood + " (weak to " + weakTo.ToString().ToUpper() + ")";
    }

    // ---------------------------------------------------------------- Body Set statuses

    // Yip Signal: the next hit from Shebu or Milo counts x2 (not Pip's own)
    string MarkedHit(ref float drop, ref float staggerGain)
    {
        if (!brutusStatus.Has(LabStatus.Marked) || (pip != null && pip.Busy) || drop <= 0f) return "";
        drop *= 2f;
        staggerGain *= 2f;
        brutusStatus.Remove(LabStatus.Marked);
        return "  <color=#FFE14D>SIGNAL x2!</color>";
    }

    // A Loud or Firm Pip move hits the Brick Wall: Pip is hurt instead
    string PipWallBounce()
    {
        lastDrop = 0f;
        lastWeak = false;
        brutusStatus.Remove(LabStatus.Wall);
        int lost = HurtMember(2, wallBouncePower);
        Shake(0.6f);
        prompt.text = "BOUNCED!";
        return "  <color=#FF5050>BOUNCED!</color> PIP -" + lost + " COURAGE";
    }

    // The dome and the beacon stay while their status lasts
    void UpdateBodySet()
    {
        if (dome != null && !shebuStatus.Has(LabStatus.Dome)) DropDome(false);
        if (dome != null)
        {
            Transform shell = dome.transform.GetChild(0);
            Color c = domeColor;
            c.a = domeColor.a * (0.8f + 0.2f * Mathf.Sin(Time.time * 4f));
            LabFx.Tint(shell.gameObject, c);
        }
        if (beacon != null && !brutusStatus.Has(LabStatus.Marked)) { Destroy(beacon); beacon = null; }
        if (beacon != null) beacon.transform.position = brutus.position;
    }

    void ResetBodySet()
    {
        LabFx.Clear();
        dome = beacon = null;
        domeNeedsHold = false;
        pipCourage = maxCourage;
        pipStatus.Clear();
    }

    // Yip Signal's beam over Brutus, kept while he's Marked
    public void SetBeacon(GameObject go)
    {
        if (beacon != null) Destroy(beacon);
        beacon = go;
    }

    // A see-through shell over the party: it blocks Brutus's next attack (Dome status).
    // needsHold: the block only works if F is held through his attack (Kuya Kalasag).
    public IEnumerator RaiseDome(Color c, bool needsHold)
    {
        if (dome != null) Destroy(dome);
        Vector3 centre = PartyCentre;
        float r = 1.2f;
        for (int who = 0; who < 3; who++)
            if (InParty(who)) r = Mathf.Max(r, Vector3.Distance(Flat(centre), Flat(DogOf(who).position)) + 1f);
        dome = LabFx.Track(new GameObject("Fx_Dome"));
        dome.transform.position = centre;
        domeColor = new Color(c.r, c.g, c.b, 0.22f);
        GameObject shell = LabFx.Shape(PrimitiveType.Sphere, centre, Vector3.zero, domeColor);
        shell.transform.SetParent(dome.transform, true);
        LineRenderer rim = LabFx.Ring(centre + Vector3.up * 0.05f, r, c, Vector3.up, 0.07f);
        rim.transform.SetParent(dome.transform, true);
        domeNeedsHold = needsHold;
        domeRadius = r;
        shebuStatus.Add(LabStatus.Dome, 1);

        // Rises out of the ground
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            float u = t / 0.5f;
            if (shell == null) yield break;
            shell.transform.localScale = new Vector3(2f * r, 2f * r * u * 0.8f, 2f * r);
            yield return null;
        }
        if (shell != null) shell.transform.localScale = new Vector3(2f * r, 1.6f * r, 2f * r);
        Shake(0.3f);
    }

    public bool HasDome => dome != null && shebuStatus.Has(LabStatus.Dome);
    public float DomeRadius => domeRadius;
    public Vector3 DomeCentre => dome != null ? dome.transform.position : PartyCentre;

    // The dome is used up: it shatters (a hit) or just fades
    public void DropDome(bool shatter)
    {
        shebuStatus.Remove(LabStatus.Dome);
        if (dome == null) return;
        if (shatter) StartCoroutine(LabFx.Burst(dome.transform.position + Vector3.up, new Color(domeColor.r, domeColor.g, domeColor.b, 0.8f), 24, 3f, 0.15f, 0.6f, PrimitiveType.Cube, 6f));
        Destroy(dome);
        dome = null;
    }

    // ---------------------------------------------------------------- shared input helpers

    public static bool EDown => PressedE;
    public static bool EHeld => HoldingE;

    // Hold E to fill the charge meter, let go to fire. 'done' gets the fill when E is let go (0 = never pressed).
    // pingPong: the fill drains again past the top. stopWhenFull: reaching the top ends it and reports 1.
    // 'tick' gets the fill every frame while it runs.
    public IEnumerator HoldMeter(string hint, float fillTime, Action<float> done, Action<float> tick = null,
        bool pingPong = true, bool stopWhenFull = false, float holdMax = 4f)
    {
        chargeMeter.SetActive(true);
        chargeFill.localScale = new Vector3(0f, 1f, 1f);
        prompt.text = hint;
        bool holding = false;
        float held = 0f, fill = 0f, waited = 0f;
        while (true)
        {
            waited += Time.deltaTime;
            if (!holding && HoldingE) holding = true;
            if (holding)
            {
                held += Time.deltaTime;
                fill = pingPong ? Mathf.PingPong(held / fillTime, 1f) : Mathf.Min(1f, held / fillTime);
                if (!HoldingE || held > holdMax) break;
                if (stopWhenFull && fill >= 1f) break;
            }
            else if (waited > 3f) break;
            chargeFill.localScale = new Vector3(fill, 1f, 1f);
            tick?.Invoke(fill);
            yield return null;
        }
        chargeMeter.SetActive(false);
        prompt.text = "";
        done(holding ? fill : 0f);
    }

    // Mash E for 'time' seconds. 'tick' gets the presses so far and the time used (0..1) every frame.
    public IEnumerator Mash(string hint, float time, Action<int> done, Action<int, float> tick = null)
    {
        int presses = 0;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            if (PressedE) presses++;
            prompt.text = hint + "\n<size=60%>" + presses + "</size>";
            tick?.Invoke(presses, t / time);
            yield return null;
        }
        prompt.text = "";
        done(presses);
    }

    // Keeps an effect on something that moves, until the effect is destroyed
    public static IEnumerator Follow(Transform fx, Func<Vector3> pos, Func<Quaternion> rot = null)
    {
        while (fx != null)
        {
            fx.position = pos();
            if (rot != null) fx.rotation = rot();
            yield return null;
        }
    }

    // A word that pops and rises over something (HAHA!, KLANG!, Zzz)
    public void Word(string text, Vector3 at, Color c, float size = 4f)
    {
        StartCoroutine(LabFx.WordPop(text, at, c, view, size));
    }

    // Runs a dog in and plays an attack clip so its hit frame lands with the nose on Brutus.
    // 'size' is the dog's size next to Shebu (Pip is smaller, so he stands closer).
    public IEnumerator StrikeAt(Transform dog, Animator anim, string state, int frame, float reach, float dashTime = 0.25f, float size = 1f)
    {
        Vector3 dir = FlatTo(dog.position, brutus.position);
        Vector3 to = brutus.position + dir * (contactGap - (1f - size) * 0.67f + reach * size);
        yield return RunIn(dog, anim, to, state, frame, size < 1f ? 1.1f : 1f);   // dashTime is unused now
    }

    // A Body Set hit lands on Brutus from 'from': the shared hit feel, and his Hurt (or Stagger) clip
    public void BodyHit(Transform from, float weight, bool stagger = false, bool knock = true)
    {
        Vector3 dir = FlatTo(brutus.position, from.position);
        if (dir.sqrMagnitude < 0.001f) dir = -ToShebu;
        brutusAnim.CrossFadeInFixedTime(stagger || offBalance ? "Stagger" : "Hurt", 0.05f);
        HitFeel(brutus, BrutusCentre - dir * 0.5f, dir, weight, lastDrop, BrutusNumberColor, knock);
    }

    // "SHEBU  TENGA RADAR  GOOD!  -6 HOSTILITY ..."
    public void BodyResult(int who, string move, bool good, string note)
    {
        string hex = ColorUtility.ToHtmlStringRGB(ColorOf(who));
        string result = good ? "<color=#7CFC00>GOOD!</color>" : "<color=#FF5050>MISS</color>";
        resultText.text = "<color=#" + hex + ">" + NameOf(who) + "</color>  " + move + "  " + result + note;
    }

    // Brutus lies down ('roll' degrees about his facing: ~80 on his side, ~150 on his back),
    // stays 'hold' seconds, then gets up. His body's middle ends 'centreHeight' off the ground.
    public IEnumerator LieDown(float roll, float hold, float centreHeight = 0.45f)
    {
        Vector3 home = brutus.position;
        Quaternion up = brutus.rotation;
        Quaternion down = up * Quaternion.Euler(0f, 0f, roll);
        Vector3 downPos = home + Vector3.up * centreHeight - (down * Vector3.up) * brutusMid;
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            float u = t / 0.3f;
            brutus.SetPositionAndRotation(Vector3.Lerp(home, downPos, u), Quaternion.Slerp(up, down, u));
            yield return null;
        }
        brutus.SetPositionAndRotation(downPos, down);
        Spawn(dustRingPrefab, home + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 1.3f;
        Shake(0.4f);
        yield return new WaitForSeconds(hold);
        for (float t = 0f; t < 0.35f; t += Time.deltaTime)
        {
            float u = t / 0.35f;
            brutus.SetPositionAndRotation(Vector3.Lerp(downPos, home, u), Quaternion.Slerp(down, up, u));
            yield return null;
        }
        brutus.SetPositionAndRotation(home, up);
    }

    public IEnumerator Bounce(Transform t, float height, float time) => PopUp(t, height, time);

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    // ---------------------------------------------------------------- SHEBU BODY SET

    // 0 Tenga Radar, 1 Buntot Propeller, 2 Puwet Bomba, 3 Dibdib Bunggo,
    // 4 Tapak Lindol, 5 Hagis Laruan, 6 Talon Lampas, 7 Sandal Gravity. Ignored while a move is playing.
    public void PlayBody(int index)
    {
        if (busy) return;
        IEnumerator move = null;
        switch (index)
        {
            case 0: move = TengaRadar(); break;
            case 1: move = BuntotPropeller(); break;
            case 2: move = PuwetBomba(); break;
            case 3: move = DibdibBunggo(); break;
            case 4: move = TapakLindol(); break;
            case 5: move = HagisLaruan(); break;
            case 6: move = TalonLampas(); break;
            case 7: move = SandalGravity(); break;
        }
        if (move != null) StartCoroutine(PlayMove(move));
    }

    void FaceBrutus(Transform dog)
    {
        Vector3 d = FlatTo(brutus.position, dog.position);
        if (d.sqrMagnitude > 0.001f) dog.rotation = Quaternion.LookRotation(d);
    }

    // ---- 0 TENGA RADAR (Special)
    // Hold E: cyan rings pulse from his ears to Brutus. Held to the top = locked on (red ring): Brutus's mood,
    // weak spot and next attack show (a free Sniff), and the headbutt counts as a hit on his weak spot.
    // Then E as the ring closes for the headbutt.
    IEnumerator TengaRadar()
    {
        Color cyan = new Color(0.3f, 0.95f, 1f);
        FaceBrutus(shebu);
        Play(shebuAnim, "HoldGround", 0.1f);
        Vector3 head = shebu.position + shebu.forward * 0.5f + Vector3.up * 0.75f;
        float nextPulse = 0f, scan = 0f;
        yield return HoldMeter("HOLD E\n<size=50%>scan with the ears to the top</size>", 1.2f, f => scan = f, f =>
        {
            if (Time.time < nextPulse) return;
            nextPulse = Time.time + 0.22f;
            StartCoroutine(LabFx.RingFly(head, BrutusCentre, 0.15f, 1.1f, 0.6f, cyan, BrutusCentre - head, 0.04f));
        }, false, true);

        bool locked = scan >= 1f;
        string read = "";
        GameObject lockRing = null;
        if (locked)
        {
            lockRing = LabFx.Ring(BrutusCentre, 0.9f, Red, view.position - BrutusCentre, 0.07f).gameObject;
            Word("LOCKED", BrutusCentre + Vector3.up * 1.2f, Red, 3f);
            read = "  MOOD: " + mood + " (weak to " + weakTo.ToString().ToUpper() + ")"
                + (brutusLab != null ? "  NEXT: " + brutusLab.NextAttackName : "");
            resultText.text = "<color=#4DF2FF>LOCKED ON</color>" + read;
        }

        int grade = 0;
        yield return TimedRing(() => BrutusCentre, cueRingSize, 0.8f, g => grade = g);
        prompt.text = GradeText(grade);
        if (lockRing != null) Destroy(lockRing);
        if (grade == 0)
        {
            BodyResult(0, "TENGA RADAR", false, locked ? read : "  no lock");
            yield break;
        }

        yield return StrikeAt(shebu, shebuAnim, "Headbutt", 12, 0.16f);
        string note = HitBrutus(locked ? weakTo : LabKind.Special, grade == 2 ? 7f : 5f, grade == 2 ? 22f : 15f);
        BodyHit(shebu, 0.7f);
        BodyResult(0, "TENGA RADAR", true, note + (locked ? read : "  (no lock: plain headbutt)"));
        yield return WaitForClip(shebuAnim);
    }

    // ---- 1 BUNTOT PROPELLER (Loud)
    // Mash E: his tail spins like a rotor and he rises. He glides over Brutus; E as the ring closes to drop on him.
    // Stagger, bigger on a timed drop.
    IEnumerator BuntotPropeller()
    {
        FaceBrutus(shebu);
        Play(shebuAnim, "HoldGround", 0.1f);
        GameObject rotor = LabFx.Track(new GameObject("Fx_Rotor"));
        for (int i = 0; i < 2; i++)
        {
            GameObject blade = LabFx.Shape(PrimitiveType.Cube, shebu.position, new Vector3(0.9f, 0.02f, 0.08f), new Color(1f, 1f, 1f, 0.65f));
            blade.transform.SetParent(rotor.transform, false);
            blade.transform.localPosition = Vector3.zero;
            blade.transform.localRotation = Quaternion.Euler(0f, i * 90f, 0f);
        }
        StartCoroutine(Spin(rotor.transform, () => shebu.position - shebu.forward * 0.45f + Vector3.up * 0.8f, 1500f));

        Vector3 ground = shebu.position;
        float height = 0f;
        yield return Mash("MASH E\n<size=50%>spin the tail to rise</size>", 1.8f, n => { }, (n, u) =>
        {
            height = Mathf.Lerp(height, Mathf.Min(2f, n * 0.13f), 6f * Time.deltaTime);
            shebu.position = ground + Vector3.up * height;
        });

        if (height < 0.4f)
        {
            Destroy(rotor);
            yield return LabFx.Arc(shebu, ground, 0.1f, 0.2f);
            BodyResult(0, "BUNTOT PROPELLER", false, "  too low to fly");
            yield break;
        }

        // Glide over Brutus's back, then the drop
        Vector3 over = brutus.position + ToShebu * 0.2f + Vector3.up * Mathf.Max(2.3f, height + 1f);
        yield return Slide(shebu, over, 0.6f);
        int grade = 0;
        yield return TimedRing(() => BrutusCentre + Vector3.up * 0.5f, cueRingSize, 0.6f, g => grade = g);
        prompt.text = GradeText(grade);
        Destroy(rotor);

        Play(shebuAnim, "Pounce", 0.05f);
        Vector3 from = shebu.position, land = BrutusCentre + Vector3.up * 0.55f + ToShebu * 0.2f;
        for (float t = 0f; t < 0.15f; t += Time.deltaTime)
        {
            float u = t / 0.15f;
            shebu.position = Vector3.Lerp(from, land, u * u);
            yield return null;
        }
        string note = HitBrutus(LabKind.Loud, grade == 2 ? 6f : grade == 1 ? 4f : 2f, grade == 2 ? 35f : grade == 1 ? 25f : 10f);
        BodyHit(shebu, grade == 2 ? 1f : 0.6f, grade > 0, false);
        Spawn(dustRingPrefab, brutus.position + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 1.5f;

        // Bounces off, back in front of him
        yield return LabFx.Arc(shebu, brutus.position + ToShebu * 1.7f, 0.8f, 0.35f);
        Play(shebuAnim, "Idle", 0.1f);
        BodyResult(0, "BUNTOT PROPELLER", grade > 0, note + (grade == 2 ? "  TIMED DROP!" : ""));
    }

    // Keeps a rotor on a moving spot, spinning, until it's destroyed
    static IEnumerator Spin(Transform fx, Func<Vector3> at, float degreesPerSecond)
    {
        while (fx != null)
        {
            fx.position = at();
            fx.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.World);
            yield return null;
        }
    }

    // ---- 2 PUWET BOMBA (Gentle)
    // Backs up to Brutus. Hold E to wiggle, let go at the top: a butt-bump and a pink puff of fairy smoke.
    // Brutus laughs: a Hostility drop.
    IEnumerator PuwetBomba()
    {
        Color pink = new Color(1f, 0.55f, 0.85f);
        Play(shebuAnim, "Run");
        Vector3 spot = brutus.position + ToShebu * 1.9f;
        yield return MoveTo(shebu, spot, Vector3.Distance(shebu.position, spot) / runSpeed);
        yield return TurnTo(shebu, Quaternion.LookRotation(ToShebu), 0.2f);   // butt to Brutus
        Play(shebuAnim, "PlayBow", 0.1f);

        Quaternion rest = shebu.rotation;
        float wiggle = 0f, fill = 0f;
        yield return HoldMeter("HOLD E\n<size=50%>wiggle... let go at the top</size>", 0.9f, f => fill = f, f =>
        {
            wiggle += Time.deltaTime * (6f + 20f * f);
            shebu.rotation = rest * Quaternion.Euler(0f, Mathf.Sin(wiggle) * 15f * (0.3f + f), 0f);
        });
        shebu.rotation = rest;
        bool good = fill >= 0.75f;

        Vector3 bump = brutus.position + ToShebu * 1.35f;
        yield return Slide(shebu, bump, 0.1f);
        StartCoroutine(LabFx.Burst(Vector3.Lerp(shebu.position, brutus.position, 0.4f) + Vector3.up * 0.6f, pink, 18, 1.4f, 0.2f, 1f));
        string note = HitBrutus(LabKind.Gentle, good ? 14f : 4f, good ? 6f : 2f);
        Punch(brutus, good ? 0.12f : 0.05f);
        if (good)
        {
            Play(brutusAnim, "Respect", 0.15f);
            Word("HAHA!", BrutusCentre + Vector3.up * 1.1f, pink, 4.5f);
            StartCoroutine(LabFx.Jitter(brutus, 0.03f, 0.6f));
        }
        yield return Slide(shebu, bump + ToShebu * 0.4f, 0.2f);
        BodyResult(0, "PUWET BOMBA", good, note + (good ? "  BRUTUS LAUGHS" : ""));
        yield return new WaitForSeconds(0.6f);
    }

    // ---- 3 DIBDIB BUNGGO (Firm)
    // A golden rune glows on his chest; he charges in. E as he reaches Brutus: a chest bump and a shockwave ring.
    // Stagger, and Shebu is Guarded (half damage) on Brutus's next turn.
    IEnumerator DibdibBunggo()
    {
        FaceBrutus(shebu);
        Play(shebuAnim, "HoldGround", 0.1f);
        GameObject rune = Rune(Gold);
        StartCoroutine(Follow(rune.transform, () => shebu.position + shebu.forward * 0.5f + Vector3.up * 0.45f, () => Quaternion.LookRotation(shebu.forward)));
        Word("RUNE", shebu.position + Vector3.up * 1.2f, Gold, 2.5f);
        yield return new WaitForSeconds(0.5f);

        // Charge in: the ring closes as he arrives
        Play(shebuAnim, "Run");
        Vector3 from = shebu.position, to = brutus.position + ToShebu * 1.35f;
        int grade = 0;
        bool judged = false;
        const float run = 0.7f;
        StartCoroutine(TimedRing(() => BrutusCentre, cueRingSize, run, g => { grade = g; judged = true; }));
        for (float t = 0f; t < run; t += Time.deltaTime)
        {
            shebu.position = Vector3.Lerp(from, to, t / run);
            yield return null;
        }
        shebu.position = to;
        while (!judged) yield return null;
        prompt.text = GradeText(grade);
        Destroy(rune);

        bool good = grade > 0;
        Play(shebuAnim, "ShoulderCheck", 0.05f);
        Vector3 contact = Vector3.Lerp(shebu.position, brutus.position, 0.5f) + Vector3.up * 0.5f;
        StartCoroutine(LabFx.RingFly(contact, contact, 0.1f, good ? 1.8f : 0.8f, 0.4f, Gold, ToShebu, 0.08f));
        StartCoroutine(LabFx.RingFly(brutus.position + Vector3.up * 0.05f, brutus.position + Vector3.up * 0.05f, 0.3f, good ? 2.5f : 1f, 0.5f, Gold, Vector3.up, 0.06f));
        string note = HitBrutus(LabKind.Firm, good ? 5f : 2f, grade == 2 ? 35f : grade == 1 ? 25f : 6f);
        BodyHit(shebu, good ? 0.85f : 0.3f, good);
        if (good)
        {
            shebuStatus.Add(LabStatus.Guard, 1);
            note += "  SHEBU GUARDED (half damage next turn)";
        }
        yield return Slide(shebu, to + ToShebu * 0.4f, 0.2f);
        BodyResult(0, "DIBDIB BUNGGO", good, note);
        yield return new WaitForSeconds(0.4f);
    }

    // A rune: a gold ring with a star in it (local XY plane)
    GameObject Rune(Color c)
    {
        GameObject rune = LabFx.Track(new GameObject("Fx_Rune"));
        LineRenderer ring = LabFx.Ring(rune.transform.position, 0.22f, c, Vector3.forward, 0.025f);
        ring.transform.SetParent(rune.transform, false);
        ring.transform.localPosition = Vector3.zero;
        ring.transform.localRotation = Quaternion.identity;
        LineRenderer star = LabFx.Beam(Vector3.zero, Vector3.zero, c, 0.02f);
        star.transform.SetParent(rune.transform, false);
        star.useWorldSpace = false;
        star.loop = true;
        star.positionCount = 5;
        for (int i = 0; i < 5; i++)
        {
            float a = Mathf.PI * 0.5f + i * 2f * Mathf.PI * 2f / 5f;   // every second point: a star
            star.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.2f);
        }
        return rune;
    }

    // ---- 4 TAPAK LINDOL (Firm)
    // Hold E to raise one paw, let go at the top: the stomp sends a glowing crack racing to Brutus and he bounces up.
    // A good release knocks him Off balance.
    IEnumerator TapakLindol()
    {
        Color glow = new Color(1f, 0.55f, 0.15f);
        Play(shebuAnim, "Run");
        yield return MoveTo(shebu, Vector3.Lerp(shebuHome, brutus.position, 0.3f), 0.3f);
        FaceBrutus(shebu);
        Play(shebuAnim, "HoldGround", 0.1f);

        Quaternion rest = shebu.rotation;
        float fill = 0f;
        yield return HoldMeter("HOLD E\n<size=50%>raise the paw... let go at the top</size>", 0.9f, f => fill = f,
            f => shebu.rotation = rest * Quaternion.Euler(-25f * f, 0f, 0f));
        bool good = fill >= 0.8f;

        // The stomp
        yield return LabFx.Rotate(shebu, rest * Quaternion.Euler(8f, 0f, 0f), 0.07f);
        shebu.rotation = rest;
        Shake(0.7f);
        Vector3 a = shebu.position + shebu.forward * 0.5f + Vector3.up * 0.03f;
        Spawn(dustRingPrefab, a, Quaternion.identity);

        // The crack races along the ground to Brutus
        Vector3 b = brutus.position + Vector3.up * 0.03f;
        LineRenderer crack = LabFx.Beam(a, a, glow, good ? 0.1f : 0.05f);
        const float travel = 0.35f;
        for (float t = 0f; t < travel; t += Time.deltaTime)
        {
            LabFx.SetBeam(crack, a, Vector3.Lerp(a, b, t / travel), 10, 0.12f);
            yield return null;
        }
        LabFx.SetBeam(crack, a, b, 10, 0.12f);
        StartCoroutine(LabFx.FadeOut(crack.gameObject, glow, 0.8f));

        string note;
        if (good)
        {
            note = HitBrutus(LabKind.Firm, 5f, 0f);
            if (!note.Contains("BOUNCED") && !offBalance)   // a move that bounced off the Brick Wall does nothing
            {
                KnockOffBalance();
                note += "  <color=#FFB627>OFF BALANCE!</color>";
            }
        }
        else note = HitBrutus(LabKind.Firm, 3f, 12f);
        StartCoroutine(PopUp(brutus, good ? 0.8f : 0.3f, 0.45f));
        BodyHit(shebu, good ? 0.8f : 0.4f, good, false);
        BodyResult(0, "TAPAK LINDOL", good, note);
        yield return new WaitForSeconds(0.7f);
    }

    // ---- 5 HAGIS LARUAN (Loud)
    // Tosses a squeaky toy up. E at the top of the toss: it lights up into a comet that flies at Brutus.
    // It drifts on the way: A / D to steer it onto him. Stagger.
    IEnumerator HagisLaruan()
    {
        Color toyColor = new Color(1f, 0.9f, 0.2f);
        FaceBrutus(shebu);
        Play(shebuAnim, "Bite", 0.05f);
        Vector3 mouth = Mouth;
        GameObject toy = LabFx.Shape(PrimitiveType.Sphere, mouth, Vector3.one * 0.18f, toyColor);
        Word("SQUEAK!", mouth + Vector3.up * 0.3f, toyColor, 2.5f);

        // Up it goes: E as the ring closes at the top
        Vector3 top = mouth + Vector3.up * 1.8f;
        const float rise = 0.6f;
        int grade = 0;
        bool judged = false;
        StartCoroutine(TimedRing(() => top, cueRingSize * 0.8f, rise, g => { grade = g; judged = true; }));
        for (float t = 0f; t < rise; t += Time.deltaTime)
        {
            float u = t / rise;
            toy.transform.position = Vector3.Lerp(mouth, top, 1f - (1f - u) * (1f - u));
            yield return null;
        }
        toy.transform.position = top;
        while (!judged) yield return null;
        prompt.text = GradeText(grade);
        Play(shebuAnim, "Idle", 0.2f);

        if (grade == 0)
        {
            yield return LabFx.Arc(toy.transform, shebu.position + shebu.forward * 0.8f + Vector3.up * 0.09f, 0.2f, 0.4f);
            Destroy(toy);
            BodyResult(0, "HAGIS LARUAN", false, "  the toy just drops");
            yield break;
        }

        // The comet: it drifts to one side, A / D pull it back
        LabFx.Trail(toy, new Color(1f, 0.85f, 0.2f), new Color(1f, 0.3f, 0.1f, 0f), 0.35f, 0.2f);
        toy.transform.localScale = Vector3.one * 0.28f;
        Vector3 target = BrutusCentre;
        Vector3 side = Vector3.Cross(Vector3.up, (target - top).normalized).normalized;   // screen right, seen from behind Shebu
        float drift = (UnityEngine.Random.value < 0.5f ? -1f : 1f) * 1.8f;
        float offset = 0f;
        const float fly = 1.1f;
        prompt.text = "A / D\n<size=50%>steer it onto him</size>";
        Keyboard kb = Keyboard.current;
        for (float t = 0f; t < fly; t += Time.deltaTime)
        {
            float steer = kb == null ? 0f : (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            offset = Mathf.Clamp(offset + (drift + steer * 3.5f) * Time.deltaTime, -2.5f, 2.5f);
            toy.transform.position = Vector3.Lerp(top, target, t / fly) + side * offset * Mathf.Min(1f, t / fly * 3f);
            yield return null;
        }
        prompt.text = "";
        bool hit = Mathf.Abs(offset) < 0.6f;
        string note;
        if (hit)
        {
            note = HitBrutus(LabKind.Loud, 4f, grade == 2 ? 30f : 22f);
            BodyHit(shebu, 0.75f, true);
            StartCoroutine(LabFx.Burst(toy.transform.position, toyColor, 14, 3f, 0.08f, 0.4f));
            Word("SQUEAK!", BrutusCentre + Vector3.up * 0.9f, toyColor, 4f);
        }
        else note = "  the comet flies past";
        Destroy(toy);
        BodyResult(0, "HAGIS LARUAN", hit, note);
        yield return new WaitForSeconds(0.5f);
    }

    // ---- 6 TALON LAMPAS (Firm)
    // Hold E to crouch, let go at the top: a rainbow leap over Brutus, landing behind him. E as he lands: a back-bump.
    // Stagger, and Brutus turns to face the wrong way: his next wind-up is longer.
    IEnumerator TalonLampas()
    {
        FaceBrutus(shebu);
        Play(shebuAnim, "HoldGround", 0.1f);
        float fill = 0f;
        yield return HoldMeter("HOLD E\n<size=50%>crouch... let go at the top to jump</size>", 0.8f, f => fill = f,
            f => shebu.localScale = new Vector3(shebuScale.x, shebuScale.y * (1f - 0.2f * f), shebuScale.z));
        shebu.localScale = shebuScale;
        bool clears = fill >= 0.6f;

        // The rainbow trail
        GameObject trailHost = LabFx.Track(new GameObject("Fx_Rainbow"));
        trailHost.transform.position = shebu.position + Vector3.up * 0.5f;
        TrailRenderer trail = LabFx.Trail(trailHost, Color.white, Color.white, 0.6f, 0.25f);
        Gradient rainbow = new Gradient();
        rainbow.SetKeys(
            new[] { new GradientColorKey(Color.red, 0f), new GradientColorKey(new Color(1f, 0.6f, 0f), 0.2f), new GradientColorKey(Color.yellow, 0.4f),
                    new GradientColorKey(Color.green, 0.6f), new GradientColorKey(Color.cyan, 0.8f), new GradientColorKey(new Color(0.6f, 0.3f, 1f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = rainbow;
        StartCoroutine(Follow(trailHost.transform, () => shebu.position + Vector3.up * 0.5f));
        Play(shebuAnim, "Pounce", 0.05f);

        if (!clears)
        {
            yield return LabFx.Arc(shebu, brutus.position + ToShebu * 1.3f, 0.6f, 0.4f);
            Punch(shebu, 0.15f);
            Word("BONK", shebu.position + Vector3.up * 1f, Color.white, 3f);
            Destroy(trailHost, 0.6f);
            BodyResult(0, "TALON LAMPAS", false, "  not high enough: bonk");
            yield break;
        }

        // Over him, E as he lands
        Vector3 behind = brutus.position - ToShebu * 1.4f;
        const float leap = 0.75f;
        int grade = 0;
        bool judged = false;
        StartCoroutine(TimedRing(() => behind + Vector3.up * 0.4f, cueRingSize, leap, g => { grade = g; judged = true; }));
        yield return LabFx.Arc(shebu, behind, 2.6f, leap);
        Play(shebuAnim, "HoldGround", 0.05f);
        while (!judged) yield return null;
        prompt.text = GradeText(grade);

        string note = "";
        if (grade > 0)
        {
            // Back-bump: he slides back into Brutus's rear end
            yield return Slide(shebu, brutus.position - ToShebu * 1.2f, 0.1f);
            note = HitBrutus(LabKind.Firm, 4f, grade == 2 ? 30f : 22f);
            BodyHit(shebu, 0.7f, true);
            if (lastDrop > 0f)
            {
                brutusStatus.Add(LabStatus.Turned, 1);
                note += "  BRUTUS TURNS THE WRONG WAY (longer wind-up)";
                StartCoroutine(LabFx.Rotate(brutus, Quaternion.LookRotation(-ToShebu), 0.35f));
            }
            yield return new WaitForSeconds(0.4f);
        }

        // Leaps back home over him
        Play(shebuAnim, "Pounce", 0.05f);
        yield return LabFx.Arc(shebu, shebuHome, 2.4f, 0.7f);
        Destroy(trailHost, 0.6f);
        BodyResult(0, "TALON LAMPAS", grade > 0, note);
    }

    // ---- 7 SANDAL GRAVITY (Gentle)
    // Hold E: purple gravity rings press down on Brutus and he sinks. Let go before the bar fills:
    // he lies down, a big Hostility drop. Fill it all the way = no effect.
    IEnumerator SandalGravity()
    {
        Color purple = new Color(0.65f, 0.35f, 1f);
        FaceBrutus(shebu);
        Play(shebuAnim, "HoldGround", 0.1f);
        Vector3 home = brutus.position;
        float fill = 0f, nextRing = 0f;
        yield return HoldMeter("HOLD E\n<size=50%>let go BEFORE the bar fills</size>", 1.6f, f => fill = f, f =>
        {
            brutus.position = home + Vector3.down * 0.12f * f;
            if (Time.time < nextRing) return;
            nextRing = Time.time + 0.18f;
            StartCoroutine(LabFx.RingFly(home + Vector3.up * 2.4f, home + Vector3.up * 0.05f, 1.4f, 0.6f, 0.5f, purple, Vector3.up, 0.05f));
        }, false, true);
        brutus.position = home;

        bool over = fill >= 1f, good = !over && fill >= 0.7f;
        string note;
        if (over)
        {
            Word("TOO MUCH!", BrutusCentre + Vector3.up * 1f, purple, 3.5f);
            note = "  OVERFILLED: no effect";
        }
        else if (good)
        {
            note = HitBrutus(LabKind.Gentle, 22f, 0f);
            Word("...", BrutusCentre + Vector3.up * 0.8f, purple, 4f);
            yield return LieDown(80f, 1f);
        }
        else note = HitBrutus(LabKind.Gentle, 5f, 0f);
        BodyResult(0, "SANDAL GRAVITY", good, note);
        yield return new WaitForSeconds(0.4f);
    }
}
