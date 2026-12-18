using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only: Pip, the puppy, in the ability lab. LabMenu drives him on his turn (after Milo, before Brutus).
// Shares Brutus, the prompt / result text, the gauges, the battle numbers and the VFX with AbilityLab;
// his Courage and statuses live there too (pipCourage, pipStatus).
// Pip is the Shebu rig, smaller, so he plays the same clips. His moves are placeholders: code tweens over those clips.
// ATTACK: Puppy Nip (one bite). BODY SET: 8 test moves (PlayBody 0-7). F5 resets him too.
public class PipLab : MonoBehaviour
{
    public AbilityLab lab;

    [Header("Pip")]
    public Transform pip;
    public Animator pipAnim;

    [Header("Look")]
    public Color color = new Color32(0xB4, 0x8C, 0xFF, 0xFF);

    [Header("Shared")]
    public float runSpeed = 9f;
    public float size = 0.6f;          // next to Shebu: he stands closer to Brutus to reach him

    [Header("Attack: Puppy Nip")]
    public int nipHitFrame = 11;
    public float nipReach = 0.17f;
    public float nipDrop = 1.5f;
    public float nipStagger = 6f;

    public static readonly string[] bodyNames =
    {
        "TALI TALI", "IYAK SIRENA", "TUTA TALBOG", "SILIP-KILITI",
        "PANAGINIP BUBBLE", "NAKAW TAG", "PAKPAK TAINGA", "YIP SIGNAL",
    };

    Vector3 pipHome, brutusHome;
    Quaternion pipHomeRot;
    Vector3 pipScale;
    bool busy;
    GameObject stolenTag;   // Nakaw Tag: Pip keeps Brutus's tag while he chases

    public bool Busy => busy;

    Transform brutus => lab.brutus;
    Animator brutusAnim => lab.brutusAnim;
    Vector3 BrutusCentre => brutus.position + Vector3.up * lab.brutusMid;
    Vector3 BrutusHead => brutus.position + brutus.forward * 0.55f + Vector3.up * 1.55f;
    Vector3 Head => pip.position + pip.forward * 0.3f + Vector3.up * 0.45f;

    // Flat direction from Brutus toward Pip's start spot
    Vector3 ToPip
    {
        get { Vector3 d = pipHome - brutusHome; d.y = 0f; return d.normalized; }
    }

    void Start()
    {
        pipHome = pip.position;
        pipHomeRot = pip.rotation;
        pipScale = pip.localScale;
        brutusHome = brutus.position;
        ResetPip();
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.f5Key.wasPressedThisFrame && !lab.loopOn) ResetPip();   // ★ CHANGED no F5 restart in the Battle Loop

        // The stolen tag goes back once Brutus has spent his turn chasing
        if (stolenTag != null && !busy && !lab.brutusStatus.Has(LabStatus.Chasing))
        {
            Destroy(stolenTag);
            stolenTag = null;
        }
    }

    // ---------------------------------------------------------------- public API

    public void PlayAttack()
    {
        if (busy) return;
        StartCoroutine(PlayMove(Nip()));
    }

    // 0 Tali Tali, 1 Iyak Sirena, 2 Tuta Talbog, 3 Silip-Kiliti,
    // 4 Panaginip Bubble, 5 Nakaw Tag, 6 Pakpak Tainga, 7 Yip Signal
    public void PlayBody(int index)
    {
        if (busy) return;
        IEnumerator move = null;
        switch (index)
        {
            case 0: move = TaliTali(); break;
            case 1: move = IyakSirena(); break;
            case 2: move = TutaTalbog(); break;
            case 3: move = SilipKiliti(); break;
            case 4: move = PanaginipBubble(); break;
            case 5: move = NakawTag(); break;
            case 6: move = PakpakTainga(); break;
            case 7: move = YipSignal(); break;
        }
        if (move != null) StartCoroutine(PlayMove(move));
    }

    public void ResetPip()
    {
        StopAllCoroutines();
        if (stolenTag != null) Destroy(stolenTag);
        stolenTag = null;
        pip.SetPositionAndRotation(pipHome, pipHomeRot);
        pip.localScale = pipScale;
        if (pipAnim.isActiveAndEnabled)
        {
            pipAnim.speed = 1f;
            Play(pipAnim, "Idle", 0f);
        }
        busy = false;
    }

    // ---------------------------------------------------------------- move flow

    IEnumerator PlayMove(IEnumerator move)
    {
        busy = true;
        lab.resultText.text = "";
        yield return move;
        yield return ReturnHome();
        busy = false;
    }

    IEnumerator ReturnHome()
    {
        lab.prompt.text = "";
        yield return new WaitForSeconds(0.4f);
        float dist = Vector3.Distance(pip.position, pipHome);
        if (dist > 0.05f)
        {
            Play(pipAnim, "Run");
            yield return MoveTo(pip, pipHome, dist / runSpeed);
        }
        pip.rotation = pipHomeRot;
        pip.localScale = pipScale;
        Play(pipAnim, "Idle", 0.15f);
    }

    // ---------------------------------------------------------------- ATTACK: PUPPY NIP
    IEnumerator Nip()
    {
        yield return lab.StrikeAt(pip, pipAnim, "Bite", nipHitFrame, nipReach, 0.25f, size);
        string note = lab.HitBrutus(null, nipDrop, nipStagger);
        lab.BodyHit(pip, 0.25f);
        lab.prompt.text = "NIP!";
        lab.resultText.text = "<color=#" + Hex + ">PIP</color>  NIP" + note;
        yield return AbilityLab.WaitForClip(pipAnim);
        Play(pipAnim, "Idle");
    }

    // ---------------------------------------------------------------- BODY SET

    // ---- 0 TALI TALI (Firm)
    // Pink magic yarn: run around Brutus by pressing W A S D in turn around him (either way round).
    // Each quarter wraps a loop round his legs. Then E to pull: Off balance with 6+ quarters.
    IEnumerator TaliTali()
    {
        Color pink = new Color(1f, 0.45f, 0.8f);
        Play(pipAnim, "Run");
        const float radius = 1.3f;
        float angle = Mathf.Atan2(ToPip.z, ToPip.x);
        yield return MoveTo(pip, Circle(angle, radius), 0.3f);

        Keyboard kb = Keyboard.current;
        Key[] keys = { Key.W, Key.D, Key.S, Key.A };
        int last = -1, turn = 0, quarters = 0;
        lab.prompt.text = "W A S D\n<size=50%>round and round him</size>";
        for (float t = 0f; t < 4f && quarters < 8; t += Time.deltaTime)
        {
            for (int i = 0; i < 4 && kb != null; i++)
            {
                if (!kb[keys[i]].wasPressedThisFrame) continue;
                // The next key round (W D S A clockwise, or the other way), and always the same way round
                int diff = last < 0 ? 0 : (i - last + 4) % 4;
                int step = diff == 1 ? 1 : diff == 3 ? -1 : 0;
                if (last >= 0 && step == 0) continue;
                if (turn != 0 && step != turn) continue;
                if (step != 0) turn = step;
                last = i;
                quarters++;
                float a0 = angle;
                angle += (turn == 0 ? 1f : turn) * Mathf.PI * 0.5f;
                StartCoroutine(RunArc(a0, angle, radius, 0.15f));
                float ring = Mathf.Lerp(1.1f, 0.65f, quarters / 8f);
                LabFx.Ring(brutus.position + Vector3.up * (0.12f + 0.06f * quarters), ring, pink, Vector3.up, 0.04f);
                lab.prompt.text = "W A S D\n<size=50%>" + quarters + " / 8</size>";
            }
            yield return null;
        }

        // E to pull
        lab.prompt.text = "E!\n<size=50%>pull</size>";
        bool pulled = false;
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            if (AbilityLab.EDown) { pulled = true; break; }
            yield return null;
        }
        lab.prompt.text = "";
        bool good = pulled && quarters >= 6;
        string note;
        if (good)
        {
            Play(pipAnim, "Bite", 0.05f);
            note = lab.HitBrutus(LabKind.Firm, 3f, 0f);
            if (!note.Contains("BOUNCED") && !lab.offBalance)
            {
                lab.KnockOffBalance();
                note += "  <color=#FFB627>OFF BALANCE!</color>";
            }
            lab.BodyHit(pip, 0.6f, true, false);
            yield return lab.LieDown(55f, 0.5f, 0.6f);
        }
        else if (pulled && quarters >= 3) { note = lab.HitBrutus(LabKind.Firm, 2f, 15f); lab.BodyHit(pip, 0.4f, false, false); }
        else note = "  " + quarters + " quarters, " + (pulled ? "too loose" : "no pull");
        lab.BodyResult(2, "TALI TALI", good, note + "  (" + quarters + "/8 wraps)");
        yield return new WaitForSeconds(0.4f);
    }

    Vector3 Circle(float angle, float radius)
    {
        return brutus.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
    }

    // Runs a quarter of the way round Brutus
    IEnumerator RunArc(float from, float to, float radius, float time)
    {
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float a = Mathf.Lerp(from, to, t / time);
            Vector3 p = Circle(a, radius);
            Vector3 d = p - pip.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) pip.rotation = Quaternion.LookRotation(d);
            pip.position = p;
            yield return null;
        }
        pip.position = Circle(to, radius);
    }

    // ---- 1 IYAK SIRENA (Loud)
    // Hold E: a red / blue siren whine in waves. Let go on the loudest wave: Angry turns to Scared.
    IEnumerator IyakSirena()
    {
        Color sirenRed = new Color(1f, 0.2f, 0.2f), sirenBlue = new Color(0.25f, 0.5f, 1f);
        FaceBrutus();
        Play(pipAnim, "Howl", 0.1f);
        float fill = 0f, next = 0f;
        bool redNext = true;
        yield return lab.HoldMeter("HOLD E\n<size=50%>let go on the loudest wave</size>", 0.8f, f => fill = f, f =>
        {
            if (Time.time < next) return;
            next = Time.time + 0.12f;
            StartCoroutine(LabFx.RingFly(Head, BrutusCentre, 0.1f, 0.4f + 1.2f * f, 0.45f, redNext ? sirenRed : sirenBlue, BrutusCentre - Head, 0.03f + 0.05f * f));
            redNext = !redNext;
        });
        bool good = fill >= 0.85f;
        string note = lab.HitBrutus(LabKind.Loud, good ? 5f : 2f, good ? 10f : 4f);
        if (good && !note.Contains("BOUNCED"))
        {
            StartCoroutine(LabFx.Jitter(brutus, 0.04f, 0.5f));
            note += lab.mood == "ANGRY" ? lab.SetMood(2) : "  (he wasn't Angry: mood stays " + lab.mood + ")";
        }
        lab.BodyResult(2, "IYAK SIRENA", good, note);
        yield return new WaitForSeconds(0.7f);
        Play(pipAnim, "Idle", 0.2f);
    }

    // ---- 2 TUTA TALBOG (Loud)
    // Hops onto Brutus's head and bounces three times: E on each landing. Stagger per good bounce.
    IEnumerator TutaTalbog()
    {
        Play(pipAnim, "Run");
        Vector3 front = brutus.position + ToPip * 1.4f;
        yield return MoveTo(pip, front, Vector3.Distance(pip.position, front) / runSpeed);
        FaceBrutus();
        Play(pipAnim, "Pounce", 0.05f);
        yield return LabFx.Arc(pip, BrutusHead, 0.8f, 0.4f);

        int good = 0;
        string note = "";
        for (int i = 0; i < 3; i++)
        {
            int grade = 0;
            bool judged = false;
            const float hop = 0.5f;
            StartCoroutine(lab.TimedRing(() => BrutusHead + Vector3.up * 0.2f, lab.cueRingSize * 0.8f, hop, g => { grade = g; judged = true; }));
            Play(pipAnim, "Pounce", 0.05f);
            yield return LabFx.Arc(pip, BrutusHead, 0.9f, hop);
            while (!judged) yield return null;
            lab.prompt.text = AbilityLab.GradeText(grade);
            if (grade > 0)
            {
                good++;
                note += lab.HitBrutus(LabKind.Loud, 2f, grade == 2 ? 14f : 10f);
                lab.Punch(brutus, 0.08f);
                lab.Shake(0.3f);
                lab.Word("BOING", BrutusHead + Vector3.up * 0.6f, color, 3f);
                brutusAnim.CrossFadeInFixedTime("Hurt", 0.05f);
            }
        }
        Play(pipAnim, "Pounce", 0.05f);
        yield return LabFx.Arc(pip, front, 0.8f, 0.4f);
        Play(pipAnim, "Idle", 0.1f);
        lab.BodyResult(2, "TUTA TALBOG", good > 0, "  " + good + "/3 BOUNCES" + note);
    }

    // ---- 3 SILIP-KILITI (Gentle)
    // Slips under Brutus's belly and tickles: mash E. Enough and he rolls over laughing: a big Hostility drop.
    IEnumerator SilipKiliti()
    {
        Color pink = new Color(1f, 0.55f, 0.85f);
        Play(pipAnim, "Run");
        Vector3 under = brutus.position + ToPip * 0.45f;
        yield return MoveTo(pip, under, Vector3.Distance(pip.position, under) / runSpeed);
        Play(pipAnim, "PlayBow", 0.1f);
        Quaternion rest = pip.rotation;
        int shown = 0;
        int presses = 0;
        yield return lab.Mash("MASH E\n<size=50%>tickle!</size>", 2f, n => presses = n, (n, u) =>
        {
            pip.rotation = rest * Quaternion.Euler(0f, Mathf.Sin(Time.time * 40f) * 12f, 0f);
            if (n >= shown + 4)
            {
                shown = n;
                lab.Word("hee", BrutusCentre + Vector3.up * 0.9f + Random.insideUnitSphere * 0.3f, pink, 2.5f);
                lab.Punch(brutus, 0.04f);
            }
        });
        pip.rotation = rest;
        bool good = presses >= 12;
        string note;
        if (good)
        {
            yield return AbilityLab.Slide(pip, under + ToPip * 1.2f, 0.2f);   // out of the way first
            note = lab.HitBrutus(LabKind.Gentle, 20f, 0f);
            lab.Word("HAHAHA!", BrutusCentre + Vector3.up * 1f, pink, 4.5f);
            yield return lab.LieDown(150f, 1.2f, 0.55f);
        }
        else note = lab.HitBrutus(LabKind.Gentle, 4f, 0f);
        lab.BodyResult(2, "SILIP-KILITI", good, note + "  (" + presses + " tickles)");
    }

    // ---- 4 PANAGINIP BUBBLE (Gentle)
    // A dream bubble floats to Brutus, wobbling: A / D to steer it, E to pop it over his head. Drowsy: he skips his next turn.
    IEnumerator PanaginipBubble()
    {
        Color dream = new Color(0.6f, 0.85f, 1f, 0.35f);
        FaceBrutus();
        Play(pipAnim, "PlayBow", 0.1f);
        GameObject bubble = LabFx.Shape(PrimitiveType.Sphere, Head, Vector3.zero, dream);
        yield return LabFx.ScaleTo(bubble.transform, Vector3.one * 0.6f, 0.3f);

        Vector3 from = Head + Vector3.up * 0.3f, to = BrutusHead + Vector3.up * 0.4f;
        Vector3 side = Vector3.Cross(Vector3.up, (to - from).normalized).normalized;
        float offset = 0f, wobble = Random.Range(0f, 10f);
        const float fly = 2.2f;
        float u = 0f;
        bool popped = false;
        Keyboard kb = Keyboard.current;
        lab.prompt.text = "A / D steer\n<size=50%>E to pop it over his head</size>";
        for (float t = 0f; t < fly; t += Time.deltaTime)
        {
            u = t / fly;
            float steer = kb == null ? 0f : (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            offset = Mathf.Clamp(offset + (Mathf.Sin(t * 2.3f + wobble) * 1.4f + steer * 2.2f) * Time.deltaTime, -2f, 2f);
            bubble.transform.position = Vector3.Lerp(from, to, u) + side * offset + Vector3.up * Mathf.Sin(t * 5f) * 0.08f;
            if (AbilityLab.EDown) { popped = true; break; }
            yield return null;
        }
        lab.prompt.text = "";
        Vector3 at = bubble.transform.position;
        Destroy(bubble);
        StartCoroutine(LabFx.Burst(at, new Color(0.7f, 0.9f, 1f, 0.8f), 12, 1.5f, 0.06f, 0.4f));

        bool good = popped && u >= 0.7f && Mathf.Abs(offset) < 0.6f;
        string note;
        if (good)
        {
            note = lab.HitBrutus(LabKind.Gentle, 4f, 0f);
            lab.brutusStatus.Add(LabStatus.Drowsy, 1);
            note += "  <color=#9BD8FF>DROWSY: he skips his next turn</color>";
            for (int i = 0; i < 3; i++) lab.Word("z", BrutusHead + Vector3.up * (0.3f + 0.25f * i) + side * 0.2f * i, Color.white, 2.5f + i);
        }
        else note = popped ? "  popped too far from his head" : "  it popped by itself";
        lab.BodyResult(2, "PANAGINIP BUBBLE", good, note);
        yield return new WaitForSeconds(0.5f);
        Play(pipAnim, "Idle", 0.2f);
    }

    // ---- 5 NAKAW TAG (Firm)
    // Dashes in: E as the ring closes to grab Brutus's collar tag. Brutus chases him: A or D on each "!" to dodge.
    // A grabbed tag: Brutus wastes his next turn chasing Pip.
    IEnumerator NakawTag()
    {
        Color gold = new Color(1f, 0.8f, 0.2f);
        int grade = 0;
        bool judged = false;
        Vector3 collar = brutus.position + brutus.forward * 0.55f + Vector3.up * 1.1f;
        StartCoroutine(lab.TimedRing(() => collar, lab.cueRingSize * 0.8f, 0.45f, g => { grade = g; judged = true; }));
        yield return lab.StrikeAt(pip, pipAnim, "Bite", nipHitFrame, nipReach, 0.3f, size);
        while (!judged) yield return null;
        lab.prompt.text = AbilityLab.GradeText(grade);
        if (grade == 0)
        {
            lab.BodyResult(2, "NAKAW TAG", false, "  missed the tag");
            yield break;
        }

        // Got it: the tag dangles from his mouth
        if (stolenTag != null) Destroy(stolenTag);
        stolenTag = LabFx.Shape(PrimitiveType.Cylinder, Head, new Vector3(0.12f, 0.01f, 0.12f), gold);
        stolenTag.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        StartCoroutine(AbilityLab.Follow(stolenTag.transform, () => Head + Vector3.down * 0.1f));
        lab.Word("TAG!", Head + Vector3.up * 0.4f, gold, 3f);
        lab.brutusStatus.Add(LabStatus.Chasing, 1);

        // The chase: Brutus lunges after him twice
        Vector3 bHome = brutus.position;
        Quaternion bRot = brutus.rotation;
        Play(pipAnim, "Run");
        yield return MoveTo(pip, Vector3.Lerp(pip.position, pipHome, 0.5f), 0.25f);
        int dodged = 0;
        string note = "";
        Keyboard kb = Keyboard.current;
        for (int k = 0; k < 2; k++)
        {
            lab.Word("!", brutus.position + Vector3.up * 2.1f, new Color(1f, 0.2f, 0.15f), 6f);
            lab.prompt.text = "A or D!";
            brutusAnim.CrossFadeInFixedTime("Charge", 0.05f);
            Vector3 from = brutus.position, target = pip.position;
            Vector3 dir = target - from;
            dir.y = 0f;
            brutus.rotation = Quaternion.LookRotation(dir);
            Vector3 stop = target - dir.normalized * 1.1f;
            bool pressed = false;
            float side = 0f;
            const float lunge = 0.55f;
            for (float t = 0f; t < lunge; t += Time.deltaTime)
            {
                brutus.position = Vector3.Lerp(from, stop, t / lunge);
                if (!pressed && kb != null && (kb.aKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame))
                {
                    pressed = true;
                    side = kb.aKey.wasPressedThisFrame ? -1f : 1f;
                    // Too early (before the last part of the run) counts as a miss
                    if (t > lunge * 0.35f)
                    {
                        Vector3 right = Vector3.Cross(Vector3.up, dir.normalized);
                        Play(pipAnim, "Dodge", 0.05f);
                        StartCoroutine(AbilityLab.Slide(pip, pip.position + right * side * 0.9f, 0.12f));
                        dodged++;
                    }
                    else pressed = false;
                }
                yield return null;
            }
            if (!pressed || side == 0f)
            {
                int lost = lab.HurtMember(2, 2);
                lab.HitFeel(pip, pip.position + Vector3.up * 0.3f, dir.normalized, 0.4f, lost, lab.numberRed);
                lab.FlashRed(pip);
                Play(pipAnim, "Hurt", 0.05f);
                note += "  CAUGHT -" + lost;
            }
            else note += "  DODGE";
            yield return new WaitForSeconds(0.2f);
        }
        lab.prompt.text = "";

        // Brutus trots back, Pip keeps the tag
        brutusAnim.CrossFadeInFixedTime("Walking", 0.15f);
        yield return MoveTo(brutus, bHome, Vector3.Distance(brutus.position, bHome) / 4f);
        brutus.rotation = bRot;
        brutusAnim.CrossFadeInFixedTime("Idle", 0.2f);
        lab.BodyResult(2, "NAKAW TAG", true, "  TAG STOLEN: Brutus wastes his next turn chasing Pip  " + dodged + "/2 dodged" + note);
    }

    // ---- 6 PAKPAK TAINGA (Firm)
    // Mash E: Pip flaps his ears and flies up. He glides over Brutus; E as the ring closes to drop a pandesal on him.
    // Small stagger, and Dizzy on a good drop.
    IEnumerator PakpakTainga()
    {
        Color ear = new Color(0.8f, 0.65f, 0.5f), bread = new Color(0.85f, 0.55f, 0.25f);
        FaceBrutus();
        Play(pipAnim, "HoldGround", 0.1f);

        // Two flat ears that flap
        GameObject ears = LabFx.Track(new GameObject("Fx_Ears"));
        GameObject[] wing = new GameObject[2];
        for (int i = 0; i < 2; i++)
        {
            wing[i] = LabFx.Shape(PrimitiveType.Cube, Head, new Vector3(0.35f, 0.02f, 0.18f), ear);
            wing[i].transform.SetParent(ears.transform, false);
            wing[i].transform.localPosition = new Vector3(i == 0 ? -0.2f : 0.2f, 0f, 0f);
        }
        StartCoroutine(Flap(ears.transform, wing));

        Vector3 ground = pip.position;
        float height = 0f;
        yield return lab.Mash("MASH E\n<size=50%>flap the ears to fly</size>", 1.6f, n => { }, (n, u) =>
        {
            height = Mathf.Lerp(height, Mathf.Min(2.4f, n * 0.15f), 6f * Time.deltaTime);
            pip.position = ground + Vector3.up * height;
        });
        if (height < 0.5f)
        {
            Destroy(ears);
            yield return LabFx.Arc(pip, ground, 0.1f, 0.2f);
            lab.BodyResult(2, "PAKPAK TAINGA", false, "  too low to fly");
            yield break;
        }

        Vector3 over = BrutusHead + Vector3.up * 1.6f;
        yield return AbilityLab.Slide(pip, over, 0.7f);
        int grade = 0;
        yield return lab.TimedRing(() => BrutusHead, lab.cueRingSize * 0.8f, 0.6f, g => grade = g);
        lab.prompt.text = AbilityLab.GradeText(grade);

        // The pandesal drops
        Vector3 landAt = grade > 0 ? BrutusHead : BrutusHead + ToPip * 1.2f;
        GameObject pan = LabFx.Shape(PrimitiveType.Capsule, pip.position + Vector3.down * 0.15f, new Vector3(0.18f, 0.12f, 0.18f), bread);
        pan.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
        Vector3 from = pan.transform.position;
        for (float t = 0f; t < 0.35f; t += Time.deltaTime)
        {
            float u = t / 0.35f;
            pan.transform.position = Vector3.Lerp(from, landAt, u * u);
            yield return null;
        }
        string note;
        if (grade > 0)
        {
            note = lab.HitBrutus(LabKind.Firm, 3f, 12f);
            if (!note.Contains("BOUNCED"))
            {
                lab.brutusStatus.Add(LabStatus.Dizzy, 2);
                note += "  <color=#FFB627>DIZZY 2</color>";
            }
            lab.BodyHit(pip, 0.5f, false, false);
            lab.Word("BONK!", BrutusHead + Vector3.up * 0.5f, bread, 4f);
            StartCoroutine(LabFx.Burst(BrutusHead + Vector3.up * 0.3f, new Color(1f, 0.95f, 0.3f), 8, 1.2f, 0.07f, 0.6f));
        }
        else note = "  the pandesal misses";
        StartCoroutine(LabFx.Arc(pan.transform, landAt + ToPip * 0.6f - Vector3.up * (landAt.y - 0.08f), 0.4f, 0.4f));
        Destroy(pan, 1.5f);

        // Glide back down
        yield return AbilityLab.Slide(pip, brutus.position + ToPip * 1.6f + Vector3.up * 0.8f, 0.5f);
        Destroy(ears);
        yield return LabFx.Arc(pip, brutus.position + ToPip * 1.8f, 0.2f, 0.3f);
        lab.BodyResult(2, "PAKPAK TAINGA", grade > 0, note);
    }

    IEnumerator Flap(Transform ears, GameObject[] wing)
    {
        while (ears != null)
        {
            ears.SetPositionAndRotation(Head + Vector3.up * 0.05f, pip.rotation);
            float a = Mathf.Sin(Time.time * 30f) * 40f;
            if (wing[0] != null) wing[0].transform.localRotation = Quaternion.Euler(0f, 0f, a);
            if (wing[1] != null) wing[1].transform.localRotation = Quaternion.Euler(0f, 0f, -a);
            yield return null;
        }
    }

    // ---- 7 YIP SIGNAL (Special)
    // A yip: E as the ring closes on Pip. A beacon beam locks onto Brutus: the next Shebu or Milo hit counts x2.
    IEnumerator YipSignal()
    {
        Color beam = new Color(1f, 0.9f, 0.3f);
        FaceBrutus();
        Play(pipAnim, "PlayBow", 0.1f);
        int grade = 0;
        yield return lab.TimedRing(() => pip.position + Vector3.up * 0.35f, lab.cueRingSize * 0.8f, 0.7f, g => grade = g);
        lab.prompt.text = AbilityLab.GradeText(grade);
        Play(pipAnim, "Bark", 0.05f);
        lab.Word("YIP!", Head + Vector3.up * 0.4f, color, 3.5f);
        StartCoroutine(LabFx.RingFly(Head, BrutusCentre, 0.1f, 0.8f, 0.3f, beam, BrutusCentre - Head, 0.04f));
        yield return new WaitForSeconds(0.3f);

        if (grade == 0)
        {
            lab.BodyResult(2, "YIP SIGNAL", false, "  no lock");
            yield break;
        }

        // The beacon: a beam up from Brutus and a lock ring round him, kept while he's Marked
        GameObject beacon = LabFx.Track(new GameObject("Fx_Beacon"));
        beacon.transform.position = brutus.position;
        LineRenderer up = LabFx.Beam(brutus.position + Vector3.up * 0.1f, brutus.position + Vector3.up * 7f, new Color(beam.r, beam.g, beam.b, 0.6f), 0.25f);
        up.useWorldSpace = false;
        up.transform.SetParent(beacon.transform, false);
        up.SetPosition(0, Vector3.up * 0.1f);
        up.SetPosition(1, Vector3.up * 7f);
        LineRenderer ring = LabFx.Ring(brutus.position + Vector3.up * 0.06f, 1.1f, beam, Vector3.up, 0.07f);
        ring.transform.SetParent(beacon.transform, true);
        lab.SetBeacon(beacon);
        lab.brutusStatus.Add(LabStatus.Marked, 1, true);   // lasts through his next turn
        lab.Shake(0.3f);
        lab.BodyResult(2, "YIP SIGNAL", true, "  <color=#FFE14D>MARKED: the next Shebu or Milo hit x2</color>");
        yield return new WaitForSeconds(0.5f);
        Play(pipAnim, "Idle", 0.2f);
    }

    // ---------------------------------------------------------------- helpers

    string Hex => ColorUtility.ToHtmlStringRGB(color);

    void FaceBrutus()
    {
        Vector3 d = brutus.position - pip.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.001f) pip.rotation = Quaternion.LookRotation(d);
    }

    static void Play(Animator anim, string state, float fade = 0.1f)
    {
        if (anim.isActiveAndEnabled) anim.CrossFadeInFixedTime(state, fade);
    }

    // Runs in a straight line, facing the way it moves
    static IEnumerator MoveTo(Transform t, Vector3 target, float time)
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
}
