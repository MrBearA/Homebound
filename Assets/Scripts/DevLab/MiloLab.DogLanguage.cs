using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only: Milo's Dog Language move, CURVE WALK (defense, best vs Proud / Angry).
// Tap R: Milo walks to Shebu's side on a curve (dogs never walk straight at each other: that's a challenge),
// then sits between Shebu and Brutus. It uses Body Block's brace: Brutus has to go through Milo, and the hit is halved.
// Hostility -5. A Proud Brutus also stands a moment (curveProudPause) before his next attack.
// Placeholder motion: the Walk clip along a code-made arc, then HoldGround and Brace's squash as the sit.
public partial class MiloLab
{
    [Header("Dog Language: Curve Walk")]
    public float curveWalkSpeed = 2.2f;   // a calm walk, not a run
    public float curveBend = 1.2f;        // how far the path bows out, away from Brutus
    public float curveWalkDrop = 5f;
    public float curveProudPause = 1f;    // vs Proud: Brutus stands this long before his attack

    public void PlayCurveWalk()
    {
        if (busy) return;
        StartCoroutine(CurveWalk());
    }

    IEnumerator CurveWalk()
    {
        busy = true;
        lab.resultText.text = "";

        // Tap R to set off
        bool tapped = false;
        lab.prompt.text = "TAP R\n<size=50%>curve walk to Shebu's side</size>";
        yield return null;
        for (float t = 0f; t < lab.tapTimeout; t += Time.deltaTime)
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) { tapped = true; break; }
            yield return null;
        }
        lab.prompt.text = "";
        if (!tapped)
        {
            ShowResult(false, "  no tap: Milo stays put");
            busy = false;
            yield break;
        }

        // The arc: a curve that bows out away from Brutus, ending in front of Shebu
        Vector3 from = milo.position;
        Vector3 spot = lab.shebu.position + FlatTo(brutus.position, lab.shebu.position) * blockGap;
        Vector3 mid = (from + spot) * 0.5f;
        Vector3 side = Vector3.Cross(Vector3.up, FlatTo(spot, from));
        if (Vector3.Dot(side, FlatTo(mid, brutus.position)) < 0f) side = -side;
        Vector3 bend = mid + side * curveBend;
        float time = (Vector3.Distance(from, bend) + Vector3.Distance(bend, spot)) / curveWalkSpeed;

        Play(miloAnim, "Walk", 0.15f);
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = t / time;
            Vector3 p = Vector3.Lerp(Vector3.Lerp(from, bend, u), Vector3.Lerp(bend, spot, u), u);
            Vector3 d = p - milo.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.000001f) milo.rotation = Quaternion.LookRotation(d);
            milo.position = p;
            yield return null;
        }
        milo.position = spot;
        yield return TurnTo(milo, Quaternion.LookRotation(FlatTo(brutus.position, milo.position)), 0.2f);

        // Sits between them: Body Block's brace
        yield return Brace();
        bodyBlocking = true;
        string note = "  sits between Shebu and Brutus: his next strike comes at Milo, halved" + lab.CalmBrutus(curveWalkDrop);
        if (lab.IsProud)
        {
            lab.brutusPause = curveProudPause;
            note += "  PROUD: he'll stop " + curveProudPause + " s before his attack";
        }
        ShowResult(true, "  CURVE WALK" + note);
        yield return new WaitForSeconds(0.4f);
        busy = false;
    }
}
