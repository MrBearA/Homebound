using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only: Brutus's 8 Body Set test attacks (9-16), and how the Body Set statuses change his turn.
// Force one with Alt+1-8, or from the BRUTUS picker in the lab menu (B).
// Drowsy: he dozes off and skips his turn. Chasing: he spends it chasing Pip. Dome: he hits the party's dome
// (Kuya Kalasag's dome only holds if F is held through his attack). Turned: he turns round first, and winds up slower.
// Placeholder motion: code tweens over his existing clips, plus code-made VFX (LabFx).
public partial class BrutusLab
{
    public const int FirstBodyAttack = 9;

    [Header("Body Set attacks (Alt+1-8)")]
    public int hukayPower = 4;
    public int bakodPower = 4;            // to every dog in the party
    public int habolPower = 6;
    public float habolPerfectStagger = 25f;
    public int taholPower = 5;            // to every dog in the party
    public int higaPower = 6;
    public int hilaPower = 3;
    public int hilaEscapeMashes = 7;
    public int upoPower = 8;
    public int ugongPower = 2;
    public float turnedWindup = 1.6f;     // Turned: wind-ups take this much longer
    public int kalasagHeal = 2;           // Kuya Kalasag's dome held: Courage back for each dog

    bool backDodge;   // Space backs away instead of stepping aside (Bakod Bagsak)

    // Rage attacks: only in his draw while he's in Rage (forcing them works any time)
    static bool RageOnly(int index) => index == Stampede || index == 10 || index == 15;

    bool BodyAttackKeys(Keyboard kb)
    {
        if (!(kb.leftAltKey.isPressed || kb.rightAltKey.isPressed)) return false;
        Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8 };
        for (int i = 0; i < digits.Length; i++)
            if (kb[digits[i]].wasPressedThisFrame) { Attack(FirstBodyAttack + i); break; }
        return true;
    }

    IEnumerator BodyAttack(int index)
    {
        switch (index)
        {
            case 9: yield return HukayTira(); break;
            case 10: yield return BakodBagsak(); break;
            case 11: yield return HabolIkot(); break;
            case 12: yield return TaholBomba(); break;
            case 13: yield return HigaHulog(); break;
            case 14: yield return HilaTali(); break;
            case 15: yield return UpoBigat(); break;
            case 16: yield return UgongTapak(); break;
        }
    }

    // ---------------------------------------------------------------- statuses on his turn

    bool BodySetSkip() => lab.brutusStatus.Has(LabStatus.Drowsy) || lab.brutusStatus.Has(LabStatus.Chasing) || lab.HasDome;

    IEnumerator BodySetTurn()
    {
        if (lab.brutusStatus.Has(LabStatus.Drowsy)) yield return DrowsySkip();
        else if (lab.brutusStatus.Has(LabStatus.Chasing)) yield return ChaseSkip();
        else yield return DomeTurn();
    }

    // Drowsy: he lies down for a nap and loses the turn
    IEnumerator DrowsySkip()
    {
        lab.brutusStatus.Remove(LabStatus.Drowsy);
        lab.prompt.text = "DROWSY...";
        lab.resultText.text = "<color=#FF5050>BRUTUS</color> dozes off and skips his turn";
        for (int i = 0; i < 4; i++) lab.Word("z", brutus.position + Vector3.up * (1.6f + 0.3f * i), Color.white, 3f + i);
        yield return lab.LieDown(75f, 1.2f);
    }

    // Chasing: he runs circles after Pip (and the stolen tag) and loses the turn
    IEnumerator ChaseSkip()
    {
        lab.brutusStatus.Remove(LabStatus.Chasing);
        bool pipThere = lab.InParty(2);
        Vector3 centre = pipThere ? lab.pip.pip.position : brutus.position + Forward * 2f;
        lab.prompt.text = "CHASING PIP!";
        lab.resultText.text = "<color=#FF5050>BRUTUS</color> chases Pip round and round and wastes his turn";
        Play(brutusAnim, "Charge", 0.1f);
        if (pipThere) lab.pip.pipAnim.CrossFadeInFixedTime("Run", 0.1f);
        Vector3 start = brutus.position;
        Vector3 off = Flat(start - centre);
        float a0 = Mathf.Atan2(off.z, off.x);
        const float radius = 1.8f, time = 2f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float a = a0 + t / time * Mathf.PI * 3f;
            Vector3 p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            p = Vector3.Lerp(start, p, Mathf.Min(1f, t * 3f));
            Vector3 d = Flat(p - brutus.position);
            if (d.sqrMagnitude > 0.0001f) brutus.rotation = Quaternion.LookRotation(d);
            brutus.position = p;
            if (pipThere)
            {
                Transform pip = lab.pip.pip;
                Vector3 runFrom = Flat(pip.position - brutus.position);
                if (runFrom.sqrMagnitude > 0.001f) pip.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, runFrom));
            }
            yield return null;
        }
        if (pipThere) lab.pip.pipAnim.CrossFadeInFixedTime("Idle", 0.15f);
        Play(brutusAnim, "Idle", 0.15f);
        lab.Word("huff", brutus.position + Vector3.up * 2f, Color.white, 3f);
        yield return new WaitForSeconds(0.4f);
    }

    // The party's dome: he charges it. It holds (Ikot Bantay), or holds only with F held through it (Kuya Kalasag).
    IEnumerator DomeTurn()
    {
        bool needsHold = lab.domeNeedsHold;
        Vector3 centre = lab.DomeCentre;
        Vector3 dir = Flat(centre - brutus.position).normalized;
        Vector3 stop = centre - dir * (lab.DomeRadius + 0.9f);
        lab.resultText.text = "<color=#FF5050>BRUTUS:</color> charges the dome";
        Play(brutusAnim, "Walking", 0.15f);
        yield return Move(brutus, stop - dir * 1.2f, Vector3.Distance(brutus.position, stop - dir * 1.2f) / walkSpeed);
        brutus.rotation = Quaternion.LookRotation(dir);
        Play(brutusAnim, "Idle_Angry", 0.1f);
        if (needsHold) lab.prompt.text = "HOLD F!\n<size=50%>through his attack</size>";

        float wind = Windup(windupTime), strike = Strike(lungeTime);
        Flash(WindupPrefab, flashSize, flashTime);
        yield return WindUp(wind);
        Play(brutusAnim, "Lunge", 0.03f);
        ResetScale();
        yield return Move(brutus, stop, strike, false);

        Keyboard kb = Keyboard.current;
        bool held = !needsHold || (kb != null && kb.fKey.isPressed);
        Spawn(lab.hitSparkPrefab, stop + dir * 0.8f + Vector3.up * lab.brutusMid, Quaternion.identity).transform.localScale = Vector3.one * 1.6f;
        Shake(0.9f);
        if (held)
        {
            Play(brutusAnim, "Stagger", 0.05f);
            lab.DropDome(true);
            string healed = "";
            if (needsHold)
                for (int who = 0; who < 3; who++)
                {
                    if (!lab.InParty(who)) continue;
                    int got = lab.HealMember(who, kalasagHeal);
                    healed += "  " + AbilityLab.NameOf(who) + " +" + got;
                    lab.Word("+" + got, lab.DogOf(who).position + Vector3.up * 1f, new Color(0.35f, 1f, 0.45f), 3.5f);
                }
            lab.prompt.text = "BLOCKED!";
            lab.resultText.text = "<color=#4DD9F2>THE DOME HOLDS</color>  Brutus bounces off" + (needsHold ? "  COURAGE" + healed : "");
        }
        else
        {
            lab.DropDome(true);
            lab.prompt.text = "THE DOME BREAKS";
            yield return LungeMove(Strike(0.2f));
            Hurt(lungePower, "NO F: THE DOME BREAKS");
        }
        yield return new WaitForSeconds(0.3f);
        Play(brutusAnim, "Idle", 0.2f);
    }

    // Turned (Talon Lampas): he's facing the wrong way, and has to turn round first
    IEnumerator TurnedAround()
    {
        if (Vector3.Dot(brutus.forward, Forward) > 0.5f) yield break;   // already facing the party
        lab.Word("?", brutus.position + Vector3.up * 2.2f, Color.white, 6f);
        lab.prompt.text = "WRONG WAY!";
        yield return new WaitForSeconds(0.5f);
        yield return TurnTo(brutus, Quaternion.LookRotation(Forward), 0.6f);
        lab.prompt.text = "";
    }

    // ---------------------------------------------------------------- 9 HUKAY TIRA (Loud)
    // He digs (nose down, dirt flying), a red "!", then flings gravel at the target. Space to jump it.
    IEnumerator HukayTira()
    {
        yield return TurnTo(brutus, Quaternion.LookRotation(Forward), 0.15f);
        Play(brutusAnim, "Idle_Angry", 0.1f);
        Quaternion face = Quaternion.LookRotation(Forward);
        float dig = Windup(0.9f), next = 0f;
        for (float t = 0f; t < dig; t += Time.deltaTime)
        {
            brutus.rotation = face * Quaternion.Euler(18f + 6f * Mathf.Sin(t * 30f), 0f, 0f);
            if (t >= next)
            {
                next += 0.12f;
                Spawn(lab.dustRingPrefab, brutus.position - Forward * 0.6f + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 0.5f;
            }
            yield return null;
        }
        brutus.rotation = face;
        Flash(WindupPrefab, flashSize, flashTime);
        yield return new WaitForSeconds(Windup(0.3f));

        // The gravel arcs at the target
        float fly = Strike(0.55f);
        Listen(Time.time + fly, stompDodgeWindow, 0f, false, true);
        lab.prompt.text = "SPACE!\n<size=50%>jump the gravel</size>";
        Play(brutusAnim, "Lunge", 0.03f);
        Shake(0.3f);
        Vector3 from = brutus.position + Forward * 0.8f + Vector3.up * 0.4f;
        for (int i = 0; i < 7; i++)
        {
            Vector3 to = aim + Vector3.up * 0.35f + new Vector3(Random.Range(-0.35f, 0.35f), 0f, Random.Range(-0.35f, 0.35f));
            GameObject g = LabFx.Shape(PrimitiveType.Cube, from, Vector3.one * Random.Range(0.07f, 0.13f), new Color(0.45f, 0.38f, 0.3f), fly + 0.8f);
            g.transform.rotation = Random.rotation;
            StartCoroutine(LabFx.Arc(g.transform, to, 0.9f, fly));
        }
        yield return new WaitForSeconds(fly);

        Outcome result = Outcome.None;
        yield return Judge(r => result = r);
        Resolve(result, false, 0f, hukayPower);
        Play(brutusAnim, "Idle", 0.2f);
    }

    // ---------------------------------------------------------------- 10 BAKOD BAGSAK (Rage)
    // A test fence stands in front of the party. Tell: he lowers his shoulder at it. He slams it and it tips onto
    // the whole party. Space to back away. Miss = every dog loses Courage.
    IEnumerator BakodBagsak()
    {
        Vector3 party = lab.PartyCentre;
        Vector3 toParty = Flat(party - brutus.position).normalized;
        Vector3 fenceBase = Flat(party) - toParty * 1.3f + Vector3.up * brutus.position.y;
        GameObject fence = Fence(fenceBase, toParty);

        // Walks up to the far side of the fence
        Vector3 spot = fenceBase - toParty * 1.7f;
        Play(brutusAnim, "Walking", 0.15f);
        yield return Move(brutus, spot, Vector3.Distance(brutus.position, spot) / (lab.Rage ? walkSpeed * rageWalk : walkSpeed));
        Quaternion face = Quaternion.LookRotation(toParty);
        brutus.rotation = face;
        Play(brutusAnim, "Idle_Angry", 0.1f);

        // The tell: shoulder lowered at the fence
        float wind = Windup(0.8f);
        Flash(WindupPrefab, flashSize * 1.2f, wind);
        lab.prompt.text = "SPACE!\n<size=50%>back away from the fence</size>";
        float slam = Strike(0.25f), tip = 0.35f;
        Listen(Time.time + wind + slam + tip, dodgeWindow * 1.6f, 0f, false, false);
        backDodge = true;
        for (float t = 0f; t < wind; t += Time.deltaTime)
        {
            float u = t / wind;
            brutus.rotation = face * Quaternion.Euler(10f * u, 0f, -14f * u);
            Squash(u * 0.7f);
            yield return null;
        }

        // The slam, and the fence tips onto the party
        Play(brutusAnim, "Lunge", 0.03f);
        ResetScale();
        brutus.rotation = face;
        yield return Move(brutus, fenceBase - toParty * 0.9f, slam, false);
        Shake(0.9f);
        Spawn(lab.dustRingPrefab, fenceBase + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 1.4f;
        yield return LabFx.Rotate(fence.transform, fence.transform.rotation * Quaternion.Euler(88f, 0f, 0f), tip);
        Shake(0.6f);
        Spawn(lab.dustRingPrefab, fenceBase + toParty * 1.3f + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 2f;

        Outcome result = Outcome.None;
        yield return Judge(r => result = r);
        backDodge = false;
        if (missReason != "") Resolve(result, false, 0f, 0);
        else if (result == Outcome.Dodge)
        {
            for (int who = 0; who < 3; who++)
                if (lab.InParty(who) && lab.DogOf(who) != tgt) StartCoroutine(BackAway(lab.DogOf(who), toParty));
            lab.prompt.text = "BACKED AWAY!";
            lab.resultText.text = "BAKOD BAGSAK  the fence crashes down in front of the party";
        }
        else HurtParty(bakodPower, result == Outcome.TooEarly ? "TOO EARLY" : "FENCE!");
        Destroy(fence, 1.5f);
        Play(brutusAnim, "Idle", 0.2f);
    }

    // A wooden test fence, 4.4 m wide and 1.3 m high, facing 'toward'
    GameObject Fence(Vector3 at, Vector3 toward)
    {
        Color wood = new Color(0.55f, 0.38f, 0.22f);
        GameObject fence = LabFx.Track(new GameObject("Fx_TestFence"));
        fence.transform.SetPositionAndRotation(at, Quaternion.LookRotation(toward));
        for (int i = 0; i < 5; i++)
        {
            GameObject post = LabFx.Shape(PrimitiveType.Cube, at, new Vector3(0.12f, 1.3f, 0.12f), wood);
            post.transform.SetParent(fence.transform, false);
            post.transform.localPosition = new Vector3(-2.2f + i * 1.1f, 0.65f, 0f);
        }
        for (int i = 0; i < 2; i++)
        {
            GameObject rail = LabFx.Shape(PrimitiveType.Cube, at, new Vector3(4.5f, 0.12f, 0.06f), wood * 0.9f);
            rail.transform.SetParent(fence.transform, false);
            rail.transform.localPosition = new Vector3(0f, 0.4f + 0.55f * i, 0f);
        }
        StartCoroutine(LabFx.ScaleTo(fence.transform, Vector3.one, 0.2f));
        fence.transform.localScale = new Vector3(1f, 0.01f, 1f);
        return fence;
    }

    // Space on the fence: the dog backs away from it, and comes back after
    IEnumerator BackStep()
    {
        yield return BackAway(tgt, Flat(tgt.position - brutus.position).normalized);
    }

    IEnumerator BackAway(Transform dog, Vector3 away)
    {
        Vector3 home = dog.position;
        yield return Move(dog, home + away * 1f, 0.15f, false);
        yield return new WaitForSeconds(0.6f);
        yield return Move(dog, home, 0.25f, false);
    }

    // ---------------------------------------------------------------- 11 HABOL IKOT (Firm)
    // He stalks side to side round the target, then a late "!" and a lunge. F parry, tight timing;
    // a perfect parry breaks his stalk: a big stagger.
    IEnumerator HabolIkot()
    {
        yield return WalkIn();
        Vector3 c = Flat(aim) + Vector3.up * brutus.position.y;
        Vector3 off = brutus.position - c;
        float r = Flat(off).magnitude;
        float a = Mathf.Atan2(off.z, off.x);
        Play(brutusAnim, "Walking", 0.1f);
        float[] swings = { 0.45f, -0.9f, 0.55f };
        foreach (float swing in swings)
        {
            float from = a, to = a + swing;
            const float time = 0.5f;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                a = Mathf.Lerp(from, to, t / time);
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                brutus.SetPositionAndRotation(p, Quaternion.LookRotation(Flat(c - p)));
                yield return null;
            }
            a = to;
        }
        Play(brutusAnim, "Idle_Angry", 0.05f);

        // The late "!": a short tell, a tight window
        float wind = Windup(0.18f), strike = Strike(lungeTime);
        Listen(Time.time + wind + strike, dodgeWindow * 0.6f, parryWindow * 0.6f);
        Flash(WindupPrefab, flashSize, Mathf.Max(0.2f, wind));
        yield return WindUp(wind);
        yield return LungeMove(strike);

        Outcome result = Outcome.None;
        yield return Judge(r2 => result = r2);
        bool perfect = result == Outcome.Parry && perfectPress && missReason == "";
        Resolve(result, true, parryShake, habolPower);
        if (perfect) lab.resultText.text += lab.StaggerBrutus(habolPerfectStagger) + "  <color=#FFB627>STALK BROKEN</color>";
    }

    // ---------------------------------------------------------------- 12 TAHOL BOMBA (Loud)
    // His chest puffs up under a "!": then a giant bark shockwave over the whole party.
    // During the puff, Q is a quick Gentle wag (1 Energy) that calms him and cancels it. Or F on the bark: a parry.
    IEnumerator TaholBomba()
    {
        yield return TurnTo(brutus, Quaternion.LookRotation(Forward), 0.15f);
        Play(brutusAnim, "Idle_Proud", 0.1f);
        float puff = Windup(1.3f);
        Flash(WindupPrefab, flashSize * 1.4f, puff);
        lab.prompt.text = "Q: GENTLE WAG (1 ENERGY)\n<size=50%>or F on the bark</size>";
        Keyboard kb = Keyboard.current;
        bool calmed = false;
        for (float t = 0f; t < puff; t += Time.deltaTime)
        {
            float u = t / puff;
            brutus.localScale = Vector3.Scale(brutusScale, new Vector3(1f + 0.15f * u, 1f + 0.1f * u, 1f + 0.15f * u));
            if (kb != null && kb.qKey.wasPressedThisFrame && lab.energy >= 1) { calmed = true; break; }
            yield return null;
        }

        if (calmed)
        {
            lab.energy -= 1;
            Play(tgtAnim, "PlayBow", 0.1f);
            for (int i = 0; i < 3; i++)
                StartCoroutine(lab.FloatUp(lab.heartPrefab, Vector3.Lerp(tgt.position, brutus.position, 0.3f + 0.2f * i) + Vector3.up * 1.2f, 0.8f, 0.9f));
            StartCoroutine(SettleScale(0.4f));
            Play(brutusAnim, "Respect", 0.2f);
            lab.prompt.text = "CALMED!";
            lab.resultText.text = "<color=#E86FA8>GENTLE WAG</color>  the bark fizzles out" + lab.HitBrutus(LabKind.Gentle, 3f, 0f);
            yield return new WaitForSeconds(0.8f);
            yield break;
        }

        // The bark
        float dist = Mathf.Max(0.5f, Flat(aim - brutus.position).magnitude);
        float travel = Strike(0.4f);
        Listen(Time.time + travel, 0f, parryWindow * 1.5f, true, false);
        lab.prompt.text = "F!";
        Play(brutusAnim, "Lunge", 0.03f);
        StartCoroutine(SettleScale(0.2f));
        Shake(0.8f);
        Vector3 mouth = brutus.position + Forward * 0.9f + Vector3.up * 0.9f;
        StartCoroutine(StompRing(brutus.position, Flat(lab.PartyCentre - brutus.position).magnitude + 2.5f, travel / dist));
        StartCoroutine(LabFx.RingFly(mouth, aim + Vector3.up * 0.5f, 0.3f, 3f, travel, new Color(1f, 0.85f, 0.4f), Forward, 0.12f));
        yield return new WaitForSeconds(travel);

        Outcome result = Outcome.None;
        yield return Judge(r => result = r);
        if (missReason != "" || result == Outcome.Parry) Resolve(result, true, parryShake, 0);
        else HurtParty(taholPower, result == Outcome.TooEarly ? "TOO EARLY" : "BARK!");
        Play(brutusAnim, "Idle", 0.2f);
    }

    // ---------------------------------------------------------------- 13 HIGA HULOG (Firm, feint)
    // He lies down (Zzz) and his tail twitches... then springs into a lunge.
    // Don't attack while he lies there: E = he was awake and counters at once. Wait for the "!", then F.
    IEnumerator HigaHulog()
    {
        yield return WalkIn();
        Vector3 stand = brutus.position;
        Quaternion up = brutus.rotation;
        Quaternion down = up * Quaternion.Euler(0f, 0f, 75f);
        Vector3 downPos = stand + Vector3.up * 0.45f - (down * Vector3.up) * lab.brutusMid;
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            float u = t / 0.3f;
            brutus.SetPositionAndRotation(Vector3.Lerp(stand, downPos, u), Quaternion.Slerp(up, down, u));
            yield return null;
        }
        lab.prompt.text = "...";

        // Any F or Space now is too early; E is an attack, and he was only pretending
        Listen(float.PositiveInfinity, dodgeWindow, parryWindow);
        float lie = Random.Range(1.4f, 2.4f) * (lab.brutusStatus.Has(LabStatus.Sleepy) ? 1.3f : 1f);
        bool poked = false;
        float nextZ = 0f;
        for (float t = 0f; t < lie; t += Time.deltaTime)
        {
            if (AbilityLab.EDown) { poked = true; break; }
            if (t >= nextZ)
            {
                nextZ += 0.5f;
                lab.Word("z", brutus.position + Vector3.up * 1.3f + Vector3.right * 0.2f, Color.white, 3f);
            }
            float twitch = t > lie - 0.7f ? Mathf.Sin(t * 30f) * 4f : 0f;   // the tail twitches just before
            brutus.rotation = down * Quaternion.Euler(0f, twitch, 0f);
            yield return null;
        }

        if (poked)
        {
            listening = false;
            lab.prompt.text = "HE WAS AWAKE!";
            lab.Word("!", brutus.position + Vector3.up * 1.8f, new Color(1f, 0.2f, 0.15f), 6f);
            for (float t = 0f; t < 0.12f; t += Time.deltaTime)
            {
                float u = t / 0.12f;
                brutus.SetPositionAndRotation(Vector3.Lerp(downPos, stand, u), Quaternion.Slerp(down, up, u));
                yield return null;
            }
            brutus.SetPositionAndRotation(stand, up);
            yield return LungeMove(Strike(0.18f));
            Hurt(higaPower + 2, "COUNTERED!");
            if (missReason == "") lab.resultText.text += "  (attacked him while he lay there)";
            yield break;
        }

        // Springs up: the "!" and the real lunge
        bool early = pressed == Outcome.TooEarly;
        float wind = Windup(0.3f), strike = Strike(lungeTime);
        impactAt = Time.time + wind + strike;
        Flash(WindupPrefab, flashSize, flashTime);
        for (float t = 0f; t < wind; t += Time.deltaTime)
        {
            float u = t / wind;
            brutus.SetPositionAndRotation(Vector3.Lerp(downPos, stand, u), Quaternion.Slerp(down, up, u));
            yield return null;
        }
        brutus.SetPositionAndRotation(stand, up);
        yield return LungeMove(strike);

        Outcome result = Outcome.None;
        if (early) { listening = false; result = Outcome.TooEarly; }
        else yield return Judge(r => result = r);
        Resolve(result, true, parryShake, higaPower);
    }

    // ---------------------------------------------------------------- 14 HILA TALI (Firm)
    // He grabs the dog's collar and tugs it toward him: mash E to break free. Each tug costs the party 1 Energy.
    IEnumerator HilaTali()
    {
        yield return WalkIn();
        float wind = Windup(windupTime), reach = Strike(scruffGrabFrame / clipFps);
        Flash(WindupPrefab, flashSize, flashTime);
        Play(brutusAnim, "Idle_Angry", 0.1f);
        yield return new WaitForSeconds(wind);
        yield return ClipTo("ScruffShake", scruffGrabFrame, reach, ClipSpot(scruffReach));
        if (missReason != "")
        {
            Resolve(Outcome.Hit, false, 0f, 0);
            yield break;
        }

        // Got the collar: he holds the grab pose and tugs
        brutusAnim.speed = 0f;
        Transform snout = Snout();
        lab.prompt.text = "GRABBED!";
        Play(tgtAnim, "Hurt", 0.05f);
        LineRenderer leash = LabFx.Beam(snout.position, tgt.position + Vector3.up * 0.45f, new Color(0.8f, 0.2f, 0.15f), 0.04f);
        Keyboard kb = Keyboard.current;
        int mashes = 0, energyLost = 0, tugs = 0;
        bool free = false;
        for (int k = 0; k < 3 && !free; k++)
        {
            Vector3 bFrom = brutus.position, dFrom = tgt.position;
            Vector3 pull = -Forward * 0.35f;
            const float tugTime = 0.6f;
            for (float t = 0f; t < tugTime; t += Time.deltaTime)
            {
                if (kb != null && kb.eKey.wasPressedThisFrame) mashes++;
                if (mashes >= hilaEscapeMashes) { free = true; break; }
                float u = Mathf.Sin(Mathf.Clamp01(t / (tugTime * 0.5f)) * Mathf.PI * 0.5f);
                brutus.position = bFrom + pull * u;
                tgt.position = dFrom + pull * u;
                LabFx.SetBeam(leash, snout.position, tgt.position + Vector3.up * 0.45f);
                lab.prompt.text = "MASH E!  " + mashes + "/" + hilaEscapeMashes;
                yield return null;
            }
            if (free) break;
            tugs++;
            if (lab.energy > 0) { lab.energy--; energyLost++; }
            Shake(0.3f);
            lab.Word("-1 ENERGY", tgt.position + Vector3.up * 1.1f, new Color(1f, 0.3f, 0.25f), 2.5f);
        }
        brutusAnim.speed = 1f;
        Destroy(leash.gameObject);

        string energy = "  " + tugs + " TUGS  -" + energyLost + " ENERGY";
        if (free)
        {
            lab.prompt.text = "BROKE FREE!";
            Play(tgtAnim, "Dodge", 0.05f);
            yield return LabFx.Arc(tgt, tgtStart, 0.4f, 0.3f);
            lab.resultText.text = (tgtIsMilo ? "MILO" : "SHEBU") + " <color=#7CFC00>BROKE FREE</color>" + energy;
        }
        else
        {
            Hurt(hilaPower, "TUGGED");
            lab.resultText.text += energy;
        }
        Play(brutusAnim, "Idle", 0.2f);
    }

    // ---------------------------------------------------------------- 15 UPO BIGAT (Rage)
    // He jumps high; a shadow grows under the target, and he sits down on it. Space to get out of the shadow.
    IEnumerator UpoBigat()
    {
        yield return TurnTo(brutus, Quaternion.LookRotation(Forward), 0.15f);
        Vector3 dir = Forward;
        float wind = Windup(0.5f);
        Flash(WindupPrefab, flashSize, flashTime);
        Play(brutusAnim, "Idle_Angry", 0.1f);
        yield return WindUp(wind);
        ResetScale();

        // Up he goes
        Play(brutusAnim, "Pounce", clipFade);
        Vector3 from = brutus.position, top = Vector3.Lerp(from, aim, 0.5f) + Vector3.up * 4f;
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            float u = t / 0.45f;
            brutus.position = Vector3.Lerp(from, top, 1f - (1f - u) * (1f - u));
            yield return null;
        }

        // The shadow grows under the target while he hangs up there
        GameObject shadow = LabFx.Shape(PrimitiveType.Cylinder, Flat(aim) + Vector3.up * 0.02f, new Vector3(0.2f, 0.005f, 0.2f), new Color(0f, 0f, 0f, 0.55f));
        float hang = Strike(0.9f);
        Listen(Time.time + hang + 0.12f, stompDodgeWindow * 1.3f, 0f, false, false);
        lab.prompt.text = "SPACE!\n<size=50%>get out of the shadow</size>";
        Vector3 over = aim - dir * 0.3f + Vector3.up * 4f;
        for (float t = 0f; t < hang; t += Time.deltaTime)
        {
            float u = t / hang;
            brutus.position = Vector3.Lerp(top, over, u);
            float s = Mathf.Lerp(0.2f, 2.2f, u);
            shadow.transform.localScale = new Vector3(s, 0.005f, s);
            yield return null;
        }

        // The sit
        Vector3 seat = aim - dir * 0.3f;
        for (float t = 0f; t < 0.12f; t += Time.deltaTime)
        {
            float u = t / 0.12f;
            brutus.position = Vector3.Lerp(over, seat, u * u);
            yield return null;
        }
        brutus.position = seat;
        Squash(1f);
        Shake(1.2f);
        Spawn(lab.dustRingPrefab, seat + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 2f;
        Destroy(shadow);

        Outcome result = Outcome.None;
        yield return Judge(r => result = r);
        bool hurt = Resolve(result, false, 0f, upoPower);
        if (hurt) lab.Word("OOF", tgt.position + Vector3.up * 1f, Color.white, 4f);
        yield return new WaitForSeconds(0.3f);
        yield return SettleScale(0.25f);

        // Hops back off
        Play(brutusAnim, "Pounce", clipFade);
        yield return LabFx.Arc(brutus, aim - dir * approachGap * 1.5f, 0.8f, 0.4f);
        brutus.rotation = Quaternion.LookRotation(dir);
        Play(brutusAnim, "Idle", 0.2f);
    }

    // ---------------------------------------------------------------- 16 UGONG TAPAK (Loud)
    // Three stomps on a beat, each a ground wave: Space as each one arrives. Any miss = Dizzy.
    IEnumerator UgongTapak()
    {
        Vector3 spot = aim - Forward * 3.2f;
        Play(brutusAnim, "Walking", 0.15f);
        yield return Move(brutus, spot, Vector3.Distance(brutus.position, spot) / walkSpeed);
        Quaternion face = Quaternion.LookRotation(Forward);
        brutus.rotation = face;
        Play(brutusAnim, "Idle_Angry", 0.1f);
        Flash(WindupPrefab, flashSize, flashTime);
        yield return new WaitForSeconds(Windup(0.4f));

        int avoided = 0;
        bool missed = false;
        string tally = "";
        float rear = Windup(0.3f);
        for (int k = 0; k < 3; k++)
        {
            // A quick rear and a slam
            for (float t = 0f; t < rear; t += Time.deltaTime)
            {
                brutus.rotation = face * Quaternion.Euler(-15f * Mathf.Sin(t / rear * Mathf.PI * 0.5f), 0f, 0f);
                yield return null;
            }
            brutus.rotation = face;
            Squash(0.6f);
            Shake(0.5f + 0.2f * k);
            Vector3 centre = brutus.position + Forward * 0.6f;
            Spawn(lab.dustRingPrefab, centre + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 1.2f;

            // The wave
            float dist = Mathf.Max(0.3f, Flat(aim - centre).magnitude);
            float travel = Strike(dist / stompSpeed);
            StartCoroutine(StompRing(centre, missReason.StartsWith("MISSED") ? dist * 0.6f : dist * 1.4f, travel / dist));
            Listen(Time.time + travel, stompDodgeWindow, 0f, false, true);
            lab.prompt.text = "SPACE!  " + (k + 1) + "/3";
            yield return new WaitForSeconds(travel);
            ResetScale();

            Outcome result = Outcome.None;
            yield return Judge(r => result = r);
            bool hurt = Resolve(result, false, 0f, ugongPower);
            if (hurt) missed = true;
            else if (missReason == "") avoided++;
            tally += "  " + (k + 1) + ": " + (missReason != "" ? "MISS" : Label(result));
            yield return new WaitForSeconds(0.2f);
        }
        if (missed)
        {
            lab.StatusOf(tgtIsMilo).Add(LabStatus.Dizzy, dizzyTurns, true);
            tally += "  <color=#FFB627>DIZZY " + dizzyTurns + "</color>";
        }
        lab.resultText.text = "UGONG TAPAK" + tally;
        if (missReason == "") lab.prompt.text = avoided + "/3 JUMPED";
        Play(brutusAnim, "Idle", 0.2f);
    }

    // ---------------------------------------------------------------- party-wide hit

    // Every dog in the party is hit (the fence, the bark). Guard and Braced halve it; Dizzy makes it worse.
    void HurtParty(int power, string label)
    {
        tookHit = true;
        string text = "";
        for (int who = 0; who < 3; who++)
        {
            if (!lab.InParty(who)) continue;
            LabStatuses st = lab.StatusOfMember(who);
            int p = power;
            string extra = "";
            if (st.Has(LabStatus.Guard)) { p = Mathf.CeilToInt(p * 0.5f); extra = " (GUARD)"; }
            if (st.Has(LabStatus.Braced)) { st.Remove(LabStatus.Braced); p = Mathf.CeilToInt(p * 0.5f); extra += " (BRACED)"; }
            int lost = lab.HurtMember(who, p);
            Transform dog = lab.DogOf(who);
            lab.AnimOf(who).CrossFadeInFixedTime("Hurt", 0.05f);
            Vector3 push = Flat(dog.position - brutus.position).normalized;
            lab.HitFeel(dog, dog.position + Vector3.up * 0.5f, push, p * weightPerPower, lost, lab.numberRed);
            lab.FlashRed(dog);
            text += "  " + AbilityLab.NameOf(who) + " -" + lost + extra;
        }
        lab.prompt.text = label;
        lab.resultText.text = "PARTY HIT:" + text + " COURAGE";
    }
}
