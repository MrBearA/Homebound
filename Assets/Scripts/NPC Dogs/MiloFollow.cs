// ★ NEW FILE: every line below is new.
using System.Collections;                    // ★ NEW: for the walk-to-battle coroutine
using UnityEngine;
using UnityEngine.Rendering;                 // ★ NEW: ShadowCastingMode, for hiding his shadow while faded

// MiloFollow: once Milo has been helped (GameState.miloHelped), he trots behind the player dog.
// Put it on Milo's root object. His model (with the Animator) is a child.
public class MiloFollow : MonoBehaviour
{
    public Transform target;                 // the player dog. Left empty = found by the "Player" tag
    public float followDistance = 1.5f;      // ★ CHANGED: only used for the emergency teleport spot now
    public float startBuffer = 0.4f;         // ★ CHANGED: Milo starts walking again once his follow slot is this far away (stops jitter)
    public float walkSpeed = 3f;             // copied from the dog's DogMovement.walkSpeed at Start
    public float runSpeed = 5f;              // ★ CHANGED: only for running into a battle; following uses the percents below

    [Header("Following Shebu")]                                          // ★ NEW
    public float runSpeedPercent = 0.85f;    // ★ NEW: Shebu runs -> Milo runs at 85% of Shebu's run speed (trails, never bumps him)
    public float catchUpPercent = 1.1f;      // ★ NEW: fallen behind -> 110% of Shebu's run speed
    public float catchUpDistance = 4f;       // ★ CHANGED: further than this from Shebu = catch up
    public float catchUpEndDistance = 2.5f;  // ★ NEW: back within this = drop to the normal speed again
    public float minGap = 1.5f;              // ★ NEW: never closer to Shebu than this
    public float sideOffset = 1f;            // ★ NEW: follow slot: this far to Shebu's side...
    public float backOffset = 1.5f;          // ★ NEW: ...and this far behind him
    public float sideSwitchSpeed = 1.5f;     // ★ NEW: how fast the slot slides to the other side when a wall is in the way
    public float bubbleDistance = 2f;        // ★ NEW: his F bubble shows only when Shebu stands still this close
    // ★ CHANGED: viewClearance, viewDodgeSpeed and viewSnapDistance removed: he no longer dodges or snaps out of the camera's view, he fades instead
    public float teleportDistance = 10f;     // ★ CHANGED: further than this = appear behind the dog, only on a spot the camera can't see
    public float turnSpeed = 10f;
    public float acceleration = 8f;          // how fast he speeds up and slows down

    [Header("Body (walls and buildings block him)")]                    // ★ NEW
    public float bodyRadius = 0.3f;          // ★ NEW: his CharacterController (added at Start if missing)
    public float bodyHeight = 0.9f;          // ★ NEW
    public float gravity = -20f;             // ★ NEW: same as DogMovement
    public float stuckTime = 2f;             // ★ NEW: no progress for this long = teleport behind the dog

    [Header("Fade when he blocks the camera")]                          // ★ NEW
    [Range(0f, 1f)] public float fadeAlpha = 0.25f; // ★ NEW: how see-through he gets (0 = invisible, 1 = solid)
    public float fadeDistance = 2f;          // ★ NEW: closer than this to the camera = fade
    public float fadeTime = 0.2f;            // ★ NEW: seconds to fade out or back in
    public float fadeLineRadius = 0.6f;      // ★ NEW: how thick the camera-to-Shebu line is (plus his body radius)

    [Header("Showing up")]
    public bool hideUntilHelped = false;     // true for the follower Milo in later scenes
    public bool hideForNewPack = false;      // true in Scene 4: if the New Pack ending is open, Milo waits there instead

    [Header("Animation (same numbers as DogAnimation)")]
    public float walkThreshold = 0.2f;
    public float runThreshold = 2.5f;
    public float walkAnimSpeed = 0.93f;
    public float runAnimSpeed = 4f;

    private Animator animator;
    private BattleManager battle;
    private string currentState = "";
    private bool moving = false;
    private float speed = 0f;
    private bool solidsOff = false;
    private Vector3 lastPosition;
    private RaycastHit[] hits = new RaycastHit[8];
    private bool battleWalking = false;      // ★ NEW: true while BattleManager walks him to his battle spot
    public bool RunningToBattle { get { return battleWalking; } } // ★ NEW: BattleManager waits for him to arrive
    private CharacterController cc;          // ★ NEW
    private float verticalVelocity = 0f;     // ★ NEW
    private float stuckTimer = 0f;           // ★ NEW
    private DogMovement dogMove;             // ★ NEW: to tell walking from running
    private CharacterController dogController; // ★ NEW: the dog's real speed
    private bool catchingUp = false;         // ★ NEW
    private bool runMode = false;            // ★ NEW: true = Run animation
    private int sideWanted = 1;              // ★ NEW: +1 = Shebu's right, -1 = his left
    private float sideValue = 1f;            // ★ NEW: slides toward sideWanted
    private float sideCheckTimer = 0f;       // ★ NEW
    private float lastSpeed = 0f;            // ★ NEW: Milo's real speed last frame (for the F bubble)
    private float lastDogSpeed = 0f;         // ★ NEW
    private float teleportRetry = 0f;        // ★ NEW: wait a moment before looking for an off-screen spot again

    // ★ NEW: fade state. While faded his renderers use see-through copies of his materials.
    private Renderer[] fadeRenderers;        // ★ NEW
    private Material[][] originalMaterials;  // ★ NEW
    private Material[][] fadeMaterials;      // ★ NEW
    private ShadowCastingMode[] originalShadows; // ★ NEW
    private float currentAlpha = 1f;         // ★ NEW
    private bool fadeSwapped = false;        // ★ NEW: true while the see-through copies are on
    private bool fadeBroken = false;         // ★ NEW: fade shader missing, fading switched off
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha"); // ★ NEW

    void Start()
    {
        if (hideUntilHelped && !GameState.miloHelped)
        {
            gameObject.SetActive(false);
            return;
        }
        if (hideForNewPack && GameState.miloHelped && GameState.pipHelped)
        {
            gameObject.SetActive(false);     // the New Pack corner already has a Milo waiting
            return;
        }

        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) target = player.transform;
        }
        if (target != null)
        {
            dogMove = target.GetComponent<DogMovement>();                      // ★ CHANGED: kept for later
            if (dogMove != null) walkSpeed = dogMove.walkSpeed;
            if (dogMove != null) runSpeed = Mathf.Max(runSpeed, dogMove.runSpeed); // ★ NEW: never slower than the dog's run
            dogController = target.GetComponent<CharacterController>();        // ★ NEW
        }

        animator = GetComponentInChildren<Animator>();
        battle = FindAnyObjectByType<BattleManager>();
        lastPosition = transform.position;
        SetUpBody();                         // ★ NEW
    }

    // ★ NEW: a CharacterController so walls and buildings stop him, set so it can never block or push the player dog.
    void SetUpBody()                                                           // ★ NEW
    {                                                                          // ★ NEW
        if (target != null) SetLayer(transform, target.gameObject.layer);      // ★ NEW: same layer as the player dog, so cameras ignore him
        cc = GetComponent<CharacterController>();                              // ★ NEW
        if (cc == null)                                                        // ★ NEW
        {                                                                      // ★ NEW
            cc = gameObject.AddComponent<CharacterController>();               // ★ NEW
            cc.radius = bodyRadius;                                            // ★ NEW
            cc.height = bodyHeight;                                            // ★ NEW
            cc.skinWidth = 0.03f;                                              // ★ NEW
            cc.stepOffset = 0.3f;                                              // ★ NEW
            cc.center = new Vector3(0f, bodyHeight * 0.5f + cc.skinWidth, 0f); // ★ NEW: feet (the pivot) stay on the floor
        }                                                                      // ★ NEW
        foreach (Collider own in GetComponentsInChildren<Collider>(true))      // ★ NEW: never bump into his own parts
        {                                                                      // ★ NEW
            if (own != cc) Physics.IgnoreCollision(cc, own);                   // ★ NEW
        }                                                                      // ★ NEW
        if (target != null)                                                    // ★ NEW: the player dog walks straight through him
        {                                                                      // ★ NEW
            foreach (Collider dogCol in target.GetComponentsInChildren<Collider>(true)) // ★ NEW
            {                                                                  // ★ NEW
                Physics.IgnoreCollision(cc, dogCol);                           // ★ NEW
            }                                                                  // ★ NEW
        }                                                                      // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: put him and all his parts on one layer.
    void SetLayer(Transform t, int layer)                                      // ★ NEW
    {                                                                          // ★ NEW
        t.gameObject.layer = layer;                                            // ★ NEW
        foreach (Transform child in t) SetLayer(child, layer);                 // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: TalkBubble asks this. While following, the F bubble shows only when Milo and Shebu both stand still, close together.
    public bool TalkBubbleAllowed()                                            // ★ NEW
    {                                                                          // ★ NEW
        if (!GameState.miloHelped || target == null) return true;              // ★ NEW: not following yet = normal NPC
        Vector3 d = target.position - transform.position;                      // ★ NEW
        d.y = 0f;                                                              // ★ NEW
        return lastSpeed < 0.1f && lastDogSpeed < 0.1f && d.magnitude <= bubbleDistance; // ★ NEW
    }                                                                          // ★ NEW

    void Update()
    {
        if (target == null) return;

        bool inBattle = battle != null && battle.state != BattleState.Idle;
        if (inBattle)                        // ★ NEW: BattleManager drives his animations during a battle
        {                                    // ★ NEW
            moving = false;                  // ★ NEW
            speed = 0f;                      // ★ NEW
            lastPosition = transform.position; // ★ NEW
            return;                          // ★ NEW
        }                                    // ★ NEW
        if (!GameState.miloHelped)           // ★ CHANGED: battle case handled above
        {
            moving = false;
            speed = 0f;
            Animate(0f, false);              // ★ CHANGED
            lastPosition = transform.position;
            return;
        }

        if (!solidsOff) TurnOffSolidColliders();

        Vector3 toDog = target.position - transform.position;
        toDog.y = 0f;
        float distance = toDog.magnitude;

        teleportRetry -= Time.deltaTime;                                       // ★ NEW
        bool fellOff = transform.position.y < target.position.y - 5f;          // ★ NEW: fell out of the level
        if ((distance > teleportDistance || fellOff) && teleportRetry <= 0f)   // ★ CHANGED: only too far or fell off; never because of the camera
        {
            if (TeleportBehindDog(fellOff))  // ★ CHANGED: only onto a spot the camera can't see (fell off = any safe spot)
            {                                                                  // ★ NEW
                toDog = target.position - transform.position;
                toDog.y = 0f;
                distance = toDog.magnitude;
            }                                                                  // ★ NEW
            else teleportRetry = 0.25f;                                        // ★ NEW: every spot is on screen: keep following, try again soon
        }

        // ★ NEW: how fast the dog is really going, and is that a run?
        float dogSpeed = 0f;                                                   // ★ NEW
        if (dogController != null)                                             // ★ NEW
        {                                                                      // ★ NEW
            Vector3 v = dogController.velocity;                                // ★ NEW
            v.y = 0f;                                                          // ★ NEW
            dogSpeed = v.magnitude;                                            // ★ NEW
        }                                                                      // ★ NEW
        float mult = dogMove != null ? dogMove.speedMultiplier : 1f;           // ★ CHANGED: slower when sick
        float dogWalk = dogMove != null ? dogMove.walkSpeed * mult : walkSpeed; // ★ CHANGED
        float dogRun = dogMove != null ? dogMove.runSpeed * mult : runSpeed;   // ★ NEW
        bool dogRunning = dogSpeed > dogWalk * 1.25f + 0.1f;                   // ★ NEW: clearly faster than a walk = running
        bool dogMoving = dogSpeed > walkThreshold;                             // ★ NEW

        // ★ NEW: the follow slot: beside and a bit behind Shebu, on the side without a wall
        UpdateSide();                                                          // ★ NEW
        Vector3 slot = SlotPosition(sideValue);                                // ★ NEW
        Vector3 toSlot = slot - transform.position;                            // ★ NEW
        toSlot.y = 0f;                                                         // ★ NEW
        float slotDistance = toSlot.magnitude;                                 // ★ NEW

        // ★ CHANGED: the camera sidestep/snap is gone. In the camera's way he just keeps following and fades (see LateUpdate).

        // ★ NEW: fallen far behind -> catch up until he's close again
        if (distance > catchUpDistance) catchingUp = true;                     // ★ NEW
        else if (distance < catchUpEndDistance) catchingUp = false;            // ★ NEW

        // Start and stop at different distances so he doesn't twitch when the dog stops. // ★ CHANGED: measured to his slot
        if (!moving && (dogMoving || slotDistance > startBuffer)) moving = true;          // ★ CHANGED
        else if (moving && !dogMoving && slotDistance < 0.15f) moving = false;            // ★ CHANGED

        float wanted = 0f;                                                     // ★ CHANGED
        runMode = false;                                                       // ★ NEW
        if (moving)                                                            // ★ CHANGED
        {                                                                      // ★ NEW
            if (catchingUp) { wanted = dogRun * catchUpPercent; runMode = true; }        // ★ NEW: 110%
            else if (dogRunning) { wanted = dogRun * runSpeedPercent; runMode = true; }  // ★ NEW: 85%, so he trails
            else wanted = slotDistance > 1f ? dogWalk * 1.3f : dogWalk;                  // ★ NEW: Shebu walks or stands -> Milo walks
            if (!catchingUp) wanted = Mathf.Min(wanted, Mathf.Max(slotDistance * 2.5f, 0.3f)); // ★ NEW: ease into the slot, no overshoot
        }                                                                      // ★ NEW
        speed = Mathf.MoveTowards(speed, wanted, acceleration * Time.deltaTime);

        Vector3 step = Vector3.zero;                                           // ★ NEW
        if (speed > 0.01f && slotDistance > 0.01f)                             // ★ CHANGED: heads for the slot, not for Shebu
        {
            step = toSlot / slotDistance * Mathf.Min(speed * Time.deltaTime, slotDistance); // ★ CHANGED
            step = KeepGap(step, dogWalk);                                     // ★ NEW: never inside minGap, never into Shebu
        }

        // ★ CHANGED: face where he's going; standing still = face the same way as Shebu
        if (step.sqrMagnitude > 0.000001f)                                     // ★ NEW
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(step), turnSpeed * Time.deltaTime); // ★ NEW
        else if (!moving)                                                      // ★ NEW
        {                                                                      // ★ NEW
            Vector3 face = target.forward;                                     // ★ NEW
            face.y = 0f;                                                       // ★ NEW
            if (face.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), turnSpeed * 0.5f * Time.deltaTime); // ★ NEW
        }                                                                      // ★ NEW

        MoveBody(step);                      // ★ CHANGED: CharacterController move + gravity instead of setting the position

        Vector3 moved = transform.position - lastPosition;
        moved.y = 0f;
        float actualSpeed = Time.deltaTime > 0f ? moved.magnitude / Time.deltaTime : 0f;
        lastPosition = transform.position;
        lastSpeed = actualSpeed;             // ★ NEW
        lastDogSpeed = dogSpeed;             // ★ NEW
        Animate(actualSpeed, runMode);       // ★ CHANGED: animation speed follows his real speed (no sliding)

        // ★ NEW: stuck = he wants to move but a wall keeps him (almost) still
        if (moving && step.magnitude > 0.001f && moved.magnitude < step.magnitude * 0.25f) stuckTimer += Time.deltaTime; // ★ NEW
        else stuckTimer = 0f;                                                  // ★ NEW
        if (stuckTimer > stuckTime && teleportRetry <= 0f)                     // ★ CHANGED
        {                                                                      // ★ NEW
            if (!TeleportBehindDog(false)) teleportRetry = 0.25f;              // ★ CHANGED: only onto an off-screen spot
        }                                                                      // ★ NEW
    }

    // ★ NEW: a step that would bring him closer than minGap loses its "toward Shebu" part (he slides around him),
    // ★ NEW: and inside the gap he only walks.
    Vector3 KeepGap(Vector3 step, float walk)                                  // ★ NEW
    {                                                                          // ★ NEW
        Vector3 dogFlat = target.position;                                     // ★ NEW
        dogFlat.y = transform.position.y;                                      // ★ NEW
        Vector3 next = transform.position + step;                              // ★ NEW
        if ((next - dogFlat).magnitude >= minGap) return step;                 // ★ NEW: far enough, fine
        Vector3 away = transform.position - dogFlat;                           // ★ NEW
        away.y = 0f;                                                           // ★ NEW
        if (away.sqrMagnitude < 0.0001f) away = -target.forward;               // ★ NEW
        away.Normalize();                                                      // ★ NEW
        float toward = Vector3.Dot(step, -away);                               // ★ NEW
        if (toward > 0f) step += away * toward;                                // ★ NEW: drop the part that goes into Shebu
        float maxStep = walk * Time.deltaTime;                                 // ★ NEW
        if (step.magnitude > maxStep) step = step.normalized * maxStep;        // ★ NEW: slow to a walk
        runMode = false;                                                       // ★ NEW
        return step;                                                           // ★ NEW
    }                                                                          // ★ NEW

    // ★ CHANGED: InCameraView, ViewGap and SnapToSlot removed (no more dodging the camera)

    // ★ NEW: after the camera has moved this frame: fade him out while he blocks the view, back in when he's clear.
    void LateUpdate()                                                          // ★ NEW
    {                                                                          // ★ NEW
        if (fadeBroken) return;                                                // ★ NEW
        bool inBattle = battle != null && battle.state != BattleState.Idle;    // ★ NEW
        bool inWay = !inBattle && !Talker.talking && BlocksCamera();           // ★ NEW: never faded in battles or talks
        float wantAlpha = inWay ? fadeAlpha : 1f;                              // ★ NEW
        float rate = (1f - fadeAlpha) / Mathf.Max(fadeTime, 0.01f);            // ★ NEW: full fade takes fadeTime seconds
        currentAlpha = Mathf.MoveTowards(currentAlpha, wantAlpha, rate * Time.deltaTime); // ★ NEW: smooth, no popping

        if (currentAlpha < 0.999f)                                             // ★ NEW
        {                                                                      // ★ NEW
            if (!fadeSwapped && !SwapToFade()) return;                         // ★ NEW
            for (int i = 0; i < fadeMaterials.Length; i++)                     // ★ NEW
                foreach (Material m in fadeMaterials[i]) m.SetFloat(AlphaId, currentAlpha); // ★ NEW
        }                                                                      // ★ NEW
        else if (fadeSwapped) SwapBack();                                      // ★ NEW: fully back: his real materials and shadow again
    }                                                                          // ★ NEW

    // ★ NEW: is he inside a capsule from the camera to Shebu, or right next to the camera?
    bool BlocksCamera()                                                        // ★ NEW
    {                                                                          // ★ NEW
        if (target == null) return false;                                      // ★ NEW
        Camera cam = Camera.main;                                              // ★ NEW
        if (cam == null) return false;                                         // ★ NEW
        Vector3 a = cam.transform.position;                                    // ★ NEW
        Vector3 body = transform.position + Vector3.up * bodyHeight * 0.5f;    // ★ NEW
        if (Vector3.Distance(a, body) < fadeDistance) return true;             // ★ NEW: right in the camera's face
        Vector3 ab = target.position + Vector3.up * 0.3f - a;                  // ★ NEW: to Shebu's body
        float t = Vector3.Dot(body - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f); // ★ NEW
        if (t <= 0f || t >= 1f) return false;                                  // ★ NEW: behind the camera or past Shebu
        return Vector3.Distance(body, a + ab * t) < fadeLineRadius + bodyRadius; // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: put the see-through copies on and hide his shadow. Copies are made the first time.
    bool SwapToFade()                                                          // ★ NEW
    {                                                                          // ★ NEW
        if (fadeRenderers == null && !BuildFadeMaterials()) { fadeBroken = true; return false; } // ★ NEW
        for (int i = 0; i < fadeRenderers.Length; i++)                         // ★ NEW
        {                                                                      // ★ NEW
            if (fadeRenderers[i] == null) continue;                            // ★ NEW
            originalMaterials[i] = fadeRenderers[i].sharedMaterials;           // ★ NEW: in case something changed them since
            originalShadows[i] = fadeRenderers[i].shadowCastingMode;           // ★ NEW
            fadeRenderers[i].sharedMaterials = fadeMaterials[i];               // ★ NEW
            fadeRenderers[i].shadowCastingMode = ShadowCastingMode.Off;        // ★ NEW
        }                                                                      // ★ NEW
        fadeSwapped = true;                                                    // ★ NEW
        return true;                                                           // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: his real materials and shadow back.
    void SwapBack()                                                            // ★ NEW
    {                                                                          // ★ NEW
        for (int i = 0; i < fadeRenderers.Length; i++)                         // ★ NEW
        {                                                                      // ★ NEW
            if (fadeRenderers[i] == null) continue;                            // ★ NEW
            fadeRenderers[i].sharedMaterials = originalMaterials[i];           // ★ NEW
            fadeRenderers[i].shadowCastingMode = originalShadows[i];           // ★ NEW
        }                                                                      // ★ NEW
        fadeSwapped = false;                                                   // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: the toon shader has no dither fade, so each of his materials gets a see-through copy
    // ★ NEW: (Homebound/MiloFade, in Assets/Resources) with the same base and shade colours.
    bool BuildFadeMaterials()                                                  // ★ NEW
    {                                                                          // ★ NEW
        Shader fadeShader = Shader.Find("Homebound/MiloFade");                 // ★ NEW
        if (fadeShader == null)                                                // ★ NEW
        {                                                                      // ★ NEW
            Debug.LogWarning("MiloFollow: shader Homebound/MiloFade not found, Milo won't fade."); // ★ NEW
            return false;                                                      // ★ NEW
        }                                                                      // ★ NEW
        Transform model = animator != null ? animator.transform : transform;   // ★ NEW: only his body, never the talk bubble
        System.Collections.Generic.List<Renderer> list = new System.Collections.Generic.List<Renderer>(); // ★ NEW
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))  // ★ NEW
            if (r is SkinnedMeshRenderer || r is MeshRenderer) list.Add(r);    // ★ NEW
        fadeRenderers = list.ToArray();                                        // ★ NEW
        originalMaterials = new Material[fadeRenderers.Length][];              // ★ NEW
        originalShadows = new ShadowCastingMode[fadeRenderers.Length];         // ★ NEW
        fadeMaterials = new Material[fadeRenderers.Length][];                  // ★ NEW
        for (int i = 0; i < fadeRenderers.Length; i++)                         // ★ NEW
        {                                                                      // ★ NEW
            Material[] src = fadeRenderers[i].sharedMaterials;                 // ★ NEW
            fadeMaterials[i] = new Material[src.Length];                       // ★ NEW
            for (int j = 0; j < src.Length; j++) fadeMaterials[i][j] = MakeFadeCopy(fadeShader, src[j]); // ★ NEW
        }                                                                      // ★ NEW
        return true;                                                           // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: one see-through copy: same colours (and texture, if any) as the toon material.
    Material MakeFadeCopy(Shader fadeShader, Material src)                     // ★ NEW
    {                                                                          // ★ NEW
        Material m = new Material(fadeShader);                                 // ★ NEW
        m.name = (src != null ? src.name : "Milo") + " (Fade)";                // ★ NEW
        if (src == null) return m;                                             // ★ NEW
        Color baseCol = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white); // ★ NEW
        Color shadeCol = src.HasProperty("_1st_ShadeColor") ? src.GetColor("_1st_ShadeColor") : baseCol * 0.7f; // ★ NEW
        m.SetColor("_BaseColor", baseCol);                                     // ★ NEW
        m.SetColor("_ShadeColor", shadeCol);                                   // ★ NEW
        if (src.HasProperty("_BaseColor_Step")) m.SetFloat("_ShadeStep", src.GetFloat("_BaseColor_Step")); // ★ NEW
        Texture tex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null; // ★ NEW
        if (tex == null && src.HasProperty("_BaseMap")) tex = src.GetTexture("_BaseMap"); // ★ NEW
        if (tex != null)                                                       // ★ NEW
        {                                                                      // ★ NEW
            m.SetTexture("_BaseMap", tex);                                     // ★ NEW
            m.SetTextureScale("_BaseMap", src.HasProperty("_MainTex") ? src.GetTextureScale("_MainTex") : Vector2.one);   // ★ NEW
            m.SetTextureOffset("_BaseMap", src.HasProperty("_MainTex") ? src.GetTextureOffset("_MainTex") : Vector2.zero); // ★ NEW
        }                                                                      // ★ NEW
        return m;                                                              // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: tidy up the copies made at runtime.
    void OnDestroy()                                                           // ★ NEW
    {                                                                          // ★ NEW
        if (fadeMaterials == null) return;                                     // ★ NEW
        foreach (Material[] set in fadeMaterials)                              // ★ NEW
            foreach (Material m in set) if (m != null) Destroy(m);             // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: switched off (scene change, cutscene): never leave him see-through.
    void OnDisable()                                                           // ★ NEW
    {                                                                          // ★ NEW
        if (fadeSwapped) SwapBack();                                           // ★ NEW
        currentAlpha = 1f;                                                     // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: Shebu's facing, flat.
    Vector3 DogForward()                                                       // ★ NEW
    {                                                                          // ★ NEW
        Vector3 f = target.forward;                                            // ★ NEW
        f.y = 0f;                                                              // ★ NEW
        return f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward;       // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: the follow slot for a side value (-1 left ... +1 right).
    Vector3 SlotPosition(float side)                                           // ★ NEW
    {                                                                          // ★ NEW
        Vector3 f = DogForward();                                              // ★ NEW
        Vector3 right = Vector3.Cross(Vector3.up, f);                          // ★ NEW
        Vector3 p = target.position - f * backOffset + right * side * sideOffset; // ★ NEW
        p.y = transform.position.y;                                            // ★ NEW
        return p;                                                              // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: every quarter second, check for walls. Switch sides only if this side is blocked and the other one isn't.
    void UpdateSide()                                                          // ★ NEW
    {                                                                          // ★ NEW
        sideCheckTimer -= Time.deltaTime;                                      // ★ NEW
        if (sideCheckTimer <= 0f)                                              // ★ NEW
        {                                                                      // ★ NEW
            sideCheckTimer = 0.25f;                                            // ★ NEW
            if (SlotBlocked(sideWanted) && !SlotBlocked(-sideWanted)) sideWanted = -sideWanted; // ★ NEW
        }                                                                      // ★ NEW
        sideValue = Mathf.MoveTowards(sideValue, sideWanted, sideSwitchSpeed * Time.deltaTime); // ★ NEW: smooth switch
    }                                                                          // ★ NEW

    bool SlotBlocked(int side)                                                 // ★ NEW
    {                                                                          // ★ NEW
        Vector3 f = DogForward();                                              // ★ NEW
        Vector3 right = Vector3.Cross(Vector3.up, f);                          // ★ NEW
        Vector3 from = target.position;                                        // ★ NEW
        Vector3 to = from - f * backOffset + right * side * (sideOffset + bodyRadius + 0.1f); // ★ NEW: room for his body too
        return Blocked(from, to);                                              // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: move with the CharacterController so walls block him; gravity keeps him on the floor.
    void MoveBody(Vector3 horizontal)                                          // ★ NEW
    {                                                                          // ★ NEW
        if (cc.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;    // ★ NEW
        verticalVelocity += gravity * Time.deltaTime;                          // ★ NEW
        cc.Move(horizontal + Vector3.up * verticalVelocity * Time.deltaTime);  // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: put him at "spot" right away (the CharacterController must be off to move it by hand).
    void PlaceAt(Vector3 spot)                                                 // ★ NEW
    {                                                                          // ★ NEW
        cc.enabled = false;                                                    // ★ NEW
        transform.position = spot;                                             // ★ NEW
        cc.enabled = true;                                                     // ★ NEW
        lastPosition = spot;                                                   // ★ NEW
        verticalVelocity = 0f;                                                 // ★ NEW
        stuckTimer = 0f;                                                       // ★ NEW
    }                                                                          // ★ NEW

    // ★ CHANGED: try spots behind and around the dog: free floor the dog can reach that the camera can't see.
    // ★ CHANGED: returns false (and doesn't move him) if every spot is on screen, unless anySpot is true (he fell out of the level).
    bool TeleportBehindDog(bool anySpot)                                       // ★ CHANGED
    {                                                                          // ★ NEW
        Camera cam = Camera.main;                                              // ★ NEW
        float dogFloor = GroundBelow(target.position + Vector3.up * 0.5f, out float y) ? y : target.position.y; // ★ NEW
        Vector3 back = -target.forward;                                        // ★ NEW
        back.y = 0f;                                                           // ★ NEW
        if (back.sqrMagnitude < 0.001f) back = Vector3.back;                   // ★ NEW
        back.Normalize();                                                      // ★ NEW
        float[] radii = { 2.5f, 4f, 6f };                                      // ★ NEW
        float[] angles = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 125f, -125f }; // ★ NEW: 0 = straight behind the dog
        Vector3 fallback = Vector3.zero;                                       // ★ NEW
        bool haveFallback = false;                                             // ★ NEW
        foreach (float r in radii)                                             // ★ NEW
        {                                                                      // ★ NEW
            foreach (float a in angles)                                        // ★ NEW
            {                                                                  // ★ NEW
                Vector3 p = target.position + Quaternion.Euler(0f, a, 0f) * back * r; // ★ NEW
                if (!GroundBelow(p + Vector3.up * 1.5f, out float floor)) continue;   // ★ NEW: nothing to stand on
                if (Mathf.Abs(floor - dogFloor) > 1.5f) continue;              // ★ NEW: a roof or a pit
                p.y = floor;                                                   // ★ NEW
                if (!SpaceIsFree(p)) continue;                                 // ★ NEW: inside a wall or a car
                if (Blocked(target.position + Vector3.up * 0.3f, p + Vector3.up * 0.4f)) continue; // ★ NEW: behind a wall = not reachable
                if (!haveFallback) { fallback = p; haveFallback = true; }      // ★ NEW
                if (cam == null || !OnScreen(cam, p + Vector3.up * 0.4f))      // ★ NEW: the camera won't see him pop in
                {                                                              // ★ NEW
                    PlaceAt(p);                                                // ★ NEW
                    FaceDog();                                                 // ★ NEW
                    return true;                                               // ★ CHANGED
                }                                                              // ★ NEW
            }                                                                  // ★ NEW
        }                                                                      // ★ NEW
        if (!anySpot) return false;                                            // ★ NEW: every spot is on screen: no teleport, he keeps following
        if (!haveFallback)                                                     // ★ NEW: no good spot at all: just behind the dog
        {                                                                      // ★ NEW
            fallback = target.position + back * followDistance;                // ★ NEW
            fallback.y = dogFloor;                                             // ★ NEW
        }                                                                      // ★ NEW
        PlaceAt(fallback);                                                     // ★ NEW
        FaceDog();                                                             // ★ NEW
        return true;                                                           // ★ NEW
    }                                                                          // ★ NEW

    void FaceDog()                                                             // ★ NEW
    {                                                                          // ★ NEW
        Vector3 look = target.position - transform.position;                   // ★ NEW
        look.y = 0f;                                                           // ★ NEW
        if (look.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(look); // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: true if the point is inside the camera's picture and nothing hides it.
    bool OnScreen(Camera cam, Vector3 point)                                   // ★ NEW
    {                                                                          // ★ NEW
        Vector3 v = cam.WorldToViewportPoint(point);                           // ★ NEW
        if (v.z <= 0f || v.x < -0.05f || v.x > 1.05f || v.y < -0.05f || v.y > 1.05f) return false; // ★ NEW
        return !Blocked(cam.transform.position, point);                        // ★ NEW: a wall in front of it = hidden
    }                                                                          // ★ NEW

    // ★ NEW: is anything solid (not Milo, not the player dog) between a and b?
    bool Blocked(Vector3 a, Vector3 b)                                         // ★ NEW
    {                                                                          // ★ NEW
        Vector3 d = b - a;                                                     // ★ NEW
        int count = Physics.RaycastNonAlloc(a, d.normalized, hits, d.magnitude, ~0, QueryTriggerInteraction.Ignore); // ★ NEW
        for (int i = 0; i < count; i++)                                        // ★ NEW
        {                                                                      // ★ NEW
            Transform h = hits[i].collider.transform;                          // ★ NEW
            if (!h.IsChildOf(transform) && !h.IsChildOf(target)) return true;  // ★ NEW
        }                                                                      // ★ NEW
        return false;                                                          // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: room for his body at this floor point?
    bool SpaceIsFree(Vector3 floor)                                            // ★ NEW
    {                                                                          // ★ NEW
        Vector3 bottom = floor + Vector3.up * (bodyRadius + 0.1f);             // ★ NEW: a bit above the floor so the floor itself doesn't count
        Vector3 top = floor + Vector3.up * Mathf.Max(bodyHeight - bodyRadius, bodyRadius + 0.11f); // ★ NEW
        Collider[] found = Physics.OverlapCapsule(bottom, top, bodyRadius, ~0, QueryTriggerInteraction.Ignore); // ★ NEW
        foreach (Collider c in found)                                          // ★ NEW
        {                                                                      // ★ NEW
            if (!c.transform.IsChildOf(transform) && !c.transform.IsChildOf(target)) return false; // ★ NEW
        }                                                                      // ★ NEW
        return true;                                                           // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: highest floor under "from" that isn't Milo or the player dog.
    bool GroundBelow(Vector3 from, out float floorY)                           // ★ NEW
    {                                                                          // ★ NEW
        floorY = 0f;                                                           // ★ NEW
        int count = Physics.RaycastNonAlloc(from, Vector3.down, hits, 6f, ~0, QueryTriggerInteraction.Ignore); // ★ NEW
        bool found = false;                                                    // ★ NEW
        for (int i = 0; i < count; i++)                                        // ★ NEW
        {                                                                      // ★ NEW
            Transform h = hits[i].collider.transform;                          // ★ NEW
            if (h.IsChildOf(transform) || h.IsChildOf(target)) continue;       // ★ NEW
            if (!found || hits[i].point.y > floorY) floorY = hits[i].point.y;  // ★ NEW
            found = true;                                                      // ★ NEW
        }                                                                      // ★ NEW
        return found;                                                          // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: BattleManager calls this at the start of a battle. Milo walks to his spot,
    // ★ NEW: turns to face the enemy and idles. Following resumes when the battle goes back to Idle.
    public void JoinBattle(Vector3 spot, Transform faceTarget)                 // ★ NEW
    {                                                                          // ★ NEW
        StopAllCoroutines();                                                   // ★ NEW
        StartCoroutine(RunToBattleSpot(spot, faceTarget));                     // ★ CHANGED: he runs in
    }                                                                          // ★ NEW

    IEnumerator RunToBattleSpot(Vector3 spot, Transform faceTarget)            // ★ CHANGED: was WalkToBattleSpot
    {                                                                          // ★ NEW
        battleWalking = true;                                                  // ★ NEW
        moving = false;                                                        // ★ NEW
        speed = 0f;                                                            // ★ NEW
        if (animator != null)                                                  // ★ NEW
        {                                                                      // ★ NEW
            PlayState("Run");                                                  // ★ CHANGED
            animator.speed = runSpeed / runAnimSpeed;                          // ★ CHANGED
        }                                                                      // ★ NEW
        float t = 0f;                                                          // ★ NEW
        while (t < 4f)                                                         // ★ NEW: safety limit, like the dog's walk-in
        {                                                                      // ★ NEW
            Vector3 toSpot = spot - transform.position;                        // ★ NEW
            toSpot.y = 0f;                                                     // ★ NEW
            if (toSpot.magnitude < 0.1f) break;                                // ★ NEW: arrived
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toSpot), turnSpeed * Time.deltaTime); // ★ NEW
            MoveBody(toSpot.normalized * Mathf.Min(runSpeed * Time.deltaTime, toSpot.magnitude)); // ★ CHANGED: run, and walls block him
            t += Time.deltaTime;                                               // ★ NEW
            yield return null;                                                 // ★ NEW
        }                                                                      // ★ NEW
        Vector3 left = spot - transform.position;                              // ★ NEW
        left.y = 0f;                                                           // ★ NEW
        if (left.magnitude > 0.3f)                                             // ★ NEW: something blocked the way: just put him on his spot
        {                                                                      // ★ NEW
            if (GroundBelow(spot + Vector3.up * 1.5f, out float floor)) spot.y = floor; // ★ NEW
            PlaceAt(spot);                                                     // ★ NEW
        }                                                                      // ★ NEW

        if (animator != null)                                                  // ★ NEW
        {                                                                      // ★ NEW
            PlayState("Idle");                                                 // ★ NEW
            animator.speed = 1f;                                               // ★ NEW
        }                                                                      // ★ NEW
        if (faceTarget != null)                                                // ★ NEW
        {                                                                      // ★ NEW
            Vector3 look = faceTarget.position - transform.position;           // ★ NEW
            look.y = 0f;                                                       // ★ NEW
            if (look.sqrMagnitude > 0.001f)                                    // ★ NEW
            {                                                                  // ★ NEW
                Quaternion face = Quaternion.LookRotation(look);               // ★ NEW
                for (float f = 0f; f < 0.3f; f += Time.deltaTime)              // ★ NEW
                {                                                              // ★ NEW
                    transform.rotation = Quaternion.Slerp(transform.rotation, face, 12f * Time.deltaTime); // ★ NEW
                    yield return null;                                         // ★ NEW
                }                                                              // ★ NEW
                transform.rotation = face;                                     // ★ NEW
            }                                                                  // ★ NEW
        }                                                                      // ★ NEW
        lastPosition = transform.position;                                     // ★ NEW
        battleWalking = false;                                                 // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: BattleManager plays his battle moves with this (Bark, HoldGround, PlayBow, Howl, Hurt, Idle), like DogAnimation.PlayOnce.
    public void PlayOnce(string state)                                          // ★ NEW
    {                                                                          // ★ NEW
        if (animator == null) return;                                          // ★ NEW
        currentState = state;                                                  // ★ NEW
        animator.speed = 1f;                                                   // ★ NEW
        animator.CrossFade(state, 0.1f, 0, 0f);                                // ★ NEW
    }                                                                          // ★ NEW

    // ★ CHANGED: Run when he's running (Shebu runs or he's catching up), else Walk; the clip speed always follows his real speed.
    void Animate(float actualSpeed, bool running)                             // ★ CHANGED
    {
        if (animator == null) return;
        if ((running || actualSpeed > runThreshold) && actualSpeed > runThreshold * 0.5f) // ★ CHANGED: still fast while slowing down = keep running
        {
            PlayState("Run");
            animator.speed = actualSpeed / runAnimSpeed;
        }
        else if (actualSpeed > walkThreshold)
        {
            PlayState("Walk");
            animator.speed = actualSpeed / walkAnimSpeed;
        }
        else
        {
            PlayState("Idle");
            animator.speed = 1f;
        }
    }

    void PlayState(string state)
    {
        if (state == currentState) return;
        currentState = state;
        animator.CrossFade(state, 0.15f);
    }

    // ★ CHANGED: SnapToGround removed; his CharacterController and gravity keep him on the floor now (GroundBelow is used for teleports)

    // While following, Milo shouldn't block the player dog, so his old solid colliders switch off. // ★ CHANGED
    // Trigger colliders (talk zones) and his CharacterController stay on.                         // ★ CHANGED
    void TurnOffSolidColliders()
    {
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (!c.isTrigger && c != cc) c.enabled = false; // ★ CHANGED: keep his CharacterController on
        }
        solidsOff = true;
    }
}
