using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only: Milo's moves for the ability lab. LabMenu drives it on Milo's turn.
// Shares Brutus, the prompt / result text, the meter and the VFX with AbilityLab.
// Milo is the Shebu rig, so he plays the same clips. F5 resets him too.
public class MiloLab : MonoBehaviour
{
    public AbilityLab lab;             // Brutus, UI and shared VFX come from here

    [Header("Milo")]
    public Transform milo;
    public Animator miloAnim;

    [Header("VFX prefabs (Assets/Prefabs/DevLab)")]
    public GameObject shieldRingPrefab;
    public GameObject[] itemPrefabs;   // scavenge finds: pandesal, bone, bottle cap
    public string[] itemNames = { "PANDESAL", "BONE", "BOTTLE CAP" };

    [Header("Status tags")]
    public RectTransform defendTag;    // next to Milo's party tag while he defends
    public RectTransform targetTag;    // follows Brutus on screen after a heckle
    public float brutusTagHeight = 2.1f;

    [Header("Look")]
    public Color teal = new Color32(0x3F, 0xC1, 0xC9, 0xFF);

    [Header("Shared")]
    public float runSpeed = 9f;        // running back home
    public float attackGap = 1.2f;     // stops this far in front of Brutus
    public float attackRunTime = 0.35f;

    [Header("Tug-o-war")]
    public float tugGap = 1f;
    public float tugTime = 2.2f;       // mash window
    public int tugMashes = 10;         // presses to fill the meter with no drain
    public float tugDrain = 0.35f;     // meter lost per second
    public float tugBrutusPull = 0.7f; // Brutus drags toward Milo this far at a full meter
    public float tugMiloLean = 0.9f;   // Milo backs off this far at a full meter

    [Header("Heckle")]
    public float heckleDistance = 1.7f; // from Brutus, off to his side
    public int heckleHops = 4;
    public float hopTime = 0.3f;
    public float hopHeight = 0.35f;
    public float brutusTurnSpeed = 6f;  // how fast Brutus turns to face Milo

    [Header("Scavenge")]
    public Vector3 digSpot = new Vector3(-0.9f, 0f, 1.3f); // from Milo's home
    public float digTime = 1.1f;
    public float clodEvery = 0.12f;
    public float itemRise = 1.2f;
    public float itemHold = 0.8f;

    [Header("Defend")]
    public float braceScaleY = 0.9f;
    public float braceTime = 0.2f;
    public float shieldSpin = 40f;     // degrees per second

    Vector3 miloHome, brutusHome;
    Quaternion miloHomeRot, brutusHomeRot;
    Vector3 miloScale;
    bool busy, defending, targeted, brutusTurningBack;
    GameObject shield;
    readonly List<GameObject> spawned = new List<GameObject>();

    // True while one of Milo's moves is playing
    public bool Busy => busy;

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
        brutusHomeRot = brutus.rotation;
        ResetMilo();
    }

    void OnEnable() { CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated); }
    void OnDisable() { CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated); }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f5Key.wasPressedThisFrame) ResetMilo();
        if (shield != null) shield.transform.Rotate(0f, shieldSpin * Time.deltaTime, 0f);
    }

    void LateUpdate()
    {
        // Brutus keeps his eyes on Milo while heckled, then turns back
        if (targeted)
        {
            Vector3 d = FlatTo(milo.position, brutus.position);
            if (d.sqrMagnitude > 0.001f)
                brutus.rotation = Quaternion.Slerp(brutus.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-brutusTurnSpeed * Time.deltaTime));
        }
        else if (brutusTurningBack)
        {
            brutus.rotation = Quaternion.Slerp(brutus.rotation, brutusHomeRot, 1f - Mathf.Exp(-brutusTurnSpeed * Time.deltaTime));
            if (Quaternion.Angle(brutus.rotation, brutusHomeRot) < 0.5f) { brutus.rotation = brutusHomeRot; brutusTurningBack = false; }
        }
    }

    // Placed after the camera moves, so the tag doesn't lag a frame
    void OnCameraUpdated(CinemachineBrain brain)
    {
        PlaceTag(targetTag, targeted, brain.OutputCamera, brutus.position + Vector3.up * brutusTagHeight);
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
        StartCoroutine(PlayMove(QuickBite()));
    }

    // 0 Tug-o-war, 1 Heckle, 2 Scavenge
    public void PlaySkill(int index)
    {
        if (busy) return;
        switch (index)
        {
            case 0: StartCoroutine(PlayMove(TugOWar())); break;
            case 1: StartCoroutine(PlayMove(Heckle())); break;
            case 2: StartCoroutine(PlayMove(Scavenge())); break;
        }
    }

    public void PlayDefend()
    {
        if (busy) return;
        StartCoroutine(Defend());
    }

    // Milo's turn starts: the brace and the heckle wear off
    public void OnTurnStart()
    {
        if (defending)
        {
            defending = false;
            if (defendTag != null) defendTag.gameObject.SetActive(false);
            milo.localScale = miloScale;
            if (shield != null) Destroy(shield);
            Play(miloAnim, "Idle", 0.2f);
        }
        if (targeted)
        {
            targeted = false;
            brutusTurningBack = true;
        }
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
        defending = targeted = brutusTurningBack = false;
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

    // ---------------------------------------------------------------- ATTACK
    // Same quick bite as Shebu's attack
    IEnumerator QuickBite()
    {
        Play(miloAnim, "Run");
        yield return MoveTo(milo, brutus.position + ToMilo * attackGap, attackRunTime);
        Play(miloAnim, "Parry", 0.05f);
        yield return new WaitForSeconds(0.12f);

        Spawn(lab.hitSparkPrefab, BrutusCentre + ToMilo * 0.6f, Quaternion.identity);
        Play(brutusAnim, "Hurt", 0.05f);
        Shake(0.4f);
        yield return new WaitForSeconds(0.3f);
        Play(miloAnim, "Idle");
    }

    // ---------------------------------------------------------------- TUG-O-WAR
    // Bite on and pull. Mash E to fill the meter before time runs out: Brutus stumbles off balance.
    IEnumerator TugOWar()
    {
        Play(miloAnim, "Run");
        yield return MoveTo(milo, brutus.position + ToMilo * tugGap, attackRunTime);
        Play(miloAnim, "Parry", 0.05f);
        yield return new WaitForSeconds(0.15f);
        Play(miloAnim, "HoldGround", 0.1f); // braced, pulling back
        Play(brutusAnim, "Hurt", 0.05f);

        lab.chargeMeter.SetActive(true);
        lab.chargeFill.localScale = new Vector3(0f, 1f, 1f);
        Vector3 miloGrip = milo.position, brutusGrip = brutus.position;
        float pull = 0f;
        int mashes = 0;
        for (float t = 0f; t < tugTime && pull < 1f; t += Time.deltaTime)
        {
            if (PressedE)
            {
                mashes++;
                pull += 1f / tugMashes;
                brutusAnim.Play("Hurt", 0, 0f); // a jerk on every tug
            }
            pull = Mathf.Clamp01(pull - tugDrain * Time.deltaTime);
            lab.chargeFill.localScale = new Vector3(pull, 1f, 1f);
            lab.prompt.text = "MASH E!  " + mashes;

            // Both drag toward Milo's side as the meter fills, with a little strain wobble
            float wobble = Mathf.Sin(t * 45f) * 0.03f * (0.3f + pull);
            milo.position = miloGrip + ToMilo * (pull * tugMiloLean + wobble);
            brutus.position = brutusGrip + ToMilo * (pull * tugBrutusPull);
            yield return null;
        }
        lab.chargeMeter.SetActive(false);
        lab.prompt.text = "";

        bool good = pull >= 1f;
        if (good)
        {
            // Yanked forward onto his chin
            Play(brutusAnim, "Stagger", 0.05f);
            yield return Slide(brutus, brutusGrip + ToMilo * (tugBrutusPull + 0.3f), 0.15f);
            Spawn(lab.dustRingPrefab, brutus.position + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 1.3f;
            Shake(1.2f);
            ShowResult(true, "  OFF BALANCE");
        }
        else
        {
            // Brutus yanks free and Milo tumbles back
            Play(brutusAnim, "Idle", 0.1f);
            Play(miloAnim, "Hurt", 0.05f);
            StartCoroutine(Slide(brutus, brutusGrip, 0.2f));
            yield return Slide(milo, milo.position + ToMilo * 0.4f, 0.2f);
            ShowResult(false, "  " + mashes + " TUGS");
        }

        yield return new WaitForSeconds(0.6f);
        Play(miloAnim, "Idle");
        Play(brutusAnim, "Idle", 0.2f);
        yield return Slide(brutus, brutusHome, 0.5f);
    }

    // ---------------------------------------------------------------- HECKLE
    // Hop and yap at Brutus' side. Brutus turns on Milo until Milo's next turn.
    IEnumerator Heckle()
    {
        // Off to Brutus' side, on Milo's half of the field
        Vector3 side = Vector3.Cross(Vector3.up, ToMilo);
        if (Vector3.Dot(side, miloHome - brutusHome) < 0f) side = -side;
        Vector3 spot = brutus.position + (side + ToMilo * 0.6f).normalized * heckleDistance;

        Play(miloAnim, "Run");
        yield return MoveTo(milo, spot, Vector3.Distance(milo.position, spot) / runSpeed);
        yield return TurnTo(milo, Quaternion.LookRotation(FlatTo(brutus.position, milo.position)), 0.12f);
        targeted = true; // Brutus starts turning toward him
        brutusTurningBack = false;

        for (int i = 0; i < heckleHops; i++)
        {
            Play(miloAnim, "Bark", 0.05f);
            StartCoroutine(Yap());
            for (float t = 0f; t < hopTime; t += Time.deltaTime)
            {
                float u = t / hopTime;
                milo.position = spot + Vector3.up * (4f * hopHeight * u * (1f - u));
                yield return null;
            }
            milo.position = spot;
            Spawn(lab.dustRingPrefab, spot + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 0.35f;
        }
        Play(miloAnim, "Idle", 0.1f);
        Play(brutusAnim, "Idle_Scared", 0.2f); // riled up
        lab.resultText.text = "<color=#" + ColorUtility.ToHtmlStringRGB(teal) + ">HECKLED!</color>  BRUTUS GOES FOR MILO";
        yield return new WaitForSeconds(0.5f);
    }

    // A small bark ring that flies at Brutus' head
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
            SetLineColor(line, colour);
            yield return null;
        }
        Destroy(ring);
    }

    // ---------------------------------------------------------------- SCAVENGE
    // Dig in a spot nearby; a random item pops out.
    IEnumerator Scavenge()
    {
        Vector3 spot = miloHome + digSpot;
        Play(miloAnim, "Run");
        yield return MoveTo(milo, spot, Vector3.Distance(milo.position, spot) / runSpeed);
        Play(miloAnim, "HoldGround", 0.1f); // stand-in for digging

        float nextClod = 0f;
        for (float t = 0f; t < digTime; t += Time.deltaTime)
        {
            if (t >= nextClod)
            {
                StartCoroutine(Clod(spot));
                nextClod += clodEvery;
            }
            yield return null;
        }

        int pick = Random.Range(0, itemPrefabs.Length);
        Vector3 hole = spot + milo.forward * 0.5f;
        Spawn(lab.dustRingPrefab, hole + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * 0.6f;
        StartCoroutine(PopItem(itemPrefabs[pick], hole));
        Shake(0.3f);
        Play(miloAnim, "PlayBow", 0.1f);
        lab.resultText.text = "<color=#" + ColorUtility.ToHtmlStringRGB(teal) + ">FOUND:</color> " + itemNames[pick] + "!";
        yield return new WaitForSeconds(itemHold + 0.6f);
        Play(miloAnim, "Idle", 0.2f);
    }

    // Dirt flicked out behind Milo
    IEnumerator Clod(Vector3 spot)
    {
        Vector3 from = spot + Vector3.up * 0.2f;
        Vector3 back = -milo.forward + milo.right * Random.Range(-0.6f, 0.6f);
        Vector3 to = spot + back.normalized * Random.Range(0.6f, 1.1f);
        GameObject clod = Spawn(lab.dirtClodPrefab, from, Random.rotation);
        Vector3 scale = clod.transform.localScale * 0.6f;
        const float time = 0.35f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = t / time;
            clod.transform.position = Vector3.Lerp(from, to, u) + Vector3.up * (4f * 0.5f * u * (1f - u));
            clod.transform.localScale = scale * (u < 0.8f ? 1f : (1f - u) * 5f);
            yield return null;
        }
        Destroy(clod);
    }

    // Pops up with an overshoot, bobs, then fades. Always faces the camera.
    IEnumerator PopItem(GameObject prefab, Vector3 from)
    {
        GameObject item = Spawn(prefab, from, FaceCamera(from));
        SpriteRenderer sprite = item.GetComponentInChildren<SpriteRenderer>();
        Vector3 scale = item.transform.localScale;
        Vector3 top = from + Vector3.up * itemRise;

        const float pop = 0.3f;
        for (float t = 0f; t < pop; t += Time.deltaTime)
        {
            float u = t / pop;
            Vector3 pos = Vector3.Lerp(from, top, 1f - (1f - u) * (1f - u));
            item.transform.SetPositionAndRotation(pos, FaceCamera(pos));
            item.transform.localScale = scale * (u < 0.7f ? u / 0.7f * 1.25f : Mathf.Lerp(1.25f, 1f, (u - 0.7f) / 0.3f));
            yield return null;
        }
        item.transform.localScale = scale;

        for (float t = 0f; t < itemHold; t += Time.deltaTime)
        {
            Vector3 pos = top + Vector3.up * Mathf.Sin(t * 6f) * 0.05f;
            item.transform.SetPositionAndRotation(pos, FaceCamera(pos) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 5f) * 8f));
            yield return null;
        }

        Color c = sprite.color;
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            float u = t / 0.3f;
            sprite.color = new Color(c.r, c.g, c.b, c.a * (1f - u));
            item.transform.position = top + Vector3.up * u * 0.3f;
            yield return null;
        }
        Destroy(item);
    }

    // ---------------------------------------------------------------- DEFEND
    // Brace low with a shield ring until Milo's next turn
    IEnumerator Defend()
    {
        busy = true;
        lab.resultText.text = "";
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
        if (defendTag != null) defendTag.gameObject.SetActive(true);
        Shake(0.2f);
        lab.resultText.text = "<color=#" + ColorUtility.ToHtmlStringRGB(teal) + ">BRACED</color>";
        yield return new WaitForSeconds(0.4f);
        busy = false;
    }

    // ---------------------------------------------------------------- helpers

    static void Play(Animator anim, string state, float fade = 0.1f)
    {
        anim.CrossFadeInFixedTime(state, fade);
    }

    void Shake(float force)
    {
        if (lab.cam != null) lab.cam.GenerateImpulseWithForce(force);
    }

    void ShowResult(bool good, string extra = "")
    {
        string result = good ? "<color=#7CFC00>GOOD!</color>" : "<color=#FF5050>MISS</color>";
        lab.resultText.text = result + extra;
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

    // Slides without turning, easing out
    IEnumerator Slide(Transform t, Vector3 target, float time)
    {
        Vector3 from = t.position;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            float u = e / time;
            t.position = Vector3.Lerp(from, target, 1f - (1f - u) * (1f - u));
            yield return null;
        }
        t.position = target;
    }

    static void SetLineColor(LineRenderer line, Color c)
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

    Quaternion FaceCamera(Vector3 pos)
    {
        return Quaternion.LookRotation(pos - lab.view.position);
    }
}
