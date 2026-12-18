using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only: Milo's Body Set, 8 test moves (PlayBody 0-7), picked from the BODY SET page of his menu.
// Placeholder motion: code tweens over his existing clips, plus code-made VFX (LabFx).
public partial class MiloLab
{
    public static readonly string[] bodyNames =
    {
        "NGISI SINDAK", "KALYE SLIDE", "BAKAL NA ULO", "BALIKAT KIDLAT",
        "IKOT BANTAY", "KALMOT TATLO", "PATAY-PATAYAN", "KUYA KALASAG",
    };

    Vector3 Head => milo.position + milo.forward * 0.5f + Vector3.up * 0.75f;

    // 0 Ngisi Sindak, 1 Kalye Slide, 2 Bakal na Ulo, 3 Balikat Kidlat,
    // 4 Ikot Bantay, 5 Kalmot Tatlo, 6 Patay-Patayan, 7 Kuya Kalasag
    public void PlayBody(int index)
    {
        if (busy) return;
        IEnumerator move = null;
        switch (index)
        {
            case 0: move = NgisiSindak(); break;
            case 1: move = KalyeSlide(); break;
            case 2: move = BakalNaUlo(); break;
            case 3: move = BalikatKidlat(); break;
            case 4: move = IkotBantay(); break;
            case 5: move = KalmotTatlo(); break;
            case 6: move = PatayPatayan(); break;
            case 7: move = KuyaKalasag(); break;
        }
        if (move != null) StartCoroutine(PlayMove(move));
    }

    void FaceBrutus()
    {
        Vector3 d = FlatTo(brutus.position, milo.position);
        if (d.sqrMagnitude > 0.001f) milo.rotation = Quaternion.LookRotation(d);
    }

    // ---- 0 NGISI SINDAK (Loud)
    // A giant shadow face (a nuno's grin) looms over Milo. Hold E, let go when it's biggest: Brutus turns Scared.
    IEnumerator NgisiSindak()
    {
        Color shadow = new Color(0.05f, 0.03f, 0.08f, 0.55f);
        FaceBrutus();
        Play(miloAnim, "HoldGround", 0.1f);

        // The face: a dark head, two glowing eyes and a wide grin, looking at Brutus
        GameObject face = LabFx.Track(new GameObject("Fx_NunoFace"));
        Vector3 toB = FlatTo(brutus.position, milo.position);
        face.transform.SetPositionAndRotation(milo.position + Vector3.up * 1.6f + toB * 0.6f, Quaternion.LookRotation(toB));
        GameObject head = LabFx.Shape(PrimitiveType.Sphere, face.transform.position, Vector3.one, shadow);
        head.transform.SetParent(face.transform, true);
        for (int i = 0; i < 2; i++)
        {
            GameObject eye = LabFx.Shape(PrimitiveType.Sphere, face.transform.position, Vector3.one * 0.14f, new Color(1f, 0.9f, 0.4f));
            eye.transform.SetParent(face.transform, false);
            eye.transform.localPosition = new Vector3(i == 0 ? -0.18f : 0.18f, 0.12f, 0.45f);
        }
        LineRenderer grin = LabFx.Beam(Vector3.zero, Vector3.zero, new Color(1f, 0.95f, 0.85f), 0.03f);
        grin.useWorldSpace = false;
        grin.transform.SetParent(face.transform, false);
        grin.positionCount = 9;
        for (int i = 0; i < 9; i++)
        {
            float a = Mathf.Lerp(-1f, 1f, i / 8f);
            grin.SetPosition(i, new Vector3(a * 0.3f, -0.12f - 0.1f * (1f - a * a), 0.46f));
        }
        face.transform.localScale = Vector3.one * 0.4f;

        float fill = 0f;
        yield return lab.HoldMeter("HOLD E\n<size=50%>let go when the face is biggest</size>", 1f, f => fill = f,
            f => face.transform.localScale = Vector3.one * Mathf.Lerp(0.4f, 2.2f, f));
        bool good = fill >= 0.85f;
        string note = lab.HitBrutus(LabKind.Loud, good ? 6f : 2f, good ? 10f : 4f);
        if (good && !note.Contains("BOUNCED"))
        {
            note += lab.SetMood(2);
            StartCoroutine(LabFx.Jitter(brutus, 0.04f, 0.6f));
            lab.Word("!!", BrutusCentre + Vector3.up * 1.2f, Color.white, 5f);
        }
        Shake(good ? 0.6f : 0.2f);
        StartCoroutine(LabFx.ScaleTo(face.transform, Vector3.zero, 0.4f));
        Destroy(face, 0.45f);
        lab.BodyResult(1, "NGISI SINDAK", good, note);
        yield return new WaitForSeconds(0.6f);
        Play(miloAnim, "Idle", 0.2f);
    }

    // ---- 1 KALYE SLIDE (Firm)
    // Hold E to run at Brutus, let go to slide: from the right distance the sliding sweep takes his legs (sparks fly).
    // Off balance. Let go too late and he runs into Brutus.
    IEnumerator KalyeSlide()
    {
        FaceBrutus();
        Keyboard kb = Keyboard.current;
        lab.prompt.text = "HOLD E to run\n<size=50%>let go in the green to slide</size>";
        const float slideLength = 1.8f, runSpeedIn = 4.5f;
        float contact = 1.3f;   // root to root at his legs
        LineRenderer mark = LabFx.Ring(brutus.position + ToMilo * (contact + slideLength) + Vector3.up * 0.04f, 0.35f, Color.green, Vector3.up, 0.05f);
        bool started = false, released = false;
        for (float waited = 0f; waited < 4f; waited += Time.deltaTime)
        {
            bool held = kb != null && kb.eKey.isPressed;
            if (!started && held) { started = true; Play(miloAnim, "Run", 0.05f); }
            if (started && !held) { released = true; break; }
            if (started)
            {
                milo.position += FlatTo(brutus.position, milo.position) * runSpeedIn * Time.deltaTime;
                if (Vector3.Distance(Flat(milo.position), Flat(brutus.position)) <= contact) break;   // ran into him
            }
            yield return null;
        }
        lab.prompt.text = "";
        Destroy(mark.gameObject);
        float dist = Vector3.Distance(Flat(milo.position), Flat(brutus.position));
        bool good = released && Mathf.Abs(dist - (contact + slideLength)) <= 0.5f;

        // The slide, low on his side, with sparks off the street
        Quaternion rest = milo.rotation;
        milo.rotation = rest * Quaternion.Euler(0f, 0f, 60f);
        Play(miloAnim, "Dodge", 0.05f);
        Vector3 from = milo.position;
        Vector3 to = brutus.position + ToMilo * Mathf.Min(dist, Mathf.Max(contact, dist - slideLength));
        const float slideTime = 0.35f;
        float nextSpark = 0f;
        for (float t = 0f; t < slideTime; t += Time.deltaTime)
        {
            milo.position = Vector3.Lerp(from, to, 1f - (1f - t / slideTime) * (1f - t / slideTime));
            if (t >= nextSpark)
            {
                nextSpark += 0.05f;
                StartCoroutine(LabFx.Burst(milo.position + Vector3.up * 0.05f, new Color(1f, 0.8f, 0.3f), 4, 2f, 0.04f, 0.3f, PrimitiveType.Cube, 4f));
            }
            yield return null;
        }
        milo.rotation = rest;

        string note;
        bool reached = Vector3.Distance(Flat(milo.position), Flat(brutus.position)) <= contact + 0.3f;
        if (good && reached)
        {
            note = lab.HitBrutus(LabKind.Firm, 4f, 0f);
            if (!note.Contains("BOUNCED") && !lab.offBalance)
            {
                lab.KnockOffBalance();
                note += "  <color=#FFB627>OFF BALANCE!</color>";
            }
            lab.BodyHit(milo, 0.8f, true);
        }
        else if (reached) { note = lab.HitBrutus(LabKind.Firm, 2f, 10f); lab.BodyHit(milo, 0.4f); }
        else note = "  slid short";
        lab.BodyResult(1, "KALYE SLIDE", good && reached, note);
        yield return new WaitForSeconds(0.5f);
        Play(miloAnim, "Idle", 0.2f);
    }

    // ---- 2 BAKAL NA ULO (Firm)
    // An iron helmet on his head; E as the ring closes: a KLANG headbutt. Big stagger, and Milo is Guarded next turn.
    IEnumerator BakalNaUlo()
    {
        Color iron = new Color(0.62f, 0.66f, 0.72f, 0.95f);
        FaceBrutus();
        Play(miloAnim, "HoldGround", 0.1f);
        GameObject helmet = LabFx.Shape(PrimitiveType.Sphere, Head, Vector3.one * 0.42f, iron);
        StartCoroutine(AbilityLab.Follow(helmet.transform, () => Head));
        lab.Word("IRON", Head + Vector3.up * 0.5f, iron, 2.5f);

        int grade = 0;
        yield return lab.TimedRing(() => BrutusCentre, 1.4f, 0.8f, g => grade = g, headbuttWindow, headbuttWindow);
        lab.prompt.text = AbilityLab.GradeText(grade);
        yield return lab.StrikeAt(milo, miloAnim, "Headbutt", headbuttHitFrame, headbuttReach, checkDashTime);

        bool good = grade > 0;
        string note = lab.HitBrutus(LabKind.Firm, good ? 5f : 1f, grade == 2 ? 45f : grade == 1 ? 35f : 5f);
        lab.BodyHit(milo, good ? 1f : 0.3f, good);
        if (good)
        {
            lab.Word("KLANG!", BrutusCentre + Vector3.up * 0.9f, iron, 5f);
            lab.miloStatus.Add(LabStatus.Guard, 1);
            note += "  MILO GUARDED (half damage next turn)";
            Shake(0.8f);
        }
        Destroy(helmet);
        lab.BodyResult(1, "BAKAL NA ULO", good, note);
        yield return AbilityLab.WaitForClip(miloAnim);
        Play(miloAnim, "Idle");
    }

    // ---- 3 BALIKAT KIDLAT (Loud)
    // Hold E: lightning flashes over Milo near the top of the bar. Let go on the flash: a lightning shoulder check.
    // Stagger, and Brutus twitches.
    IEnumerator BalikatKidlat()
    {
        Color bolt = new Color(1f, 0.95f, 0.4f);
        FaceBrutus();
        Play(miloAnim, "HoldGround", 0.1f);
        LineRenderer flash = null;
        float fill = 0f;
        yield return lab.HoldMeter("HOLD E\n<size=50%>let go on the lightning flash</size>", 1.1f, f => fill = f, f =>
        {
            bool on = f >= 0.78f && f <= 0.95f;
            if (on)
            {
                if (flash == null) flash = LabFx.Beam(milo.position + Vector3.up * 5f, Head, bolt, 0.07f);
                LabFx.SetBeam(flash, milo.position + Vector3.up * 5f, Head, 8, 0.25f);
            }
            else if (flash != null) { Destroy(flash.gameObject); flash = null; }
        });
        if (flash != null) Destroy(flash.gameObject);
        bool good = fill >= 0.78f && fill <= 0.95f;

        if (good)
        {
            LabFx.Beam(milo.position + Vector3.up * 6f, milo.position, bolt, 0.15f, 0.25f, 10, 0.35f);
            Shake(0.5f);
        }
        yield return lab.StrikeAt(milo, miloAnim, "ShoulderCheck", checkHitFrame, checkReach, good ? 0.2f : checkDashTime);
        string note = lab.HitBrutus(LabKind.Loud, good ? 5f : 2f, good ? 30f : 8f);
        lab.BodyHit(milo, good ? 0.9f : 0.4f, good);
        if (good && !note.Contains("BOUNCED"))
        {
            StartCoroutine(LabFx.Jitter(brutus, 0.05f, 0.8f));
            for (int i = 0; i < 3; i++)
            {
                Vector3 a = BrutusCentre + Random.insideUnitSphere * 0.6f;
                LabFx.Beam(a, a + Random.insideUnitSphere * 0.6f, bolt, 0.04f, 0.3f + 0.15f * i, 4, 0.1f);
            }
            note += "  BRUTUS TWITCHES";
        }
        lab.BodyResult(1, "BALIKAT KIDLAT", good, note);
        yield return AbilityLab.WaitForClip(miloAnim);
        Play(miloAnim, "Idle");
    }

    // ---- 4 IKOT BANTAY (Firm)
    // Milo runs a circle round the party: W A S D in turn (either way round) draws a quarter each.
    // E to close it: the circle rises into a shield dome that blocks Brutus's next attack for the whole party.
    IEnumerator IkotBantay()
    {
        Color guard = new Color(0.3f, 0.85f, 0.95f);
        Vector3 centre = lab.PartyCentre;
        float radius = 1.2f;
        for (int who = 0; who < 3; who++)
            if (lab.InParty(who)) radius = Mathf.Max(radius, Vector3.Distance(Flat(centre), Flat(lab.DogOf(who).position)) + 1f);
        Vector3 start = milo.position - centre;
        start.y = 0f;
        float angle = Mathf.Atan2(start.z, start.x);
        Play(miloAnim, "Run");
        yield return MoveTo(milo, centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius, 0.25f);

        Keyboard kb = Keyboard.current;
        Key[] keys = { Key.W, Key.D, Key.S, Key.A };
        int last = -1, turn = 0, quarters = 0;
        lab.prompt.text = "W A S D\n<size=50%>round the party, then E to close</size>";
        bool closed = false;
        for (float t = 0f; t < 5f; t += Time.deltaTime)
        {
            if (quarters >= 4 && AbilityLab.EDown) { closed = true; break; }
            for (int i = 0; i < 4 && kb != null && quarters < 4; i++)
            {
                if (!kb[keys[i]].wasPressedThisFrame) continue;
                int diff = last < 0 ? 0 : (i - last + 4) % 4;
                int step = diff == 1 ? 1 : diff == 3 ? -1 : 0;
                if (last >= 0 && step == 0) continue;
                if (turn != 0 && step != turn) continue;
                if (step != 0) turn = step;
                last = i;
                quarters++;
                float a0 = angle;
                angle += (turn == 0 ? 1f : turn) * Mathf.PI * 0.5f;
                StartCoroutine(RunQuarter(centre, radius, a0, angle, guard));
                lab.prompt.text = quarters < 4 ? "W A S D\n<size=50%>" + quarters + " / 4</size>" : "E!\n<size=50%>close the circle</size>";
            }
            yield return null;
        }
        lab.prompt.text = "";

        if (!closed)
        {
            lab.BodyResult(1, "IKOT BANTAY", false, "  the circle wasn't closed (" + quarters + "/4)");
            yield break;
        }
        Play(miloAnim, "HoldGround", 0.1f);
        yield return lab.RaiseDome(guard, false);
        lab.BodyResult(1, "IKOT BANTAY", true, "  <color=#4DD9F2>DOME: blocks Brutus's next attack for the whole party</color>");
        yield return new WaitForSeconds(0.4f);
    }

    // Runs a quarter of the circle and leaves a glowing line behind
    IEnumerator RunQuarter(Vector3 centre, float radius, float a0, float a1, Color c)
    {
        LineRenderer line = LabFx.Beam(centre, centre, c, 0.06f);
        const int points = 12;
        const float time = 0.18f;
        for (float t = 0f; t <= time; t += Time.deltaTime)
        {
            float u = Mathf.Min(1f, t / time);
            int n = Mathf.Max(2, Mathf.CeilToInt(points * u));
            line.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(a0, a1, u * i / (n - 1f));
                line.SetPosition(i, centre + new Vector3(Mathf.Cos(a), 0.04f, Mathf.Sin(a)) * radius);
            }
            Vector3 p = centre + new Vector3(Mathf.Cos(Mathf.Lerp(a0, a1, u)), 0f, Mathf.Sin(Mathf.Lerp(a0, a1, u))) * radius;
            Vector3 d = p - milo.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) milo.rotation = Quaternion.LookRotation(d);
            milo.position = p;
            yield return null;
        }
        Destroy(line.gameObject, 2.5f);
    }

    // ---- 5 KALMOT TATLO (Loud)
    // Three spirit claw swipes: E as each ring closes. Stagger per good press.
    IEnumerator KalmotTatlo()
    {
        Color spirit = new Color(0.7f, 0.95f, 1f);
        Play(miloAnim, "Run");
        Vector3 spot = lab.ContactSpot(milo, 0.17f);
        yield return MoveTo(milo, spot, Vector3.Distance(milo.position, spot) / runSpeed);
        FaceBrutus();
        Play(miloAnim, "HoldGround", 0.1f);

        string[] clips = { "Bite", "TailBite", "Bite" };
        int good = 0;
        string note = "";
        for (int i = 0; i < 3; i++)
        {
            int grade = 0;
            yield return lab.TimedRing(() => BrutusCentre, 1.3f, 0.55f, g => grade = g);
            lab.prompt.text = AbilityLab.GradeText(grade);
            if (grade == 0) continue;
            good++;
            Play(miloAnim, clips[i], 0.05f);
            Claw(spirit, i % 2 == 0 ? 1f : -1f);
            note += lab.HitBrutus(LabKind.Loud, 2f, grade == 2 ? 14f : 10f);
            lab.BodyHit(milo, 0.45f + 0.15f * i, i == 2);
        }
        lab.BodyResult(1, "KALMOT TATLO", good > 0, "  " + good + "/3 CLAWS" + note);
        yield return new WaitForSeconds(0.4f);
        Play(miloAnim, "Idle");
    }

    // Three glowing slashes across Brutus, facing the camera
    void Claw(Color c, float slant)
    {
        Transform view = lab.view;
        Vector3 right = view.right, up = view.up;
        Vector3 toward = (view.position - BrutusCentre).normalized * 0.6f;
        for (int k = -1; k <= 1; k++)
        {
            Vector3 off = right * 0.22f * k + toward;
            Vector3 a = BrutusCentre + off + up * 0.6f - right * 0.4f * slant;
            Vector3 b = BrutusCentre + off - up * 0.5f + right * 0.4f * slant;
            LineRenderer line = LabFx.Beam(a, b, c, 0.07f, 0.4f);
            StartCoroutine(LabFx.FadeOut(line.gameObject, c, 0.35f));
        }
        Shake(0.35f);
    }

    // ---- 6 PATAY-PATAYAN (Special)
    // Milo plays dead and his ghost double floats up. Brutus comes to sniff... then lunges:
    // E after his "!" and before the lunge lands: Milo rolls clear and Brutus stumbles (stagger).
    IEnumerator PatayPatayan()
    {
        FaceBrutus();
        Play(miloAnim, "Hurt", 0.05f);
        Quaternion rest = milo.rotation;
        yield return LabFx.Rotate(milo, rest * Quaternion.Euler(0f, 0f, 85f), 0.25f);
        miloAnim.speed = 0f;   // frozen, playing dead
        lab.Word("x_x", Head + Vector3.up * 0.4f, Color.white, 3f);

        // The ghost double: a see-through copy of the model, floating up
        GameObject ghost = Instantiate(miloAnim.gameObject, miloAnim.transform.position, miloAnim.transform.rotation);
        LabFx.Track(ghost);
        ghost.name = "Fx_MiloGhost";
        foreach (Renderer r in ghost.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = LabFx.Mat;
            r.sharedMaterials = mats;
        }
        LabFx.Tint(ghost, new Color(0.85f, 0.95f, 1f, 0.35f));
        ghost.transform.localScale = miloAnim.transform.lossyScale;
        StartCoroutine(GhostFloat(ghost.transform));

        // Brutus takes the bait
        Vector3 bHome = brutus.position;
        Quaternion bRot = brutus.rotation;
        Vector3 toMilo = FlatTo(milo.position, brutus.position);
        Vector3 sniff = milo.position - toMilo * 1.9f;
        brutusAnim.CrossFadeInFixedTime("Walking", 0.15f);
        yield return MoveTo(brutus, sniff, Vector3.Distance(brutus.position, sniff) / 2.5f);
        brutusAnim.CrossFadeInFixedTime("Idle", 0.15f);
        lab.prompt.text = "WAIT for the \"!\"\n<size=50%>then E before he lunges</size>";

        bool early = false;
        float wait = Random.Range(0.6f, 1.3f);
        for (float t = 0f; t < wait; t += Time.deltaTime)
        {
            if (AbilityLab.EDown) { early = true; break; }
            yield return null;
        }

        bool good = false;
        if (!early)
        {
            lab.Word("!", brutus.position + Vector3.up * 2.1f, new Color(1f, 0.2f, 0.15f), 6f);
            lab.prompt.text = "E!";
            const float lunge = 0.45f;
            brutusAnim.CrossFadeInFixedTime("Lunge", 0.03f);
            Vector3 from = brutus.position, to = milo.position - toMilo * 1.2f;
            for (float t = 0f; t < lunge; t += Time.deltaTime)
            {
                if (!good && AbilityLab.EDown) good = true;
                brutus.position = Vector3.Lerp(from, to, t * t / (lunge * lunge));
                yield return null;
            }
        }
        lab.prompt.text = "";

        // The ghost snaps back into him either way
        if (ghost != null) Destroy(ghost);
        miloAnim.speed = 1f;
        string note;
        if (good)
        {
            Vector3 side = Vector3.Cross(Vector3.up, toMilo);
            milo.rotation = rest;
            Play(miloAnim, "Dodge", 0.05f);
            yield return AbilityLab.Slide(milo, milo.position + side * 1.1f, 0.15f);
            brutusAnim.CrossFadeInFixedTime("Stagger", 0.05f);
            Spawn(lab.dustRingPrefab, brutus.position + Vector3.up * 0.05f, Quaternion.identity);
            note = lab.HitBrutus(LabKind.Special, 3f, 30f) + "  BRUTUS LUNGES AT NOTHING AND STUMBLES";
            Shake(0.5f);
        }
        else
        {
            milo.rotation = rest;
            int lost = lab.HurtMember(1, 4);
            lab.HitFeel(milo, milo.position + Vector3.up * 0.5f, toMilo, 0.5f, lost, lab.numberRed);
            lab.FlashRed(milo);
            Play(miloAnim, "Hurt", 0.05f);
            note = (early ? "  moved too early" : "  too late") + ": MILO -" + lost + " COURAGE";
        }
        yield return new WaitForSeconds(0.6f);

        // Brutus goes back to his spot
        brutusAnim.CrossFadeInFixedTime("Walking", 0.15f);
        yield return MoveTo(brutus, bHome, Vector3.Distance(brutus.position, bHome) / 3f);
        brutus.rotation = bRot;
        brutusAnim.CrossFadeInFixedTime("Idle", 0.2f);
        lab.BodyResult(1, "PATAY-PATAYAN", good, note);
    }

    IEnumerator GhostFloat(Transform ghost)
    {
        Vector3 from = ghost.position;
        for (float t = 0f; ghost != null; t += Time.deltaTime)
        {
            ghost.position = from + Vector3.up * (Mathf.Min(1f, t / 0.8f) * 1.1f + Mathf.Sin(t * 3f) * 0.08f);
            yield return null;
        }
    }

    // ---- 7 KUYA KALASAG (Gentle)
    // Big brother: Milo stands over Pip (or Shebu when Pip is out) and a green dome rises with + signs.
    // On Brutus's next attack, hold F through it: the party blocks the hit and gets a little Courage back.
    IEnumerator KuyaKalasag()
    {
        Color green = new Color(0.35f, 1f, 0.45f);
        int protect = lab.InParty(2) ? 2 : 0;
        Transform little = lab.DogOf(protect);
        Vector3 spot = little.position + FlatTo(brutus.position, little.position) * 0.6f;
        Play(miloAnim, "Run");
        yield return MoveTo(milo, spot, Vector3.Distance(milo.position, spot) / runSpeed);
        FaceBrutus();
        Play(miloAnim, "HoldGround", 0.1f);
        yield return lab.RaiseDome(green, true);
        for (int i = 0; i < 5; i++)
        {
            lab.Word("+", lab.PartyCentre + Vector3.up * 0.8f + Random.insideUnitSphere * 0.8f, green, 4f);
            yield return new WaitForSeconds(0.08f);
        }
        lab.BodyResult(1, "KUYA KALASAG", true, "  <color=#5AFF73>DOME OVER " + AbilityLab.NameOf(protect)
            + ": HOLD F through Brutus's next attack to block it (+Courage)</color>");
        yield return new WaitForSeconds(0.5f);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
}
