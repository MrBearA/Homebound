using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only: the Dog Language moves. Real small street-dog body language that Brutus reads through his mood.
// Here: Shebu's Turn Away, Shake Off and Play Bow, and Pip's Offer Pandesal (played on Pip's model from here).
// Milo's Curve Walk is in MiloLab.DogLanguage, Brutus's Chest Puff (and his bow back) in BrutusLab.DogLanguage.
// LabMenu's DOG LANGUAGE page (L) plays them; M picks Brutus's mood so each move can be tried against each one.
// Motion is placeholder: the existing clips plus code tweens (turn away, sit, shake, walk). Small VFX only.
public partial class AbilityLab
{
    [Header("Dog Language: Turn Away (Shebu, Gentle, best vs Proud)")]
    public float turnAwayDrop = 10f;          // no mood
    public float turnAwaySlow = 1.5f;         // his next wind-up takes this much longer (also vs Angry)
    public float turnAwayProudDrop = 20f;
    public float turnAwayProudSlow = 2f;
    public float turnAwaySit = 1f;            // seconds Shebu sits looking away
    public float turnAwayAngle = 70f;         // how far he turns from Brutus
    public float sitScaleY = 0.85f;           // the sit: a squash (there's no sit clip yet)
    public float tapTimeout = 3f;             // no key press by then = nothing happens

    [Header("Dog Language: Shake Off (Shebu, Gentle reset, best vs Angry)")]
    public float shakeOffLead = 0.8f;         // the ring closes, and the "!" pops, this long after it starts
    public int shakeOffCourage = 10;
    public float shakeOffAngryDrop = 10f;     // a PERFECT shake's dust spray, vs Angry only
    public float shakeOffTime = 0.5f;
    public float shakeOffAngle = 14f;         // the shake's roll, side to side

    [Header("Dog Language: Play Bow (Shebu, Gentle, risky, best vs Angry)")]
    public float playBowHold = 1f;            // hold E this long for a full bow
    public float playBowDrop = 15f;           // taken off when he bows back
    public float playBowAngryDrop = 30f;
    public float bowHitMultiplier = 1.5f;     // a hit while Shebu is bowing

    [Header("Dog Language: Offer Pandesal (Pip, Favorite Things, best vs Scared)")]
    public float pandesalRightDrop = 40f;
    public float pandesalWrongDrop = 5f;
    public float pandesalPushTime = 1.1f;     // Pip nose-pushes it halfway, then it rolls the rest
    public Color pandesalColor = new Color(0.85f, 0.6f, 0.3f);

    [Header("Dog Language: shared")]
    public Color calmColor = new Color(0.45f, 0.85f, 0.45f);   // Hostility numbers from a calming move
    public Color dustColor = new Color(0.55f, 0.47f, 0.37f);
    public Color sparkleColor = new Color(1f, 0.9f, 0.45f);

    // Brutus's hidden favorite thing, rolled at each reset. Scent Sight (or the right gift) reveals it.
    public static readonly string[] favoriteThings = { "PANDESAL", "BELLY RUB", "FETCH" };
    public const int LastingTurns = 99;       // a status that stays for the fight (shown without a count)

    [NonSerialized] public string favorite = "";
    [NonSerialized] public float windupSlow = 1f;       // SlowedWindup: his wind-ups take this much longer
    [NonSerialized] public bool turnedAway;             // Shebu used Turn Away this round (Chest Puff reads it)
    [NonSerialized] public LabKind? lastShebuKind;      // the kind of Shebu's last move this round (Chest Puff reads Loud)
    [NonSerialized] public float bowDrop;               // what Brutus's bow back takes off his Hostility
    [NonSerialized] public float brutusPause;           // Curve Walk vs Proud: he stops this long before his attack

    public bool IsProud => mood == "PROUD";
    public bool IsAngry => mood == "ANGRY";
    public bool IsScared => mood == "SCARED";

    void ResetDogLanguage()
    {
        favorite = favoriteThings[UnityEngine.Random.Range(0, favoriteThings.Length)];
        windupSlow = 1f;
        bowDrop = 0f;
        EndDogLanguageRound();
    }

    // Brutus's turn is over: what Shebu did this round is forgotten
    void EndDogLanguageRound()
    {
        turnedAway = false;
        lastShebuKind = null;
        brutusPause = 0f;
    }

    // ---------------------------------------------------------------- public API

    // 0 Turn Away, 1 Shake Off, 2 Play Bow (Shebu), 3 Offer Pandesal (Pip). Ignored while a move is playing.
    public void PlayDogLanguage(int index)
    {
        if (busy) return;
        switch (index)
        {
            case 0: lastShebuKind = LabKind.Gentle; StartCoroutine(PlayMove(TurnAway())); break;
            case 1: lastShebuKind = LabKind.Gentle; StartCoroutine(PlayMove(ShakeOff())); break;
            case 2: lastShebuKind = LabKind.Gentle; StartCoroutine(PlayMove(PlayBowMove())); break;
            case 3: if (pip != null && pipIn) StartCoroutine(PipMove(OfferPandesal())); break;
        }
    }

    // A calming move: Hostility drops with no weak-spot bonus, and a green number shows it.
    // Gentle, so it also ends his Brick Wall. Returns a note for the result line.
    public string CalmBrutus(float drop)
    {
        string wallNote = "";
        if (brutusStatus.Has(LabStatus.Wall))
        {
            brutusStatus.Remove(LabStatus.Wall);
            wallNote = "  BRICK WALL DROPS";
        }
        bool wasRage = Rage;
        float before = hostility;
        hostility = Mathf.Max(0f, hostility - drop);
        lastDrop = before - hostility;
        lastWeak = false;
        if (lastDrop > 0.5f) DamageNumber(brutus.position + Vector3.up * numberHeightBrutus, lastDrop, calmColor);
        string note = "  -" + Mathf.RoundToInt(lastDrop) + " HOSTILITY" + wallNote;
        if (!wasRage && Rage) note += "  <color=#FF4A3D>RAGE MODE!</color>";
        if (before > 0f && hostility <= 0f) note += "  <color=#7CFC00>BRUTUS CALMS DOWN!</color>";
        return note;
    }

    // ---------------------------------------------------------------- TURN AWAY (Shebu)
    // Tap E: Shebu turns his head and body away from Brutus and sits for a moment. A dog's "I'm no threat".
    // Proud: he feels respected (-20, next wind-up x2 slower). Angry: he slows down but stays hostile.
    // Scared: a scared dog doesn't read it: nothing.
    IEnumerator TurnAway()
    {
        bool tapped = false;
        yield return WaitTap(() => PressedE, "TAP E\n<size=50%>turn away and sit</size>", t => tapped = t);
        if (!tapped)
        {
            BodyResult(0, "TURN AWAY", false, "  no tap: Shebu just stands there");
            yield break;
        }

        Play(shebuAnim, "HoldGround", 0.15f);
        yield return TurnTo(shebu, Quaternion.LookRotation(-ToShebu) * Quaternion.Euler(0f, turnAwayAngle, 0f), 0.25f);
        yield return Sit(shebu, shebuScale, 0.2f, sitScaleY);

        bool worked = !IsScared;
        string note;
        if (worked)
        {
            float slow = IsProud ? turnAwayProudSlow : turnAwaySlow;
            float drop = IsProud ? turnAwayProudDrop : IsAngry ? 0f : turnAwayDrop;
            windupSlow = slow;
            brutusStatus.Add(LabStatus.SlowedWindup, 1);
            turnedAway = true;
            note = "  NEXT WIND-UP x" + slow + " SLOWER";
            if (drop > 0f) note += CalmBrutus(drop);
            else note += "  (ANGRY: he slows, but Hostility stays)";
            if (IsProud) Play(brutusAnim, "Idle_Proud", 0.2f);   // satisfied: he got his respect
        }
        else
        {
            note = "  <color=#FF9F43>needs a bolder move</color>  (a Scared dog doesn't read a turned back)";
            Word("?", brutus.position + Vector3.up * 2.2f, Color.white, 4f);
        }
        yield return new WaitForSeconds(turnAwaySit);
        BodyResult(0, "TURN AWAY", worked, note);
    }

    // ---------------------------------------------------------------- SHAKE OFF (Shebu)
    // Shebu stands tense; a ring closes on him and a "!" pops: tap E right then and he shakes it off like a wet dog.
    // GOOD: clears his bad statuses and +10 Courage. PERFECT: also a dust spray, which cools an Angry Brutus (-10).
    // A miss does nothing and the turn is gone.
    IEnumerator ShakeOff()
    {
        Play(shebuAnim, "HoldGround", 0.15f);
        StartCoroutine(PopLater("!", shebu.position + Vector3.up * 1.3f, Red, shakeOffLead));
        int grade = 0;
        yield return TimedRing(() => shebu.position + Vector3.up * 0.5f, cueRingSize, shakeOffLead, g => grade = g);
        prompt.text = GradeText(grade);
        if (grade == 0)
        {
            BodyResult(0, "SHAKE OFF", false, "  missed the moment: nothing happens, turn lost");
            yield break;
        }

        // The shake: a fast roll side to side that dies out
        Play(shebuAnim, "Idle", 0.05f);
        Quaternion rest = shebu.rotation;
        for (float t = 0f; t < shakeOffTime; t += Time.deltaTime)
        {
            float u = t / shakeOffTime;
            shebu.rotation = rest * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 55f) * shakeOffAngle * (1f - u));
            yield return null;
        }
        shebu.rotation = rest;

        string cleared = ClearBadStatuses(shebuStatus);
        int healed = HealMember(0, shakeOffCourage);
        string note = (grade == 2 ? "  <color=#FFB627>PERFECT</color>" : "") + "  +" + healed + " COURAGE"
            + (cleared != "" ? "  CLEARED " + cleared : "");
        if (grade == 2)
        {
            Spawn(dustRingPrefab, shebu.position + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 0.8f;
            StartCoroutine(LabFx.Burst(shebu.position + Vector3.up * 0.4f, dustColor, 12, 2.2f, 0.07f, 0.5f, PrimitiveType.Cube, 4f));
            note += IsAngry ? "  DUST SPRAY" + CalmBrutus(shakeOffAngryDrop) : "  (the dust only cools an Angry dog)";
        }
        BodyResult(0, "SHAKE OFF", true, note);
        yield return new WaitForSeconds(0.4f);
    }

    // The statuses that are bad for a dog; returns their names
    static string ClearBadStatuses(LabStatuses s)
    {
        LabStatus[] bad = { LabStatus.Dizzy, LabStatus.Sleepy, LabStatus.Blinded, LabStatus.Charmed, LabStatus.Bowing };
        string names = "";
        foreach (LabStatus b in bad)
        {
            if (!s.Has(b)) continue;
            s.Remove(b);
            names += (names == "" ? "" : " ") + b.ToString().ToUpper();
        }
        return names;
    }

    // ---------------------------------------------------------------- PLAY BOW (Shebu)
    // Hold E for a full second: chest down, rump up, tail high (the PlayBow clip). "This is play, not a fight."
    // A full bow cancels his next attack once: he bows back (-15, -30 vs Angry).
    // Risk: let go early (half a bow reads as a crouch to pounce), or bow at him in Rage (too wound up to read it):
    // Shebu is left exposed, and the next hit on him is x1.5 and ends the bow.
    IEnumerator PlayBowMove()
    {
        float fill = 0f;
        bool bowing = false;
        yield return HoldMeter("HOLD E\n<size=50%>play bow: hold the full second</size>", playBowHold, f => fill = f,
            f => { if (!bowing && f > 0f) { bowing = true; Play(shebuAnim, "PlayBow", 0.1f); } },
            false, true);
        if (fill <= 0f)
        {
            BodyResult(0, "PLAY BOW", false, "  no bow");
            yield break;
        }

        bool full = fill >= 1f;
        bool read = full && !Rage;
        shebuStatus.Add(LabStatus.Bowing, 1);
        string note;
        if (read)
        {
            bowDrop = IsAngry ? playBowAngryDrop : playBowDrop;
            brutusStatus.Add(LabStatus.WindupCancelled, 1);
            note = "  his next attack is cancelled once (he bows back: -" + Mathf.RoundToInt(bowDrop) + " HOSTILITY)";
        }
        else note = full ? "  <color=#FF5050>RAGE: too wound up to read it.</color> Exposed: next hit x" + bowHitMultiplier
            : "  <color=#FF5050>half a bow looks like a pounce.</color> Exposed: next hit x" + bowHitMultiplier;
        yield return new WaitForSeconds(0.6f);
        BodyResult(0, "PLAY BOW", read, note);
    }

    // ---------------------------------------------------------------- OFFER PANDESAL (Pip)
    // Tap Q: Pip noses a pandesal halfway to Brutus and stops (a small dog keeps its distance); it rolls the rest.
    // His favorite (Pandesal) = a big drop and a tiny sparkle. Anything else = a small drop, "not their favorite".
    // Belly Rub and Fetch aren't offered yet: only the pandesal button exists.
    IEnumerator OfferPandesal()
    {
        Transform p = pip.pip;
        Animator a = pip.pipAnim;
        Vector3 dir = FlatTo(brutus.position, p.position);
        if (dir.sqrMagnitude > 0.001f) p.rotation = Quaternion.LookRotation(dir);

        bool tapped = false;
        yield return WaitTap(() => Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame,
            "TAP Q\n<size=50%>push the pandesal over</size>", t => tapped = t);
        if (!tapped)
        {
            BodyResult(2, "OFFER PANDESAL", false, "  no tap: Pip keeps it");
            yield break;
        }

        // Pip walks it halfway, nose behind the bread
        float nose = 0.3f * pip.size / 0.6f;
        Vector3 start = p.position, stop = Vector3.Lerp(start, brutus.position, 0.5f);
        GameObject pan = LabFx.Shape(PrimitiveType.Capsule, start + dir * nose + Vector3.up * 0.08f, new Vector3(0.18f, 0.12f, 0.18f), pandesalColor);
        pan.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, 90f);
        Play(a, "Walk", 0.1f);
        for (float t = 0f; t < pandesalPushTime; t += Time.deltaTime)
        {
            p.position = Vector3.Lerp(start, stop, t / pandesalPushTime);
            pan.transform.position = p.position + dir * nose + Vector3.up * 0.08f;
            yield return null;
        }
        Play(a, "Idle", 0.1f);

        // A last nudge: it rolls to Brutus's front paws, and he lowers his head to sniff it
        Vector3 paws = brutus.position - dir * 1.1f + Vector3.up * 0.08f;
        yield return Slide(pan.transform, paws, 0.45f);
        Quaternion up = brutus.rotation;
        yield return LabFx.Rotate(brutus, up * Quaternion.Euler(15f, 0f, 0f), 0.3f);
        yield return new WaitForSeconds(0.3f);
        yield return LabFx.Rotate(brutus, up, 0.2f);

        bool right = favorite == "PANDESAL";
        string note;
        if (right)
        {
            brutusStatus.Add(LabStatus.FavoriteRevealed, LastingTurns);
            Destroy(pan);   // eaten
            StartCoroutine(LabFx.Burst(paws + Vector3.up * 0.4f, sparkleColor, 6, 0.8f, 0.05f, 0.5f));
            Play(brutusAnim, "Respect", 0.2f);
            note = "  <color=#FFB627>HIS FAVORITE!</color>" + CalmBrutus(pandesalRightDrop)
                + (IsScared ? "  (a Scared dog takes food from a distance)" : "");
        }
        else
        {
            Destroy(pan, 1.5f);
            Word("not their favorite", brutus.position + Vector3.up * 2.2f, Color.white, 2.5f);
            note = "  not their favorite" + CalmBrutus(pandesalWrongDrop) + "  (sniff him to learn what he likes)";
        }
        yield return new WaitForSeconds(0.8f);
        BodyResult(2, "OFFER PANDESAL", right, note);
    }

    // Plays a move on Pip from here, then walks him back to where he started
    IEnumerator PipMove(IEnumerator move)
    {
        busy = true;
        resultText.text = "";
        Transform p = pip.pip;
        Vector3 home = p.position;
        Quaternion homeRot = p.rotation;
        yield return move;
        prompt.text = "";
        yield return new WaitForSeconds(0.4f);
        float dist = Vector3.Distance(p.position, home);
        if (dist > 0.05f)
        {
            Play(pip.pipAnim, "Run");
            yield return MoveTo(p, home, dist / pip.runSpeed);
        }
        p.rotation = homeRot;
        Play(pip.pipAnim, "Idle", 0.15f);
        Play(brutusAnim, "Idle", 0.25f);
        busy = false;
    }

    // ---------------------------------------------------------------- helpers

    // Waits for one press of 'key' (up to tapTimeout). Skips the frame the move was picked on.
    IEnumerator WaitTap(Func<bool> key, string hint, Action<bool> done)
    {
        prompt.text = hint;
        yield return null;
        for (float t = 0f; t < tapTimeout; t += Time.deltaTime)
        {
            if (key())
            {
                prompt.text = "";
                done(true);
                yield break;
            }
            yield return null;
        }
        prompt.text = "";
        done(false);
    }

    // The sit: squashes down (ReturnHome puts the scale back)
    static IEnumerator Sit(Transform dog, Vector3 rest, float time, float scaleY = 0.85f)
    {
        Vector3 sat = Vector3.Scale(rest, new Vector3(1.03f, scaleY, 1.03f));
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            dog.localScale = Vector3.Lerp(rest, sat, t / time);
            yield return null;
        }
        dog.localScale = sat;
    }

    IEnumerator PopLater(string text, Vector3 at, Color c, float delay)
    {
        yield return new WaitForSeconds(delay);
        Word(text, at, c, 5f);
    }
}
