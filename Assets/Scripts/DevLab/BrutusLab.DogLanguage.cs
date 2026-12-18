using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only: Brutus's side of the Dog Language moves.
// CHEST PUFF (attack 17, the Proud tell): he puffs his chest out under the red "!", then lunges.
//   Shebu turned away first = the strike is 2x slower and easy to dodge. Shebu's last move was Loud = the puff is 0.7x quicker.
//   A perfect parry still gets the usual counter. Only drawn while he's Proud; force it with Alt+9,
//   or line it up as his next attack from the DOG LANGUAGE page (L) in the lab menu.
// BOW BACK: Shebu's Play Bow cancels his next attack: the "!" and the start of the wind-up, then he stops and bows back.
// HESITATE: Milo's Curve Walk vs a Proud Brutus: he stands a moment before his attack.
// Placeholder motion: code tweens over his existing clips (Idle_Proud, Lunge, Respect).
public partial class BrutusLab
{
    public const int ChestPuff = 17;

    [Header("Dog Language: Chest Puff (Alt+9)")]
    [Range(0f, 1f)]
    public float chestPuffChance = 0.35f;   // while Proud, his next attack is a Chest Puff this often
    public float chestPuffWindup = 0.7f;    // the puff, under the red "!"
    public float chestPuffSwell = 0.12f;    // chest out: this much longer front to back, less up and across
    public int chestPuffPower = 6;
    public float puffAfterLoud = 0.7f;      // Shebu's last move was Loud: the wind-up takes this much of the time
    public float puffAfterTurnAway = 2f;    // Shebu turned away: the strike takes this much longer...
    public float puffEasyDodge = 2f;        // ...and the dodge window is this much wider

    [Header("Dog Language: his answers")]
    public float bowBackTime = 1.2f;        // he bows back after a cancelled wind-up

    bool puffQueued;   // Chest Puff was lined up from the menu: it stays his next attack whatever his mood

    // Lines Chest Puff up as his next attack (the menu's DOG LANGUAGE page), so a move can be set up before it
    public void QueueChestPuff()
    {
        nextAttack = ChestPuff;
        puffQueued = true;
    }

    bool DogLanguageKeys(Keyboard kb)
    {
        if (!(kb.leftAltKey.isPressed || kb.rightAltKey.isPressed) || !kb.digit9Key.wasPressedThisFrame) return false;
        Attack(ChestPuff);
        return true;
    }

    // ---------------------------------------------------------------- CHEST PUFF
    IEnumerator ChestPuffAttack()
    {
        bool loud = lab.lastShebuKind == LabKind.Loud;
        bool calm = lab.turnedAway;
        yield return WalkIn();

        float wind = Windup(chestPuffWindup) * (loud ? puffAfterLoud : 1f);
        float strike = Strike(lungeTime) * (calm ? puffAfterTurnAway : 1f);
        Listen(Time.time + wind + strike, dodgeWindow * (calm ? puffEasyDodge : 1f), parryWindow);
        if (loud) lab.resultText.text += "  <color=#FF4A3D>after a LOUD move: he puffs up faster</color>";
        if (calm) lab.resultText.text += "  <color=#7CFC00>Shebu turned away: slow, easy strike</color>";

        Play(brutusAnim, "Idle_Proud", 0.1f);
        Flash(WindupPrefab, flashSize, Mathf.Max(flashTime, wind));
        yield return Puff(wind);
        yield return LungeMove(strike);

        Outcome result = Outcome.None;
        yield return Judge(r => result = r);
        Resolve(result, true, parryShake, chestPuffPower);
    }

    // Chest out and head up, leaning back a little: he swells instead of crouching
    IEnumerator Puff(float time)
    {
        Quaternion face = Quaternion.LookRotation(Forward);
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = Mathf.Sin(t / time * Mathf.PI * 0.5f);
            float s = chestPuffSwell * u;
            brutus.localScale = Vector3.Scale(brutusScale, new Vector3(1f + s * 0.3f, 1f + s * 0.5f, 1f + s));
            brutus.rotation = face * Quaternion.Euler(-leanAngle * 0.6f * u, 0f, 0f);
            yield return null;
        }
        brutus.rotation = face;
    }

    // ---------------------------------------------------------------- BOW BACK (Play Bow)
    // He comes in and starts his wind-up, sees Shebu's play bow, stops, and bows back. No attack this turn.
    IEnumerator BowBack()
    {
        lab.brutusStatus.Remove(LabStatus.WindupCancelled);
        lab.shebuStatus.Remove(LabStatus.Bowing);
        yield return WalkIn();
        Flash(WindupPrefab, flashSize, flashTime);
        yield return WindUp(Windup(windupTime) * 0.5f);
        ResetScale();
        Play(shebuAnim, "PlayBow", 0.1f);
        Play(brutusAnim, "Respect", 0.2f);
        lab.prompt.text = "WIND-UP CANCELLED";
        lab.resultText.text = "<color=#FF5050>BRUTUS</color> sees the play bow and bows back" + lab.CalmBrutus(lab.bowDrop);
        yield return new WaitForSeconds(bowBackTime);
    }

    // ---------------------------------------------------------------- HESITATE (Curve Walk vs Proud)
    IEnumerator Hesitate()
    {
        Play(brutusAnim, "Idle_Proud", 0.15f);
        lab.prompt.text = "...";
        lab.resultText.text += "  <color=#7CFC00>he hesitates: Milo came in on a curve</color>";
        yield return new WaitForSeconds(lab.brutusPause);
        lab.brutusPause = 0f;
        lab.prompt.text = "";
    }
}
