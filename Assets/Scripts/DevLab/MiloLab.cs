using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only: Milo's moves for the ability lab. LabMenu drives it on Milo's turn.
// Shares Brutus, the prompt / result text, the gauges, the battle numbers and the VFX with AbilityLab.
// Milo is the Shebu rig, so he plays the same clips.
// ATTACK is a heavy two-hit combo (Shoulder Check, then a timed Headbutt) through the lab's shared hit feel.
// Hidden dev keys: Shift+F1 Snarl, Shift+F2 Body Block, Shift+F3 Tail Wag. F5 resets him too.
public partial class MiloLab : MonoBehaviour
{
    public AbilityLab lab;             // Brutus, UI, battle numbers and shared VFX come from here

    [Header("Milo")]
    public Transform milo;
    public Animator miloAnim;

    [Header("VFX prefabs (Assets/Prefabs/DevLab)")]
    public GameObject shieldRingPrefab;

    [Header("Status tags")]
    public RectTransform defendTag;    // next to Milo's party tag while he defends or blocks
    public RectTransform targetTag;    // "TARGET: MILO" over Brutus while Milo body-blocks
    public float brutusTagHeight = 2.1f;

    [Header("Look")]
    public Color teal = new Color32(0x3F, 0xC1, 0xC9, 0xFF);

    [Header("Shared")]
    public float runSpeed = 9f;        // running back home
    public float attackRunTime = 0.35f; // running in for Snarl

    [Header("Attack: Shoulder Check + Headbutt")]
    public float checkDashTime = 0.4f;     // slower than Shebu's dash
    public float checkShake = 0.5f;        // extra camera shake on top of the hit feel
    public float headbuttLead = 0.65f;     // the ring closes this long after the check
    public float headbuttWindow = 0.2f;    // full width (s) of the gold window
    public int checkHitFrame = 12;         // DEV_ clips (24 fps): the frame each hit lands on...
    public float checkReach = 0.22f;       // ...and how far the clip carries Milo forward by then (m)
    public int headbuttHitFrame = 12;
    public float headbuttReach = 0.16f;
    public float headbuttStepTime = 0.12f; // shuffle to the headbutt's spot as it starts
    public float[] attackDrop = { 2f, 3f };          // less damage than Shebu...
    public float[] attackStagger = { 12f, 20f };     // ...more stagger
    public float[] attackWeight = { 0.6f, 0.85f };   // hit feel per hit

    [Header("Snarl")]
    public float snarlGap = 1.8f;      // stands a bit further off than a bite
    public float snarlLeadIn = 0.6f;   // the ring closes this long after he squares up

    [Header("Body Block")]
    public float blockGap = 1.3f;      // stands this far in front of Shebu, toward Brutus

    [Header("Defend / Body Block brace")]
    public float braceScaleY = 0.9f;
    public float braceTime = 0.2f;
    public float shieldSpin = 40f;     // degrees per second

    Vector3 miloHome, brutusHome;
    Quaternion miloHomeRot;
    Vector3 miloScale;
    bool busy, defending, bodyBlocking;
    GameObject shield;
    readonly List<GameObject> spawned = new List<GameObject>();

    // True while one of Milo's moves is playing
    public bool Busy => busy;

    // True while Milo stands in front of Shebu: Brutus has to attack Milo
    public bool BodyBlocking => bodyBlocking;

    static bool PressedE => Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;

    Transform brutus => lab.brutus;
    Animator brutusAnim => lab.brutusAnim;
    Vector3 BrutusCentre => brutus.position + Vector3.up * lab.brutusMid;

    // Flat direction from Brutus toward Milo's start spot
    Vector3 ToMilo
    {
        get { Vector3 d = miloHome - brutusHome; d.y = 0f; return d.normalized; }
    }

    void Start()
    {
        miloHome = milo.position;
        miloHomeRot = milo.rotation;
        miloScale = milo.localScale;
        brutusHome = brutus.position;
        ResetMilo();
    }

    void OnEnable() { CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated); }
    void OnDisable() { CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated); }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.f5Key.wasPressedThisFrame && !lab.loopOn) ResetMilo();   // ★ CHANGED no F5 restart in the Battle Loop

        // The shield spins and stays with Milo
        if (shield != null)
        {
            shield.transform.position = milo.position;
            shield.transform.Rotate(0f, shieldSpin * Time.deltaTime, 0f);
        }

        // The brace ends when Brutus's turn has used it up
        if (defending && !busy && !lab.miloStatus.Has(LabStatus.Braced)) EndGuard();

        // Hidden dev keys: Shift+F1-F3 (not while anything else plays)
        if (kb == null || lab.loopOn || !(kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)) return;   // ★ CHANGED none in the Battle Loop
        if (lab.Busy || (lab.brutusLab != null && lab.brutusLab.Busy)) return;
        if (kb.f1Key.wasPressedThisFrame) PlaySkill(0);
        else if (kb.f2Key.wasPressedThisFrame) PlaySkill(1);
        else if (kb.f3Key.wasPressedThisFrame) PlaySkill(2);
    }

    // Placed after the camera moves, so the tag doesn't lag a frame
    void OnCameraUpdated(CinemachineBrain brain)
    {
        PlaceTag(targetTag, bodyBlocking, brain.OutputCamera, brutus.position + Vector3.up * brutusTagHeight);
    }

    static void PlaceTag(RectTransform tag, bool show, Camera c, Vector3 world)
    {
        if (tag == null) return;
        Vector3 p = c != null ? c.WorldToScreenPoint(world) : Vector3.back;
        bool visible = show && p.z > 0f;
        if (tag.gameObject.activeSelf != visible) tag.gameObject.SetActive(visible);
        if (visible) tag.position = new Vector3(p.x, p.y, 0f);
    }

    // ---------------------------------------------------------------- public API

    public void PlayAttack()
    {
        if (busy) return;
        StartCoroutine(PlayMove(ShoulderCheck()));
    }

    // ★ NEW One clip attack on its own, picked from the menu list: 0 Shoulder Check, 1 Headbutt
    public void PlaySingleAttack(int hit)
    {
        if (busy) return;
        StartCoroutine(PlayMove(SingleAttack(hit)));
    }

    // ★ NEW The same slow dash, then just that clip and its hit
    IEnumerator SingleAttack(int hit)
    {
        int hits = 0;
        float totalDrop = 0f, staggerBefore = lab.stagger;

        Vector3 to = lab.ContactSpot(milo, hit == 0 ? checkReach : headbuttReach);

        if (hit == 0)
        {
            yield return lab.RunIn(milo, miloAnim, to, "ShoulderCheck", checkHitFrame, 0.85f);
            AttackHit(0, ref totalDrop, ref hits);
            Shake(checkShake);
        }
        else
        {
            yield return lab.RunIn(milo, miloAnim, to, "Headbutt", headbuttHitFrame, 0.85f);
            Play(brutusAnim, "Stagger", 0.05f);
            AttackHit(1, ref totalDrop, ref hits);
            lab.prompt.text = "HEADBUTT!";
        }

        float staggerGained = lab.offBalance ? 100f - staggerBefore : lab.stagger - staggerBefore;
        lab.resultText.text = "<color=#" + Hex + ">MILO " + (hit == 0 ? "SHOULDER CHECK" : "HEADBUTT") + "</color>  -" + Mathf.RoundToInt(totalDrop)
            + " HOSTILITY  +" + Mathf.RoundToInt(staggerGained) + " STAGGER" + (lab.offBalance ? "  <color=#FFB627>OFF BALANCE!</color>" : "");
        yield return AbilityLab.WaitForClip(miloAnim);
        Play(miloAnim, "Idle");
    }

    // 0 Snarl, 1 Body Block, 2 Tail Wag
    public void PlaySkill(int index)
    {
        if (busy) return;
        switch (index)
        {
            case 0: StartCoroutine(PlayMove(Snarl())); break;
            case 1: StartCoroutine(BodyBlock()); break;   // stays in front of Shebu: no run home
            case 2: StartCoroutine(PlayMove(TailWag())); break;
        }
    }

    public void PlayDefend()
    {
        if (busy) return;
        StartCoroutine(Defend());
    }

    // Moon Howl: Milo howls along for a moment
    public void HowlAlong()
    {
        if (busy) return;
        StartCoroutine(HowlRoutine());
    }

    IEnumerator HowlRoutine()
    {
        Play(miloAnim, "Howl", 0.05f);
        yield return new WaitForSeconds(2f);
        Play(miloAnim, "Idle", 0.2f);
    }

    // Milo's turn starts: the brace (and the body block) wear off
    public void OnTurnStart()
    {
        if (defending) EndGuard();
    }

    public void ResetMilo()
    {
        StopAllCoroutines();
        foreach (GameObject go in spawned) if (go != null) Destroy(go);
        spawned.Clear();
        if (shield != null) Destroy(shield);

        milo.SetPositionAndRotation(miloHome, miloHomeRot);
        milo.localScale = miloScale;
        miloAnim.speed = 1f;
        Play(miloAnim, "Idle", 0f);
        defending = bodyBlocking = false;
        if (defendTag != null) defendTag.gameObject.SetActive(false);
        if (targetTag != null) targetTag.gameObject.SetActive(false);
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

        float dist = Vector3.Distance(milo.position, miloHome);
        if (dist > 0.05f)
        {
            Play(miloAnim, "Run");
            yield return MoveTo(milo, miloHome, dist / runSpeed);
        }
        milo.rotation = miloHomeRot;
        milo.localScale = miloScale;
        Play(miloAnim, "Idle", 0.15f);
        Play(brutusAnim, "Idle", 0.25f);
    }

    // ---------------------------------------------------------------- ATTACK: SHOULDER CHECK + HEADBUTT
    // The heavy big brother: slower and weightier than Shebu's combo, more stagger, less damage.
    // Hit 1 Shoulder Check: a slower dash, then the ShoulderCheck clip and a heavy shake.
    // Then a ring closes on Brutus: E in its gold window for Hit 2 Headbutt (the Headbutt clip), a big stagger.
    // Milo stops short of Brutus by each clip's reach, so he ends on him, not inside him.
    IEnumerator ShoulderCheck()
    {
        int hits = 0;
        float totalDrop = 0f, staggerBefore = lab.stagger;

        // Hit 1: Shoulder Check
        yield return lab.RunIn(milo, miloAnim, lab.ContactSpot(milo, checkReach), "ShoulderCheck", checkHitFrame, 0.85f);
        AttackHit(0, ref totalDrop, ref hits);
        Shake(checkShake);

        // The gold window for the headbutt (the check clip plays on meanwhile)
        int grade = 0;
        yield return lab.TimedRing(() => BrutusCentre, 1.4f, headbuttLead, g => grade = g, headbuttWindow, headbuttWindow);
        if (grade == 0) lab.prompt.text = "MISS";
        else
        {
            // Hit 2: Headbutt
            StartCoroutine(AbilityLab.Slide(milo, lab.ContactSpot(milo, headbuttReach), headbuttStepTime));
            yield return lab.ToHitFrame(miloAnim, "Headbutt", headbuttHitFrame);
            Play(brutusAnim, "Stagger", 0.05f);
            AttackHit(1, ref totalDrop, ref hits);
        }

        float staggerGained = lab.offBalance ? 100f - staggerBefore : lab.stagger - staggerBefore;
        lab.resultText.text = "<color=#" + Hex + ">MILO x" + hits + "</color>  -" + Mathf.RoundToInt(totalDrop) + " HOSTILITY  +"
            + Mathf.RoundToInt(staggerGained) + " STAGGER" + (lab.offBalance ? "  <color=#FFB627>OFF BALANCE!</color>" : "");
        yield return AbilityLab.WaitForClip(miloAnim);
        Play(miloAnim, "Idle");
    }

    // One of Milo's hits lands, through the lab's shared hit feel
    void AttackHit(int i, ref float totalDrop, ref int hits)
    {
        lab.HitBrutus(null, Pick(attackDrop, i), Pick(attackStagger, i));
        totalDrop += lab.lastDrop;
        hits++;
        if (i == 0) brutusAnim.Play("Hurt", 0, 0f);
        lab.HitFeel(brutus, BrutusCentre + ToMilo * 0.5f, -ToMilo, Pick(attackWeight, i), lab.lastDrop, lab.BrutusNumberColor);
        lab.prompt.text = i == 0 ? "CHECK!" : "x2";
    }

    static float Pick(float[] values, int i)
    {
        return values == null || values.Length == 0 ? 0f : values[Mathf.Clamp(i, 0, values.Length - 1)];
    }


    // ---------------------------------------------------------------- SNARL (Loud)
    // Squares up to Brutus; a ring closes on him: press E as it closes for a volley of teal bark rings.
    IEnumerator Snarl()
    {
        Play(miloAnim, "Run");
        yield return MoveTo(milo, brutus.position + ToMilo * snarlGap, attackRunTime);
        Play(miloAnim, "HoldGround", 0.1f); // low and ready

        // The timing ring sits on Brutus, pulled a little toward the camera so he doesn't hide it
        lab.prompt.text = "E!\n<size=50%>as the ring closes</size>";
        int grade = 0;
        yield return lab.TimedRing(() => BrutusCentre + FlatTo(lab.view.position, BrutusCentre) * 0.5f, 1.5f, snarlLeadIn, g => grade = g);
        lab.prompt.text = AbilityLab.GradeText(grade);

        // The snarl: three rings on a hit, one weak one on a miss
        Play(miloAnim, "Bark", 0.05f);
        int rings = grade > 0 ? 3 : 1;
        for (int i = 0; i < rings; i++)
        {
            StartCoroutine(Yap());
            yield return new WaitForSeconds(0.08f);
        }
        yield return new WaitForSeconds(0.25f);

        string note;
        if (grade > 0)
        {
            Spawn(lab.hitSparkPrefab, BrutusCentre + ToMilo * 0.5f, Quaternion.identity);
            Play(brutusAnim, "Hurt", 0.05f);
            Shake(grade == 2 ? 1f : 0.6f);
            note = lab.HitBrutus(LabKind.Loud, grade == 2 ? 12f : 9f, grade == 2 ? 30f : 22f);
        }
        else note = lab.HitBrutus(LabKind.Loud, 3f, 6f);
        ShowResult(grade > 0, note);

        yield return new WaitForSeconds(0.4f);
        Play(miloAnim, "Idle");
    }

    // A small teal bark ring that flies at Brutus' head
    IEnumerator Yap()
    {
        Vector3 from = milo.position + milo.forward * 0.6f + Vector3.up * 0.8f;
        Vector3 to = BrutusCentre + Vector3.up * 0.4f;
        GameObject ring = Spawn(lab.barkRingPrefab, from, Quaternion.LookRotation(to - from));
        LineRenderer line = ring.GetComponent<LineRenderer>();
        Color colour = teal;
        const float time = 0.3f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = t / time;
            ring.transform.position = Vector3.Lerp(from, to, u);
            ring.transform.localScale = Vector3.one * Mathf.Lerp(0.25f, 0.9f, u);
            colour.a = 1f - u * u;
            AbilityLab.SetLineColor(line, colour);
            yield return null;
        }
        Destroy(ring);
    }

    // ---------------------------------------------------------------- BODY BLOCK
    // Milo plants himself between Shebu and Brutus with a shield. Automatic.
    // Until Brutus's turn is over, Brutus must attack Milo, and the hit is halved.
    IEnumerator BodyBlock()
    {
        busy = true;
        lab.resultText.text = "";

        // Run to the spot in front of Shebu and face Brutus
        Vector3 spot = lab.shebu.position + FlatTo(brutus.position, lab.shebu.position) * blockGap;
        Play(miloAnim, "Run");
        yield return MoveTo(milo, spot, Vector3.Distance(milo.position, spot) / runSpeed);
        yield return TurnTo(milo, Quaternion.LookRotation(FlatTo(brutus.position, milo.position)), 0.12f);

        yield return Brace();
        bodyBlocking = true;
        lab.resultText.text = "<color=#" + Hex + ">BODY BLOCK</color>  Brutus has to go through Milo: his hit is halved";
        yield return new WaitForSeconds(0.4f);
        busy = false;
    }

    // ---------------------------------------------------------------- TAIL WAG (Gentle)
    // Play bow and a big wag: stop the needle in the gold. Hearts float over to Brutus.
    IEnumerator TailWag()
    {
        Play(miloAnim, "PlayBow", 0.1f);
        bool good = false;
        yield return lab.NeedleGauge("E!\n<size=50%>wag in the gold</size>", g => good = g);

        string note;
        if (good)
        {
            // Three hearts rise between Milo and Brutus
            for (int i = 0; i < 3; i++)
            {
                Vector3 pos = Vector3.Lerp(milo.position, brutus.position, 0.3f + i * 0.2f) + Vector3.up * 1.2f;
                StartCoroutine(lab.FloatUp(lab.heartPrefab, pos, 0.8f, 0.9f));
                yield return new WaitForSeconds(0.1f);
            }
            Play(brutusAnim, "Respect", 0.2f);
            note = lab.HitBrutus(LabKind.Gentle, 10f, 18f);
        }
        else note = lab.HitBrutus(LabKind.Gentle, 3f, 4f);
        ShowResult(good, note);

        yield return new WaitForSeconds(0.8f);
        Play(miloAnim, "Idle", 0.2f);
    }

    // ---------------------------------------------------------------- DEFEND
    // Brace low with a shield ring: the next hit on Milo is halved
    IEnumerator Defend()
    {
        busy = true;
        lab.resultText.text = "";
        yield return Brace();
        lab.resultText.text = "<color=#" + Hex + ">BRACED</color>  the next hit on Milo is halved";
        yield return new WaitForSeconds(0.4f);
        busy = false;
    }

    // Squash down, pop the shield ring, and put Braced on Milo
    IEnumerator Brace()
    {
        Play(miloAnim, "HoldGround", 0.1f);
        if (shield != null) Destroy(shield);
        shield = Instantiate(shieldRingPrefab, milo.position, Quaternion.identity);
        Vector3 shieldScale = shield.transform.localScale;

        for (float t = 0f; t < braceTime; t += Time.deltaTime)
        {
            float u = t / braceTime;
            milo.localScale = new Vector3(miloScale.x, miloScale.y * Mathf.Lerp(1f, braceScaleY, u), miloScale.z);
            shield.transform.localScale = shieldScale * (u < 0.7f ? u / 0.7f * 1.15f : Mathf.Lerp(1.15f, 1f, (u - 0.7f) / 0.3f));
            yield return null;
        }
        milo.localScale = new Vector3(miloScale.x, miloScale.y * braceScaleY, miloScale.z);
        shield.transform.localScale = shieldScale;
        defending = true;
        lab.miloStatus.Add(LabStatus.Braced, 1);
        if (defendTag != null) defendTag.gameObject.SetActive(true);
        Shake(0.2f);
    }

    // The brace is over: stand up, drop the shield, and walk home if he was blocking
    void EndGuard()
    {
        defending = false;
        lab.miloStatus.Remove(LabStatus.Braced);
        if (defendTag != null) defendTag.gameObject.SetActive(false);
        milo.localScale = miloScale;
        if (shield != null) Destroy(shield);
        Play(miloAnim, "Idle", 0.2f);
        if (bodyBlocking)
        {
            bodyBlocking = false;
            StartCoroutine(WalkHome());
        }
    }

    IEnumerator WalkHome()
    {
        busy = true;
        yield return ReturnHome();
        busy = false;
    }

    // ---------------------------------------------------------------- helpers

    string Hex => ColorUtility.ToHtmlStringRGB(teal);

    static void Play(Animator anim, string state, float fade = 0.1f)
    {
        if (anim.isActiveAndEnabled) anim.CrossFadeInFixedTime(state, fade);   // not while he's out of the party
    }

    void Shake(float force)
    {
        lab.Shake(force);
    }

    // Milo's results start with his name in teal
    void ShowResult(bool good, string extra = "")
    {
        string result = good ? "<color=#7CFC00>GOOD!</color>" : "<color=#FF5050>MISS</color>";
        lab.resultText.text = "<color=#" + Hex + ">MILO</color>  " + result + extra;
    }

    GameObject Spawn(GameObject prefab, Vector3 pos, Quaternion rot)
    {
        GameObject go = Instantiate(prefab, pos, rot);
        spawned.Add(go);
        return go;
    }

    // Runs in a straight line, facing the way it moves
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

    // Flat direction from 'from' toward 'to'
    static Vector3 FlatTo(Vector3 to, Vector3 from)
    {
        Vector3 d = to - from;
        d.y = 0f;
        return d.normalized;
    }
}
